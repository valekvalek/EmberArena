using System.Collections.Generic;
using UnityEngine;

public sealed partial class EmberArena : MonoBehaviour
{
    private const float Width = 360f;
    private const float Height = 640f;
    private const float JoystickDeadZone = 6f;
    private const float JoystickTravel = 42f;
    private const float PackPause = 0.85f;
    private const float ReinforcementPause = 0.55f;
    private const float CastWarning = 0.55f;
    private const float BossWarning = 0.75f;
    private const float BossSpread = 22f;
    private const float QuakeWarning = 0.9f;
    private const float QuakeRadius = 74f;
    private const float FrostDuration = 1.4f;
    private const float GolemWindup = 0.62f;
    private const float RunnerWindup = 0.34f;
    private const float ShieldChargeTime = 0.9f;
    private const float ImpactDuration = 0.32f;
    private static readonly Rect Field = new Rect(16, 104, 328, 446);
    private static readonly Color Ink = new Color32(14, 21, 32, 255);
    private static readonly Color Ember = new Color32(255, 190, 103, 255);
    private static readonly Color Mint = new Color32(110, 229, 200, 255);
    private static readonly Color Frost = new Color32(142, 213, 255, 255);
    private static readonly Color Rage = new Color32(255, 115, 93, 255);

    private enum Phase { Ready, Fighting, Upgrade, Defeat, Victory }
    private enum EnemyKind { Stalker, Caster, Runner, Warden }
    private enum Upgrade { Pierce, DoubleShot, Shield, QuickDraw, FleetFoot, Ricochet, Frostbolt, HeavyBolt, Recovery }
    private enum BossAttack { Fan, Quake }

    private static readonly Upgrade[] UpgradePool =
    {
        Upgrade.Pierce, Upgrade.DoubleShot, Upgrade.Shield, Upgrade.QuickDraw, Upgrade.FleetFoot,
        Upgrade.Ricochet, Upgrade.Frostbolt, Upgrade.HeavyBolt, Upgrade.Recovery
    };

    private sealed class Enemy
    {
        public EnemyKind Kind;
        public Vector2 Position;
        public int Health;
        public int MaxHealth;
        public float Cooldown;
        public float Recoil;
        public float Windup;
        public Vector2 CastDirection;
        public float Flinch;
        public float FrostTime;
        public float RecoveryTime;
        public BossAttack Attack;
        public Vector2 QuakeCenter;
        public Vector2 HitDirection;
        public ArenaWorld.Fighter Model;
    }

