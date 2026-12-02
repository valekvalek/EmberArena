const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const http = require("node:http");
const path = require("node:path");
const { chromium } = require("playwright");

const build = path.resolve("build/WebGL");
const results = path.resolve("playtest-results");
const mime = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css",
    ".wasm": "application/wasm", ".png": "image/png", ".jpg": "image/jpeg" };

async function serveBuild() {
    await fs.access(path.join(build, "index.html"));
    const server = http.createServer(async (req, res) => {
        try {
            const url = new URL(req.url, "http://localhost");
            const filename = path.resolve(build, "." + decodeURIComponent(url.pathname === "/" ? "/index.html" : url.pathname));
            if (!filename.startsWith(build + path.sep)) {
                res.writeHead(403).end();
                return;
            }
            const data = await fs.readFile(filename);
            res.writeHead(200, { "Content-Type": mime[path.extname(filename)] || "application/octet-stream" });
            res.end(data);
        } catch {
            res.writeHead(404).end();
        }
    });
    await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
    return server;
}

const keys = [["KeyD", 1, 0], ["KeyA", -1, 0], ["KeyS", 0, 1], ["KeyW", 0, -1]];

function evade(status) {
    if (!status.dangerRadius)
        return null;
    let best = null, distance = -1;
    for (const [key, dx, dy] of keys) {
        const x = Math.max(28, Math.min(332, status.x + dx * 54));
        const y = Math.max(116, Math.min(538, status.y + dy * 54));
        const score = Math.hypot(x - status.dangerX, y - status.dangerY);
        if (score > distance) {
            best = key;
            distance = score;
        }
    }
    return best;
}

async function play(page, canvas) {
    await canvas.click({ position: { x: 180, y: 582 } });
    await page.waitForFunction(() => window.__emberPlaytest?.phase === "Fighting");
    const start = await page.evaluate(() => window.__emberPlaytest);
    await page.keyboard.down("KeyD");
    try {
        await page.waitForFunction(x => window.__emberPlaytest.x > x + 5, start.x, { timeout: 5000 });
    } finally {
        await page.keyboard.up("KeyD");
    }

    let choices = 0;
    let engaged = false;
    const deadline = Date.now() + 180_000;
    while (Date.now() < deadline) {
        const status = await page.evaluate(() => window.__emberPlaytest);
        if (status.phase === "Victory") {
            assert.equal(status.wave, 1);
            assert.equal(choices, 2);
            assert.equal(status.defeated, 13);
            assert(engaged && status.fightSeconds > 0 && status.fightSeconds < status.elapsedSeconds);
            return { ...status, choices };
        }
        if (status.phase === "Defeat")
            throw new Error("Wave 1-1 ended in defeat: " + JSON.stringify(status));

        if (status.phase === "Upgrade") {
            await canvas.click({ position: { x: 180, y: 250 } });
            await page.waitForFunction(() => window.__emberPlaytest?.phase === "Fighting");
            choices++;
            continue;
        }

        engaged ||= status.enemies > 0;
        const key = evade(status);
        if (key) await page.keyboard.down(key);
        try {
            await page.waitForTimeout(key ? 230 : 85);
        } finally {
            if (key) await page.keyboard.up(key);
        }
    }
    throw new Error("Wave 1-1 did not finish in three minutes.");
}

async function main() {
    await fs.mkdir(results, { recursive: true });
    const server = await serveBuild();
    let browser;
    let page;
    const errors = [];
    try {
        browser = await chromium.launch({ args: ["--use-gl=angle", "--use-angle=swiftshader", "--enable-unsafe-swiftshader"] });
        page = await browser.newPage({ viewport: { width: 420, height: 720 } });
        page.on("pageerror", error => errors.push(error.message));
        await page.goto("http://127.0.0.1:" + server.address().port);
        await page.waitForFunction(() => window.__emberPlaytest?.phase === "Ready", { }, { timeout: 120_000 });
        const canvas = page.locator("#unity-canvas");
        await canvas.evaluate(el => Object.assign(el.style, { width: "360px", height: "640px" }));
        const summary = await play(page, canvas);
        assert.deepEqual(errors, []);
        await fs.writeFile(path.join(results, "wave-1-1.json"), JSON.stringify(summary, null, 2));
        console.log("Wave 1-1 complete:", JSON.stringify(summary));

        await canvas.click({ position: { x: 180, y: 384 } });
        await page.waitForFunction(() => window.__emberPlaytest?.phase === "Fighting" && window.__emberPlaytest.wave === 2);
        console.log("Wave 1-2 unlocked and started.");
    } finally {
        try {
            if (page) {
                await page.screenshot({ path: path.join(results, "playtest.png") });
                if (errors.length)
                    await fs.writeFile(path.join(results, "browser-errors.json"), JSON.stringify(errors, null, 2));
            }
        } finally {
            if (browser) await browser.close();
            server.close();
        }
    }
}

main().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
