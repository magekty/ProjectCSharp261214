using System;
using System.Collections.Generic;
using System.Text;

namespace BloodyAmnesia.Engine;

public static class TextWidth
{
    public static int Of(char ch)
    {
        if (ch == '\0' || char.IsControl(ch))
            return 0;

        if (ch >= 0x20 && ch <= 0x7E)
            return 1;

        if ((ch >= 0x1100 && ch <= 0x115F) ||
            (ch >= 0x2E80 && ch <= 0xA4CF && ch != 0x303F) ||
            (ch >= 0xAC00 && ch <= 0xD7A3) ||
            (ch >= 0xF900 && ch <= 0xFAFF) ||
            (ch >= 0xFE10 && ch <= 0xFE19) ||
            (ch >= 0xFE30 && ch <= 0xFE6F) ||
            (ch >= 0xFF00 && ch <= 0xFF60) ||
            (ch >= 0xFFE0 && ch <= 0xFFE6))
        {
            return 2;
        }

        return 1;
    }

    public static int Of(ReadOnlySpan<char> text)
    {
        int total = 0;
        for (int i = 0; i < text.Length; i++)
        {
            total += Of(text[i]);
        }
        return total;
    }

    public static int Of(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        return Of(text.AsSpan());
    }

    public static string TruncateVisual(string? text, int maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0)
            return string.Empty;

        int current = 0;
        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            int w = Of(c);
            if (current + w > maxWidth)
                break;
            sb.Append(c);
            current += w;
        }
        return sb.ToString();
    }

    public static string PadRightVisual(string? text, int totalWidth, char padChar = ' ')
    {
        string safe = TruncateVisual(text, totalWidth);
        int used = Of(safe);
        int rem = totalWidth - used;
        if (rem <= 0)
            return safe;
        return safe + new string(padChar, rem);
    }

    public static string CenterVisual(string? text, int totalWidth, char padChar = ' ')
    {
        string safe = TruncateVisual(text, totalWidth);
        int used = Of(safe);
        int rem = totalWidth - used;
        if (rem <= 0)
            return safe;
        int left = rem / 2;
        int right = rem - left;
        return new string(padChar, left) + safe + new string(padChar, right);
    }

    public static List<string> WrapLines(string? text, int maxWidth)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text) || maxWidth <= 0)
            return result;

        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
        foreach (string para in paragraphs)
        {
            if (para.Length == 0)
            {
                result.Add(string.Empty);
                continue;
            }

            var line = new StringBuilder();
            int currentWidth = 0;

            for (int i = 0; i < para.Length; i++)
            {
                char ch = para[i];
                int w = Of(ch);
                if (w == 0) continue;

                if (currentWidth + w > maxWidth)
                {
                    result.Add(line.ToString());
                    line.Clear();
                    currentWidth = 0;
                    if (ch == ' ') continue;
                }

                line.Append(ch);
                currentWidth += w;
            }

            if (line.Length > 0)
                result.Add(line.ToString());
        }

        return result;
    }
}
