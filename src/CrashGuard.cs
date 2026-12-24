namespace HommAccelerator;

/// If the game dies while the hooks are new, the next start goes without them, so a bad game update cannot lock the player out.
internal static class CrashGuard
{
    /// False if the previous start never reached Passed.
    public static bool Begin()
    {
        var previousFinished = !Settings.StartUnfinished.Value;
        Settings.StartUnfinished.Value = previousFinished;
        return previousFinished;
    }

    public static void Passed() => Settings.StartUnfinished.Value = false;
}
