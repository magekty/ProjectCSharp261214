using System;
using System.Collections.Generic;
using BloodyAmnesia.Battle;
using BloodyAmnesia.Data;
using BloodyAmnesia.Engine;
using BloodyAmnesia.Models;

namespace BloodyAmnesia.Scenes;

public sealed class PlayScene : GameScene
{
    private enum PlayPhase
    {
        Narration,
        ChoiceSelect,
        DiceRolling,
        DiceResultPause,
        DiceOutcomeNarration,
        CombatLogNarration,
        CombatCommandSelect,
        CombatPlayerDiceRolling,
        CombatEnemyDiceRolling,
        EndingScreen
    }

    private enum CombatActionType
    {
        BasicAttack = 0,
        ClanSkill = 1,
        BloodDrain = 2
    }

    private readonly DataManager _data;
    private readonly JuiceSystem _juice;

    private CharacterData? _character;
    private ScenarioNode? _currentNode;
    private PlayPhase _phase = PlayPhase.Narration;

    private int _pageIndex;
    private float _charTimer;
    private int _visibleChars;

    private List<ScenarioChoice> _availableChoices = new();
    private int _choiceIndex;
    private ScenarioChoice? _pendingChoice;

    private int _diceBaseRoll;
    private int _diceStatBonus;
    private int _diceTargetDc;
    private string _diceStatLabel = string.Empty;
    private bool _diceSuccess;
    private string _resultBanner = string.Empty;
    private string _outcomeNarrationText = string.Empty;

    private BattleSystem? _battle;
    private int _combatCmdIndex;
    private CombatActionType _pendingCombatAction;
    private int _combatPlayerRoll;
    private int _combatEnemyRoll;
    private string _combatActiveLog = string.Empty;
    private string _combatDiceHeader = string.Empty;
    private bool _combatEndedAfterLog;

    public bool ReturnToTitle { get; private set; }

    public PlayScene(DataManager data, JuiceSystem juice) : base(data, juice)
    {
        _data = data;
        _juice = juice;
    }

    public void OnEnter(CharacterData character)
    {
        _character = character;
        ReturnToTitle = false;
        _resultBanner = string.Empty;
        _outcomeNarrationText = string.Empty;
        _battle = null;

        string targetNodeId = string.IsNullOrEmpty(character.CurrentNodeId)
            ? _data.Scenario.StartNodeId
            : character.CurrentNodeId;

        EnterNode(targetNodeId);
    }

    private void EnterNode(string nodeId)
    {
        if (_character == null) return;

        ScenarioNode? found = FindNode(nodeId);
        if (found == null && _data.Scenario.Nodes.Count > 0)
        {
            found = _data.Scenario.Nodes[0];
        }

        _currentNode = found;
        if (_currentNode == null)
        {
            ReturnToTitle = true;
            return;
        }

        _character.CurrentNodeId = _currentNode.NodeId;
        _data.SaveSlotsToDisk();

        _pageIndex = 0;
        _charTimer = 0f;
        _visibleChars = 0;
        _choiceIndex = 0;
        _pendingChoice = null;
        _resultBanner = string.Empty;
        _outcomeNarrationText = string.Empty;
        _battle = null;
        _combatEndedAfterLog = false;

        if (!string.IsNullOrEmpty(_currentNode.EnemyId) ||
            string.Equals(_currentNode.NodeType, "Combat", StringComparison.OrdinalIgnoreCase))
        {
            StartCombatEncounter(_currentNode.EnemyId ?? string.Empty);
            return;
        }

        if (_currentNode.NarrationPages.Count == 0)
        {
            TransitionAfterNarration();
        }
        else
        {
            _phase = PlayPhase.Narration;
        }
    }

    private void StartCombatEncounter(string enemyId)
    {
        if (_character == null) return;

        ClanDefinition clan = _data.FindClan(_character.ClanId) ?? new ClanDefinition
        {
            Id = _character.ClanId,
            Name = _character.ClanName,
            SkillName = "혈액 해방",
            BloodCost = 1,
            DamageMultiplier = 1.5f
        };

        EnemyDefinition enemy = _data.FindEnemy(enemyId) ?? new EnemyDefinition
        {
            Id = "unknown_foe",
            Name = "어둠의 추격자",
            MaxHp = 16,
            AttackMin = 3,
            AttackMax = 5,
            Defense = 1,
            FeedDc = 10,
            AsciiArt =
            [
                "      .-------.      ",
                "     /  x   x  \\     ",
                "    |   =====   |    ",
                "   /|___________|\\   "
            ]
        };

        _battle = new BattleSystem(_character, clan, enemy, _juice, _data.Settings);
        _combatCmdIndex = 0;
        _combatEndedAfterLog = false;
        SetCombatLog(_battle.LastLog);
    }

