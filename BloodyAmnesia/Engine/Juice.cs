using System;
using System.Collections.Generic;

namespace BloodyAmnesia.Engine;

public struct AsciiParticle
{
    public bool Active;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Life;
    public float MaxLife;
    public char Glyph;
    public ConsoleColor Color;
}

public sealed class DiceRoller
{
    private readonly Random _rng = new();
    private float _elapsed;
    private float _duration = 0.5f;
    private float _spinTick;
    private int _targetValue = 1;
    private int _displayValue = 20;

    public bool IsRolling { get; private set; }
    public bool JustFinished { get; private set; }
    public int DisplayValue => _displayValue;
    public int FinalValue => _targetValue;
    public float Progress => _duration <= 0f ? 1f : Math.Clamp(_elapsed / _duration, 0f, 1f);

    public int StartRoll(float duration = 0.5f, int? forcedResult = null)
    {
        _duration = Math.Max(0.05f, duration);
        _elapsed = 0f;
        _spinTick = 0f;
        _targetValue = forcedResult.HasValue
            ? Math.Clamp(forcedResult.Value, 1, 20)
            : _rng.Next(1, 21);
        _displayValue = _rng.Next(1, 21);
        IsRolling = true;
        JustFinished = false;
        return _targetValue;
    }

    public void Update(float dt)
    {
        JustFinished = false;
        if (!IsRolling)
            return;

        _elapsed += dt;
        _spinTick += dt;

        float currentInterval = MathHelperLerp(0.025f, 0.09f, Progress);
        if (_spinTick >= currentInterval)
        {
            _spinTick = 0f;
            int next = _rng.Next(1, 21);
            if (next == _displayValue)
                next = (next % 20) + 1;
            _displayValue = next;
        }

        if (_elapsed >= _duration)
        {
            _displayValue = _targetValue;
            IsRolling = false;
            JustFinished = true;
        }
    }

    private static float MathHelperLerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);
}

public sealed class JuiceSystem
{
    private static readonly char[] ParticleGlyphs = ['*', '+', '.', '#'];

    private readonly Random _rng = new();
    private readonly AsciiParticle[] _particles = new AsciiParticle[128];

    private float _trauma;
    private float _shakeTime;
    private float _hitstopTimer;
    private float _flashTimer;

    public float ShakeMultiplier { get; set; } = 1.0f;
    public int ShakeX { get; private set; }
    public int ShakeY { get; private set; }
    public bool IsHitstopped => _hitstopTimer > 0f;
    public bool IsFlashing => _flashTimer > 0f;
    public DiceRoller Dice { get; } = new();

    public void AddTrauma(float amount)
    {
        _trauma = Math.Clamp(_trauma + amount, 0f, 1f);
    }

    public void TriggerHitstop(float durationSec)
    {
        _hitstopTimer = Math.Max(_hitstopTimer, durationSec);
    }

    public void TriggerFlash(float durationSec = 0.08f)
    {
        _flashTimer = Math.Max(_flashTimer, durationSec);
    }

    public void SpawnBurst(float originX, float originY, int count, ConsoleColor primaryColor, ConsoleColor secondaryColor = ConsoleColor.Red)
    {
        int spawned = 0;
        for (int i = 0; i < _particles.Length && spawned < count; i++)
        {
            if (_particles[i].Active)
                continue;

            double angle = _rng.NextDouble() * Math.PI * 2.0;
            float speed = 6f + (float)_rng.NextDouble() * 22f;

            _particles[i] = new AsciiParticle
            {
                Active = true,
                X = originX,
                Y = originY,
                Vx = (float)Math.Cos(angle) * speed * 1.8f,
                Vy = (float)Math.Sin(angle) * speed * 0.85f,
                Life = 0f,
                MaxLife = 0.25f + (float)_rng.NextDouble() * 0.35f,
                Glyph = ParticleGlyphs[_rng.Next(ParticleGlyphs.Length)],
                Color = _rng.NextDouble() < 0.65 ? primaryColor : secondaryColor
            };
            spawned++;
        }
    }

    public void Update(float dt)
    {
        if (_hitstopTimer > 0f)
            _hitstopTimer = Math.Max(0f, _hitstopTimer - dt);

        if (_flashTimer > 0f)
            _flashTimer = Math.Max(0f, _flashTimer - dt);

        Dice.Update(dt);

        if (_trauma > 0f)
        {
            _shakeTime += dt * 42f;
            float shakePower = _trauma * _trauma * ShakeMultiplier;
            float nx = (float)(Math.Sin(_shakeTime * 1.1) * 0.6 + Math.Cos(_shakeTime * 2.3) * 0.4);
            float ny = (float)(Math.Cos(_shakeTime * 1.4) * 0.6 + Math.Sin(_shakeTime * 2.7) * 0.4);

            ShakeX = (int)Math.Round(nx * 4.0f * shakePower);
            ShakeY = (int)Math.Round(ny * 2.0f * shakePower);
            ShakeX = Math.Clamp(ShakeX, -4, 4);
            ShakeY = Math.Clamp(ShakeY, -2, 2);

            _trauma = Math.Max(0f, _trauma - dt * 1.85f);
        }
        else
        {
            ShakeX = 0;
            ShakeY = 0;
        }

        for (int i = 0; i < _particles.Length; i++)
        {
            if (!_particles[i].Active)
                continue;

            ref AsciiParticle p = ref _particles[i];
            p.Life += dt;
            if (p.Life >= p.MaxLife)
            {
                p.Active = false;
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vx *= 0.94f;
            p.Vy += 14f * dt;
        }
    }

    public void RenderParticles(Terminal term, int clipX, int clipY, int clipW, int clipH)
    {
        for (int i = 0; i < _particles.Length; i++)
        {
            if (!_particles[i].Active)
                continue;

            ref readonly AsciiParticle p = ref _particles[i];
            int px = (int)Math.Round(p.X) + ShakeX;
            int py = (int)Math.Round(p.Y) + ShakeY;

            if (px >= clipX && px < clipX + clipW && py >= clipY && py < clipY + clipH)
            {
                char glyph = p.Life > p.MaxLife * 0.7f ? '.' : p.Glyph;
                term.SetCell(px, py, glyph, p.Color, ConsoleColor.Black);
            }
        }
    }
}
