using System;
using System.Collections.Generic;
using System.Text;
using BloodyAmnesia.Data;
using BloodyAmnesia.Engine;
using BloodyAmnesia.Models;

namespace BloodyAmnesia.Scenes;

public enum CharacterSelectResult
{
    None,
    BackToTitle,
    StartGame
}

public sealed class CharacterSelectScene
{
    private enum SubState
    {
        SlotList,
        ExistingSlotAction,
        ConfirmDelete,
        CreateName,
        CreateClan,
        CreateStats
    }

    private readonly DataManager _data;
    private readonly JuiceSystem _juice;

    private SubState _state = SubState.SlotList;
    private int _slotIndex;
    private int _actionPopupIndex;

    // 캐릭터 생성 임시 데이터
    private readonly StringBuilder _nameBuilder = new();
    private int _selectedClanIndex;
    private int _bonusStr;
    private int _bonusAgi;
    private int _bonusInt;
    private int _statCursor;
    private string _warningMsg = string.Empty;

    public CharacterData? SelectedCharacter { get; private set; }

    public CharacterSelectScene(DataManager data, JuiceSystem juice)
    {
        _data = data;
        _juice = juice;
    }

    public void OnEnter(InputState input)
    {
        _state = SubState.SlotList;
        _slotIndex = 0;
        _actionPopupIndex = 0;
        _warningMsg = string.Empty;
        SelectedCharacter = null;
        input.TextCaptureMode = false;
    }

    public CharacterSelectResult Update(InputState input, float dt)
    {
        switch (_state)
        {
            case SubState.SlotList:
                return UpdateSlotList(input, dt);

            case SubState.ExistingSlotAction:
                return UpdateExistingSlotAction(input, dt);

            case SubState.ConfirmDelete:
                UpdateConfirmDelete(input);
                return CharacterSelectResult.None;

            case SubState.CreateName:
                UpdateCreateName(input);
                return CharacterSelectResult.None;

            case SubState.CreateClan:
                UpdateCreateClan(input, dt);
                return CharacterSelectResult.None;

            case SubState.CreateStats:
                UpdateCreateStats(input, dt);
                return CharacterSelectResult.None;

            default:
                return CharacterSelectResult.None;
        }
    }

    private CharacterSelectResult UpdateSlotList(InputState input, float dt)
    {
        if (input.Repeat(GameAction.Left, 0.35f, 0.12f, dt))
        {
            _slotIndex = (_slotIndex + 2) % 3;
            _warningMsg = string.Empty;
        }
        else if (input.Repeat(GameAction.Right, 0.35f, 0.12f, dt))
        {
            _slotIndex = (_slotIndex + 1) % 3;
            _warningMsg = string.Empty;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            CharacterData? slot = _data.SaveSlots[_slotIndex];
            if (slot == null)
            {
                StartNewCharacterFlow(input);
            }
            else
            {
                _actionPopupIndex = 0;
                _state = SubState.ExistingSlotAction;
            }
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            return CharacterSelectResult.BackToTitle;
        }

        return CharacterSelectResult.None;
    }