    private sealed class Shot
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public bool Hostile;
        public int HitsRemaining;
        public int Damage;
        public bool CanBounce;
        public Enemy FirstTarget;
        public Transform Model;
    }

    private struct Impact
    {
        public Vector2 Position;
        public float Remaining;
        public float Radius;
        public Color Color;
    }

    private readonly HashSet<Upgrade> upgrades = new HashSet<Upgrade>();
    private readonly List<Upgrade> offers = new List<Upgrade>();
    private readonly List<Impact> impacts = new List<Impact>();
    private readonly List<Enemy> enemies = new List<Enemy>();
    private readonly List<Shot> shots = new List<Shot>();
    private Phase phase;
    private Vector2 player;
    private Vector2 origin;
    private Vector2 aim;
    private int pointer = -1;
    private int wave;
    private int maximumHealth;
    private int baseDamage;
    private EnemyKind[][] packs;
    private int nextPack;
    private float packPause;
    private int defeatedEnemies;
    private float fightSeconds;
    private float activeFightSeconds;
    private bool reinforcement;
    private int bestClearMilliseconds;
    private bool personalBest;
    private int health;
    private float shieldCharge;
    private bool shieldSpent;
    private float attackInterval;
    private float attackCooldown;
    private float protection;
    private float speed;
    private ArenaWorld world;
    private ArenaWorld.Fighter heroModel;
    private Vector2 heroFacing = Vector2.up;
    private float recoil;
    private float doubleShotAngle;
    private int volleyCount;
    private Texture2D disc;
    private Texture2D ring;
    private GUIStyle title;
    private GUIStyle normal;
    private GUIStyle small;
    private GUIStyle cardDetail;
    private Rect viewport;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartGame()
    {
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.Portrait;
        Input.simulateMouseWithTouches = true;
        new GameObject("Ember Arena").AddComponent<EmberArena>();
    }

    private void Awake()
    {
        InitializeMenu();
        disc = MakeDisc(false);
        ring = MakeDisc(true);
        player = Field.center;
        world = new ArenaWorld(transform);
    }

    private static Texture2D MakeDisc(bool outline)
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        var pixels = new Color32[64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float radius = new Vector2(x - 31.5f, y - 31.5f).magnitude;
            float outer = Mathf.Clamp01(31.5f - radius);
            float inner = outline ? Mathf.Clamp01(radius - 28.5f) : 1;
            pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * outer * inner));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void OnDestroy()
    {
        world?.Dispose();
        Destroy(disc);
        Destroy(ring);
    }

    private static Vector3 Direction(Vector2 planar) => new Vector3(planar.x, 0, -planar.y);
    private static Vector3 WorldPosition(Vector2 position) => Direction(position - Field.center) / 40;


    private void ResetRun()
    {
        ClearBattle();
        ArenaProfile.Stats stats = profile.CurrentStats();
        ArenaProfile.Hero hero = ArenaProfile.Heroes[profile.HeroIndex];
        heroModel = world.CreateFighter(-1, hero.Color, hero.Scale);
        player = Field.center;
        heroFacing = Vector2.up;
        heroModel.Place(WorldPosition(player), Direction(heroFacing), false, 0, 1);
        wave = profile.SelectedWave;
        packs = BuildPacks(wave);
        bestClearMilliseconds = profile.BestTime(wave);
        maximumHealth = stats.Health;
        health = maximumHealth;
        baseDamage = stats.Damage;
        speed = stats.Speed;
        attackInterval = 1 / stats.FireRate;
        upgrades.Clear();
        offers.Clear();
        protection = 0;
        recoil = 0;
        doubleShotAngle = 11;
        volleyCount = 0;
        nextPack = 0;
        defeatedEnemies = 0;
        fightSeconds = 0;
        activeFightSeconds = 0;
        personalBest = false;
        StartPack();
    }

    private void ClearBattle()
    {
        foreach (Enemy enemy in enemies)
            Destroy(enemy.Model.Root.gameObject);
        enemies.Clear();
        ClearShots();
        impacts.Clear();
        if (heroModel != null)
        {
            Destroy(heroModel.Root.gameObject);
            heroModel = null;
        }
    }

    private void StartPack()
    {
        pointer = -1;
        aim = Vector2.zero;
        attackCooldown = 0.25f;
        shieldCharge = 0;
        shieldSpent = false;
        packPause = PackPause;
        reinforcement = false;
        phase = Phase.Fighting;
    }

    private static EnemyKind[][] BuildPacks(int wave)
    {
        int chapter = wave / ArenaProfile.WavesPerChapter;
        int localWave = wave % ArenaProfile.WavesPerChapter;
        const EnemyKind golem = EnemyKind.Stalker;
        const EnemyKind caster = EnemyKind.Caster;
        const EnemyKind runner = EnemyKind.Runner;
        if (wave == 0)
            return new[] { new[] { golem }, new[] { golem, golem }, new[] { golem, golem } };

        EnemyKind[][] packs;
        switch (localWave)
        {
            case 0:
                packs = new[] { new[] { golem, golem }, new[] { runner, runner }, new[] { golem, caster, runner } };
                break;
            case 1:
                packs = new[] { new[] { golem, caster }, new[] { golem, caster }, new[] { golem, golem, caster } };
                break;
            case 2:
                packs = new[] { new[] { golem, runner }, new[] { runner, runner }, new[] { golem, caster, runner } };
                break;
            case 3:
                packs = new[] { new[] { caster, caster }, new[] { golem, runner }, new[] { caster, caster, runner } };
                break;
            case 4:
                packs = new[] { new[] { golem, runner }, new[] { golem, golem, caster }, new[] { golem, runner, runner } };
                break;
            case 5:
                packs = new[] { new[] { caster, runner }, new[] { caster, runner, runner }, new[] { golem, caster, caster } };
                break;
            case 6:
                packs = new[] { new[] { golem, golem }, new[] { golem, caster, caster }, new[] { golem, runner, caster } };
                break;
            case 7:
                packs = new[] { new[] { runner, runner }, new[] { golem, runner, runner }, new[] { caster, runner, runner } };
                break;
            case 8:
                packs = new[] { new[] { golem, caster }, new[] { caster, caster, runner }, new[] { golem, golem, caster, runner } };
                break;
            default:
                packs = new[] { new[] { golem, runner }, new[] { golem, caster, runner }, new[] { EnemyKind.Warden, caster, runner } };
                break;
        }

        if (chapter >= 2 && packs[2].Length < 4)
        {
            var finalPack = new List<EnemyKind>(packs[2]) { chapter == 2 ? golem : chapter == 3 ? runner : caster };
            packs[2] = finalPack.ToArray();
        }
        return packs;
    }

    private void ClearShots()
    {
        foreach (Shot shot in shots)
            Destroy(shot.Model.gameObject);
        shots.Clear();
    }

    private void SpawnPack(EnemyKind[] pack)
    {
        float angle = ChoosePackAngle(pack.Length);
        for (int i = 0; i < pack.Length; i++)
        {
            Vector2 position = SpawnPosition(angle + i * (2 * Mathf.PI / pack.Length));
            EnemyKind kind = pack[i];
            int chapter = wave / ArenaProfile.WavesPerChapter;
            int localWave = wave % ArenaProfile.WavesPerChapter;
            int hp = kind == EnemyKind.Warden ? 22 + chapter * 5 :
                (kind == EnemyKind.Stalker ? 3 : 2) + chapter + localWave / 5;
            Color color = kind == EnemyKind.Caster ? new Color32(187, 129, 240, 255) :
                kind == EnemyKind.Runner ? Ember : new Color32(239, 109, 112, 255);
            float scale = kind == EnemyKind.Warden ? 1.95f : kind == EnemyKind.Runner ? 0.86f : 1;
            ArenaWorld.Fighter model = world.CreateFighter((int)kind, color, scale);
            model.Place(WorldPosition(position), Direction(player - position), false, 0, 1);
            enemies.Add(new Enemy
            {
                Kind = kind, Position = position, Health = hp, MaxHealth = hp, Cooldown = 1.1f, Model = model
            });
        }
    }

    private static Vector2 SpawnPosition(float angle) => Field.center +
        new Vector2(145 * Mathf.Cos(angle), 198 * Mathf.Sin(angle));

    private float ChoosePackAngle(int count)
    {
        const int candidates = 12;
        float start = wave + nextPack * 0.37f + (reinforcement ? 0.41f : 0);
        float bestAngle = start;
        float bestDistance = -1;
        for (int candidate = 0; candidate < candidates; candidate++)
        {
            float angle = start + candidate * (2 * Mathf.PI / (count * candidates));
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Vector2 spawn = SpawnPosition(angle + i * (2 * Mathf.PI / count));
                nearest = Mathf.Min(nearest, (spawn - player).sqrMagnitude);
            }
            if (nearest > bestDistance)
            {
                bestAngle = angle;
                bestDistance = nearest;
            }
        }
        return bestAngle;
    }

    private void UpdateEncounter(float dt)
    {
        if (enemies.Count > 0)
            return;

        if (packPause > 0)
        {
            packPause = Mathf.Max(0, packPause - dt);
            if (packPause == 0)
            {
                if (reinforcement)
                    SpawnPack(BuildReinforcements());
                else
                    SpawnPack(packs[nextPack++]);
            }
            return;
        }

        ClearShots();
        bool bossGroup = nextPack == packs.Length &&
            wave % ArenaProfile.WavesPerChapter == ArenaProfile.WavesPerChapter - 1;
        if (!reinforcement && !bossGroup)
        {
            reinforcement = true;
            packPause = ReinforcementPause;
            return;
        }

        if (nextPack == packs.Length)
            FinishRun(true);
        else
        {
            phase = Phase.Upgrade;
            PrepareOffers();
        }
    }

    private EnemyKind[] BuildReinforcements()
    {
        if (wave == 0)
            return nextPack == 1
                ? new[] { EnemyKind.Stalker, EnemyKind.Stalker }
                : new[] { EnemyKind.Stalker, EnemyKind.Stalker, EnemyKind.Stalker };

        EnemyKind ranged = wave % ArenaProfile.WavesPerChapter == 2 ? EnemyKind.Runner : EnemyKind.Caster;
        EnemyKind flanker = wave == 1 ? EnemyKind.Stalker : EnemyKind.Runner;
        return nextPack == 1
            ? new[] { EnemyKind.Stalker, ranged }
            : new[] { EnemyKind.Stalker, ranged, flanker };
    }

    private void FinishRun(bool victory)
    {
        heroModel.Root.gameObject.SetActive(true);
        phase = victory ? Phase.Victory : Phase.Defeat;
        if (!victory)
            return;

        int milliseconds = Mathf.Max(1, Mathf.RoundToInt(fightSeconds * 1000));
        personalBest = profile.CompleteWave(wave, milliseconds);
        if (personalBest)
            bestClearMilliseconds = milliseconds;
    }

    private void Update()
    {
        UpdateViewport();
        world.SetViewport(viewport);
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        UpdateImpacts(dt);
        if (phase != Phase.Fighting || viewport.width <= 0)
            return;

        fightSeconds += Time.deltaTime;
        if (enemies.Count > 0)
            activeFightSeconds += Time.deltaTime;
        ReadPointer();
        Vector2 movement = aim;
        if (pointer == -1)
        {
            movement = new Vector2(
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) -
                (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0) -
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)).normalized;
        }

        player = ClampToField(player + movement * speed * dt, 12);
        bool moving = movement.sqrMagnitude > 0;
        if (moving)
        {
            heroFacing = movement;
            shieldCharge = 0;
            shieldSpent = false;
        }
        else if (upgrades.Contains(Upgrade.Shield) && !shieldSpent)
        {
            shieldCharge = Mathf.Min(ShieldChargeTime, shieldCharge + dt);
        }
        recoil = Mathf.Max(0, recoil - dt * 7);
        attackCooldown -= dt;
        protection -= dt;
        if (!moving && attackCooldown <= 0 && enemies.Count > 0)
        {
            Enemy nearest = enemies[0];
            foreach (Enemy enemy in enemies)
                if ((enemy.Position - player).sqrMagnitude < (nearest.Position - player).sqrMagnitude)
                    nearest = enemy;

            Vector2 target = nearest.Position - player;
            if (target.sqrMagnitude > 0.01f)
                heroFacing = target;
            recoil = 1;
            volleyCount++;
            int boltDamage = upgrades.Contains(Upgrade.HeavyBolt) && volleyCount % 3 == 0 ?
                baseDamage * 2 : baseDamage;
            Fire(player, heroFacing, 385, false, boltDamage, boltDamage > baseDamage);
            if (upgrades.Contains(Upgrade.DoubleShot))
            {
                Fire(player, RotateAim(heroFacing, doubleShotAngle), 385, false, baseDamage);
                doubleShotAngle = -doubleShotAngle;
            }
            attackCooldown = attackInterval;
        }

        heroModel.Place(WorldPosition(player), Direction(heroFacing), moving, recoil, dt);
        heroModel.Root.gameObject.SetActive(protection <= 0 || Mathf.Repeat(protection, 0.18f) < 0.11f);

        foreach (Enemy enemy in enemies)
            UpdateEnemy(enemy, dt);
        UpdateShots(dt);

        if (health <= 0)
            FinishRun(false);
        else
            UpdateEncounter(dt);
    }

    private void UpdateViewport()
    {
        Rect safe = Screen.safeArea;
        float scale = Mathf.Min(safe.width / Width, safe.height / Height);
        viewport = new Rect(safe.center.x - Width * scale / 2,
            Screen.height - safe.center.y - Height * scale / 2, Width * scale, Height * scale);
    }

    private void ReadPointer()
    {
        if (pointer == -2)
        {
            if (Input.GetMouseButton(0))
                MovePointer(Input.mousePosition);
            else
                ReleasePointer();
            return;
        }

        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (pointer == -1 && touch.phase == TouchPhase.Began && BeginPointer(touch.position))
                pointer = touch.fingerId;
            if (touch.fingerId != pointer)
                continue;

            found = true;
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                ReleasePointer();
            else
                MovePointer(touch.position);
            break;
        }

        if (pointer >= 0 && !found)
            ReleasePointer();
        if (pointer == -1 && Input.touchCount == 0 && Input.GetMouseButtonDown(0) &&
            BeginPointer(Input.mousePosition))
            pointer = -2;
    }

    private Vector2 ToArena(Vector2 screen) =>
        (new Vector2(screen.x, Screen.height - screen.y) - viewport.position) / (viewport.width / Width);

    private bool BeginPointer(Vector2 screen)
    {
        origin = ToArena(screen);
        return new Rect(0, Field.yMin, Width, Height - Field.yMin).Contains(origin);
    }

    private void MovePointer(Vector2 screen)
    {
        Vector2 delta = ToArena(screen) - origin;
        float distance = delta.magnitude;
        float strength = Mathf.InverseLerp(JoystickDeadZone, JoystickTravel, distance);
        aim = strength > 0 ? delta * (strength / distance) : Vector2.zero;
    }

    private void ReleasePointer()
    {
        pointer = -1;
        aim = Vector2.zero;
    }

    private void UpdateEnemy(Enemy enemy, float dt)
    {
        Vector2 offset = player - enemy.Position;
        float distance = offset.magnitude;
        bool boss = enemy.Kind == EnemyKind.Warden;
        bool ranged = enemy.Kind == EnemyKind.Caster || boss;
        bool windingUp = enemy.Windup > 0;
        bool recovering = enemy.RecoveryTime > 0;
        enemy.FrostTime = Mathf.Max(0, enemy.FrostTime - dt);
        float pace = enemy.Kind == EnemyKind.Runner ? 118 : 58;
        if (enemy.FrostTime > 0)
            pace *= 0.6f;
        float radius = Radius(enemy);
        float attackRange = ranged ? 225 : MeleeRadius(enemy);
        float stopDistance = ranged ? 132 : attackRange - 8;
        bool moving = !windingUp && !recovering && distance > stopDistance;
        if (moving)
            enemy.Position = ClampToField(enemy.Position + offset.normalized * pace * dt, radius);

        enemy.Recoil = Mathf.Max(0, enemy.Recoil - dt * 6);
        enemy.Flinch = Mathf.Max(0, enemy.Flinch - dt * 8);
        if (windingUp)
        {
            enemy.Windup = Mathf.Max(0, enemy.Windup - dt);
            if (enemy.Windup == 0)
            {
                if (boss)
                    ResolveBossAttack(enemy);
                else if (ranged)
                    Fire(enemy.Position, enemy.CastDirection, 151, true);
                else
                {
                    if (InsideMelee(enemy))
                        HurtPlayer();
                    AddImpact(enemy.Position, Ember);
                }
                enemy.Recoil = 1;
                enemy.Cooldown = boss ? 0 : 1.1f;
            }
        }
        else if (recovering)
        {
            enemy.RecoveryTime = Mathf.Max(0, enemy.RecoveryTime - dt);
        }
        else
        {
            enemy.Cooldown = Mathf.Max(0, enemy.Cooldown - dt);
            Vector2 target = player - enemy.Position;
            if (enemy.Cooldown == 0 && target.sqrMagnitude <= attackRange * attackRange)
            {
                enemy.CastDirection = target.sqrMagnitude > 0.0001f ? target.normalized :
                    (enemy.CastDirection.sqrMagnitude > 0 ? enemy.CastDirection : Vector2.up);
                if (boss)
                {
                    enemy.QuakeCenter = player;
                    enemy.Windup = BossWindup(enemy);
                }
                else
                    enemy.Windup = ranged ? CastWarning : MeleeWindup(enemy);
                moving = false;
            }
        }

        Vector2 facing = windingUp || enemy.Windup > 0 ? enemy.CastDirection : offset;
        Vector3 visualOffset = Direction(enemy.HitDirection) * (0.13f * enemy.Flinch);
        if (!ranged)
            visualOffset.y -= 0.13f * (enemy.Windup / MeleeWindup(enemy));
        else if (boss && enemy.Attack == BossAttack.Quake && enemy.Windup > 0)
            visualOffset.y += 0.28f * (1 - enemy.Windup / QuakeWarning);
        enemy.Model.Place(WorldPosition(enemy.Position) + visualOffset, Direction(facing), moving, enemy.Recoil, dt);
    }

    private static bool IsEnraged(Enemy enemy) => enemy.Health * 2 <= enemy.MaxHealth;

    private static float BossWindup(Enemy enemy) => enemy.Attack == BossAttack.Quake ? QuakeWarning : BossWarning;

    private void ResolveBossAttack(Enemy boss)
    {
        bool enraged = IsEnraged(boss);
        if (boss.Attack == BossAttack.Quake)
        {
            if ((player - boss.QuakeCenter).sqrMagnitude <= QuakeRadius * QuakeRadius)
                HurtPlayer();
            AddImpact(boss.QuakeCenter, Rage, QuakeRadius);
            boss.RecoveryTime = enraged ? 0.85f : 1.35f;
            boss.Attack = BossAttack.Fan;
        }
        else
        {
            Fire(boss.Position, boss.CastDirection, 151, true);
            Fire(boss.Position, RotateAim(boss.CastDirection, BossSpread), 151, true);
            Fire(boss.Position, RotateAim(boss.CastDirection, -BossSpread), 151, true);
            boss.RecoveryTime = enraged ? 0.48f : 0.8f;
            boss.Attack = BossAttack.Quake;
        }
    }

    private static float MeleeRadius(Enemy enemy) => enemy.Kind == EnemyKind.Runner ? 33 : 44;
    private static float MeleeWindup(Enemy enemy) => enemy.Kind == EnemyKind.Runner ? RunnerWindup : GolemWindup;

    private bool InsideMelee(Enemy enemy)
    {
        float radius = MeleeRadius(enemy);
        return (player - enemy.Position).sqrMagnitude <= radius * radius;
    }

    private static Vector2 RotateAim(Vector2 direction, float degrees) =>
        Quaternion.Euler(0, 0, degrees) * direction;

    private static float Radius(Enemy enemy) => enemy.Kind == EnemyKind.Warden ? 20 : 10;

    private static Vector2 ClampToField(Vector2 position, float margin) => new Vector2(
        Mathf.Clamp(position.x, Field.xMin + margin, Field.xMax - margin),
        Mathf.Clamp(position.y, Field.yMin + margin, Field.yMax - margin));

    private void Fire(Vector2 position, Vector2 direction, float speed, bool hostile, int damage = 1, bool heavy = false)
    {
        Color color = hostile ? Ember : heavy ? new Color32(255, 225, 146, 255) :
            upgrades.Contains(Upgrade.Frostbolt) ? Frost : Mint;
        Transform model = world.CreateShot(color, hostile);
        model.position = ShotPosition(position, hostile);
        if (direction.sqrMagnitude > 0.001f)
            model.rotation = Quaternion.LookRotation(Direction(direction));
        shots.Add(new Shot
        {
            Position = position, Velocity = direction.normalized * speed, Hostile = hostile, Model = model,
            Damage = damage,
            CanBounce = !hostile && upgrades.Contains(Upgrade.Ricochet),
            HitsRemaining = !hostile && upgrades.Contains(Upgrade.Pierce) ? 2 : 1
        });
    }

    private static Vector3 ShotPosition(Vector2 position, bool hostile) =>
        WorldPosition(position) + Vector3.up * (hostile ? 0.33f : 0.49f);

    private void HurtPlayer()
    {
        if (protection > 0 || health <= 0)
            return;
        if (shieldCharge >= ShieldChargeTime && !shieldSpent)
        {
            shieldSpent = true;
            shieldCharge = 0;
            protection = 0.18f;
            AddImpact(player, Mint);
            return;
        }
        health--;
        protection = 0.8f;
        AddImpact(player, new Color32(255, 104, 104, 255));
    }

    private void UpdateShots(float dt)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot shot = shots[i];
            Vector2 start = shot.Position;
            Vector2 step = shot.Velocity * dt;
            shot.Position = start + step;
            bool hit;
            if (shot.Hostile)
            {
                hit = HitEntry(start, shot.Position, player, 12) <= 1;
                if (hit)
                    HurtPlayer();
            }
            else
                hit = AdvanceFriendlyShot(shot, start, step);

            shot.Model.position = ShotPosition(shot.Position, shot.Hostile);
            if (hit || OutsideField(shot.Position))
            {
                Destroy(shot.Model.gameObject);
                shots.RemoveAt(i);
            }
        }
    }

    private static bool OutsideField(Vector2 position) => position.x < Field.xMin || position.x > Field.xMax ||
        position.y < Field.yMin || position.y > Field.yMax;

    private bool AdvanceFriendlyShot(Shot shot, Vector2 start, Vector2 step)
    {
        if (!shot.CanBounce || !OutsideField(shot.Position))
            return HitEnemies(shot, start);

        float verticalWall = step.x > 0 ? Field.xMax : Field.xMin;
        float horizontalWall = step.y > 0 ? Field.yMax : Field.yMin;
        float hitX = step.x == 0 ? float.PositiveInfinity : (verticalWall - start.x) / step.x;
        float hitY = step.y == 0 ? float.PositiveInfinity : (horizontalWall - start.y) / step.y;
        float entry = Mathf.Min(hitX, hitY);
        Vector2 contact = start + step * entry;
        bool reflectX = hitX <= hitY + 0.00001f;
        bool reflectY = hitY <= hitX + 0.00001f;
        if (reflectX)
            contact.x = verticalWall;
        if (reflectY)
            contact.y = horizontalWall;
        shot.Position = contact;
        if (HitEnemies(shot, start))
            return true;

        shot.CanBounce = false;
        shot.Velocity = new Vector2(reflectX ? -shot.Velocity.x : shot.Velocity.x,
            reflectY ? -shot.Velocity.y : shot.Velocity.y);
        shot.Model.rotation = Quaternion.LookRotation(Direction(shot.Velocity));
        AddImpact(contact, Mint);
        Vector2 reflectedStep = new Vector2(reflectX ? -step.x : step.x, reflectY ? -step.y : step.y);
        shot.Position = contact + reflectedStep * (1 - entry);
        return HitEnemies(shot, contact);
    }

    private bool HitEnemies(Shot shot, Vector2 start)
    {
        while (shot.HitsRemaining > 0)
        {
            Enemy closest = null;
            float earliest = float.PositiveInfinity;
            foreach (Enemy enemy in enemies)
            {
                if (enemy == shot.FirstTarget)
                    continue;
                float entry = HitEntry(start, shot.Position, enemy.Position, Radius(enemy) + 3);
                if (entry < earliest)
                {
                    earliest = entry;
                    closest = enemy;
                }
            }

            if (closest == null)
                return false;

            closest.Health -= shot.Damage;
            if (upgrades.Contains(Upgrade.Frostbolt))
                closest.FrostTime = FrostDuration;
            closest.Flinch = 1;
            closest.HitDirection = shot.Velocity.normalized;
            AddImpact(closest.Position, Mint);
            if (closest.Health <= 0)
            {
                Destroy(closest.Model.Root.gameObject);
                enemies.Remove(closest);
                defeatedEnemies++;
            }
            shot.FirstTarget = closest;
            shot.HitsRemaining--;
        }
        return true;
    }

    private static float HitEntry(Vector2 start, Vector2 end, Vector2 center, float radius)
    {
        Vector2 offset = start - center;
        float outside = offset.sqrMagnitude - radius * radius;
        if (outside <= 0)
            return 0;
        Vector2 step = end - start;
        float length = step.sqrMagnitude;
        float projected = Vector2.Dot(step, offset);
        float discriminant = projected * projected - length * outside;
        if (length <= 0 || projected >= 0 || discriminant < 0)
            return float.PositiveInfinity;
        float entry = (-projected - Mathf.Sqrt(discriminant)) / length;
        return entry <= 1 ? entry : float.PositiveInfinity;
    }

    private void AddImpact(Vector2 position, Color color, float radius = 0)
    {
        impacts.Add(new Impact { Position = position, Remaining = ImpactDuration, Color = color, Radius = radius });
    }

    private void UpdateImpacts(float dt)
    {
        for (int i = impacts.Count - 1; i >= 0; i--)
        {
            Impact impact = impacts[i];
            impact.Remaining -= dt;
            if (impact.Remaining <= 0)
                impacts.RemoveAt(i);
            else
                impacts[i] = impact;
        }
    }

    private void OnGUI()
    {
        UpdateViewport();
        if (viewport.width <= 0)
            return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            normal = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            cardDetail = new GUIStyle(small) { wordWrap = true };
        }

        Box(new Rect(0, 0, viewport.xMin, Screen.height), Ink);
        Box(new Rect(viewport.xMax, 0, Screen.width - viewport.xMax, Screen.height), Ink);
        Box(new Rect(viewport.xMin, 0, viewport.width, viewport.yMin), Ink);
        Box(new Rect(viewport.xMin, viewport.yMax, viewport.width, Screen.height - viewport.yMax), Ink);
        Matrix4x4 original = GUI.matrix;
        float scale = viewport.width / Width;
        GUI.matrix = Matrix4x4.TRS(viewport.position, Quaternion.identity, new Vector3(scale, scale, 1));
        if (phase == Phase.Ready)
            DrawStartMenu();
        else
        {
            DrawArena();
            if (phase != Phase.Fighting)
                DrawOverlay();
        }
        GUI.matrix = original;
    }

    private void DrawArena()
    {
        GUI.Label(new Rect(16, 15, 320, 38), "EMBER ARENA", title);
        int pack = packPause > 0 && !reinforcement ? nextPack + 1 : nextPack;
        GUI.Label(new Rect(16, 60, 200, 24),
            $"Волна {ArenaProfile.WaveName(wave)}  ·  Группа {pack}/{packs.Length}", normal);
        if (phase == Phase.Fighting && packPause > 0)
        {
            string announcement = reinforcement ? "Подходит подкрепление" :
                pack == 1 ? "Волна начинается" : "Приближается новая группа";
            GUI.Label(new Rect(16, 83, 320, 20), announcement, small);
        }

        const float spacing = 3;
        float segment = 112f / maximumHealth;
        for (int i = 0; i < maximumHealth; i++)
            Box(new Rect(232 + segment * i, 66, segment - spacing, 8),
                i < health ? Mint : new Color32(46, 61, 75, 255));

        if (phase == Phase.Fighting)
        {
            DrawWarnings();
            DrawShield();
        }
        DrawImpacts();

        foreach (Enemy enemy in enemies)
        {
            if (enemy.Kind == EnemyKind.Warden)
            {
                DrawBossHealth(enemy);
                continue;
            }

            Vector3 head = world.Project(WorldPosition(enemy.Position) + Vector3.up * 1.06f);
            Vector2 point = ToArena(head);
            const float width = 23;
            Box(new Rect(point.x - width / 2, point.y, width, 4), Ink);
            Box(new Rect(point.x - width / 2, point.y, width * enemy.Health / enemy.MaxHealth, 4),
                enemy.FrostTime > 0 ? Frost : Ember);
        }

        if (pointer != -1 && phase == Phase.Fighting)
        {
            Circle(origin, 31, new Color(0.7f, 0.9f, 1f, 0.13f));
            Circle(origin + aim * 25, 10, new Color(0.7f, 0.9f, 1f, 0.6f));
        }

        if (phase == Phase.Fighting)
            DrawCombatGuide();
    }

    private void DrawCombatGuide()
    {
        const float barWidth = 250f;
        float charge = 1 - Mathf.Clamp01(attackCooldown / attackInterval);
        GUI.Label(new Rect(16, 553, 72, 22), "Арбалет", small);
        Box(new Rect(94, 563, barWidth, 5), Ink);
        Box(new Rect(94, 563, barWidth * charge, 5), Mint);

        bool touch = Application.isMobilePlatform || Input.touchCount > 0;
        string movement = touch ? "Потяни палец. Отпусти, чтобы выстрелить." :
            "WASD или стрелки. Стой, чтобы стрелять.";
        string danger = wave == 0 ? "Выйди из круга до удара голема." :
            "Круг отмечает удар, линия — траекторию выстрела.";
        GUI.Label(new Rect(16, 579, 328, 22), movement, small);
        GUI.Label(new Rect(16, 601, 328, 22), danger, small);
    }

    private void DrawBossHealth(Enemy boss)
    {
        bool enraged = IsEnraged(boss);
        GUI.Label(new Rect(16, 517, 328, 21), enraged ? "СТРАЖ  ·  ЯРОСТЬ" : "СТРАЖ", small);
        Box(new Rect(16, 539, 328, 8), Ink);
        Box(new Rect(16, 539, 328f * boss.Health / boss.MaxHealth, 8), enraged ? Rage : Ember);
    }

    private void DrawWarnings()
    {
        foreach (Enemy enemy in enemies)
        {
            if (enemy.Windup <= 0)
                continue;

            if (enemy.Kind == EnemyKind.Stalker || enemy.Kind == EnemyKind.Runner)
            {
                float progressMelee = 1 - enemy.Windup / MeleeWindup(enemy);
                Color fill = new Color(1f, 0.45f, 0.19f, Mathf.Lerp(0.13f, 0.44f, progressMelee));
                DrawGroundDisc(enemy.Position, MeleeRadius(enemy), fill,
                    new Color(1f, 0.66f, 0.34f, 0.9f));
                continue;
            }

            bool boss = enemy.Kind == EnemyKind.Warden;
            float progress = 1 - enemy.Windup / (boss ? BossWindup(enemy) : CastWarning);
            if (boss && enemy.Attack == BossAttack.Quake)
            {
                Color fill = new Color(1f, 0.33f, 0.21f, Mathf.Lerp(0.17f, 0.52f, progress));
                DrawGroundDisc(enemy.QuakeCenter, QuakeRadius, fill, Rage);
                continue;
            }
            Color color = new Color(1f, 0.55f, 0.25f, Mathf.Lerp(0.35f, 0.95f, progress));
            DrawWarningRay(enemy.Position, enemy.CastDirection, color, progress);
            if (boss)
            {
                DrawWarningRay(enemy.Position, RotateAim(enemy.CastDirection, BossSpread), color, progress);
                DrawWarningRay(enemy.Position, RotateAim(enemy.CastDirection, -BossSpread), color, progress);
            }
        }
    }

    private void DrawShield()
    {
        if (shieldCharge <= 0)
            return;
        float charge = shieldCharge / ShieldChargeTime;
        DrawGroundDisc(player, 19, new Color(0.41f, 0.9f, 0.78f, 0.12f * charge),
            new Color(0.41f, 0.9f, 0.78f, charge));
    }

    private void DrawGroundDisc(Vector2 position, float radius, Color fill, Color outline)
    {
        Vector2 center = ToArena(world.Project(WorldPosition(position) + Vector3.up * 0.04f));
        Vector2 edge = ToArena(world.Project(WorldPosition(position + Vector2.one * radius) + Vector3.up * 0.04f));
        Vector2 size = new Vector2(Mathf.Abs(edge.x - center.x), Mathf.Abs(edge.y - center.y));
        var rect = new Rect(center - size, size * 2);
        DrawTexture(rect, disc, fill);
        DrawTexture(rect, ring, outline);
    }

    private void DrawWarningRay(Vector2 start, Vector2 direction, Color color, float progress)
    {
        float toWallX = direction.x > 0 ? Field.xMax - start.x : start.x - Field.xMin;
        float toWallY = direction.y > 0 ? Field.yMax - start.y : start.y - Field.yMin;
        float length = Mathf.Min(toWallX / Mathf.Max(Mathf.Abs(direction.x), 0.0001f),
            toWallY / Mathf.Max(Mathf.Abs(direction.y), 0.0001f));
        Vector2 end = start + direction * length;
        Vector2 from = ToArena(world.Project(WorldPosition(start) + Vector3.up * 0.04f));
        Vector2 to = ToArena(world.Project(WorldPosition(end) + Vector3.up * 0.04f));
        Vector2 line = to - from;
        Matrix4x4 original = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg, from);
        float thickness = Mathf.Lerp(2, 4, progress);
        Box(new Rect(from.x, from.y - thickness / 2, line.magnitude, thickness), color);
        GUI.matrix = original;
    }

    private void DrawImpacts()
    {
        foreach (Impact impact in impacts)
        {
            float life = impact.Remaining / ImpactDuration;
            if (impact.Radius > 0)
            {
                Color edge = impact.Color;
                edge.a = life;
                DrawGroundDisc(impact.Position, Mathf.Lerp(impact.Radius, impact.Radius * 0.35f, life),
                    Color.clear, edge);
                continue;
            }

            float travel = Mathf.Lerp(24, 4, life);
            Vector2 center = ToArena(world.Project(WorldPosition(impact.Position) + Vector3.up * 0.43f));
            Color color = impact.Color;
            color.a = life;
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * travel;
                Circle(center + offset, 1 + 2 * life, color);
            }
        }
    }

    private void DrawOverlay()
    {
        if (phase == Phase.Upgrade)
        {
            DrawUpgradeCards();
            return;
        }

        Box(new Rect(24, 164, 312, 324), new Color32(32, 47, 64, 255));
        bool victory = phase == Phase.Victory;
        GUI.Label(new Rect(43, 182, 274, 42), victory ? "Волна пройдена" : "Забег окончен", title);
        GUI.Label(new Rect(43, 231, 274, 25), $"Волна {ArenaProfile.WaveName(wave)}  ·  Группа {nextPack}/{packs.Length}", normal);
        GUI.Label(new Rect(43, 261, 274, 25), $"Побеждено врагов   {defeatedEnemies}", normal);
        GUI.Label(new Rect(43, 291, 274, 25), $"Активный бой   {FormatTime(activeFightSeconds)}", normal);
        if (bestClearMilliseconds > 0)
        {
            string record = personalBest ? "Новый рекорд" : "Лучшее прохождение";
            GUI.Label(new Rect(43, 322, 274, 25), $"{record} с паузами   {FormatTime(bestClearMilliseconds / 1000f)}", small);
        }

        bool hasNext = victory && wave + 1 < ArenaProfile.WaveCount;
        string action = hasNext ? $"Волна {ArenaProfile.WaveName(wave + 1)}" : "Играть снова";
        if (GUI.Button(new Rect(43, 359, 274, 49), action))
        {
            if (hasNext)
                profile.ChooseWave(wave + 1);
            ResetRun();
        }
        else if (GUI.Button(new Rect(43, 420, 274, 43), "В главное меню"))
        {
            if (hasNext)
                profile.ChooseWave(wave + 1);
            viewedChapter = profile.SelectedWave / ArenaProfile.WavesPerChapter;
            ClearBattle();
            inventoryOpen = false;
            phase = Phase.Ready;
        }
    }

    private static string FormatTime(float seconds)
    {
        int tenths = Mathf.RoundToInt(seconds * 10);
        return $"{tenths / 600:00}:{(tenths / 10) % 60:00}.{tenths % 10}";
    }

    private void PrepareOffers()
    {
        offers.Clear();
        var available = new List<Upgrade>();
        foreach (Upgrade upgrade in UpgradePool)
            if (!upgrades.Contains(upgrade))
                available.Add(upgrade);

        while (offers.Count < 3 && available.Count > 0)
        {
            int index = Random.Range(0, available.Count);
            offers.Add(available[index]);
            available.RemoveAt(index);
        }
    }

    private static (string Name, string Detail) UpgradeText(Upgrade upgrade)
    {
        switch (upgrade)
        {
            case Upgrade.Pierce: return ("Пробитие", "Болт поражает до двух врагов.");
            case Upgrade.DoubleShot: return ("Двойной выстрел", "Два болта расходятся под небольшим углом.");
            case Upgrade.Shield: return ("Щит", "Через 0,9 с на месте блокирует один удар. Движение сбрасывает заряд.");
            case Upgrade.QuickDraw: return ("Быстрая перезарядка", "Арбалет стреляет на 25% чаще.");
            case Upgrade.Ricochet: return ("Рикошет", "Каждый болт один раз отскакивает от границы арены.");
            case Upgrade.Frostbolt: return ("Ледяной болт", "Попадание замедляет врага на 40% на 1,4 с.");
            case Upgrade.HeavyBolt: return ("Тяжёлый болт", "Каждый третий основной болт наносит двойной урон.");
            case Upgrade.Recovery: return ("Передышка", "Восстанавливает 1 здоровье сейчас и между группами этой волны.");
            default: return ("Лёгкий шаг", "Герой движется на 20% быстрее.");
        }
    }

    private void DrawUpgradeCards()
    {
        Box(new Rect(24, 155, 312, 330), new Color32(32, 47, 64, 255));
        GUI.Label(new Rect(39, 170, 284, 39), "Выбери улучшение", title);
        for (int index = 0; index < offers.Count; index++)
        {
            Upgrade upgrade = offers[index];
            var (name, detail) = UpgradeText(upgrade);
            float top = 220 + index * 83;
            if (GUI.Button(new Rect(39, top, 282, 72), GUIContent.none))
            {
                upgrades.Add(upgrade);
                if (upgrade == Upgrade.QuickDraw)
                    attackInterval /= 1.25f;
                else if (upgrade == Upgrade.FleetFoot)
                    speed *= 1.2f;
                else if (upgrade == Upgrade.HeavyBolt)
                    volleyCount = 0;
                if (upgrades.Contains(Upgrade.Recovery))
                    health = Mathf.Min(maximumHealth, health + 1);
                StartPack();
                return;
            }

            GUI.Label(new Rect(50, top + 6, 259, 23), name, normal);
            GUI.Label(new Rect(50, top + 29, 259, 41), detail, cardDetail);
        }
    }

    private void Circle(Vector2 center, float radius, Color color)
    {
        DrawTexture(new Rect(center.x - radius, center.y - radius, 2 * radius, 2 * radius), disc, color);
    }

    private static void Box(Rect rect, Color color) => DrawTexture(rect, Texture2D.whiteTexture, color);

    private static void DrawTexture(Rect rect, Texture2D texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, texture);
        GUI.color = previous;
    }
}
