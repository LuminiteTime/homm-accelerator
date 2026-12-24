using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace HommAccelerator;

[BepInPlugin("luminais.homm-accelerator", "HoMM Accelerator", "1.1.0")]
public sealed class AcceleratorPlugin : BasePlugin
{
    public override void Load()
    {
        Settings.Bind(Config);
        AddComponent<StatusPanel>();
        if (!CrashGuard.Begin())
        {
            Status.Fail(Problem.PreviousStartFailed);
            Log.LogWarning("the previous start did not finish, this one goes without the accelerator");
            return;
        }
        try
        {
            SceneCache.Initialize(Log);
            RenderHooks.Install(Log);
            AcceleratorDriver.Log = Log;
            AddComponent<AcceleratorDriver>();
        }
        catch (Exception error)
        {
            CrashGuard.Passed();
            Status.Fail(Problem.UnknownGameVersion);
            Log.LogError($"not started, the game runs as usual: {error}");
        }
    }
}
