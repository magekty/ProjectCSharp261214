using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BloodyAmnesia.Engine;

public readonly record struct Cell(char Ch, ConsoleColor Fg, ConsoleColor Bg, bool IsWideTrail = false);

public sealed class Terminal : IDisposable
{
    public const int MinWidth = 100;
    public const int MinHeight = 32;

    private const int STD_INPUT_HANDLE = -10;
    private const int STD_OUTPUT_HANDLE = -11;

    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;
    private const uint DISABLE_NEWLINE_AUTO_RETURN = 0x0008;
    private const uint ENABLE_QUICK_EDIT_MODE = 0x0040;
    private const uint ENABLE_EXTENDED_FLAGS = 0x0080;
    private const uint ENABLE_WINDOW_INPUT = 0x0008;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    private readonly IntPtr _stdOutHandle;
    private readonly IntPtr _stdInHandle;
    private readonly uint _origOutMode;
    private readonly uint _origInMode;
    private readonly bool _hasWin32Handles;
    private readonly Encoding _origOutputEncoding;
    private readonly Stream _outStream;
    private readonly StringBuilder _frameBuilder = new(32768);

    private Cell[,] _backBuffer;
    private Cell[,] _frontBuffer;
    private bool _disposed;
    private bool _forceFullRedraw = true;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public bool IsSizeValid => Width >= MinWidth && Height >= MinHeight;

