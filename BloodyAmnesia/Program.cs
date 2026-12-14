using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using BloodyAmnesia.Data;
using BloodyAmnesia.Engine;
using BloodyAmnesia.Models;
using BloodyAmnesia.Scenes;

namespace BloodyAmnesia;

internal static class Program
{
    private enum AppSceneState
    {
        Title,
        CharacterSelect,
        PlayPlaceholder
    }

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint uPeriod);

    private static void Main()
    {
        bool timerActive = false;
        if (OperatingSystem.IsWindows())
        {
            timerActive = timeBeginPeriod(1) == 0;
        }

        try
        {
            var dataManager = new DataManager();
            dataManager.InitializeAndLoadAll();

            using var terminal = new Terminal();
            var input = new InputState();
            var juice = new JuiceSystem
            {
                ShakeMultiplier = dataManager.Settings.ShakeIntensity
            };

            var titleScene = new TitleScene(dataManager, juice);
            var charSelectScene = new CharacterSelectScene(dataManager, juice);

            AppSceneState currentState = AppSceneState.Title;
            CharacterData? activeCharacter = null;
            titleScene.OnEnter();

            const float FixedDt = 1f / 60f;
            long freq = Stopwatch.Frequency;
            long targetTicks = (long)(freq * FixedDt);
            long maxLagTicks = targetTicks * 5;

            var sw = Stopwatch.StartNew();
            long nextFrameTicks = sw.ElapsedTicks;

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

                juice.Update(FixedDt);

                if (currentState == AppSceneState.Title)
                {
                    TitleNextAction action = titleScene.Update(input, FixedDt);
                    if (action == TitleNextAction.ExitGame)
                    {
                        break;
                    }
                    if (action == TitleNextAction.GoToCharacterSelect)
                    {
                        currentState = AppSceneState.CharacterSelect;
                        charSelectScene.OnEnter(input);
                    }
                    else
                    {
                        titleScene.Render(term: terminal);
                    }
                }
                else if (currentState == AppSceneState.CharacterSelect)
                {
                    CharacterSelectResult res = charSelectScene.Update(input, FixedDt);
                    if (res == CharacterSelectResult.BackToTitle)
                    {
                        currentState = AppSceneState.Title;
                        titleScene.OnEnter();
                    }
                    else if (res == CharacterSelectResult.StartGame)
                    {
                        activeCharacter = charSelectScene.SelectedCharacter;
                        currentState = AppSceneState.PlayPlaceholder;
                    }
                    else
                    {
                        charSelectScene.Render(terminal);
                    }
                }
                else if (currentState == AppSceneState.PlayPlaceholder)
                {
                    if (input.WasPressed(GameAction.Cancel))
                    {
                        currentState = AppSceneState.Title;
                        titleScene.OnEnter();
                    }
                    else
                    {
                        RenderPlayPlaceholder(terminal, activeCharacter);
                    }
                }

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

    private static void RenderPlayPlaceholder(Terminal term, CharacterData? ch)
    {
        term.Clear(ConsoleColor.Gray, ConsoleColor.Black);
        term.DrawBoxAscii(0, 0, 100, 32, ConsoleColor.DarkRed, ConsoleColor.Black, true);

        string info = ch == null
            ? "선택된 캐릭터 없음"
            : $"슬롯 {ch.SlotIndex + 1} | {ch.Name} ({ch.ClanName}) | HP {ch.CurrentHp}/{ch.MaxHp} | 혈액 {ch.CurrentBlood}/{ch.MaxBlood} | 근력:{ch.Strength} 민첩:{ch.Agility} 지능:{ch.Intellect}";

        term.DrawText(3, 12, TextWidth.CenterVisual(info, 94), ConsoleColor.White, ConsoleColor.Black, 94);
        term.DrawText(3, 15, TextWidth.CenterVisual("3-B단계 본편 루프 연결 대기 중 (ESC로 타이틀 복귀)", 94), ConsoleColor.Yellow, ConsoleColor.Black, 94);
    }
}
