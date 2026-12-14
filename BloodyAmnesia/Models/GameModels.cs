using System;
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
    public int MaxHp { get; set; }
    public int CurrentHp { get; set; }
    public int MaxBlood { get; set; }
    public int CurrentBlood { get; set; }
    public int Strength { get; set; }
    public int Agility { get; set; }
    public int Intellect { get; set; }
    public string CurrentNodeId { get; set; } = "node_01";
    public List<string> Flags { get; set; } = new();
}

public sealed class ClanDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int BaseHp { get; set; }
    public int BaseBlood { get; set; }
    public int BaseStr { get; set; }
    public int BaseAgi { get; set; }
    public int BaseInt { get; set; }
    public string SkillName { get; set; } = string.Empty;
    public string SkillDesc { get; set; } = string.Empty;
    public string SkillStat { get; set; } = "Intellect";
    public int BloodCost { get; set; }
    public float DamageMultiplier { get; set; } = 1.5f;
    public float HealRatio { get; set; } = 0.0f;
    public bool StunsEnemy { get; set; } = false;
}

public sealed class EnemyDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int MaxHp { get; set; }
    public int AttackMin { get; set; }
    public int AttackMax { get; set; }
    public int Defense { get; set; }
    public int FeedDc { get; set; } = 11;
    public List<string> AsciiArt { get; set; } = new();
}

public sealed class ScenarioChoice
{
    public string Text { get; set; } = string.Empty;
    public string? CheckStat { get; set; }
    public int Dc { get; set; }
    public string? RequiredFlag { get; set; }
    public string? GrantFlag { get; set; }
    public int HpDelta { get; set; }
    public int BloodDelta { get; set; }
    public string SuccessNextNodeId { get; set; } = string.Empty;
    public string? FailNextNodeId { get; set; }
}

public sealed class ScenarioNode
{
    public string NodeId { get; set; } = string.Empty;
    public string LocationTitle { get; set; } = string.Empty;
    public string NodeType { get; set; } = "Story";
    public List<string> AsciiArt { get; set; } = new();
    public List<string> NarrationPages { get; set; } = new();
    public string? EnemyId { get; set; }
    public string? WinNextNodeId { get; set; }
    public string? EndingTitle { get; set; }
    public List<ScenarioChoice> Choices { get; set; } = new();
}

public sealed class ScenarioRoot
{
    public string Title { get; set; } = "블러디 암네시아 (Bloody Amnesia)";
    public string StartNodeId { get; set; } = "node_01";
    public List<ScenarioNode> Nodes { get; set; } = new();
}
