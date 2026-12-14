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

    public string MasterDataDir { get; }
    public string UserSaveDir { get; }

    private readonly string _settingsPath;
    private readonly string _savesPath;
    private readonly string _clansPath;
    private readonly string _enemiesPath;
    private readonly string _scenarioPath;

    private readonly Dictionary<string, ScenarioNode> _nodeMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _nodeDepthMap = new(StringComparer.OrdinalIgnoreCase);

    public GameSettings Settings { get; private set; } = new();
    public CharacterData?[] SaveSlots { get; private set; } = new CharacterData?[3];
    public List<ClanDefinition> Clans { get; private set; } = new();
    public List<EnemyDefinition> Enemies { get; private set; } = new();
    public ScenarioRoot Scenario { get; private set; } = new();
    public int MaxStoryDepth { get; private set; }

    public DataManager(string? baseDirectory = null)
    {
        string root = baseDirectory ?? AppContext.BaseDirectory;
        MasterDataDir = Path.Combine(root, "Data");
        UserSaveDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BloodyAmnesia");

        Directory.CreateDirectory(MasterDataDir);
        Directory.CreateDirectory(UserSaveDir);

        _settingsPath = Path.Combine(UserSaveDir, "settings.json");
        _savesPath = Path.Combine(UserSaveDir, "saves.json");
        _clansPath = Path.Combine(MasterDataDir, "balance_clans.json");
        _enemiesPath = Path.Combine(MasterDataDir, "balance_enemies.json");
        _scenarioPath = Path.Combine(MasterDataDir, "scenario_bloody_amnesia.json");
    }

    public void InitializeAndLoadAll()
    {
        Settings = LoadOrCreate(_settingsPath, CreateDefaultSettings);
        SaveSlots = EnsureThreeSlots(LoadOrCreate(_savesPath, CreateDefaultSaveSlots));
        Clans = LoadOrCreate(_clansPath, CreateDefaultClans);
        Enemies = LoadOrCreate(_enemiesPath, CreateDefaultEnemies);
        Scenario = LoadOrCreate(_scenarioPath, CreateDefaultScenario);
        BuildScenarioGraphIndex();
    }

    private void BuildScenarioGraphIndex()
    {
        _nodeMap.Clear();
        _nodeDepthMap.Clear();
        MaxStoryDepth = 0;

        for (int i = 0; i < Scenario.Nodes.Count; i++)
        {
            ScenarioNode node = Scenario.Nodes[i];
            if (!string.IsNullOrEmpty(node.NodeId))
            {
                _nodeMap[node.NodeId] = node;
            }
        }

        if (string.IsNullOrEmpty(Scenario.StartNodeId) || !_nodeMap.ContainsKey(Scenario.StartNodeId))
            return;

        // BFS(너비 우선 탐색)로 시작 노드부터 각 노드까지의 최단 단계 깊이 계산
        var queue = new Queue<string>();
        _nodeDepthMap[Scenario.StartNodeId] = 0;
        queue.Enqueue(Scenario.StartNodeId);

        while (queue.Count > 0)
        {
            string currentId = queue.Dequeue();
            int currentDepth = _nodeDepthMap[currentId];
            if (currentDepth > MaxStoryDepth)
            {
                MaxStoryDepth = currentDepth;
            }

            if (!_nodeMap.TryGetValue(currentId, out ScenarioNode? node))
                continue;

            if (!string.IsNullOrEmpty(node.WinNextNodeId))
            {
                TryEnqueueNeighbor(node.WinNextNodeId, currentDepth + 1, queue);
            }

            for (int i = 0; i < node.Choices.Count; i++)
            {
                ScenarioChoice choice = node.Choices[i];
                if (!string.IsNullOrEmpty(choice.SuccessNextNodeId))
                {
                    TryEnqueueNeighbor(choice.SuccessNextNodeId, currentDepth + 1, queue);
                }
                if (!string.IsNullOrEmpty(choice.FailNextNodeId))
                {
                    TryEnqueueNeighbor(choice.FailNextNodeId, currentDepth + 1, queue);
                }
            }
        }
    }

    private void TryEnqueueNeighbor(string nextNodeId, int nextDepth, Queue<string> queue)
    {
        if (_nodeMap.ContainsKey(nextNodeId) && !_nodeDepthMap.ContainsKey(nextNodeId))
        {
            _nodeDepthMap[nextNodeId] = nextDepth;
            queue.Enqueue(nextNodeId);
        }
    }

    public ScenarioNode? FindNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId))
            return null;
        return _nodeMap.TryGetValue(nodeId, out ScenarioNode? node) ? node : null;
    }

    public int GetNodeDepth(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId))
            return 0;
        return _nodeDepthMap.TryGetValue(nodeId, out int depth) ? depth : 0;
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

    public EnemyDefinition? FindEnemy(string enemyId)
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            if (string.Equals(Enemies[i].Id, enemyId, StringComparison.OrdinalIgnoreCase))
                return Enemies[i];
        }
        return Enemies.Count > 0 ? Enemies[0] : null;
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
            Id = "guard_01",
            Name = "타락한 영안실 경비",
            MaxHp = 18,
            AttackMin = 4,
            AttackMax = 4,
            Defense = 2,
            FeedDc = 11,
            AsciiArt =
            [
                "                    .-----------.                    ",
                "                   /   _     _   \\                   ",
                "                  |   (x)   (x)   |                  ",
                "                  |      ^^^      |                  ",
                "                   \\   [=====]   /                   ",
                "                  __\\___________/__                  ",
                "                 /  |   |   |   |  \\                 ",
                "                |   |   | @ |   |   |                ",
                "                |___|___|___|___|___|                "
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
                LocationTitle = "지하 영안실 - 제3 냉동실",
                NodeType = "Story",
                AsciiArt =
                [
                    "         +----------------------------------------------+         ",
                    "         |  [MORGUE - SECTOR 03]       .::.             |         ",
                    "         |    +--------+             .::::::.           |         ",
                    "         |    |  ====  |   /\\      '::::::::'          |         ",
                    "         |    |  |  |  |  /  \\      |  @@  |           |         ",
                    "         |    |  |[]|  | /____\\     |______|           |         ",
                    "         |____|__|__|__|/______\\____|______|___________|         ",
                    "        ==================================================        "
                ],
                NarrationPages =
                [
                    "차가운 스테인리스 해부대 위에서 눈을 떴다. 혀끝에 맴도는 짙은 철분의 비린내, 그리고 이름조차 희미한 기억의 공백.",
                    "잠긴 철문 너머로 누군가의 거친 숨소리가 들려온다. 벽면에는 붉은 피로 휘갈겨 쓴 기괴한 문양이 남아 있다."
                ],
                Choices =
                [
                    new ScenarioChoice
                    {
                        Text = "녹슨 철문을 힘으로 부순다",
                        CheckStat = "Strength",
                        Dc = 10,
                        SuccessNextNodeId = "node_02",
                        FailNextNodeId = "node_02"
                    },
                    new ScenarioChoice
                    {
                        Text = "벽에 적힌 피의 암호를 해독한다",
                        CheckStat = "Intellect",
                        Dc = 10,
                        SuccessNextNodeId = "node_02",
                        FailNextNodeId = "node_02"
                    }
                ]
            },
            new ScenarioNode
            {
                NodeId = "node_02",
                LocationTitle = "지하 영안실 - 중앙 복도",
                NodeType = "Combat",
                EnemyId = "guard_01",
                WinNextNodeId = "node_end",
                AsciiArt =
                [
                    "                    .-----------.                    ",
                    "                   /   _     _   \\                   ",
                    "                  |   (x)   (x)   |                  ",
                    "                   \\   [=====]   /                   ",
                    "                  __\\___________/__                  ",
                    "                 /  |   |   |   |  \\                 "
                ],
                NarrationPages =
                [
                    "철문을 열고 나서자 충혈된 눈을 번뜩이는 영안실 경비원이 쇠파이프를 치켜든 채 앞길을 가로막았다!"
                ]
            },
            new ScenarioNode
            {
                NodeId = "node_end",
                LocationTitle = "어둠의 회랑 입구",
                NodeType = "Ending",
                EndingTitle = "3-B2 전투 & 시나리오 검증 클리어",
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
                    "쓰러진 경비원을 뒤로하고 차가운 밤공기가 흐르는 회랑으로 발을 내디뎠다. 3-B2 턴제 전투 및 전체 게임 루프 검증이 완료되었습니다."
                ]
            }
        ]
    };
}
