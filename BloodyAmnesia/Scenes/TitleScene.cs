using System;
using BloodyAmnesia.Data;
using BloodyAmnesia.Engine;
using BloodyAmnesia.Models;

namespace BloodyAmnesia.Scenes;

public enum TitleNextAction
{
    None,
    GoToCharacterSelect,
    ExitGame
}

public sealed class TitleScene
{
    private static readonly string[] TitleLogoAscii =
    [
        "  ____  _      ____   ____  _____ __   __     /\\    __  __ _   _ ______  _____ _____    /\\    ",
        " |  _ \\| |    / __ \\ / __ \\|  __ \\ \\ /  /    /  \\  |  \\/  | \\ | |  ____|/ ____|_   _|  /  \\   ",
        " | |_) | |   | |  | | |  | | |  | |\\ V /    / /\\ \\ | \\  / |  \\| | |__  | (___   | |   / /\\ \\  ",
        " |  _ <| |   | |  | | |  | | |  | | | |    / /  \\ \\| |\\/| | . ` |  __|  \\___ \\  | |  / /  \\ \\ ",
        " | |_) | |___| |__| | |__| | |__| | | |   / /____\\ \\ |  | | |\\  | |____ ____) |_| |_/ /____\\ \\",
        " |____/|______\\____/ \\____/|_____/  |_|  /_/      \\_\\_|  |_|_| \\_|______|_____/|____|/_/    \\_\\"
    ];

    private readonly DataManager _data;
    private readonly JuiceSystem _juice;

    private bool _inSettings;
    private int _menuIndex;
    private int _settingIndex;
    private string _toastMessage = string.Empty;
    private float _toastTimer;

    public TitleScene(DataManager data, JuiceSystem juice)
    {
        _data = data;
        _juice = juice;
    }

    public void OnEnter()
    {
        _inSettings = false;
        _menuIndex = 0;
        _settingIndex = 0;
        _toastMessage = string.Empty;
        _toastTimer = 0f;
    }

