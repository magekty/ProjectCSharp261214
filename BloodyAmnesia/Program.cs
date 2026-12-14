using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BloodyAmnesia.Engine;

namespace BloodyAmnesia;

internal static class Program
{
    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);

    private static readonly string[] DemoPages =
    [
        "차가운 대리석 바닥 위에서 눈을 떴다. 혀끝에 맴도는 짙은 철분의 비린내, 그리고 기억의 공백... 이곳은 어둠의 세계(World of Darkness)의 심연이다. [아무 키: 즉시 완성 / 한 번 더: 다음 문장]",
        "한글 전각(2칸)과 ASCII 반각(1칸) 폭 계산기(TextWidth)가 작동 중이다. 100x32 해상도 백버퍼에서 줄바꿈과 정렬이 1픽셀의 밀림도 없이 고정된다.",
        "테스트 준비 완료! [SPACE] 키로 D20 주사위 및 흔들림/파티클 주스를 시험하고, [T] 키로 한글 이름 입력 모드를 켜고 끌 수 있습니다. [ESC] 키로 안전 종료합니다."
    ];

    private static readonly string[] VampireCastleAscii =
    [
        "                    /\\                    /\\                    ",
        "                   /  \\                  /  \\                   ",
        "                  / /\\ \\      .::.      / /\\ \\                  ",
        "                 / /  \\ \\   .::::::.   / /  \\ \\                 ",
        "                | | [] | |  ::::::::  | | [] | |                ",
        "            /\\  | |    | |   '::::'   | |    | |  /\\            ",
        "           /  \\ | |____| |____    ____| |____| | /  \\           ",
        "          | [] ||  ____   ____|  |____   ____  || [] |          ",
        "          |    || |    | |   /    \\   | |    | ||    |          ",
        "          |____||_|____|_|__/  @@  \\__|_|____|_||____|          ",
        "       ====================================================     ",
        "       ..:: BLOODY AMNESIA :: CORE ENGINE SANDBOX v0.2 ::..     "
    ];

    private static void Main()
    {
        bool timerActive = false;
        if (OperatingSystem.IsWindows())
        {
            timerActive = timeBeginPeriod(1) == 0;
        }

        try
        {
            using var terminal = new Terminal();
            var input = new InputState();
            var juice = new JuiceSystem();

            const float FixedDt = 1f / 60f;
            long freq = Stopwatch.Frequency;
            long targetTicks = (long)(freq * FixedDt);
            long maxLagTicks = targetTicks * 5;

            var sw = Stopwatch.StartNew();
            long nextFrameTicks = sw.ElapsedTicks;

            int pageIndex = 0;
            float charTimer = 0f;
            int visibleChars = 0;
            const float CharsPerSec = 42f;

            var nameBuffer = new StringBuilder("카인");
            int lastDiceRoll = 20;
            string statusBanner = "대기 중 - SPACE: D20 주사위 판정 | T: 이름 입력 전환 | ESC: 종료";

            while (true)
            {
                long now = sw.ElapsedTicks;
                if (now - nextFrameTicks > maxLagTicks)
                {
                    nextFrameTicks = now;
                }

                if (now < nextFrameTicks)
                {
                    long remainingTicks = nextFrameTicks - now;
                    double remainingMs = (remainingTicks * 1000.0) / freq;
                    if (remainingMs > 2.0)
                    {
                        Thread.Sleep((int)(remainingMs - 1.5));
                    }
                    else
                    {
                        Thread.SpinWait(64);
                    }
                    continue;
                }

                nextFrameTicks += targetTicks;

                terminal.SyncSize();
                input.Update(FixedDt);

                if (!terminal.IsSizeValid)
                {
                    terminal.RenderSizeWarning();
                    terminal.Present();
                    continue;
                }

                if (input.WasPressed(GameAction.Cancel) && !input.TextCaptureMode)
                {
                    break;
                }

                if (input.WasPressed(GameAction.Cancel) && input.TextCaptureMode)
                {
                    input.TextCaptureMode = false;
                    statusBanner = "이름 입력 모드 해제됨.";
                }

                if (!input.TextCaptureMode && input.WasPressed(GameAction.ToggleTextInput))
                {
                    input.TextCaptureMode = true;
                    statusBanner = "이름 입력 모드 활성 (한글/영문 타이핑, Backspace 삭제, Enter/ESC 완료)";
                }

                if (input.TextCaptureMode)
                {
                    string typed = input.ConsumeTypedChars();
                    foreach (char c in typed)
                    {
                        if (c == '\b')
                        {
                            if (nameBuffer.Length > 0)
                                nameBuffer.Remove(nameBuffer.Length - 1, 1);
                        }
                        else if (TextWidth.Of(nameBuffer.ToString()) + TextWidth.Of(c) <= 16)
                        {
                            nameBuffer.Append(c);
                        }
                    }

                    if (input.WasPressed(GameAction.Confirm))
                    {
                        input.TextCaptureMode = false;
                        statusBanner = $"캐릭터 이름 확정: [{nameBuffer}]";
                    }
                }
                else
                {
                    string currentFullText = DemoPages[pageIndex];
                    bool isLineComplete = visibleChars >= currentFullText.Length;

                    if (input.IsKeyDown(0x20) && input.WasKeyPressed(0x20))
                    {
                        lastDiceRoll = juice.Dice.StartRoll(0.5f);
                        juice.AddTrauma(0.45f);
                        statusBanner = "D20 주사위 회전 중...";
                    }
                    else if (input.WasPressed(GameAction.AnyKey))
                    {
                        if (!isLineComplete)
                        {
                            visibleChars = currentFullText.Length;
                        }
                        else
                        {
                            pageIndex = (pageIndex + 1) % DemoPages.Length;
                            visibleChars = 0;
                            charTimer = 0f;
                        }
                    }
                }

                bool wasRolling = juice.Dice.IsRolling;
                juice.Update(FixedDt);

                if (wasRolling && juice.Dice.JustFinished)
                {
                    if (lastDiceRoll == 20)
                    {
                        juice.AddTrauma(1.0f);
                        juice.TriggerHitstop(0.08f);
                        juice.TriggerFlash(0.06f);
                        juice.SpawnBurst(84f, 11f, 45, ConsoleColor.Yellow, ConsoleColor.Red);
                        statusBanner = $"[CRITICAL SUCCESS! D20 = {lastDiceRoll}] 대성공! 화면 반전 및 충격파 발생!";
                    }
                    else if (lastDiceRoll == 1)
                    {
                        juice.AddTrauma(0.95f);
                        juice.TriggerFlash(0.05f);
                        juice.SpawnBurst(84f, 11f, 35, ConsoleColor.DarkRed, ConsoleColor.Magenta);
                        statusBanner = $"[CRITICAL FUMBLE! D20 = {lastDiceRoll}] 대실패! 핏빛 트라우마 발생!";
                    }
                    else if (lastDiceRoll >= 11)
                    {
                        juice.AddTrauma(0.55f);
                        juice.SpawnBurst(84f, 11f, 24, ConsoleColor.Green, ConsoleColor.White);
                        statusBanner = $"[SUCCESS! D20 = {lastDiceRoll} vs DC 11] 판정 성공!";
                    }
                    else
                    {
                        juice.AddTrauma(0.35f);
                        juice.SpawnBurst(84f, 11f, 14, ConsoleColor.DarkYellow, ConsoleColor.Gray);
                        statusBanner = $"[FAIL! D20 = {lastDiceRoll} vs DC 11] 판정 실패...";
                    }
                }

                if (!juice.IsHitstopped)
                {
                    string currentFullText = DemoPages[pageIndex];
                    if (visibleChars < currentFullText.Length)
                    {
                        charTimer += FixedDt * CharsPerSec;
                        int add = (int)charTimer;
                        if (add > 0)
                        {
                            charTimer -= add;
                            visibleChars = Math.Min(currentFullText.Length, visibleChars + add);
                        }
                    }
                }

                RenderSandboxFrame(terminal, juice, input, nameBuffer.ToString(), DemoPages[pageIndex], visibleChars, pageIndex, statusBanner);

                if (juice.IsFlashing)
                {
                    terminal.ApplyInvertFlash();
                }

                terminal.Present();
            }
        }
        finally
        {
            if (timerActive && OperatingSystem.IsWindows())
            {
                timeEndPeriod(1);
            }
        }
    }

    private static void RenderSandboxFrame(
        Terminal term,
        JuiceSystem juice,
        InputState input,
        string playerName,
        string fullNarration,
        int visibleChars,
        int pageIndex,
        string statusBanner)
    {
        term.Clear(ConsoleColor.Gray, ConsoleColor.Black);

        int sx = juice.ShakeX;
        int sy = juice.ShakeY;

        // 1. 상단 HUD (Y: 0 ~ 2)
        term.DrawBoxAscii(0, 0, 100, 3, ConsoleColor.DarkRed, ConsoleColor.Black);
        string nameDisplay = input.TextCaptureMode ? $"[{playerName}_]" : $"[{playerName}]";
        string hudLeft = $" {nameDisplay} (트레미어)   HP: [########--] 16/20   BLOOD: [****-] 4/5";
        string hudRight = $"SHAKE:({sx:+0;-0;0},{sy:+0;-0;0}) | 60Hz VT ";
        term.DrawText(1, 1, hudLeft, ConsoleColor.White, ConsoleColor.Black, 68);
        term.DrawText(99 - TextWidth.Of(hudRight), 1, hudRight, ConsoleColor.DarkGray, ConsoleColor.Black, 30);

        // 2. 중앙 뷰포트 (Y: 3 ~ 19)
        term.DrawBoxAscii(0, 3, 70, 17, ConsoleColor.DarkGray, ConsoleColor.Black);
        for (int i = 0; i < VampireCastleAscii.Length; i++)
        {
            int drawY = 5 + i + sy;
            int drawX = 2 + sx;
            if (drawY >= 4 && drawY <= 18)
            {
                ConsoleColor lineColor = i >= 10 ? ConsoleColor.Red : ConsoleColor.Gray;
                term.DrawText(drawX, drawY, VampireCastleAscii[i], lineColor, ConsoleColor.Black, 66);
            }
        }

        // 우측 주사위 및 인스펙터 패널 (X: 70 ~ 99, Y: 3 ~ 19)
        term.DrawBoxAscii(70, 3, 30, 17, ConsoleColor.DarkGray, ConsoleColor.Black);
        term.DrawText(72, 4, TextWidth.CenterVisual("[ D20 판정 엔진 테스트 ]", 26), ConsoleColor.Yellow, ConsoleColor.Black, 26);
        term.DrawText(72, 6, TextWidth.CenterVisual("목표 난이도 : DC 11", 26), ConsoleColor.Gray, ConsoleColor.Black, 26);

        int diceBoxX = 79 + sx;
        int diceBoxY = 8 + sy;
        ConsoleColor diceColor = juice.Dice.IsRolling
            ? ConsoleColor.Cyan
            : (juice.Dice.DisplayValue == 20 ? ConsoleColor.Yellow : (juice.Dice.DisplayValue == 1 ? ConsoleColor.Red : ConsoleColor.White));

        term.DrawBoxAscii(diceBoxX, diceBoxY, 12, 5, diceColor, ConsoleColor.Black, true);
        term.DrawText(diceBoxX + 1, diceBoxY + 1, TextWidth.CenterVisual("D20", 10), ConsoleColor.DarkGray, ConsoleColor.Black, 10);
        term.DrawText(diceBoxX + 1, diceBoxY + 2, TextWidth.CenterVisual($"[ {juice.Dice.DisplayValue:00} ]", 10), diceColor, ConsoleColor.Black, 10);

        term.DrawText(72, 15, "[SPACE] 주사위 굴리기", ConsoleColor.White, ConsoleColor.Black, 26);
        term.DrawText(72, 16, "[T]     한글 이름 입력", ConsoleColor.White, ConsoleColor.Black, 26);
        term.DrawText(72, 17, "[ESC]   프로그램 종료", ConsoleColor.DarkGray, ConsoleColor.Black, 26);

        // 파티클 렌더링 (중앙 뷰포트 전체 클리핑)
        juice.RenderParticles(term, 1, 4, 98, 15);

        // 3. 하단 나레이션 & 상태창 (Y: 20 ~ 31)
        term.DrawBoxAscii(0, 20, 100, 12, ConsoleColor.DarkRed, ConsoleColor.Black, true);
        string pageTag = $" 나레이션 ({pageIndex + 1}/{DemoPages.Length}) ";
        term.DrawText(3, 20, pageTag, ConsoleColor.Red, ConsoleColor.Black, 24);

        string shownText = fullNarration.Substring(0, Math.Min(visibleChars, fullNarration.Length));
        List<string> wrapped = TextWidth.WrapLines(shownText, 94);
        for (int lineIdx = 0; lineIdx < Math.Min(5, wrapped.Count); lineIdx++)
        {
            term.DrawText(3, 22 + lineIdx, wrapped[lineIdx], ConsoleColor.White, ConsoleColor.Black, 94);
        }

        if (visibleChars >= fullNarration.Length)
        {
            term.DrawText(91, 26, "[NEXT v]", ConsoleColor.Yellow, ConsoleColor.Black, 8);
        }

        // 하단 구분선 및 상태 바 (Y: 27 ~ 30)
        term.DrawText(0, 27, "+" + new string('-', 98) + "+", ConsoleColor.DarkGray, ConsoleColor.Black, 100);
        ConsoleColor statusColor = input.TextCaptureMode ? ConsoleColor.Cyan : ConsoleColor.Yellow;
        term.DrawText(3, 28, "> " + statusBanner, statusColor, ConsoleColor.Black, 94);

        string inputGuide = input.TextCaptureMode
            ? $"현재 입력 버퍼 ({TextWidth.Of(playerName)}/16칸): {playerName}_"
            : "타자기 출력 중 아무 키: 즉시 완성 | 완성 후 아무 키: 다음 문장";
        term.DrawText(3, 29, "  " + inputGuide, ConsoleColor.Gray, ConsoleColor.Black, 94);
    }
}
