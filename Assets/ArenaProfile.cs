using UnityEngine;

internal sealed class ArenaProfile
{
    public const int ChapterCount = 5;
    public const int WavesPerChapter = 10;
    public const int WaveCount = ChapterCount * WavesPerChapter;
    private const string Key = "EmberArena.Campaign.v1.";

    internal readonly struct Stats
    {
        public readonly int Health;
        public readonly int Damage;
        public readonly float Speed;
        public readonly float FireRate;

        public Stats(int health, int damage, float speed, float fireRate)
        {
            Health = health;
            Damage = damage;
            Speed = speed;
            FireRate = fireRate;
        }

        public Stats With(Stats bonus) => new Stats(Health + bonus.Health, Damage + bonus.Damage,
            Speed + bonus.Speed, FireRate + bonus.FireRate);
    }

    internal readonly struct Hero
    {
        public readonly string Name;
        public readonly Stats Stats;
        public readonly Color32 Color;
        public readonly float Scale;

        public Hero(string name, Stats stats, Color32 color, float scale)
        {
            Name = name;
            Stats = stats;
            Color = color;
            Scale = scale;
        }
    }

    internal readonly struct Item
    {
        public readonly string Name;
        public readonly string Description;
        public readonly int RequiredClears;
        public readonly Stats Bonus;

        public Item(string name, string description, int requiredClears,
            int health = 0, int damage = 0, float speed = 0, float fireRate = 0)
        {
            Name = name;
            Description = description;
            RequiredClears = requiredClears;
            Bonus = new Stats(health, damage, speed, fireRate);
        }
    }

    public static readonly Hero[] Heroes =
    {
        new Hero("Лучник", new Stats(6, 1, 150, 2.0f), new Color32(49, 162, 153, 255), 1.15f),
        new Hero("Хранитель", new Stats(8, 2, 118, 1.35f), new Color32(172, 115, 59, 255), 1.28f),
        new Hero("Следопыт", new Stats(5, 1, 177, 2.55f), new Color32(111, 121, 186, 255), 1.08f)
    };

    public static readonly string[] SlotNames = { "Оружие", "Шлем", "Броня", "Перчатки", "Обувь", "Амулет" };

    public static readonly Item[][] Gear =
    {
        new[] { new Item("Деревянный арбалет", "+0,08 выстрела/с", 0, fireRate: 0.08f),
                new Item("Стальной арбалет", "+0,22 выстрела/с", 1, fireRate: 0.22f) },
        new[] { new Item("Капюшон", "+3 к скорости", 0, speed: 3),
                new Item("Шлем дозорного", "+1 к здоровью", 3, health: 1) },
        new[] { new Item("Походный плащ", "+3 к скорости", 0, speed: 3),
                new Item("Броня хранителя", "+2 к здоровью, −10 к скорости", 5, health: 2, speed: -10) },
        new[] { new Item("Кожаные перчатки", "+0,06 выстрела/с", 0, fireRate: 0.06f),
                new Item("Перчатки дуэлянта", "+0,18 выстрела/с", 8, fireRate: 0.18f) },
        new[] { new Item("Походные сапоги", "+4 к скорости", 0, speed: 4),
                new Item("Сапоги ветра", "+17 к скорости", 12, speed: 17) },
        new[] { new Item("Медный амулет", "+1 к здоровью", 0, health: 1),
                new Item("Янтарное ядро", "+1 к урону, −0,25 выстрела/с", 16, damage: 1, fireRate: -0.25f) }
    };

    private readonly int[] equipped = new int[Gear.Length];
    public int HeroIndex { get; private set; }
    public int SelectedWave { get; private set; }
    public int Cleared { get; private set; }
    public int LastAvailableWave => Mathf.Min(Cleared, WaveCount - 1);

    public ArenaProfile()
    {
        Cleared = Mathf.Clamp(PlayerPrefs.GetInt(Key + "cleared"), 0, WaveCount);
        HeroIndex = Mathf.Clamp(PlayerPrefs.GetInt(Key + "hero"), 0, Heroes.Length - 1);
        SelectedWave = Mathf.Clamp(PlayerPrefs.GetInt(Key + "wave", LastAvailableWave), 0, LastAvailableWave);
        for (int slot = 0; slot < equipped.Length; slot++)
        {
            int saved = PlayerPrefs.GetInt(Key + "slot." + slot, 0);
            equipped[slot] = saved >= -1 && saved < Gear[slot].Length &&
                (saved < 0 || Gear[slot][saved].RequiredClears <= Cleared) ? saved : 0;
        }
    }

    public static string WaveName(int wave) => $"{wave / WavesPerChapter + 1}-{wave % WavesPerChapter + 1}";
    private static string TimeKey(int wave) => Key + "time." + wave;
    public int BestTime(int wave) => PlayerPrefs.GetInt(TimeKey(wave));
    public int Equipped(int slot) => equipped[slot];

    public Stats CurrentStats()
    {
        Stats stats = Heroes[HeroIndex].Stats;
        for (int slot = 0; slot < equipped.Length; slot++)
            if (equipped[slot] >= 0)
                stats = stats.With(Gear[slot][equipped[slot]].Bonus);
        return stats;
    }

    public void ChooseHero(int hero)
    {
        HeroIndex = hero;
        PlayerPrefs.SetInt(Key + "hero", hero);
        PlayerPrefs.Save();
    }

    public void ChooseWave(int wave)
    {
        if (wave < 0 || wave > LastAvailableWave)
            return;
        SelectedWave = wave;
        PlayerPrefs.SetInt(Key + "wave", wave);
        PlayerPrefs.Save();
    }

    public void Equip(int slot, int item)
    {
        if (item < -1 || item >= Gear[slot].Length || (item >= 0 && Gear[slot][item].RequiredClears > Cleared))
            return;
        equipped[slot] = item;
        PlayerPrefs.SetInt(Key + "slot." + slot, item);
        PlayerPrefs.Save();
    }

    public bool CompleteWave(int wave, int milliseconds)
    {
        Cleared = Mathf.Max(Cleared, wave + 1);
        PlayerPrefs.SetInt(Key + "cleared", Cleared);
        int previous = BestTime(wave);
        bool record = previous <= 0 || milliseconds < previous;
        if (record)
            PlayerPrefs.SetInt(TimeKey(wave), milliseconds);
        PlayerPrefs.Save();
        return record;
    }
}