    public TitleNextAction Update(InputState input, float dt)
    {
        if (_toastTimer > 0f)
        {
            _toastTimer = Math.Max(0f, _toastTimer - dt);
            if (_toastTimer == 0f) _toastMessage = string.Empty;
        }

        if (_inSettings)
        {
            UpdateSettings(input, dt);
            return TitleNextAction.None;
        }

        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _menuIndex = (_menuIndex + 2) % 3;
        }
        else if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _menuIndex = (_menuIndex + 1) % 3;
        }
        else if (input.WasPressed(GameAction.Confirm))
        {
            if (_menuIndex == 0)
            {
                return TitleNextAction.GoToCharacterSelect;
            }
            if (_menuIndex == 1)
            {
                _inSettings = true;
                _settingIndex = 0;
            }
            else if (_menuIndex == 2)
            {
                return TitleNextAction.ExitGame;
            }
        }
        else if (input.WasPressed(GameAction.Cancel))
        {
            return TitleNextAction.ExitGame;
        }

        return TitleNextAction.None;
    }

    private void UpdateSettings(InputState input, float dt)
    {
        GameSettings s = _data.Settings;

        if (input.Repeat(GameAction.Up, 0.35f, 0.12f, dt))
        {
            _settingIndex = (_settingIndex + 3) % 4;
            return;
        }
        if (input.Repeat(GameAction.Down, 0.35f, 0.12f, dt))
        {
            _settingIndex = (_settingIndex + 1) % 4;
            return;
        }

        int dir = 0;
        if (input.Repeat(GameAction.Left, 0.30f, 0.08f, dt)) dir = -1;
        else if (input.Repeat(GameAction.Right, 0.30f, 0.08f, dt)) dir = 1;

        if (dir != 0 && _settingIndex < 3)
        {
            if (_settingIndex == 0)
            {
                s.TextSpeed = Math.Clamp((float)Math.Round(s.TextSpeed + dir * 5.0f, 1), 15.0f, 120.0f);
            }
            else if (_settingIndex == 1)
            {
                s.ShakeIntensity = Math.Clamp((float)Math.Round(s.ShakeIntensity + dir * 0.1f, 1), 0.0f, 1.5f);
                _juice.ShakeMultiplier = s.ShakeIntensity;
                _juice.AddTrauma(0.35f);
            }
            else if (_settingIndex == 2)
            {
                s.DiceSpeed = Math.Clamp((float)Math.Round(s.DiceSpeed + dir * 0.1f, 1), 0.5f, 2.0f);
            }

            _data.SaveSettings();
            _toastMessage = "설정이 Data/settings.json 에 자동 저장되었습니다.";
            _toastTimer = 2.0f;
        }

        if (input.WasPressed(GameAction.Cancel) || (_settingIndex == 3 && input.WasPressed(GameAction.Confirm)))
        {
            _data.SaveSettings();
            _inSettings = false;
        }
    }

    public void Render(Terminal term)
    {
        term.Clear(ConsoleColor.Gray, ConsoleColor.Black);
        int sx = _juice.ShakeX;
        int sy = _juice.ShakeY;

        term.DrawBoxAscii(0, 0, 100, 32, ConsoleColor.DarkRed, ConsoleColor.Black, true);

        for (int i = 0; i < TitleLogoAscii.Length; i++)
        {
            ConsoleColor logoColor = i < 3 ? ConsoleColor.Red : ConsoleColor.DarkRed;
            term.DrawText(3 + sx, 3 + i + sy, TitleLogoAscii[i], logoColor, ConsoleColor.Black, 94);
        }

        term.DrawText(3, 10, TextWidth.CenterVisual(":: WORLD OF DARKNESS - 10-MINUTE MYSTERY HORROR TRPG ::", 94), ConsoleColor.DarkGray, ConsoleColor.Black, 94);

        if (!_inSettings)
        {
            RenderMainMenu(term, sx, sy);
        }
        else
        {
            RenderSettingsMenu(term, sx, sy);
        }

        if (!string.IsNullOrEmpty(_toastMessage))
        {
            term.DrawText(3, 28, TextWidth.CenterVisual(_toastMessage, 94), ConsoleColor.Green, ConsoleColor.Black, 94);
        }

        string footer = _inSettings
            ? "[UP/DOWN] 항목 이동   [LEFT/RIGHT] 수치 조절   [ENTER/ESC] 저장 후 돌아가기"
            : "[UP/DOWN] 메뉴 이동   [ENTER/SPACE] 선택   [ESC] 게임 종료";
        term.DrawText(3, 30, TextWidth.CenterVisual(footer, 94), ConsoleColor.DarkGray, ConsoleColor.Black, 94);
    }

    private void RenderMainMenu(Terminal term, int sx, int sy)
    {
        int boxW = 42;
        int boxH = 11;
        int bx = 29 + sx;
        int by = 14 + sy;

        term.DrawBoxAscii(bx, by, boxW, boxH, ConsoleColor.DarkGray, ConsoleColor.Black, false);
        term.DrawText(bx + 2, by + 1, TextWidth.CenterVisual("[ MAIN MENU ]", boxW - 4), ConsoleColor.Yellow, ConsoleColor.Black, boxW - 4);

        string[] items =
        [
            "게임 시작 (START CHRONICLE)",
            "환경 설정 (SYSTEM SETTINGS)",
            "게임 종료 (EXIT TO DESKTOP)"
        ];

        for (int i = 0; i < items.Length; i++)
        {
            bool selected = i == _menuIndex;
            string prefix = selected ? " > " : "   ";
            string label = TextWidth.PadRightVisual(prefix + items[i], boxW - 4);
            ConsoleColor fg = selected ? ConsoleColor.Yellow : ConsoleColor.Gray;
            ConsoleColor bg = selected ? ConsoleColor.DarkRed : ConsoleColor.Black;
            term.DrawText(bx + 2, by + 3 + i * 2, label, fg, bg, boxW - 4);
        }
    }

    private void RenderSettingsMenu(Terminal term, int sx, int sy)
    {
        int boxW = 68;
        int boxH = 14;
        int bx = 16 + sx;
        int by = 13 + sy;

        GameSettings s = _data.Settings;
        term.DrawBoxAscii(bx, by, boxW, boxH, ConsoleColor.Yellow, ConsoleColor.Black, false);
        term.DrawText(bx + 2, by + 1, TextWidth.CenterVisual("[ 환경 설정 - Data/settings.json 실시간 연동 ]", boxW - 4), ConsoleColor.Yellow, ConsoleColor.Black, boxW - 4);

        string[] labels =
        [
            $"텍스트 출력 속도   : < {s.TextSpeed:0} 글자/초 >",
            $"화면 흔들림 강도   : < {s.ShakeIntensity:0.0} 배율 >",
            $"주사위 연출 속도   : < {s.DiceSpeed:0.0} 배속 >",
            "타이틀 메뉴로 돌아가기"
        ];

        for (int i = 0; i < labels.Length; i++)
        {
            bool selected = i == _settingIndex;
            string line = TextWidth.PadRightVisual((selected ? " > " : "   ") + labels[i], boxW - 4);
            ConsoleColor fg = selected ? ConsoleColor.White : ConsoleColor.Gray;
            ConsoleColor bg = selected ? ConsoleColor.DarkRed : ConsoleColor.Black;
            term.DrawText(bx + 2, by + 4 + i * 2, line, fg, bg, boxW - 4);
        }
    }
}