    private CharacterSelectResult UpdateExistingSlotAction(InputState input, float dt)
    {
        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt) || input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _actionPopupIndex = (_actionPopupIndex + 1) % 2;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            if (_actionPopupIndex == 0)
            {
                SelectedCharacter = _data.SaveSlots[_slotIndex];
                return CharacterSelectResult.StartGame;
            }
            else
            {
                _state = SubState.ConfirmDelete;
            }
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            _state = SubState.SlotList;
        }

        return CharacterSelectResult.None;
    }

    private void UpdateConfirmDelete(InputState input)
    {
        if (input.WasPressed(GameAction.Confirm))
        {
            _data.SaveSlots[_slotIndex] = null;
            _data.SaveSlotsToDisk();
            _juice.AddTrauma(0.4f);
            _warningMsg = $"슬롯 {_slotIndex + 1}번 데이터가 삭제되었습니다.";
            _state = SubState.SlotList;
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            _state = SubState.ExistingSlotAction;
        }
    }

    private void StartNewCharacterFlow(InputState input)
    {
        _nameBuilder.Clear();
        _selectedClanIndex = 0;
        _bonusStr = 0;
        _bonusAgi = 0;
        _bonusInt = 0;
        _statCursor = 0;
        _warningMsg = string.Empty;
        input.TextCaptureMode = true;
        _state = SubState.CreateName;
    }

    private void UpdateCreateName(InputState input)
    {
        string typed = input.ConsumeTypedChars();
        for (int i = 0; i < typed.Length; i++)
        {
            char c = typed[i];
            if (c == '')
            {
                if (_nameBuilder.Length > 0)
                {
                    _nameBuilder.Remove(_nameBuilder.Length - 1, 1);
                }
            }
            else if (TextWidth.Of(_nameBuilder.ToString()) + TextWidth.Of(c) <= 14)
            {
                _nameBuilder.Append(c);
            }
        }

        if (input.WasPressed(GameAction.Cancel))
        {
            input.TextCaptureMode = false;
            _state = SubState.SlotList;
            return;
        }

        if (input.WasPressed(GameAction.Confirm))
        {
            string trimmed = _nameBuilder.ToString().Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                _warningMsg = "이름을 1글자 이상 입력해야 합니다.";
                return;
            }

            _nameBuilder.Clear();
            _nameBuilder.Append(trimmed);
            _warningMsg = string.Empty;
            input.TextCaptureMode = false;
            _state = SubState.CreateClan;
        }
    }

    private void UpdateCreateClan(InputState input, float dt)
    {
        int count = _data.Clans.Count;
        if (count == 0) return;

        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _selectedClanIndex = (_selectedClanIndex + count - 1) % count;
        }
        else if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _selectedClanIndex = (_selectedClanIndex + 1) % count;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            _statCursor = 0;
            _bonusStr = 0;
            _bonusAgi = 0;
            _bonusInt = 0;
            _warningMsg = string.Empty;
            _state = SubState.CreateStats;
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            input.TextCaptureMode = true;
            _state = SubState.CreateName;
        }
    }

    private void UpdateCreateStats(InputState input, float dt)
    {
        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _statCursor = (_statCursor + 3) % 4;
            return;
        }
        if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _statCursor = (_statCursor + 1) % 4;
            return;
        }

        int remaining = 3 - (_bonusStr + _bonusAgi + _bonusInt);

        if (_statCursor < 3)
        {
            if (input.Repeat(GameAction.Right, 0.30f, 0.10f, dt) && remaining > 0)
            {
                if (_statCursor == 0) _bonusStr++;
                else if (_statCursor == 1) _bonusAgi++;
                else if (_statCursor == 2) _bonusInt++;
                _warningMsg = string.Empty;
            }
            else if (input.Repeat(GameAction.Left, 0.30f, 0.10f, dt))
            {
                if (_statCursor == 0 && _bonusStr > 0) _bonusStr--;
                else if (_statCursor == 1 && _bonusAgi > 0) _bonusAgi--;
                else if (_statCursor == 2 && _bonusInt > 0) _bonusInt--;
                _warningMsg = string.Empty;
            }
        }

        if (input.WasPressed(GameAction.Confirm) && _statCursor == 3)
        {
            if (remaining > 0)
            {
                _warningMsg = $"잔여 보너스 포인트({remaining}pt)를 모두 배분해 주세요.";
                return;
            }

            ClanDefinition clan = _data.Clans[_selectedClanIndex];
            var created = new CharacterData
            {
                SlotIndex = _slotIndex,
                Name = _nameBuilder.ToString(),
                ClanId = clan.Id,
                ClanName = clan.Name,
                MaxHp = clan.BaseHp,
                CurrentHp = clan.BaseHp,
                MaxBlood = clan.BaseBlood,
                CurrentBlood = clan.BaseBlood,
                Strength = clan.BaseStr + _bonusStr,
                Agility = clan.BaseAgi + _bonusAgi,
                Intellect = clan.BaseInt + _bonusInt,
                CurrentNodeId = _data.Scenario.StartNodeId,
                Flags = new List<string>()
            };

            _data.SaveSlots[_slotIndex] = created;
            _data.SaveSlotsToDisk();
            _juice.AddTrauma(0.3f);
            _warningMsg = $"[{created.Name}] 캐릭터가 슬롯 {_slotIndex + 1}에 저장되었습니다.";
            _state = SubState.SlotList;
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            _state = SubState.CreateClan;
        }
    }

    public void Render(Terminal term)
    {
        term.Clear(ConsoleColor.Gray, ConsoleColor.Black);
        term.DrawBoxAscii(0, 0, 100, 32, ConsoleColor.DarkRed, ConsoleColor.Black, true);

        if (_state == SubState.SlotList || _state == SubState.ExistingSlotAction || _state == SubState.ConfirmDelete)
        {
            RenderSlotCards(term);
            if (_state == SubState.ExistingSlotAction) RenderExistingActionModal(term);
            else if (_state == SubState.ConfirmDelete) RenderDeleteConfirmModal(term);
        }
        else
        {
            RenderCharacterCreation(term);
        }

        if (!string.IsNullOrEmpty(_warningMsg))
        {
            term.DrawText(3, 28, TextWidth.CenterVisual(_warningMsg, 94), ConsoleColor.Yellow, ConsoleColor.Black, 94);
        }
    }

    private void RenderSlotCards(Terminal term)
    {
        term.DrawText(3, 2, TextWidth.CenterVisual(":: 혈족 기록 보관소 - 캐릭터 슬롯 선택 (MAX 3 SLOTS) ::", 94), ConsoleColor.Yellow, ConsoleColor.Black, 94);

        for (int i = 0; i < 3; i++)
        {
            int cardW = 30;
            int cardH = 20;
            int cx = 3 + i * 32;
            int cy = 5;
            bool selected = i == _slotIndex;

            ConsoleColor borderFg = selected ? ConsoleColor.Yellow : ConsoleColor.DarkGray;
            term.DrawBoxAscii(cx, cy, cardW, cardH, borderFg, ConsoleColor.Black, selected);

            string header = TextWidth.CenterVisual($"[ SLOT 0{i + 1} ]", cardW - 4);
            term.DrawText(cx + 2, cy + 1, header, selected ? ConsoleColor.Yellow : ConsoleColor.Gray, ConsoleColor.Black, cardW - 4);

            CharacterData? ch = _data.SaveSlots[i];
            if (ch == null)
            {
                term.DrawText(cx + 2, cy + 7, TextWidth.CenterVisual("+------------------+", cardW - 4), ConsoleColor.DarkGray, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 8, TextWidth.CenterVisual("|   비어 있는 관   |", cardW - 4), ConsoleColor.DarkGray, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 9, TextWidth.CenterVisual("|  (새 캐릭터 생성)|", cardW - 4), selected ? ConsoleColor.White : ConsoleColor.DarkGray, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 10, TextWidth.CenterVisual("+------------------+", cardW - 4), ConsoleColor.DarkGray, ConsoleColor.Black, cardW - 4);
            }
            else
            {
                term.DrawText(cx + 2, cy + 4, $"이름 : {ch.Name}", ConsoleColor.White, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 6, $"클랜 : {ch.ClanName}", ConsoleColor.Red, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 9, $"체력 : {ch.CurrentHp} / {ch.MaxHp}", ConsoleColor.Green, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 10, $"혈액 : {ch.CurrentBlood} / {ch.MaxBlood}", ConsoleColor.Magenta, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 13, $"근력:{ch.Strength}  민첩:{ch.Agility}  지능:{ch.Intellect}", ConsoleColor.Gray, ConsoleColor.Black, cardW - 4);
                term.DrawText(cx + 2, cy + 16, $"진행 : {ch.CurrentNodeId}", ConsoleColor.DarkGray, ConsoleColor.Black, cardW - 4);
            }
        }

        term.DrawText(3, 30, TextWidth.CenterVisual("[LEFT/RIGHT] 슬롯 이동   [ENTER] 선택/생성   [ESC] 타이틀 복귀", 94), ConsoleColor.DarkGray, ConsoleColor.Black, 94);
    }

    private void RenderExistingActionModal(Terminal term)
    {
        int mw = 40;
        int mh = 9;
        int mx = 30;
        int my = 11;

        term.FillRect(mx, my, mw, mh, ' ', ConsoleColor.White, ConsoleColor.Black);
        term.DrawBoxAscii(mx, my, mw, mh, ConsoleColor.Yellow, ConsoleColor.Black, true);
        term.DrawText(mx + 2, my + 1, TextWidth.CenterVisual("선택한 혈족 기록을 어떻게 하시겠습니까?", mw - 4), ConsoleColor.White, ConsoleColor.Black, mw - 4);

        string[] opts = ["모험 시작 (START GAME)", "캐릭터 삭제 (DELETE)"];
        for (int i = 0; i < opts.Length; i++)
        {
            bool sel = i == _actionPopupIndex;
            string line = TextWidth.PadRightVisual((sel ? " > " : "   ") + opts[i], mw - 4);
            term.DrawText(mx + 2, my + 4 + i * 2, line, sel ? ConsoleColor.Yellow : ConsoleColor.Gray, sel ? ConsoleColor.DarkRed : ConsoleColor.Black, mw - 4);
        }
    }

    private void RenderDeleteConfirmModal(Terminal term)
    {
        int mw = 46;
        int mh = 8;
        int mx = 27;
        int my = 12;

        term.FillRect(mx, my, mw, mh, ' ', ConsoleColor.White, ConsoleColor.Black);
        term.DrawBoxAscii(mx, my, mw, mh, ConsoleColor.Red, ConsoleColor.Black, true);
        term.DrawText(mx + 2, my + 2, TextWidth.CenterVisual("정말 이 캐릭터를 영구 삭제하시겠습니까?", mw - 4), ConsoleColor.Red, ConsoleColor.Black, mw - 4);
        term.DrawText(mx + 2, my + 5, TextWidth.CenterVisual("[ENTER] 예, 삭제합니다   [ESC] 취소", mw - 4), ConsoleColor.Yellow, ConsoleColor.Black, mw - 4);
    }

    private void RenderCharacterCreation(Terminal term)
    {
        string stepBanner = _state switch
        {
            SubState.CreateName => "STEP 1/3 : 이름 입력",
            SubState.CreateClan => "STEP 2/3 : 클랜(혈족) 선택",
            _ => "STEP 3/3 : 보너스 스탯(3pt) 배분"
        };

        term.DrawText(3, 2, TextWidth.CenterVisual($":: 신규 뱀파이어 각성 의식 - {stepBanner} ::", 94), ConsoleColor.Yellow, ConsoleColor.Black, 94);

        // 좌측 패널 (이름, 클랜 리스트, 스탯 배분)
        term.DrawBoxAscii(2, 4, 46, 23, ConsoleColor.DarkGray, ConsoleColor.Black, false);

        // 1. 이름 영역
        bool isNameStep = _state == SubState.CreateName;
        term.DrawText(4, 5, "1. 이름 (최대 14칸):", isNameStep ? ConsoleColor.Yellow : ConsoleColor.Gray, ConsoleColor.Black, 42);
        string nameDisplay = isNameStep ? $"[{_nameBuilder}_]" : $"[{_nameBuilder}]";
        term.DrawText(4, 6, TextWidth.PadRightVisual(nameDisplay, 40), isNameStep ? ConsoleColor.Cyan : ConsoleColor.White, isNameStep ? ConsoleColor.DarkBlue : ConsoleColor.Black, 40);

        // 2. 클랜 선택 영역
        bool isClanStep = _state == SubState.CreateClan;
        term.DrawText(4, 9, "2. 혈족(클랜) 선택:", isClanStep ? ConsoleColor.Yellow : ConsoleColor.Gray, ConsoleColor.Black, 42);
        for (int i = 0; i < _data.Clans.Count; i++)
        {
            bool sel = i == _selectedClanIndex;
            string prefix = sel ? " > " : "   ";
            string text = TextWidth.PadRightVisual(prefix + _data.Clans[i].Name, 40);
            ConsoleColor fg = sel ? ConsoleColor.Yellow : ConsoleColor.Gray;
            ConsoleColor bg = (sel && isClanStep) ? ConsoleColor.DarkRed : ConsoleColor.Black;
            term.DrawText(4, 10 + i, text, fg, bg, 40);
        }

        // 3. 스탯 배분 영역
        bool isStatStep = _state == SubState.CreateStats;
        ClanDefinition clan = _data.Clans[_selectedClanIndex];
        int rem = 3 - (_bonusStr + _bonusAgi + _bonusInt);

        term.DrawText(4, 15, $"3. 능력치 배분 (잔여 포인트: {rem} pt):", isStatStep ? ConsoleColor.Yellow : ConsoleColor.Gray, ConsoleColor.Black, 42);

        string[] statRows =
        [
            $"근력 (STR) : {clan.BaseStr} + {_bonusStr} = {clan.BaseStr + _bonusStr}",
            $"민첩 (AGI) : {clan.BaseAgi} + {_bonusAgi} = {clan.BaseAgi + _bonusAgi}",
            $"지능 (INT) : {clan.BaseInt} + {_bonusInt} = {clan.BaseInt + _bonusInt}",
            "[ 캐릭터 생성 완료 및 저장 ]"
        ];

        for (int i = 0; i < statRows.Length; i++)
        {
            bool sel = isStatStep && (_statCursor == i);
            string line = TextWidth.PadRightVisual((sel ? " > " : "   ") + statRows[i], 40);
            ConsoleColor fg = sel ? ConsoleColor.White : (i == 3 && rem == 0 ? ConsoleColor.Green : ConsoleColor.Gray);
            ConsoleColor bg = sel ? ConsoleColor.DarkRed : ConsoleColor.Black;
            term.DrawText(4, 17 + i * 2, line, fg, bg, 40);
        }

        // 우측 패널 (선택한 클랜 상세 명세)
        term.DrawBoxAscii(50, 4, 48, 23, ConsoleColor.DarkRed, ConsoleColor.Black, false);
        term.DrawText(52, 5, TextWidth.CenterVisual($"[ {clan.Name} ]", 44), ConsoleColor.Red, ConsoleColor.Black, 44);
        term.DrawText(52, 6, TextWidth.CenterVisual(clan.Subtitle, 44), ConsoleColor.Yellow, ConsoleColor.Black, 44);

        List<string> descLines = TextWidth.WrapLines(clan.Description, 44);
        for (int i = 0; i < Math.Min(4, descLines.Count); i++)
        {
            term.DrawText(52, 8 + i, descLines[i], ConsoleColor.Gray, ConsoleColor.Black, 44);
        }

        term.DrawText(52, 13, "+------------------------------------------+", ConsoleColor.DarkGray, ConsoleColor.Black, 44);
        term.DrawText(52, 14, $"기본 체력(HP) : {clan.BaseHp}   기본 혈액 : {clan.BaseBlood}", ConsoleColor.White, ConsoleColor.Black, 44);
        term.DrawText(52, 15, $"기본 능력치   : 근력 {clan.BaseStr} / 민첩 {clan.BaseAgi} / 지능 {clan.BaseInt}", ConsoleColor.White, ConsoleColor.Black, 44);
        term.DrawText(52, 17, $"고유 스킬     : {clan.SkillName} (혈액 {clan.BloodCost} 소모)", ConsoleColor.Cyan, ConsoleColor.Black, 44);

        List<string> skillLines = TextWidth.WrapLines(clan.SkillDesc, 44);
        for (int i = 0; i < Math.Min(4, skillLines.Count); i++)
        {
            term.DrawText(52, 19 + i, skillLines[i], ConsoleColor.Gray, ConsoleColor.Black, 44);
        }

        string guide = _state switch
        {
            SubState.CreateName => "한글/영문 타이핑   [BACKSPACE] 지우기   [ENTER] 다음   [ESC] 취소",
            SubState.CreateClan => "[UP/DOWN] 클랜 변경   [ENTER] 확정   [ESC] 이름 수정",
            _ => "[UP/DOWN] 항목   [LEFT/RIGHT] 포인트 증감   [ENTER] 완료   [ESC] 이전"
        };
        term.DrawText(3, 30, TextWidth.CenterVisual(guide, 94), ConsoleColor.DarkGray, ConsoleColor.Black, 94);
    }
}
