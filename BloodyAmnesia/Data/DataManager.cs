using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BloodyAmnesia.Models;

namespace BloodyAmnesia.Data;

public sealed class DataManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _dataDir;
    private readonly string _settingsPath;
    private readonly string _savesPath;
    private readonly string _clansPath;
    private readonly string _enemiesPath;
    private readonly string _scenarioPath;

    public GameSettings Settings { get; private set; } = new();
    public CharacterData?[] SaveSlots { get; private set; } = new CharacterData?[3];
    public List<ClanDefinition> Clans { get; private set; } = new();
    public List<EnemyDefinition> Enemies { get; private set; } = new();
    public ScenarioRoot Scenario { get; private set; } = new();

    public DataManager(string? baseDirectory = null)
    {
        string root = baseDirectory ?? AppContext.BaseDirectory;
        _dataDir = Path.Combine(root, "Data");
        Directory.CreateDirectory(_dataDir);

        _settingsPath = Path.Combine(_dataDir, "settings.json");
        _savesPath = Path.Combine(_dataDir, "saves.json");
        _clansPath = Path.Combine(_dataDir, "balance_clans.json");
        _enemiesPath = Path.Combine(_dataDir, "balance_enemies.json");
        _scenarioPath = Path.Combine(_dataDir, "scenario_bloody_amnesia.json");
    }

    public void InitializeAndLoadAll()
    {
        Settings = LoadOrCreate(_settingsPath, CreateDefaultSettings);
        SaveSlots = EnsureThreeSlots(LoadOrCreate(_savesPath, CreateDefaultSaveSlots));
        Clans = LoadOrCreate(_clansPath, CreateDefaultClans);
        Enemies = LoadOrCreate(_enemiesPath, CreateDefaultEnemies);
        Scenario = LoadOrCreate(_scenarioPath, CreateDefaultScenario);
    }

    public void SaveSettings()
    {
        WriteJson(_settingsPath, Settings);
    }

    public void SaveSlotsToDisk()
    {
        SaveSlots = EnsureThreeSlots(SaveSlots);
        WriteJson(_savesPath, SaveSlots);
    }

    public ClanDefinition? FindClan(string clanId)
    {
        for (int i = 0; i < Clans.Count; i++)
        {
            if (string.Equals(Clans[i].Id, clanId, StringComparison.OrdinalIgnoreCase))
                return Clans[i];
        }
        return Clans.Count > 0 ? Clans[0] : null;
    }

    private static CharacterData?[] EnsureThreeSlots(CharacterData?[]? loaded)
    {
        var result = new CharacterData?[3];
        if (loaded == null) return result;
        for (int i = 0; i < Math.Min(3, loaded.Length); i++)
        {
            result[i] = loaded[i];
            if (result[i] != null)
            {
                result[i]!.SlotIndex = i;
            }
        }
        return result;
    }

    private static T LoadOrCreate<T>(string path, Func<T> seedFactory)
    {
        if (!File.Exists(path))
        {
            T seeded = seedFactory();
            WriteJson(path, seeded);
            return seeded;
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            T? deserialized = JsonSerializer.Deserialize<T>(json, JsonOptions);
            if (deserialized != null)
                return deserialized;
        }
        catch
        {
        }

        T fallback = seedFactory();
        WriteJson(path, fallback);
        return fallback;
    }

    private static void WriteJson<T>(string path, T data)
    {
        string json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(path, json, new UTF8Encoding(false));
    }

    private static GameSettings CreateDefaultSettings() => new()
    {
        TextSpeed = 45.0f,
        ShakeIntensity = 1.0f,
        DiceSpeed = 1.0f
    };

    private static CharacterData?[] CreateDefaultSaveSlots() => new CharacterData?[3];

    private static List<ClanDefinition> CreateDefaultClans() =>
    [
        new ClanDefinition
        {
            Id = "tremere",
            Name = "트레미어 (Tremere)",
            Subtitle = "타우마투르기 혈마법사",
            Description = "금지된 혈마법으로 적의 체내 혈액을 끓이고 생명력을 강탈하는 비술사입니다.",
            BaseHp = 18,
            BaseBlood = 6,
            BaseStr = 2,
            BaseAgi = 2,
            BaseInt = 4,
            SkillName = "피의 창",
            SkillDesc = "혈액 2 소모 | 지능 비례 강력한 마법 피해 + 피해량 40% 체력 흡수",
            SkillStat = "Intellect",
            BloodCost = 2,
            DamageMultiplier = 2.2f,
            HealRatio = 0.4f,
            StunsEnemy = false
        },
        new ClanDefinition
        {
            Id = "nosferatu",
            Name = "노스페라투 (Nosferatu)",
            Subtitle = "어둠 속의 그림자 정보상",
            Description = "기괴한 외모 대신 은신과 치명적인 기습에 특화된 밤의 추적자입니다.",
            BaseHp = 20,
            BaseBlood = 5,
            BaseStr = 2,
            BaseAgi = 4,
            BaseInt = 2,
            SkillName = "그림자 기습",
            SkillDesc = "혈액 1 소모 | 민첩 비례 급소 치명타 피해 (방어 무시)",
            SkillStat = "Agility",
            BloodCost = 1,
            DamageMultiplier = 2.4f,
            HealRatio = 0.0f,
            StunsEnemy = false
        },
        new ClanDefinition
        {
            Id = "ventrue",
            Name = "벤트루 (Ventrue)",
            Subtitle = "고귀한 지배의 귀족",
            Description = "강인한 육체와 절대적인 정신 지배 권능으로 적의 의지를 꺾는 지배자입니다.",
            BaseHp = 22,
            BaseBlood = 5,
            BaseStr = 4,
            BaseAgi = 2,
            BaseInt = 2,
            SkillName = "절대 복종",
            SkillDesc = "혈액 2 소모 | 근력/위압 피해 + 적 행동 1턴 경직(스턴)",
            SkillStat = "Strength",
            BloodCost = 2,
            DamageMultiplier = 1.7f,
            HealRatio = 0.0f,
            StunsEnemy = true
        }
    ];

    private static List<EnemyDefinition> CreateDefaultEnemies() =>
    [
        new EnemyDefinition
        {
            Id = "feral_ghoul",
            Name = "폭주한 구울 경비원",
            MaxHp = 16,
            AttackMin = 3,
            AttackMax = 5,
            Defense = 1,
            FeedDc = 11,
            AsciiArt =
            [
                "                    .-------.                    ",
                "                   /  x   x  \\                   ",
                "                  |   =====   |                  ",
                "                 /|___________|\\                 ",
                "                / |   |   |   | \\                ",
                "               *  |___|___|___|  *               "
            ]
        }
    ];

    private static ScenarioRoot CreateDefaultScenario() => new()
    {
        Title = "블러디 암네시아 (Bloody Amnesia)",
        StartNodeId = "node_01",
        Nodes =
        [
            new ScenarioNode
            {
                NodeId = "node_01",
                LocationTitle = "차가운 지하 성당",
                NodeType = "Story",
                AsciiArt =
                [
                    "                    /\\                    /\\                    ",
                    "                   /  \\                  /  \\                   ",
                    "                  / /\\ \\      .::.      / /\\ \\                  ",
                    "                | | [] | |  ::::::::  | | [] | |                ",
                    "                | |____| |____    ____| |____| |                ",
                    "                |____||_|____|__/  @@  \\__|____|                "
                ],
                NarrationPages =
                [
                    "차가운 대리석 바닥 위에서 눈을 떴다. 혀끝에 맴도는 짙은 철분의 비린내, 그리고 지워진 기억... (3-B단계에서 본편 시나리오가 이어집니다.)"
                ],
                Choices =
                [
                    new ScenarioChoice
                    {
                        Text = "일어나 주변을 살핀다.",
                        SuccessNextNodeId = "node_01"
                    }
                ]
            }
        ]
    };
}
