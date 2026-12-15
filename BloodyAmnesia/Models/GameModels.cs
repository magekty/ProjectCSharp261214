using System.Collections.Generic;

namespace BloodyAmnesia.Models;

public sealed class GameSettings
{
    public float TextSpeed { get; set; } = 45.0f;
    public float ShakeIntensity { get; set; } = 1.0f;
    public float DiceSpeed { get; set; } = 1.0f;
}

public sealed class CharacterData
{
    public int SlotIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ClanId { get; set; } = string.Empty;
    public string ClanName { get; set; } = string.Empty;
    public int MaxHp { get; set; } = 18;
    public int CurrentHp { get; set; } = 18;
    public int MaxBlood { get; set; } = 6;
    public int CurrentBlood { get; set; } = 6;
    public int Strength { get; set; } = 2;
    public int Agility { get; set; } = 2;
    public int Intellect { get; set; } = 2;
    public string CurrentNodeId { get; set; } = "node_01";
    public List<string> Flags { get; set; } = new();
}

public sealed class ClanDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int BaseHp { get; set; } = 18;
    public int BaseBlood { get; set; } = 6;
    public int BaseStr { get; set; } = 2;
    public int BaseAgi { get; set; } = 2;
    public int BaseInt { get; set; } = 2;
    public string SkillName { get; set; } = string.Empty;
    public string SkillDesc { get; set; } = string.Empty;
    public string SkillStat { get; set; } = "Intellect";
    public int BloodCost { get; set; } = 1;
    public float DamageMultiplier { get; set; } = 2.0f;
    public float HealRatio { get; set; } = 0.0f;
    public bool StunsEnemy { get; set; } = false;
}

public sealed class EnemyDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int MaxHp { get; set; } = 18;
    public int AttackMin { get; set; } = 3;
    public int AttackMax { get; set; } = 5;
    public int Defense { get; set; } = 2;
    public int FeedDc { get; set; } = 11;
    public List<string> AsciiArt { get; set; } = new();
}

public sealed class ScenarioRoot
{
    public string Title { get; set; } = "블러디 암네시아 (Bloody Amnesia)";
    public string StartNodeId { get; set; } = "node_01";
    public List<ScenarioNode> Nodes { get; set; } = new();
}

public sealed class ScenarioNode
{
    public string NodeId { get; set; } = string.Empty;
    public string LocationTitle { get; set; } = string.Empty;
    public string NodeType { get; set; } = "Story";
    public string? EnemyId { get; set; }
    public string? WinNextNodeId { get; set; }
    public string? EndingTitle { get; set; }
    public List<string> AsciiArt { get; set; } = new();
    public List<string> NarrationPages { get; set; } = new();
    public List<ScenarioChoice> Choices { get; set; } = new();
}

public sealed class ScenarioChoice
{
    public string Text { get; set; } = string.Empty;
    public string? CheckStat { get; set; }
    public int Dc { get; set; } = 0;
    public string? RequiredFlag { get; set; }
    public string? GrantFlag { get; set; }
    public int HpDelta { get; set; } = 0;
    public int BloodDelta { get; set; } = 0;
    public string? SuccessText { get; set; }
    public string? FailText { get; set; }
    public string SuccessNextNodeId { get; set; } = string.Empty;
    public string? FailNextNodeId { get; set; }
}