    private void SetCombatLog(string logText)
    {
        _combatActiveLog = logText;
        _charTimer = 0f;
        _visibleChars = 0;
        _phase = PlayPhase.CombatLogNarration;
    }

    private void TransitionAfterNarration()
    {
        if (_currentNode == null || _character == null) return;

        if (string.Equals(_currentNode.NodeType, "Ending", StringComparison.OrdinalIgnoreCase))
        {
            _phase = PlayPhase.EndingScreen;
            return;
        }

        _availableChoices.Clear();
        for (int i = 0; i < _currentNode.Choices.Count; i++)
        {
            ScenarioChoice ch = _currentNode.Choices[i];
            if (string.IsNullOrEmpty(ch.RequiredFlag) || _character.Flags.Contains(ch.RequiredFlag))
            {
                _availableChoices.Add(ch);
            }
        }

        if (_availableChoices.Count == 0)
        {
            _phase = PlayPhase.EndingScreen;
        }
        else
        {
            _choiceIndex = 0;
            _phase = PlayPhase.ChoiceSelect;
        }
    }

    public void Update(InputState input, float dt)
    {
        if (_character == null || _currentNode == null)
        {
            ReturnToTitle = true;
            return;
        }

        if (input.WasPressed(GameAction.Pause))
        {
            _data.SaveSlotsToDisk();
            ReturnToTitle = true;
            return;
        }

        switch (_phase)
        {
            case PlayPhase.Narration:
                UpdateNarration(input, dt);
                break;

            case PlayPhase.ChoiceSelect:
                UpdateChoiceSelect(input, dt);
                break;

            case PlayPhase.DiceRolling:
                UpdateDiceRolling();
                break;

            case PlayPhase.DiceResultPause:
                if (input.WasPressed(GameAction.Confirm) || input.WasPressed(GameAction.AnyKey))
                {
                    EnterDiceOutcomeOrApply();
                }
                break;

            case PlayPhase.DiceOutcomeNarration:
                UpdateDiceOutcomeNarration(input, dt);
                break;

            case PlayPhase.CombatLogNarration:
                UpdateCombatLogNarration(input, dt);
                break;

            case PlayPhase.CombatCommandSelect:
                UpdateCombatCommandSelect(input, dt);
                break;

            case PlayPhase.CombatPlayerDiceRolling:
                UpdateCombatPlayerDiceRolling();
                break;

            case PlayPhase.CombatEnemyDiceRolling:
                UpdateCombatEnemyDiceRolling();
                break;

            case PlayPhase.EndingScreen:
                if (input.WasPressed(GameAction.Confirm) || input.WasPressed(GameAction.Cancel))
                {
                    _character.CurrentNodeId = _data.Scenario.StartNodeId;
                    _character.CurrentHp = _character.MaxHp;
                    _character.CurrentBlood = _character.MaxBlood;
                    _character.Flags.Clear();
                    _data.SaveSlotsToDisk();
                    ReturnToTitle = true;
                }
                break;
        }
    }

    private void UpdateNarration(InputState input, float dt)
    {
        if (_currentNode == null) return;

        string currentText = _currentNode.NarrationPages[_pageIndex];
        bool isComplete = _visibleChars >= currentText.Length;

        if (!isComplete && !_juice.IsHitstopped)
        {
            float speed = Math.Max(10f, _data.Settings.TextSpeed);
            _charTimer += dt * speed;
            int step = (int)_charTimer;
            if (step > 0)
            {
                _charTimer -= step;
                _visibleChars = Math.Min(currentText.Length, _visibleChars + step);
                isComplete = _visibleChars >= currentText.Length;
            }
        }

        if (input.WasPressed(GameAction.Confirm) || input.WasPressed(GameAction.AnyKey))
        {
            if (!isComplete)
            {
                _visibleChars = currentText.Length;
            }
            else
            {
                if (_pageIndex + 1 < _currentNode.NarrationPages.Count)
                {
                    _pageIndex++;
                    _visibleChars = 0;
                    _charTimer = 0f;
                }
                else
                {
                    TransitionAfterNarration();
                }
            }
        }
    }

    private void UpdateChoiceSelect(InputState input, float dt)
    {
        int count = _availableChoices.Count;
        if (count == 0) return;

        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _choiceIndex = (_choiceIndex + count - 1) % count;
        }
        else if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _choiceIndex = (_choiceIndex + 1) % count;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            ScenarioChoice chosen = _availableChoices[_choiceIndex];
            _pendingChoice = chosen;

