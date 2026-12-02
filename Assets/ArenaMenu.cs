using UnityEngine;

public sealed partial class EmberArena
{
    private static readonly Color MenuPanel = new Color32(27, 38, 51, 255);
    private static readonly Color MenuEdge = new Color32(52, 73, 87, 255);
    private static readonly Color MenuMuted = new Color32(150, 173, 185, 255);
    private static readonly Color MenuAccent = new Color32(28, 73, 71, 255);
    private readonly string[] heroRoles = { "Универсал", "Тяжёлый класс", "Быстрый класс" };

    private ArenaProfile profile;
    private bool inventoryOpen;
    private int viewedChapter;
    private int viewedSlot;
    private GUIStyle menuHeading;
    private GUIStyle menuButton;
    private GUIStyle menuHint;

    private void InitializeMenu()
    {
        profile = new ArenaProfile();
        viewedChapter = profile.SelectedWave / ArenaProfile.WavesPerChapter;
    }

    private void DrawStartMenu()
    {
        if (menuHeading == null)
        {
            menuHeading = new GUIStyle(normal) { fontSize = 17, fontStyle = FontStyle.Bold };
            menuButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleCenter
            };
            menuHint = new GUIStyle(cardDetail);
            menuHint.normal.textColor = MenuMuted;
        }

        Box(new Rect(0, 0, Width, Height), Ink);
        Box(new Rect(16, 20, 42, 3), Ember);
        GUI.Label(new Rect(16, 29, 328, 40), "EMBER ARENA", title);
        GUI.Label(new Rect(16, 72, 328, 25), $"Пройдено волн   {profile.Cleared} / {ArenaProfile.WaveCount}", menuHint);

        if (MenuControl(new Rect(16, 105, 160, 38), "Забег", !inventoryOpen))
            inventoryOpen = false;
        if (MenuControl(new Rect(184, 105, 160, 38), "Инвентарь", inventoryOpen))
            inventoryOpen = true;

        if (inventoryOpen)
            DrawInventory();
        else
            DrawRunSetup();
    }

    private void DrawRunSetup()
    {
        GUI.Label(new Rect(16, 158, 328, 28), "Класс персонажа", menuHeading);
        for (int i = 0; i < ArenaProfile.Heroes.Length; i++)
        {
            var card = new Rect(16 + 111 * i, 193, 106, 57);
            if (MenuControl(card, ArenaProfile.Heroes[i].Name, i == profile.HeroIndex))
                profile.ChooseHero(i);
        }

        ArenaProfile.Stats stats = profile.CurrentStats();
        Box(new Rect(16, 265, 328, 60), MenuPanel);
        GUI.Label(new Rect(27, 272, 305, 22), heroRoles[profile.HeroIndex], normal);
        GUI.Label(new Rect(27, 297, 305, 20),
            $"ОЗ {stats.Health} · Урон {stats.Damage} · Скорость {stats.Speed:0} · {stats.FireRate:0.00} выстр./с", menuHint);

        GUI.Label(new Rect(16, 345, 328, 28), "Глава и волна", menuHeading);
        for (int i = 0; i < ArenaProfile.ChapterCount; i++)
            if (MenuControl(new Rect(16 + 67 * i, 380, 60, 33), (i + 1).ToString(), i == viewedChapter))
                viewedChapter = i;

        for (int i = 0; i < ArenaProfile.WavesPerChapter; i++)
        {
            int number = viewedChapter * ArenaProfile.WavesPerChapter + i;
            var cell = new Rect(16 + 67 * (i % 5), 424 + 47 * (i / 5), 60, 39);
            bool unlocked = number <= profile.LastAvailableWave;
            if (MenuControl(cell, ArenaProfile.WaveName(number), number == profile.SelectedWave, unlocked))
                profile.ChooseWave(number);
            if (number < profile.Cleared)
                Box(new Rect(cell.xMax - 10, cell.y + 5, 5, 5), Mint);
        }

        GUI.Label(new Rect(16, 522, 328, 22), "Следующая волна открывается после победы", menuHint);
        string wave = ArenaProfile.WaveName(profile.SelectedWave);
        if (MenuControl(new Rect(16, 558, 328, 51), $"Начать волну {wave}", true))
            ResetRun();
    }

    private void DrawInventory()
    {
        GUI.Label(new Rect(16, 158, 328, 28), "Экипировка", menuHeading);
        for (int slot = 0; slot < ArenaProfile.SlotNames.Length; slot++)
        {
            var card = new Rect(16 + 111 * (slot % 3), 195 + 50 * (slot / 3), 106, 43);
            if (MenuControl(card, ArenaProfile.SlotNames[slot], slot == viewedSlot))
                viewedSlot = slot;
            if (profile.Equipped(slot) >= 0)
                Box(new Rect(card.xMax - 10, card.y + 5, 5, 5), Mint);
        }

        var items = ArenaProfile.Gear[viewedSlot];
        int equipped = profile.Equipped(viewedSlot);
        GUI.Label(new Rect(16, 302, 328, 28), ArenaProfile.SlotNames[viewedSlot], menuHeading);
        for (int i = 0; i < items.Length; i++)
        {
            ArenaProfile.Item item = items[i];
            float y = 339 + 74 * i;
            bool available = item.RequiredClears <= profile.Cleared;
            bool active = i == equipped;
            if (MenuControl(new Rect(16, y, 328, 64), "", active, available))
                profile.Equip(viewedSlot, i);
            GUI.Label(new Rect(28, y + 6, 250, 24), item.Name, normal);
            GUI.Label(new Rect(28, y + 32, 305, 25), item.Description, menuHint);
            string state = active ? "Надето" : available ? "Надеть" :
                $"После {ArenaProfile.WaveName(item.RequiredClears - 1)}";
            GUI.Label(new Rect(263, y + 6, 72, 22), state, menuHint);
        }

        if (MenuControl(new Rect(16, 498, 328, 39), "Снять предмет", false, equipped >= 0))
            profile.Equip(viewedSlot, -1);

        ArenaProfile.Stats stats = profile.CurrentStats();
        Box(new Rect(16, 558, 328, 51), MenuPanel);
        GUI.Label(new Rect(27, 565, 305, 21), "Характеристики с экипировкой", normal);
        GUI.Label(new Rect(27, 587, 305, 19),
            $"ОЗ {stats.Health} · Урон {stats.Damage} · Скорость {stats.Speed:0} · {stats.FireRate:0.00} выстр./с", menuHint);
    }

    private bool MenuControl(Rect rect, string label, bool active, bool enabled = true)
    {
        Box(rect, active ? MenuAccent : MenuPanel);
        if (active)
            Box(new Rect(rect.x, rect.y, 3, rect.height), Mint);
        else if (enabled)
            Box(new Rect(rect.x, rect.yMax - 1, rect.width, 1), MenuEdge);

        bool previous = GUI.enabled;
        Color oldBackground = GUI.backgroundColor;
        GUI.enabled = previous && enabled;
        GUI.backgroundColor = new Color(0.7f, 0.85f, 0.85f, 0.3f);
        bool clicked = GUI.Button(rect, label, menuButton);
        GUI.backgroundColor = oldBackground;
        GUI.enabled = previous;
        return clicked;
    }
}
