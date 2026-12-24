using BepInEx.Configuration;

namespace HommAccelerator;

/// Fine tuning in BepInEx/config/luminais.homm-accelerator.cfg, reread while the game runs. Players do not need it.
internal static class Settings
{
    private static ConfigFile file;

    public static ConfigEntry<bool> Enabled, LogStatistics, StartUnfinished;
    public static ConfigEntry<int> MaxSceneInterval, ActiveSceneInterval, CameraSceneInterval, IdleFrameInterval, LightFrameDelay;
    public static ConfigEntry<float> VisibleStep, ActionRate, GroundHeight, MovingScale, IdleAfterSeconds;

    public static void Bind(ConfigFile config)
    {
        file = config;
        Enabled = config.Bind("General", "Enabled", true, "The same switch as F8 in the game");
        LogStatistics = config.Bind("General", "LogStatistics", false, "Log the governor's state every second");
        StartUnfinished = config.Bind("General", "StartUnfinished", false, "Set by the plugin while the game starts");
        MaxSceneInterval = config.Bind("Scene", "MaxInterval", 4, "Redraw 3D at least once in so many frames when all is calm");
        ActiveSceneInterval = config.Bind("Scene", "ActiveInterval", 2, "The same while the player moves the mouse or clicks");
        CameraSceneInterval = config.Bind("Scene", "ScrollInterval", 2, "The same while the map scrolls; a homography fills the frames between");
        GroundHeight = config.Bind("Scene", "GroundHeight", 1f, "Height of the map plane for the homography");
        VisibleStep = config.Bind("Scene", "VisibleStep", 0.02f, "Allowed luminance jump between updates, 0 to 1");
        ActionRate = config.Bind("Scene", "ActionRate", 2.5f, "Rate of change that makes every frame redrawn: a calm battle has 0.8-2, attacks 3-11");
        MovingScale = config.Bind("Scene", "MovingScale", 0.7f, "3D size while the camera moves; full size at rest, the interface is always full");
        LightFrameDelay = config.Bind("Scene", "LightFrameDelay", 10, "Milliseconds that place cached frames evenly between drawn ones");
        IdleFrameInterval = config.Bind("Idle", "FrameInterval", 2, "Draw one whole frame in so many when the player does nothing");
        IdleAfterSeconds = config.Bind("Idle", "AfterSeconds", 1.5f, "Seconds without input that count as idle");
    }

    public static void Reload() => file.Reload();
}