            if (string.IsNullOrEmpty(chosen.CheckStat) || chosen.Dc <= 0)
            {
                _diceSuccess = true;
                _resultBanner = string.Empty;
                EnterDiceOutcomeOrApply();
            }
            else
            {
                _diceStatBonus = GetStatValue(chosen.CheckStat);
                _diceStatLabel = GetStatKoreanName(chosen.CheckStat);
                _diceTargetDc = chosen.Dc;

                float duration = 0.5f / Math.Clamp(_data.Settings.DiceSpeed, 0.25f, 3.0f);
                _diceBaseRoll = _juice.Dice.StartRoll(duration);
                _juice.AddTrauma(0.25f * _data.Settings.ShakeIntensity);
                _phase = PlayPhase.DiceRolling;
            }
        }
    }

    private void UpdateDiceRolling()
    {
        if (_juice.Dice.IsRolling)
            return;

        int total = _diceBaseRoll + _diceStatBonus;
        if (_diceBaseRoll == 20)
        {
            _diceSuccess = true;
            _juice.TriggerFlash(0.06f);
            _juice.TriggerHitstop(0.06f);
            _juice.AddTrauma(0.75f * _data.Settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 36, ConsoleColor.Yellow, ConsoleColor.Red);
            _resultBanner = $"[대성공!] D20({_diceBaseRoll}) + {_diceStatLabel}({_diceStatBonus}) = {total} (DC {_diceTargetDc})";
        }
        else if (_diceBaseRoll == 1)
        {
            _diceSuccess = false;
            _juice.AddTrauma(0.85f * _data.Settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 24, ConsoleColor.DarkRed, ConsoleColor.Magenta);
            _resultBanner = $"[대실패!] D20({_diceBaseRoll}) + {_diceStatLabel}({_diceStatBonus}) = {total} (DC {_diceTargetDc})";
        }
        else if (total >= _diceTargetDc)
        {
            _diceSuccess = true;
            _juice.AddTrauma(0.35f * _data.Settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 20, ConsoleColor.Green, ConsoleColor.White);
            _resultBanner = $"[판정 성공] D20({_diceBaseRoll}) + {_diceStatLabel}({_diceStatBonus}) = {total} >= DC {_diceTargetDc}";
        }
        else
        {
            _diceSuccess = false;
            _juice.AddTrauma(0.65f * _data.Settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 18, ConsoleColor.Red, ConsoleColor.DarkYellow);
            _resultBanner = $"[판정 실패] D20({_diceBaseRoll}) + {_diceStatLabel}({_diceStatBonus}) = {total} < DC {_diceTargetDc}";
        }

        _phase = PlayPhase.DiceResultPause;
    }

    private void EnterDiceOutcomeOrApply()
    {
        if (_pendingChoice == null)
            return;

        string? outcomeText = _diceSuccess
            ? _pendingChoice.SuccessText
            : _pendingChoice.FailText;

        if (!string.IsNullOrWhiteSpace(outcomeText))
        {
            _outcomeNarrationText = outcomeText;
            _charTimer = 0f;
            _visibleChars = 0;

            if (_diceSuccess)
            {
                _juice.TriggerFlash(0.05f);
                _juice.SpawnBurst(50f, 11f, 22, ConsoleColor.Yellow, ConsoleColor.Red);
            }
            else
            {
                _juice.AddTrauma(0.55f * _data.Settings.ShakeIntensity);
                _juice.SpawnBurst(50f, 11f, 20, ConsoleColor.Red, ConsoleColor.DarkRed);
            }

            _phase = PlayPhase.DiceOutcomeNarration;
            return;
        }

        ApplyPendingChoiceOutcome();
    }

    private void UpdateDiceOutcomeNarration(InputState input, float dt)
    {
        bool isComplete = _visibleChars >= _outcomeNarrationText.Length;

        if (!isComplete && !_juice.IsHitstopped)
        {
            float speed = Math.Max(10f, _data.Settings.TextSpeed);
            _charTimer += dt * speed;
            int step = (int)_charTimer;
            if (step > 0)
            {
                _charTimer -= step;
                _visibleChars = Math.Min(_outcomeNarrationText.Length, _visibleChars + step);
                isComplete = _visibleChars >= _outcomeNarrationText.Length;
            }
        }

        if (input.WasPressed(GameAction.Confirm) || input.WasPressed(GameAction.AnyKey))
        {
            if (!isComplete)
            {
                _visibleChars = _outcomeNarrationText.Length;
            }
            else
            {
                ApplyPendingChoiceOutcome();
            }
        }
    }

    private void ApplyPendingChoiceOutcome()
    {
        if (_character == null || _pendingChoice == null)
            return;

        ScenarioChoice ch = _pendingChoice;

        if (_diceSuccess)
        {
            if (!string.IsNullOrEmpty(ch.GrantFlag) && !_character.Flags.Contains(ch.GrantFlag))
            {
                _character.Flags.Add(ch.GrantFlag);
            }
            _character.CurrentHp = Math.Clamp(_character.CurrentHp + ch.HpDelta, 0, _character.MaxHp);
            _character.CurrentBlood = Math.Clamp(_character.CurrentBlood + ch.BloodDelta, 0, _character.MaxBlood);
            _data.SaveSlotsToDisk();

            if (_character.CurrentHp <= 0)
            {
                EnterEndingOrFallback();
                return;
            }

            EnterNode(ch.SuccessNextNodeId);
        }
        else
        {
            string nextNode = !string.IsNullOrEmpty(ch.FailNextNodeId)
                ? ch.FailNextNodeId
                : ch.SuccessNextNodeId;

            if (string.IsNullOrEmpty(ch.FailNextNodeId) && ch.HpDelta == 0)
            {
                _character.CurrentHp = Math.Max(0, _character.CurrentHp - 2);
            }
            else if (ch.HpDelta < 0)
            {
                _character.CurrentHp = Math.Max(0, _character.CurrentHp + ch.HpDelta);
            }

            _data.SaveSlotsToDisk();

            if (_character.CurrentHp <= 0)
            {
                EnterEndingOrFallback();
                return;
            }

            EnterNode(nextNode);
        }
    }

    private void EnterEndingOrFallback()
    {
        ScenarioNode? ashesNode = FindNode("ending_ashes");
        if (ashesNode != null)
        {
            EnterNode("ending_ashes");
        }
        else
        {
            _phase = PlayPhase.EndingScreen;
        }
    }

    private void UpdateCombatLogNarration(InputState input, float dt)
    {
        if (_battle == null || _currentNode == null || _character == null)
            return;

        bool isComplete = _visibleChars >= _combatActiveLog.Length;
        if (!isComplete && !_juice.IsHitstopped)
        {
            float speed = Math.Max(10f, _data.Settings.TextSpeed);
            _charTimer += dt * speed;
            int step = (int)_charTimer;
            if (step > 0)
            {
                _charTimer -= step;
                _visibleChars = Math.Min(_combatActiveLog.Length, _visibleChars + step);
                isComplete = _visibleChars >= _combatActiveLog.Length;
            }
        }

        if (input.WasPressed(GameAction.Confirm) || input.WasPressed(GameAction.AnyKey))
        {
            if (!isComplete)
            {
                _visibleChars = _combatActiveLog.Length;
                return;
            }

            if (_battle.IsVictory)
            {
                if (!_combatEndedAfterLog)
                {
                    _combatEndedAfterLog = true;
                    _data.SaveSlotsToDisk();
                    SetCombatLog($"[전투 승리!] {_battle.Enemy.Name}을(를) 쓰러뜨렸습니다! 진행 상황이 자동 저장되었습니다.");
                    return;
                }

                string nextId = !string.IsNullOrEmpty(_currentNode.WinNextNodeId)
                    ? _currentNode.WinNextNodeId
                    : (_currentNode.Choices.Count > 0 ? _currentNode.Choices[0].SuccessNextNodeId : string.Empty);

                _battle = null;
                if (string.IsNullOrEmpty(nextId))
                {
                    _phase = PlayPhase.EndingScreen;
                }
                else
                {
                    EnterNode(nextId);
                }
                return;
            }

            if (_battle.IsDefeat)
            {
                if (!_combatEndedAfterLog)
                {
                    _combatEndedAfterLog = true;
                    SetCombatLog("[패배] 치명적인 상처를 입고 차가운 바닥 위로 쓰러졌습니다...");
                    return;
                }

                _battle = null;
                EnterEndingOrFallback();
                return;
            }

            _phase = PlayPhase.CombatCommandSelect;
        }
    }

    private void UpdateCombatCommandSelect(InputState input, float dt)
    {
        if (_battle == null) return;

        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _combatCmdIndex = (_combatCmdIndex + 2) % 3;
        }
        else if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _combatCmdIndex = (_combatCmdIndex + 1) % 3;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            _pendingCombatAction = (CombatActionType)_combatCmdIndex;

            if (_pendingCombatAction == CombatActionType.ClanSkill && !_battle.CanUseClanSkill())
            {
                _battle.ExecuteClanSkill(10);
                SetCombatLog(_battle.LastLog);
                return;
            }

            if (_pendingCombatAction == CombatActionType.BloodDrain)
            {
                bool acted = _battle.ExecuteBloodDrain();
                string playerLog = _battle.LastLog;
                if (!acted)
                {
                    SetCombatLog(playerLog);
                    return;
                }

                if (_battle.IsBattleOver)
                {
                    SetCombatLog(playerLog);
                    return;
                }

                StartEnemyTurnRoll(playerLog);
                return;
            }

            float duration = 0.45f / Math.Clamp(_data.Settings.DiceSpeed, 0.25f, 3.0f);
            _combatPlayerRoll = _juice.Dice.StartRoll(duration);
            _combatDiceHeader = _pendingCombatAction == CombatActionType.BasicAttack
                ? "기본 공격 명중 판정"
                : $"{_battle.Clan.SkillName} 권능 판정";
            _phase = PlayPhase.CombatPlayerDiceRolling;
        }
    }

    private void UpdateCombatPlayerDiceRolling()
    {
        if (_battle == null || _juice.Dice.IsRolling)
            return;

        if (_pendingCombatAction == CombatActionType.BasicAttack)
        {
            _battle.ExecuteBasicAttack(_combatPlayerRoll);
        }
        else
        {
            _battle.ExecuteClanSkill(_combatPlayerRoll);
        }

        string playerLog = _battle.LastLog;
        if (_battle.IsBattleOver)
        {
            SetCombatLog(playerLog);
            return;
        }

        StartEnemyTurnRoll(playerLog);
    }

    private void StartEnemyTurnRoll(string precedingPlayerLog)
    {
        if (_battle == null) return;

        _combatActiveLog = precedingPlayerLog;
        float duration = 0.40f / Math.Clamp(_data.Settings.DiceSpeed, 0.25f, 3.0f);
        _combatEnemyRoll = _juice.Dice.StartRoll(duration);
        _combatDiceHeader = $"{_battle.Enemy.Name} 반격 판정";
        _phase = PlayPhase.CombatEnemyDiceRolling;
    }

    private void UpdateCombatEnemyDiceRolling()
    {
        if (_battle == null || _juice.Dice.IsRolling)
            return;

        string prevPlayerLog = _combatActiveLog;
        _battle.ExecuteEnemyTurn(_combatEnemyRoll);
        string enemyLog = _battle.LastLog;

        SetCombatLog($"{prevPlayerLog} / {enemyLog}");
    }

    public override void Render(Terminal term)
    {
        term.Clear(ConsoleColor.Gray, ConsoleColor.Black);
        if (_character == null || _currentNode == null)
            return;

        int sx = _juice.ShakeX;
        int sy = _juice.ShakeY;

        RenderTopHud(term);
        RenderCenterViewport(term, sx, sy);
        RenderBottomWindow(term);
    }

    private void RenderTopHud(Terminal term)
    {
        if (_character == null || _currentNode == null) return;

        term.DrawBoxAscii(0, 0, 100, 3, ConsoleColor.DarkRed, ConsoleColor.Black, false);

        string hpGauge = BuildAsciiGauge(_character.CurrentHp, _character.MaxHp, 8, '|', '-');
        string bloodGauge = BuildAsciiGauge(_character.CurrentBlood, _character.MaxBlood, 5, '|', '.');

        int currentIndex = FindNodeOrderIndex(_currentNode.NodeId) + 1;
        int totalNodes = Math.Max(1, _data.Scenario.Nodes.Count);

        string leftHud = $" [{_character.Name} ({_character.ClanName})]  HP: [{hpGauge}] {_character.CurrentHp}/{_character.MaxHp}  BLOOD: [{bloodGauge}] {_character.CurrentBlood}/{_character.MaxBlood}";
        string rightHud = $"진행: {currentIndex}/{totalNodes} [ESC:타이틀] ";

        term.DrawText(1, 1, leftHud, ConsoleColor.White, ConsoleColor.Black, 74);
        term.DrawText(99 - TextWidth.Of(rightHud), 1, rightHud, ConsoleColor.Yellow, ConsoleColor.Black, 25);
    }

    private void RenderCenterViewport(Terminal term, int sx, int sy)
    {
        if (_currentNode == null) return;

        term.DrawBoxAscii(0, 3, 100, 17, ConsoleColor.DarkGray, ConsoleColor.Black, false);

        if (_battle != null)
        {
            string enemyHpBar = BuildAsciiGauge(_battle.EnemyCurrentHp, _battle.EnemyMaxHp, 10, '|', '-');
            string statusTag = string.Empty;
            if (_battle.EnemyStunnedTurns > 0) statusTag += " [경직]";
            if (_battle.EnemyBlindTurns > 0) statusTag += " [실명]";

            string enemyHeader = $" [적: {_battle.Enemy.Name}]  HP: [{enemyHpBar}] {_battle.EnemyCurrentHp}/{_battle.EnemyMaxHp}{statusTag} ";
            term.DrawText(3, 3, enemyHeader, ConsoleColor.Red, ConsoleColor.Black, 94);

            List<string> enemyArt = _battle.Enemy.AsciiArt;
            int startY = 4 + Math.Max(0, (15 - enemyArt.Count) / 2);
            for (int i = 0; i < enemyArt.Count; i++)
            {
                int drawY = startY + i + sy;
                if (drawY < 4 || drawY > 18)
                    continue;

                string line = enemyArt[i];
                int lineW = TextWidth.Of(line);
                int drawX = Math.Max(2, (100 - lineW) / 2) + sx;
                ConsoleColor artColor = _battle.EnemyStunnedTurns > 0 ? ConsoleColor.DarkYellow : ConsoleColor.Red;
                term.DrawText(drawX, drawY, line, artColor, ConsoleColor.Black, 96);
            }
        }
        else
        {
            string locHeader = $" [ {_currentNode.LocationTitle} ] ";
            term.DrawText(3, 3, locHeader, ConsoleColor.Red, ConsoleColor.Black, 46);

            if (_character != null)
            {
                string statTag = $" 근력:{_character.Strength}  민첩:{_character.Agility}  지능:{_character.Intellect} ";
                term.DrawText(97 - TextWidth.Of(statTag), 3, statTag, ConsoleColor.DarkGray, ConsoleColor.Black, 40);
            }

            List<string> art = _currentNode.AsciiArt;
            int startY = 4 + Math.Max(0, (15 - art.Count) / 2);
            for (int i = 0; i < art.Count; i++)
            {
                int drawY = startY + i + sy;
                if (drawY < 4 || drawY > 18)
                    continue;

                string line = art[i];
                int lineW = TextWidth.Of(line);
                int drawX = Math.Max(2, (100 - lineW) / 2) + sx;
                ConsoleColor artColor = _phase == PlayPhase.DiceOutcomeNarration
                    ? (_diceSuccess ? ConsoleColor.Yellow : ConsoleColor.Red)
                    : ConsoleColor.Gray;
                term.DrawText(drawX, drawY, line, artColor, ConsoleColor.Black, 96);
            }
        }

        _juice.RenderParticles(term, 1, 4, 98, 15);

        if (_phase == PlayPhase.DiceRolling || _phase == PlayPhase.DiceResultPause)
        {
            RenderDiceOverlay(term, sx, sy, $"[ {_diceStatLabel} 판정 - 목표 DC {_diceTargetDc} ]", true);
        }
        else if (_phase == PlayPhase.CombatPlayerDiceRolling || _phase == PlayPhase.CombatEnemyDiceRolling)
        {
            RenderDiceOverlay(term, sx, sy, $"[ {_combatDiceHeader} ]", false);
        }
    }

    private void RenderDiceOverlay(Terminal term, int sx, int sy, string headerText, bool isEventCheck)
    {
        int boxW = 36;
        int boxH = 13;
        int bx = 32 + sx;
        int by = 5 + sy;

        ConsoleColor borderFg = _juice.Dice.IsRolling
            ? ConsoleColor.Cyan
            : (isEventCheck ? (_diceSuccess ? ConsoleColor.Green : ConsoleColor.Red) : ConsoleColor.Yellow);

        int shownRoll = _juice.Dice.DisplayValue;
        ConsoleColor numFg = _juice.Dice.IsRolling
            ? ConsoleColor.Yellow
            : (shownRoll == 20 ? ConsoleColor.Yellow : (shownRoll == 1 ? ConsoleColor.Red : ConsoleColor.White));

        term.FillRect(bx, by, boxW, boxH, ' ', ConsoleColor.White, ConsoleColor.Black);
        term.DrawBoxAscii(bx, by, boxW, boxH, borderFg, ConsoleColor.Black, true);

        term.DrawText(bx + 2, by + 1, TextWidth.CenterVisual(headerText, boxW - 4), ConsoleColor.Yellow, ConsoleColor.Black, boxW - 4);

        string numStr = shownRoll.ToString("00");
        string[] icosahedronLines =
        [
            "       .---.       ",
            "     .' / \\ '.     ",
            "    /  /   \\  \\    ",
            $"   |==| {numStr}  |==|   ",
            "    \\  \\   /  /    ",
            "     '. \\ / .'     ",
            "       '---'       "
        ];

        for (int i = 0; i < icosahedronLines.Length; i++)
        {
            ConsoleColor lineColor = (i == 3) ? numFg : borderFg;
            term.DrawText(bx + 2, by + 3 + i, TextWidth.CenterVisual(icosahedronLines[i], boxW - 4), lineColor, ConsoleColor.Black, boxW - 4);
        }

        if (_juice.Dice.IsRolling)
        {
            term.DrawText(bx + 2, by + 11, TextWidth.CenterVisual("... D20 ROLLING ...", boxW - 4), ConsoleColor.Cyan, ConsoleColor.Black, boxW - 4);
        }
        else if (isEventCheck)
        {
            string calcText = $"D20({shownRoll:00}) + {_diceStatBonus} = {shownRoll + _diceStatBonus} [{(_diceSuccess ? "SUCCESS" : "FAIL")}]";
            term.DrawText(bx + 2, by + 11, TextWidth.CenterVisual(calcText, boxW - 4), borderFg, ConsoleColor.Black, boxW - 4);
        }
    }

    private void RenderBottomWindow(Terminal term)
    {
        if (_currentNode == null || _character == null) return;

        term.DrawBoxAscii(0, 20, 100, 12, ConsoleColor.DarkRed, ConsoleColor.Black, true);

        if (_phase == PlayPhase.EndingScreen)
        {
            string endTitle = _character.CurrentHp <= 0
                ? "[ BAD END : 새벽 전의 한 줌 재 ]"
                : (string.IsNullOrEmpty(_currentNode.EndingTitle) ? "[ CHRONICLE COMPLETE ]" : $"[ {_currentNode.EndingTitle} ]");

            term.DrawText(3, 22, TextWidth.CenterVisual(endTitle, 94), ConsoleColor.Yellow, ConsoleColor.Black, 94);

            string summary = _character.CurrentHp <= 0
                ? "육체의 한계를 넘은 고통 끝에 의식이 영원한 어둠 속으로 가라앉았습니다."
                : (_currentNode.NarrationPages.Count > 0 ? _currentNode.NarrationPages[0] : "기억의 파편을 되찾고 밤의 장막 속으로 걸어 들어갑니다.");

            List<string> endLines = TextWidth.WrapLines(summary, 92);
            for (int i = 0; i < Math.Min(3, endLines.Count); i++)
            {
                term.DrawText(4, 24 + i, endLines[i], ConsoleColor.White, ConsoleColor.Black, 92);
            }

            term.DrawText(0, 27, "+" + new string('-', 98) + "+", ConsoleColor.DarkGray, ConsoleColor.Black, 100);
            term.DrawText(3, 29, TextWidth.CenterVisual("[ENTER / SPACE] 기록 초기화 후 타이틀 화면으로 복귀", 94), ConsoleColor.Cyan, ConsoleColor.Black, 94);
            return;
        }

        if (_battle != null)
        {
            RenderCombatBottomWindow(term);
            return;
        }

        if (_phase == PlayPhase.DiceOutcomeNarration)
        {
            string shownOutcome = _outcomeNarrationText.Substring(0, Math.Min(_visibleChars, _outcomeNarrationText.Length));
            List<string> outcomeLines = TextWidth.WrapLines(shownOutcome, 94);
            ConsoleColor textFg = _diceSuccess ? ConsoleColor.Yellow : ConsoleColor.Red;

            for (int i = 0; i < Math.Min(5, outcomeLines.Count); i++)
            {
                term.DrawText(3, 21 + i, outcomeLines[i], textFg, ConsoleColor.Black, 94);
            }

            term.DrawText(0, 26, "+" + new string('-', 98) + "+", ConsoleColor.DarkGray, ConsoleColor.Black, 100);

            bool complete = _visibleChars >= _outcomeNarrationText.Length;
            string hint = complete
                ? "[아무 키] 다음 장면으로 진행 >>>"
                : "[아무 키] 결과 연출 즉시 완성";
            term.DrawText(3, 28, TextWidth.CenterVisual(hint, 94), complete ? ConsoleColor.Cyan : ConsoleColor.DarkGray, ConsoleColor.Black, 94);
            return;
        }

        string fullText = _currentNode.NarrationPages.Count > 0
            ? _currentNode.NarrationPages[Math.Clamp(_pageIndex, 0, _currentNode.NarrationPages.Count - 1)]
            : string.Empty;

        string shownText = _phase == PlayPhase.Narration
            ? fullText.Substring(0, Math.Min(_visibleChars, fullText.Length))
            : fullText;

        List<string> wrapped = TextWidth.WrapLines(shownText, 94);
        for (int i = 0; i < Math.Min(5, wrapped.Count); i++)
        {
            term.DrawText(3, 21 + i, wrapped[i], ConsoleColor.White, ConsoleColor.Black, 94);
        }

        term.DrawText(0, 26, "+" + new string('-', 98) + "+", ConsoleColor.DarkGray, ConsoleColor.Black, 100);

        if (_phase == PlayPhase.Narration)
        {
            bool complete = _visibleChars >= fullText.Length;
            string hint = complete
                ? $"[아무 키] 다음 진행 ({_pageIndex + 1}/{_currentNode.NarrationPages.Count}) >>>"
                : "[아무 키] 문장 즉시 완성";
            term.DrawText(3, 28, TextWidth.CenterVisual(hint, 94), complete ? ConsoleColor.Yellow : ConsoleColor.DarkGray, ConsoleColor.Black, 94);
        }
        else if (_phase == PlayPhase.ChoiceSelect)
        {
            for (int i = 0; i < Math.Min(4, _availableChoices.Count); i++)
            {
                ScenarioChoice ch = _availableChoices[i];
                bool sel = i == _choiceIndex;
                string dcTag = (!string.IsNullOrEmpty(ch.CheckStat) && ch.Dc > 0)
                    ? $" [{GetStatKoreanName(ch.CheckStat)} DC {ch.Dc}]"
                    : string.Empty;

                string line = TextWidth.PadRightVisual($"{(sel ? " > " : "   ")}{i + 1}. {ch.Text}{dcTag}", 94);
                term.DrawText(3, 27 + i, line, sel ? ConsoleColor.Yellow : ConsoleColor.Gray, sel ? ConsoleColor.DarkRed : ConsoleColor.Black, 94);
            }
        }
        else if (_phase == PlayPhase.DiceRolling || _phase == PlayPhase.DiceResultPause)
        {
            string msg = _phase == PlayPhase.DiceRolling ? "운명의 D20 주사위가 구르고 있습니다..." : _resultBanner;
            ConsoleColor msgColor = _phase == PlayPhase.DiceRolling ? ConsoleColor.Cyan : (_diceSuccess ? ConsoleColor.Green : ConsoleColor.Red);
            term.DrawText(3, 28, TextWidth.CenterVisual(msg, 94), msgColor, ConsoleColor.Black, 94);
        }
    }

    private void RenderCombatBottomWindow(Terminal term)
    {
        if (_battle == null) return;

        string shownLog = _phase == PlayPhase.CombatLogNarration
            ? _combatActiveLog.Substring(0, Math.Min(_visibleChars, _combatActiveLog.Length))
            : _combatActiveLog;

        List<string> wrapped = TextWidth.WrapLines(shownLog, 94);
        for (int i = 0; i < Math.Min(5, wrapped.Count); i++)
        {
            term.DrawText(3, 21 + i, wrapped[i], ConsoleColor.White, ConsoleColor.Black, 94);
        }

        term.DrawText(0, 26, "+" + new string('-', 98) + "+", ConsoleColor.DarkGray, ConsoleColor.Black, 100);

        if (_phase == PlayPhase.CombatLogNarration)
        {
            bool complete = _visibleChars >= _combatActiveLog.Length;
            string hint = complete ? "[아무 키] 다음 행동 선택 >>>" : "[아무 키] 전투 로그 즉시 완성";
            term.DrawText(3, 28, TextWidth.CenterVisual(hint, 94), complete ? ConsoleColor.Yellow : ConsoleColor.DarkGray, ConsoleColor.Black, 94);
        }
        else if (_phase == PlayPhase.CombatCommandSelect)
        {
            string drainLabel = _battle.IsEnemyDying()
                ? "[3. 피 흡수 (빈사 흡혈: 혈액 소모 없이 HP & 혈액 동시 회복)]"
                : "[3. 피 흡수 (혈액 1 소모 -> 체력 회복)]";

            string[] cmds =
            [
                $"[1. 기본 공격] (D20 + 근력:{_battle.Player.Strength} 명중 판정)",
                $"[2. 클랜 스킬: {_battle.Clan.SkillName}] (혈액 {_battle.Clan.BloodCost} 소모 - {_battle.Clan.SkillDesc})",
                drainLabel
            ];

            for (int i = 0; i < cmds.Length; i++)
            {
                bool sel = i == _combatCmdIndex;
                bool disabled = (i == 1 && !_battle.CanUseClanSkill());
                ConsoleColor fg = sel
                    ? ConsoleColor.Yellow
                    : (disabled ? ConsoleColor.DarkGray : ConsoleColor.Gray);
                ConsoleColor bg = sel ? ConsoleColor.DarkRed : ConsoleColor.Black;

                string line = TextWidth.PadRightVisual($"{(sel ? " > " : "   ")}{cmds[i]}", 94);
                term.DrawText(3, 27 + i, line, fg, bg, 94);
            }
        }
        else
        {
            string rollingMsg = $"{_combatDiceHeader} - 주사위가 구르고 있습니다...";
            term.DrawText(3, 28, TextWidth.CenterVisual(rollingMsg, 94), ConsoleColor.Cyan, ConsoleColor.Black, 94);
        }
    }

    private ScenarioNode? FindNode(string nodeId)
    {
        for (int i = 0; i < _data.Scenario.Nodes.Count; i++)
        {
            if (string.Equals(_data.Scenario.Nodes[i].NodeId, nodeId, StringComparison.OrdinalIgnoreCase))
                return _data.Scenario.Nodes[i];
        }
        return null;
    }

    private int FindNodeOrderIndex(string nodeId)
    {
        for (int i = 0; i < _data.Scenario.Nodes.Count; i++)
        {
            if (string.Equals(_data.Scenario.Nodes[i].NodeId, nodeId, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return 0;
    }

    private int GetStatValue(string statName)
    {
        if (_character == null) return 0;
        return statName.ToLowerInvariant() switch
        {
            "strength" or "str" => _character.Strength,
            "agility" or "agi" => _character.Agility,
            "intellect" or "int" => _character.Intellect,
            _ => 0
        };
    }

    private static string GetStatKoreanName(string statName) => statName.ToLowerInvariant() switch
    {
        "strength" or "str" => "근력",
        "agility" or "agi" => "민첩",
        "intellect" or "int" => "지능",
        _ => statName
    };

    private static string BuildAsciiGauge(int current, int max, int width, char fillChar, char emptyChar)
    {
        if (max <= 0) return new string(emptyChar, width);
        int filled = Math.Clamp((int)Math.Round((double)current / max * width), 0, width);
        return new string(fillChar, filled) + new string(emptyChar, width - filled);
    }
}
