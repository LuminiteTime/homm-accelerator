using System;

namespace HommAccelerator;

/// Decides whether to redraw the 3D scene in this frame. Independent of Unity, covered by tests.
///
/// Model: the picture changes at rate v (luminance per second, in the fastest part of the screen).
/// Skipping n frames of length dt shows the viewer a jump of v·n·dt.
/// Hence n = threshold / (v·dt), limited to [1, MaxInterval].
/// While nothing much happens (v < ActionRate), 30 scene updates per second are enough even if n = 1.
public sealed class SceneGovernor
{
    private const float ReleaseSeconds = 0.35f;
    private const float CalmSceneSeconds = 1f / 30;

    private float changeRate, previousSample;
    private float boostUntil;
    private int framesSinceRender;

    public float VisibleStep = 0.02f;
    public float ActionRate = 2.5f;
    public int MaxInterval = 4;
    public int ActiveInterval = 2;
    public int CameraInterval = 1;

    public float ChangeRate => changeRate;

    /// An attack, a flight or a spell is on screen: show it at the full rate.
    public bool IsAction => changeRate >= ActionRate;

    public int Interval { get; private set; } = 1;

    /// A new measurement of the difference between two consecutive scene renders.
    /// A rise counts once two measurements in a row confirm it: a hover highlight gives a single spike.
    /// The fall is smoothed: dv/dt = -(v - measured)/T.
    public void ObserveChange(float luminanceStep, float elapsedSeconds)
    {
        if (elapsedSeconds <= 0) return;
        var sample = luminanceStep / elapsedSeconds;
        var measured = MathF.Min(sample, previousSample);
        previousSample = sample;
        changeRate = measured >= changeRate
            ? measured
            : measured + (changeRate - measured) * MathF.Exp(-elapsedSeconds / ReleaseSeconds);
    }

    /// After a click the scene updates at least every ActiveInterval frames for a while, so the response is not late.
    public void Boost(float now, float seconds) => boostUntil = MathF.Max(boostUntil, now + seconds);

    /// There is no stored scene, the next frame has to be drawn.
    public void RequireRender() => framesSinceRender = int.MaxValue - 1;

    public bool ShouldRender(float now, float frameSeconds, bool cameraMoved, bool pointerMoves)
    {
        Interval = ChooseInterval(now, frameSeconds, cameraMoved, pointerMoves);
        framesSinceRender++;
        if (framesSinceRender < Interval) return false;
        framesSinceRender = 0;
        return true;
    }

    private int ChooseInterval(float now, float frameSeconds, bool cameraMoved, bool pointerMoves)
    {
        if (cameraMoved) return CameraInterval;
        var active = pointerMoves || now < boostUntil;
        var limit = active ? Math.Min(MaxInterval, ActiveInterval) : MaxInterval;
        var stepPerFrame = changeRate * frameSeconds;
        if (stepPerFrame * limit <= VisibleStep) return limit;
        return Math.Clamp((int)(VisibleStep / stepPerFrame), Math.Min(CalmInterval(frameSeconds), limit), limit);
    }

    private int CalmInterval(float frameSeconds) =>
        IsAction ? 1 : Math.Clamp((int)MathF.Round(CalmSceneSeconds / frameSeconds), 1, 2);
}