    public Terminal()
    {
        _origOutputEncoding = Console.OutputEncoding;
        Console.OutputEncoding = new UTF8Encoding(false);
        _outStream = Console.OpenStandardOutput();

        if (OperatingSystem.IsWindows())
        {
            _stdOutHandle = GetStdHandle(STD_OUTPUT_HANDLE);
            _stdInHandle = GetStdHandle(STD_INPUT_HANDLE);

            if (_stdOutHandle != IntPtr.Zero && _stdOutHandle != new IntPtr(-1) &&
                GetConsoleMode(_stdOutHandle, out _origOutMode) &&
                GetConsoleMode(_stdInHandle, out _origInMode))
            {
                _hasWin32Handles = true;
                uint newOutMode = _origOutMode | ENABLE_VIRTUAL_TERMINAL_PROCESSING | DISABLE_NEWLINE_AUTO_RETURN;
                SetConsoleMode(_stdOutHandle, newOutMode);

                uint newInMode = (_origInMode | ENABLE_EXTENDED_FLAGS | ENABLE_WINDOW_INPUT) & ~ENABLE_QUICK_EDIT_MODE;
                SetConsoleMode(_stdInHandle, newInMode);
            }
        }

        Console.CancelKeyPress += OnCancelKeyPress;

        WriteRawImmediate("\e[?1049h\e[?25l\e[0m");

        Width = Math.Max(1, Console.WindowWidth - 1);
        Height = Math.Max(1, Console.WindowHeight);
        _backBuffer = new Cell[Height, Width];
        _frontBuffer = new Cell[Height, Width];
        Clear(ConsoleColor.Gray, ConsoleColor.Black);
    }

    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        RestoreTerminalState();
    }

    public void SyncSize()
    {
        int newW = Math.Max(1, Console.WindowWidth - 1);
        int newH = Math.Max(1, Console.WindowHeight);
        if (newW != Width || newH != Height)
        {
            Width = newW;
            Height = newH;
            _backBuffer = new Cell[Height, Width];
            _frontBuffer = new Cell[Height, Width];
            _forceFullRedraw = true;
            Clear(ConsoleColor.Gray, ConsoleColor.Black);
        }
    }

    public void Clear(ConsoleColor fg = ConsoleColor.Gray, ConsoleColor bg = ConsoleColor.Black)
    {
        var blank = new Cell(' ', fg, bg, false);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                _backBuffer[y, x] = blank;
            }
        }
    }

    public void SetCell(int x, int y, char ch, ConsoleColor fg = ConsoleColor.Gray, ConsoleColor bg = ConsoleColor.Black)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            return;

        if (_backBuffer[y, x].IsWideTrail && x > 0)
        {
            _backBuffer[y, x - 1] = new Cell(' ', _backBuffer[y, x - 1].Fg, _backBuffer[y, x - 1].Bg, false);
        }

        int w = TextWidth.Of(ch);
        if (w <= 0)
            return;

        if (w == 2)
        {
            if (x + 1 >= Width)
            {
                _backBuffer[y, x] = new Cell(' ', fg, bg, false);
                return;
            }

            if (x + 2 < Width && _backBuffer[y, x + 2].IsWideTrail)
            {
                _backBuffer[y, x + 2] = new Cell(' ', _backBuffer[y, x + 2].Fg, _backBuffer[y, x + 2].Bg, false);
            }

            _backBuffer[y, x] = new Cell(ch, fg, bg, false);
            _backBuffer[y, x + 1] = new Cell('\0', fg, bg, true);
        }
        else
        {
            if (x + 1 < Width && _backBuffer[y, x + 1].IsWideTrail)
            {
                _backBuffer[y, x + 1] = new Cell(' ', _backBuffer[y, x + 1].Fg, _backBuffer[y, x + 1].Bg, false);
            }
            _backBuffer[y, x] = new Cell(ch, fg, bg, false);
        }
    }

    public void FillRect(int x, int y, int width, int height, char fillChar = ' ', ConsoleColor fg = ConsoleColor.Gray, ConsoleColor bg = ConsoleColor.Black)
    {
        int xEnd = Math.Min(Width, x + width);
        int yEnd = Math.Min(Height, y + height);
        int xStart = Math.Max(0, x);
        int yStart = Math.Max(0, y);

        for (int row = yStart; row < yEnd; row++)
        {
            for (int col = xStart; col < xEnd; col++)
            {
                SetCell(col, row, fillChar, fg, bg);
            }
        }
    }

    public void DrawText(int x, int y, string? text, ConsoleColor fg = ConsoleColor.Gray, ConsoleColor bg = ConsoleColor.Black, int maxVisualWidth = int.MaxValue)
    {
        if (string.IsNullOrEmpty(text) || (uint)y >= (uint)Height || maxVisualWidth <= 0)
            return;

        int cursorX = x;
        int drawnWidth = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            int w = TextWidth.Of(ch);
            if (w == 0) continue;

            if (drawnWidth + w > maxVisualWidth || cursorX + w > Width)
                break;

            if (cursorX >= 0)
            {
                SetCell(cursorX, y, ch, fg, bg);
            }

            cursorX += w;
            drawnWidth += w;
        }
    }

    public void DrawBoxAscii(int x, int y, int width, int height, ConsoleColor fg = ConsoleColor.DarkGray, ConsoleColor bg = ConsoleColor.Black, bool doubleHorizontal = false)
    {
        if (width < 2 || height < 2)
            return;

        char hLine = doubleHorizontal ? '=' : '-';
        int right = x + width - 1;
        int bottom = y + height - 1;

        SetCell(x, y, '+', fg, bg);
        SetCell(right, y, '+', fg, bg);
        SetCell(x, bottom, '+', fg, bg);
        SetCell(right, bottom, '+', fg, bg);

        for (int col = x + 1; col < right; col++)
        {
            SetCell(col, y, hLine, fg, bg);
            SetCell(col, bottom, hLine, fg, bg);
        }

        for (int row = y + 1; row < bottom; row++)
        {
            SetCell(x, row, '|', fg, bg);
            SetCell(right, row, '|', fg, bg);
        }
    }

    public void ApplyInvertFlash()
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Cell c = _backBuffer[y, x];
                _backBuffer[y, x] = new Cell(c.Ch, c.Bg, c.Fg, c.IsWideTrail);
            }
        }
    }

    public void RenderSizeWarning()
    {
        Clear(ConsoleColor.Gray, ConsoleColor.Black);
        int boxW = Math.Min(Width, 64);
        int boxH = Math.Min(Height, 7);
        int bx = Math.Max(0, (Width - boxW) / 2);
        int by = Math.Max(0, (Height - boxH) / 2);

        if (boxW >= 10 && boxH >= 5)
        {
            DrawBoxAscii(bx, by, boxW, boxH, ConsoleColor.Red, ConsoleColor.Black, true);
            DrawText(bx + 2, by + 1, TextWidth.CenterVisual("[ 화면 크기 부족 / PAUSED ]", boxW - 4), ConsoleColor.Yellow, ConsoleColor.Black, boxW - 4);
            DrawText(bx + 2, by + 3, TextWidth.CenterVisual($"현재: {Width + 1}x{Height} / 필요: {MinWidth + 1}x{MinHeight} 이상", boxW - 4), ConsoleColor.White, ConsoleColor.Black, boxW - 4);
            DrawText(bx + 2, by + 4, TextWidth.CenterVisual("콘솔 창 테두리를 드래그하여 크기를 키워주세요.", boxW - 4), ConsoleColor.Gray, ConsoleColor.Black, boxW - 4);
        }
        else
        {
            DrawText(0, 0, $"RESIZE >= {MinWidth + 1}x{MinHeight}", ConsoleColor.Red, ConsoleColor.Black, Width);
        }
    }

    public void Present()
    {
        _frameBuilder.Clear();
        _frameBuilder.Append("\e[?2026h");

        ConsoleColor lastFg = (ConsoleColor)(-1);
        ConsoleColor lastBg = (ConsoleColor)(-1);
        bool anyWritten = false;

        for (int y = 0; y < Height; y++)
        {
            bool rowDirty = _forceFullRedraw;
            if (!rowDirty)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (_backBuffer[y, x] != _frontBuffer[y, x])
                    {
                        rowDirty = true;
                        break;
                    }
                }
            }

            if (!rowDirty)
                continue;

            anyWritten = true;
            _frameBuilder.Append($"\e[{y + 1};1H");

            for (int x = 0; x < Width; x++)
            {
                Cell cell = _backBuffer[y, x];
                _frontBuffer[y, x] = cell;

                if (cell.IsWideTrail)
                    continue;

                if (cell.Fg != lastFg)
                {
                    _frameBuilder.Append(GetFgAnsi(cell.Fg));
                    lastFg = cell.Fg;
                }

                if (cell.Bg != lastBg)
                {
                    _frameBuilder.Append(GetBgAnsi(cell.Bg));
                    lastBg = cell.Bg;
                }

                _frameBuilder.Append(cell.Ch == '\0' ? ' ' : cell.Ch);
            }
        }

        _forceFullRedraw = false;

        if (!anyWritten)
            return;

        _frameBuilder.Append("\e[0m\e[?2026l");
        byte[] payload = Encoding.UTF8.GetBytes(_frameBuilder.ToString());
        _outStream.Write(payload, 0, payload.Length);
        _outStream.Flush();
    }

    private static string GetFgAnsi(ConsoleColor color) => color switch
    {
        ConsoleColor.Black => "\e[30m",
        ConsoleColor.DarkBlue => "\e[34m",
        ConsoleColor.DarkGreen => "\e[32m",
        ConsoleColor.DarkCyan => "\e[36m",
        ConsoleColor.DarkRed => "\e[31m",
        ConsoleColor.DarkMagenta => "\e[35m",
        ConsoleColor.DarkYellow => "\e[33m",
        ConsoleColor.Gray => "\e[37m",
        ConsoleColor.DarkGray => "\e[90m",
        ConsoleColor.Blue => "\e[94m",
        ConsoleColor.Green => "\e[92m",
        ConsoleColor.Cyan => "\e[96m",
        ConsoleColor.Red => "\e[91m",
        ConsoleColor.Magenta => "\e[95m",
        ConsoleColor.Yellow => "\e[93m",
        ConsoleColor.White => "\e[97m",
        _ => "\e[37m"
    };

    private static string GetBgAnsi(ConsoleColor color) => color switch
    {
        ConsoleColor.Black => "\e[40m",
        ConsoleColor.DarkBlue => "\e[44m",
        ConsoleColor.DarkGreen => "\e[42m",
        ConsoleColor.DarkCyan => "\e[46m",
        ConsoleColor.DarkRed => "\e[41m",
        ConsoleColor.DarkMagenta => "\e[45m",
        ConsoleColor.DarkYellow => "\e[43m",
        ConsoleColor.Gray => "\e[47m",
        ConsoleColor.DarkGray => "\e[100m",
        ConsoleColor.Blue => "\e[104m",
        ConsoleColor.Green => "\e[102m",
        ConsoleColor.Cyan => "\e[106m",
        ConsoleColor.Red => "\e[101m",
        ConsoleColor.Magenta => "\e[105m",
        ConsoleColor.Yellow => "\e[103m",
        ConsoleColor.White => "\e[107m",
        _ => "\e[40m"
    };

    private void WriteRawImmediate(string sequence)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(sequence);
        _outStream.Write(bytes, 0, bytes.Length);
        _outStream.Flush();
    }

    private void RestoreTerminalState()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            WriteRawImmediate("\e[0m\e[?25h\e[?1049l");
        }
        catch
        {
        }

        if (_hasWin32Handles && OperatingSystem.IsWindows())
        {
            SetConsoleMode(_stdOutHandle, _origOutMode);
            SetConsoleMode(_stdInHandle, _origInMode);
        }

        try
        {
            Console.OutputEncoding = _origOutputEncoding;
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;
        RestoreTerminalState();
        GC.SuppressFinalize(this);
    }
}
