using System;
using System.Collections.Generic;
using BloodyAmnesia.Engine;
using BloodyAmnesia.Models;

namespace BloodyAmnesia.Battle;

public sealed class BattleSystem
{
    private const int MaxLogCapacity = 24;

    private readonly CharacterData _player;
    private readonly ClanDefinition _clan;
    private readonly EnemyDefinition _enemy;
    private readonly JuiceSystem _juice;
    private readonly GameSettings _settings;
    private readonly Random _rng = new();
    private readonly Queue<string> _logs = new(MaxLogCapacity);

    public CharacterData Player => _player;
    public ClanDefinition Clan => _clan;
    public EnemyDefinition Enemy => _enemy;

    public int EnemyCurrentHp { get; private set; }
    public int EnemyMaxHp => _enemy.MaxHp;
    public int EnemyStunnedTurns { get; private set; }
    public int EnemyBlindTurns { get; private set; }

    public IReadOnlyCollection<string> Logs => _logs;
    public string LastLog { get; private set; } = string.Empty;

    public bool IsVictory => EnemyCurrentHp <= 0;
    public bool IsDefeat => _player.CurrentHp <= 0;
    public bool IsBattleOver => IsVictory || IsDefeat;

    public BattleSystem(
        CharacterData player,
        ClanDefinition clan,
        EnemyDefinition enemy,
        JuiceSystem juice,
        GameSettings settings)
    {
        _player = player;
        _clan = clan;
        _enemy = enemy;
        _juice = juice;
        _settings = settings;

        EnemyCurrentHp = Math.Max(1, enemy.MaxHp);
        EnemyStunnedTurns = 0;
        EnemyBlindTurns = 0;

        AddLog($"[조우] {_enemy.Name}이(가) 어둠 속에서 모습을 드러냈습니다! (HP: {EnemyCurrentHp}/{EnemyMaxHp})");
    }

    public bool CanUseClanSkill()
    {
        return _player.CurrentBlood >= _clan.BloodCost;
    }

    public bool IsEnemyDying()
    {
        return EnemyCurrentHp > 0 && EnemyCurrentHp <= Math.Max(1, (int)Math.Ceiling(_enemy.MaxHp * 0.30));
    }

    public bool ExecuteBasicAttack(int d20Roll)
    {
        if (IsBattleOver) return false;

        int total = d20Roll + _player.Strength;
        int targetAc = 9 + Math.Max(0, _enemy.Defense);

        if (d20Roll == 1 || (d20Roll != 20 && total < targetAc))
        {
            AddLog($"[기본 공격 실패] D20({d20Roll}) + 근력({_player.Strength}) = {total} < 방어({targetAc}). 공격이 빗나갔습니다!");
            return false;
        }

        int baseDmg = Math.Max(2, 2 + _player.Strength + _rng.Next(1, 4) - (_enemy.Defense / 2));
        if (d20Roll == 20)
        {
            baseDmg = (int)Math.Ceiling(baseDmg * 1.6f);
            _juice.TriggerFlash(0.05f);
        }

        EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - baseDmg);
        _juice.TriggerHitstop(0.08f);
        _juice.AddTrauma(0.35f * _settings.ShakeIntensity);
        _juice.SpawnBurst(50f, 11f, d20Roll == 20 ? 32 : 18, ConsoleColor.Yellow, ConsoleColor.Red);

