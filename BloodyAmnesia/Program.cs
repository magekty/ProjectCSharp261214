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
        Play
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
            var playScene = new PlayScene(dataManager, juice);

            AppSceneState currentState = AppSceneState.Title;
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
                        titleScene.Render(terminal);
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
                    else if (res == CharacterSelectResult.StartGame && charSelectScene.SelectedCharacter != null)
                    {
                        CharacterData selected = charSelectScene.SelectedCharacter;
                        currentState = AppSceneState.Play;
                        playScene.OnEnter(selected);
                    }
                    else
                    {
                        charSelectScene.Render(terminal);
                    }
                }
                else if (currentState == AppSceneState.Play)
                {
                    playScene.Update(input, FixedDt);
                    if (playScene.ReturnToTitle)
                    {
                        currentState = AppSceneState.Title;
                        titleScene.OnEnter();
                    }
                    else
                    {
                        playScene.Render(terminal);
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
}
