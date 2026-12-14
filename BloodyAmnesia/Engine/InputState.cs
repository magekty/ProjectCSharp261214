using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BloodyAmnesia.Engine;

public enum GameAction
{
    Up,
    Down,
    Left,
    Right,
    Confirm,
    Cancel,
    Pause,
    ToggleTextInput,
    AnyKey
}

public sealed class InputState
{
    private const int STD_INPUT_HANDLE = -10;
    private const ushort KEY_EVENT = 0x0001;

    private const int VK_BACK = 0x08;
    private const int VK_RETURN = 0x0D;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_SPACE = 0x20;
    private const int VK_LEFT = 0x25;
    private const int VK_UP = 0x26;
    private const int VK_RIGHT = 0x27;
    private const int VK_DOWN = 0x28;
    private const int VK_A = 0x41;
    private const int VK_D = 0x44;
    private const int VK_P = 0x50;
    private const int VK_S = 0x53;
    private const int VK_T = 0x54;
    private const int VK_W = 0x57;
    private const int VK_X = 0x58;
    private const int VK_Z = 0x5A;

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT_RECORD
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public KEY_EVENT_RECORD KeyEvent;
    }

    [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
    private struct KEY_EVENT_RECORD
    {
        [FieldOffset(0)] public int bKeyDown;
        [FieldOffset(4)] public ushort wRepeatCount;
        [FieldOffset(6)] public ushort wVirtualKeyCode;
        [FieldOffset(8)] public ushort wVirtualScanCode;
        [FieldOffset(10)] public char UnicodeChar;
        [FieldOffset(12)] public uint dwControlKeyState;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNumberOfConsoleInputEvents(IntPtr hConsoleInput, out uint lpcNumberOfEvents);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ReadConsoleInputW(
        IntPtr hConsoleInput,
        [Out] INPUT_RECORD[] lpBuffer,
        uint nLength,
        out uint lpNumberOfEventsRead);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private readonly IntPtr _stdInHandle;
    private readonly INPUT_RECORD[] _recordBuffer = new INPUT_RECORD[64];

    private readonly bool[] _isDown = new bool[256];
    private readonly bool[] _wasDown = new bool[256];
    private readonly float[] _holdDuration = new float[256];
    private readonly float[] _repeatTimer = new float[256];
    private readonly List<char> _typedChars = new(32);

    private bool _anyKeyPressedThisTick;
    private bool _anyKeyDownThisTick;

    public bool TextCaptureMode { get; set; }

    public InputState()
    {
        if (OperatingSystem.IsWindows())
        {
            _stdInHandle = GetStdHandle(STD_INPUT_HANDLE);
        }
    }

    public void Update(float dt)
    {
        Array.Copy(_isDown, _wasDown, 256);
        _typedChars.Clear();
        _anyKeyPressedThisTick = false;

        if (OperatingSystem.IsWindows() && _stdInHandle != IntPtr.Zero && _stdInHandle != new IntPtr(-1))
        {
            if (GetNumberOfConsoleInputEvents(_stdInHandle, out uint eventCount) && eventCount > 0)
            {
                uint toRead = Math.Min(eventCount, (uint)_recordBuffer.Length);
                if (ReadConsoleInputW(_stdInHandle, _recordBuffer, toRead, out uint readCount))
                {
                    for (uint i = 0; i < readCount; i++)
                    {
                        if (_recordBuffer[i].EventType != KEY_EVENT)
                            continue;

                        KEY_EVENT_RECORD key = _recordBuffer[i].KeyEvent;
                        int vk = key.wVirtualKeyCode & 0xFF;

                        if (key.bKeyDown != 0)
                        {
                            if (!_isDown[vk])
                            {
                                _isDown[vk] = true;
                                _anyKeyPressedThisTick = true;
                            }

                            if (key.UnicodeChar != '\0')
                            {
                                if (key.UnicodeChar == '\b' || !char.IsControl(key.UnicodeChar))
                                {
                                    _typedChars.Add(key.UnicodeChar);
                                }
                            }
                        }
                        else
                        {
                            _isDown[vk] = false;
                        }
                    }
                }
            }

            for (int vk = 1; vk < 255; vk++)
            {
                if (_isDown[vk])
                {
                    short asyncState = GetAsyncKeyState(vk);
                    if ((asyncState & 0x8000) == 0)
                    {
                        _isDown[vk] = false;
                    }
                }
            }
        }

        _anyKeyDownThisTick = false;
        for (int vk = 1; vk < 255; vk++)
        {
            if (_isDown[vk])
            {
                _anyKeyDownThisTick = true;
                if (_wasDown[vk])
                {
                    _holdDuration[vk] += dt;
                }
                else
                {
                    _holdDuration[vk] = 0f;
                    _repeatTimer[vk] = 0f;
                }
            }
            else
            {
                _holdDuration[vk] = 0f;
                _repeatTimer[vk] = 0f;
            }
        }
    }

    public string ConsumeTypedChars()
    {
        if (_typedChars.Count == 0)
            return string.Empty;

        string result = new string(_typedChars.ToArray());
        _typedChars.Clear();
        return result;
    }

    public bool IsKeyDown(int vk) => (uint)vk < 256 && _isDown[vk];
    public bool WasKeyPressed(int vk) => (uint)vk < 256 && _isDown[vk] && !_wasDown[vk];
    public bool WasKeyReleased(int vk) => (uint)vk < 256 && !_isDown[vk] && _wasDown[vk];

    public bool IsDown(GameAction action)
    {
        if (action == GameAction.AnyKey)
            return _anyKeyDownThisTick;

        foreach (int vk in GetMappedKeys(action))
        {
            if (IsKeyDown(vk)) return true;
        }
        return false;
    }

    public bool WasPressed(GameAction action)
    {
        if (action == GameAction.AnyKey)
            return _anyKeyPressedThisTick;

        foreach (int vk in GetMappedKeys(action))
        {
            if (WasKeyPressed(vk)) return true;
        }
        return false;
    }

    public bool WasReleased(GameAction action)
    {
        if (action == GameAction.AnyKey)
            return !_anyKeyDownThisTick && _anyKeyPressedThisTick;

        foreach (int vk in GetMappedKeys(action))
        {
            if (WasKeyReleased(vk)) return true;
        }
        return false;
    }

    public bool Repeat(GameAction action, float delay = 0.35f, float interval = 0.08f, float dt = 1f / 60f)
    {
        foreach (int vk in GetMappedKeys(action))
        {
            if (!_isDown[vk]) continue;
            if (!_wasDown[vk]) return true;

            if (_holdDuration[vk] >= delay)
            {
                _repeatTimer[vk] += dt;
                if (_repeatTimer[vk] >= interval)
                {
                    _repeatTimer[vk] -= interval;
                    return true;
                }
            }
        }
        return false;
    }

    private ReadOnlySpan<int> GetMappedKeys(GameAction action)
    {
        if (TextCaptureMode)
        {
            return action switch
            {
                GameAction.Confirm => new[] { VK_RETURN },
                GameAction.Cancel => new[] { VK_ESCAPE },
                _ => ReadOnlySpan<int>.Empty
            };
        }

        return action switch
        {
            GameAction.Up => new[] { VK_UP, VK_W },
            GameAction.Down => new[] { VK_DOWN, VK_S },
            GameAction.Left => new[] { VK_LEFT, VK_A },
            GameAction.Right => new[] { VK_RIGHT, VK_D },
            GameAction.Confirm => new[] { VK_RETURN, VK_SPACE, VK_Z },
            GameAction.Cancel => new[] { VK_ESCAPE, VK_X, VK_BACK },
            GameAction.Pause => new[] { VK_ESCAPE, VK_P },
            GameAction.ToggleTextInput => new[] { VK_T },
            _ => ReadOnlySpan<int>.Empty
        };
    }
}