        string critTag = d20Roll == 20 ? "치명타! " : string.Empty;
        AddLog($"[기본 공격] {critTag}D20({d20Roll})+근력({_player.Strength})={total} 명중! {_enemy.Name}에게 {baseDmg} 피해! (남은 HP: {EnemyCurrentHp}/{EnemyMaxHp})");
        return true;
    }

    public bool ExecuteClanSkill(int d20Roll)
    {
        if (IsBattleOver) return false;

        if (_player.CurrentBlood < _clan.BloodCost)
        {
            AddLog($"[혈액 부족] '{_clan.SkillName}' 사용에는 혈액 {_clan.BloodCost}이(가) 필요합니다!");
            return false;
        }

        _player.CurrentBlood = Math.Max(0, _player.CurrentBlood - _clan.BloodCost);
        string clanId = _clan.Id.ToLowerInvariant();

        if (clanId == "tremere")
        {
            int rawPower = Math.Max(4, (int)Math.Round((_player.Intellect + 3) * _clan.DamageMultiplier) + _rng.Next(0, 3));
            if (d20Roll == 20)
            {
                rawPower = (int)Math.Ceiling(rawPower * 1.4f);
                _juice.TriggerFlash(0.06f);
            }
            else if (d20Roll == 1)
            {
                rawPower = Math.Max(2, rawPower / 2);
            }

            int heal = Math.Max(1, (int)Math.Round(rawPower * Math.Max(0.25f, _clan.HealRatio)));
            EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - rawPower);
            _player.CurrentHp = Math.Min(_player.MaxHp, _player.CurrentHp + heal);

            _juice.TriggerHitstop(0.09f);
            _juice.AddTrauma(0.60f * _settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 34, ConsoleColor.Red, ConsoleColor.DarkRed);

            AddLog($"[{_clan.SkillName}] 끓어오르는 혈마법 창이 방어를 뚫고 {rawPower} 피해! 생명력 {heal} 흡수! (적 HP: {EnemyCurrentHp}/{EnemyMaxHp})");
            return true;
        }

        if (clanId == "nosferatu")
        {
            int dmg = Math.Max(4, (int)Math.Round((_player.Agility + 3) * _clan.DamageMultiplier) + _rng.Next(1, 4));
            if (d20Roll == 20)
            {
                dmg = (int)Math.Ceiling(dmg * 1.4f);
                _juice.TriggerFlash(0.06f);
            }

            EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - dmg);
            EnemyBlindTurns = 1;

            _juice.TriggerHitstop(0.08f);
            _juice.AddTrauma(0.45f * _settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 28, ConsoleColor.DarkMagenta, ConsoleColor.Cyan);

            AddLog($"[{_clan.SkillName}] 그림자 속 급소 기습으로 {dmg} 치명 피해! 어둠의 장막으로 적의 시야를 1턴 차단했습니다!");
            return true;
        }

        if (clanId == "ventrue")
        {
            int selfDmg = Math.Max(3, (int)Math.Round((_player.Strength + 2) * _clan.DamageMultiplier) + _rng.Next(0, 3));
            if (d20Roll == 20)
            {
                selfDmg = (int)Math.Ceiling(selfDmg * 1.4f);
                _juice.TriggerFlash(0.06f);
            }

            EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - selfDmg);
            EnemyStunnedTurns = 1;

            _juice.TriggerHitstop(0.08f);
            _juice.AddTrauma(0.50f * _settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 26, ConsoleColor.Yellow, ConsoleColor.White);

            AddLog($"[{_clan.SkillName}] 절대적 정신 지배! {_enemy.Name}이(가) 스스로를 공격해 {selfDmg} 피해를 입고 1턴간 경직되었습니다!");
            return true;
        }

        int fallbackDmg = Math.Max(3, (int)Math.Round((_player.Strength + _player.Intellect) * 1.2f));
        EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - fallbackDmg);
        _juice.TriggerHitstop(0.08f);
        _juice.AddTrauma(0.40f * _settings.ShakeIntensity);
        _juice.SpawnBurst(50f, 11f, 20, ConsoleColor.Red, ConsoleColor.Yellow);
        AddLog($"[{_clan.SkillName}] 혈액의 권능을 해방하여 {fallbackDmg} 피해를 입혔습니다!");
        return true;
    }

    public bool ExecuteBloodDrain()
    {
        if (IsBattleOver) return false;

        if (IsEnemyDying())
        {
            int drainDmg = Math.Max(3, 2 + _player.Strength);
            int hpGain = Math.Max(4, _player.MaxHp / 4);
            int bloodGain = 2;

            EnemyCurrentHp = Math.Max(0, EnemyCurrentHp - drainDmg);
            _player.CurrentHp = Math.Min(_player.MaxHp, _player.CurrentHp + hpGain);
            _player.CurrentBlood = Math.Min(_player.MaxBlood, _player.CurrentBlood + bloodGain);

            _juice.TriggerHitstop(0.08f);
            _juice.AddTrauma(0.40f * _settings.ShakeIntensity);
            _juice.SpawnBurst(50f, 11f, 26, ConsoleColor.Red, ConsoleColor.Magenta);

            AddLog($"[빈사 흡혈] 비틀거리는 {_enemy.Name}의 목덜미를 물어 {drainDmg} 피해! HP +{hpGain}, 혈액 +{bloodGain} 회복!");
            return true;
        }

        if (_player.CurrentBlood <= 0)
        {
            AddLog("[흡수 불가] 내면의 혈액이 고갈되었고 적도 아직 저항력이 남아 있습니다!");
            return false;
        }

        _player.CurrentBlood = Math.Max(0, _player.CurrentBlood - 1);
        int healAmount = Math.Max(4, 3 + (_player.Intellect / 2) + (_player.MaxHp / 6));
        int beforeHp = _player.CurrentHp;
        _player.CurrentHp = Math.Min(_player.MaxHp, _player.CurrentHp + healAmount);
        int actualHeal = _player.CurrentHp - beforeHp;

        _juice.SpawnBurst(25f, 11f, 18, ConsoleColor.Red, ConsoleColor.Yellow);
        AddLog($"[피 흡수] 혈액 1을 태워 상처를 봉합했습니다. HP +{actualHeal} 회복! (현재 HP: {_player.CurrentHp}/{_player.MaxHp})");
        return true;
    }

    public void ExecuteEnemyTurn(int d20Roll)
    {
        if (IsBattleOver) return;

        if (EnemyStunnedTurns > 0)
        {
            EnemyStunnedTurns--;
            AddLog($"[적 행동 불능] {_enemy.Name}은(는) 정신 지배의 여파로 몸을 움직이지 못합니다!");
            return;
        }

        int blindPenalty = 0;
        if (EnemyBlindTurns > 0)
        {
            blindPenalty = 6;
            EnemyBlindTurns--;
        }

        int playerDodgeAc = 9 + (_player.Agility / 2);
        int enemyTotal = d20Roll + 2 - blindPenalty;

        if (d20Roll == 1 || (d20Roll != 20 && enemyTotal < playerDodgeAc))
        {
            string blindNote = blindPenalty > 0 ? "(시야 차단 효과!) " : string.Empty;
            AddLog($"[적 공격 회피] {blindNote}{_enemy.Name}의 반격(D20:{d20Roll})을 민첩하게 흘려냈습니다!");
            return;
        }

        int minAtk = Math.Max(1, _enemy.AttackMin);
        int maxAtk = Math.Max(minAtk, _enemy.AttackMax);
        int dmg = _rng.Next(minAtk, maxAtk + 1);
        if (d20Roll == 20)
        {
            dmg = (int)Math.Ceiling(dmg * 1.4f);
        }

        _player.CurrentHp = Math.Max(0, _player.CurrentHp - dmg);
        _juice.TriggerHitstop(0.07f);
        _juice.AddTrauma(0.50f * _settings.ShakeIntensity);
        _juice.TriggerFlash(0.05f);
        _juice.SpawnBurst(20f, 12f, 22, ConsoleColor.Red, ConsoleColor.DarkRed);

        AddLog($"[적 반격 피격!] {_enemy.Name}의 공격에 {dmg} 피해를 입었습니다! (남은 HP: {_player.CurrentHp}/{_player.MaxHp})");
    }

    private void AddLog(string message)
    {
        if (_logs.Count >= MaxLogCapacity)
        {
            _logs.Dequeue();
        }
        _logs.Enqueue(message);
        LastLog = message;
    }
}
