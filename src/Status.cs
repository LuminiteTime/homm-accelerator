using System.IO;
using BepInEx;

namespace HommAccelerator;

internal enum Problem { None, UnknownGameVersion, PreviousStartFailed, Error }

/// Whether the accelerator works right now, in words the player understands.
internal static class Status
{
    private static readonly bool russian = GameIsRussian();

    public static Problem Problem { get; private set; }

    public static bool IsOn => Problem == Problem.None && Settings.Enabled.Value;

    public static void Fail(Problem problem) => Problem = problem;

    public static void Toggle()
    {
        if (Problem == Problem.None) Settings.Enabled.Value = !Settings.Enabled.Value;
    }

    public static string Text => Problem switch
    {
        Problem.UnknownGameVersion => russian ? "Ускоритель не знает эту версию игры, игра работает как обычно" : "Accelerator does not know this game version, the game runs as usual",
        Problem.PreviousStartFailed => russian ? "Ускоритель выключен: прошлый запуск игры сорвался. Перезапусти игру, чтобы включить" : "Accelerator is off: the last start failed. Restart the game to turn it on",
        Problem.Error => russian ? "Ускоритель выключился из-за ошибки. Перезапусти игру, чтобы включить" : "Accelerator stopped after an error. Restart the game to turn it on",
        _ when Settings.Enabled.Value => russian ? "Ускоритель включён" : "Accelerator on",
        _ => russian ? "Ускоритель выключен" : "Accelerator off",
    };

    /// Steam writes the chosen game language into the manifest next to the game folder.
    private static bool GameIsRussian()
    {
        var manifest = Path.Combine(Paths.GameRootPath, "..", "..", "appmanifest_3105440.acf");
        return File.Exists(manifest) && File.ReadAllText(manifest).Contains("\"russian\"");
    }
}
