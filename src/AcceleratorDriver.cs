using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommAccelerator;

/// Watches the player's input every frame and passes settings to the governor.
public sealed class AcceleratorDriver : MonoBehaviour
{
    private const float BoostSeconds = 0.4f, HousekeepingSeconds = 1f;
    internal static ManualLogSource Log;

    private float nextHousekeeping, lastEvent;
    private int lastRendered, lastReused;

    public AcceleratorDriver(IntPtr pointer) : base(pointer) { }

    private void Update()
    {
        var now = Time.unscaledTime;
        PlayerInput.Poll(now);
        if (PlayerInput.Pressed) SceneCache.Governor.Boost(now, BoostSeconds);
        var frameInterval = ChooseFrameInterval(now);
        OnDemandRendering.renderFrameInterval = frameInterval;
        // Frame and scene intervals multiply, so the scene limit is lower when idle.
        SceneCache.Governor.MaxInterval = Mathf.Max(1, Settings.MaxSceneInterval.Value / frameInterval);
        if (now >= nextHousekeeping) KeepHouse(now);
    }

    /// Idle means no input and no action on screen for a while. A pause between attacks is not idle.
    private int ChooseFrameInterval(float now)
    {
        if (SceneCache.Governor.IsAction || SceneCache.MapScrolls) lastEvent = now;
        var stillSeconds = Mathf.Min(now - lastEvent, PlayerInput.SecondsSinceInput(now));
        var idle = Status.IsOn && stillSeconds > Settings.IdleAfterSeconds.Value;
        return idle ? Mathf.Max(1, Settings.IdleFrameInterval.Value) : 1;
    }

    private void KeepHouse(float now)
    {
        nextHousekeeping = now + HousekeepingSeconds;
        Settings.Reload();
        var governor = SceneCache.Governor;
        governor.ActiveInterval = Mathf.Max(1, Settings.ActiveSceneInterval.Value);
        governor.VisibleStep = Settings.VisibleStep.Value;
        governor.ActionRate = Settings.ActionRate.Value;
        if (!Settings.LogStatistics.Value) return;
        Log.LogInfo($"scene drawn {SceneCache.Rendered - lastRendered}, cached {SceneCache.Reused - lastReused}, " +
                    $"change {governor.ChangeRate:F3}/s, interval {governor.Interval}, frame 1/{OnDemandRendering.renderFrameInterval}");
        (lastRendered, lastReused) = (SceneCache.Rendered, SceneCache.Reused);
    }
}
