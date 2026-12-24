using System.Runtime.InteropServices;

namespace HommAccelerator;

/// Player input through Win32, independent of the game's input system.
internal static class PlayerInput
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo { public uint Size; public uint Tick; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);

    private const float PointerSettleSeconds = 0.15f;

    private static uint lastTick;
    private static Point lastPoint;
    private static float lastMove = float.NegativeInfinity, lastInput = float.NegativeInfinity;

    public static bool Pressed { get; private set; }

    public static void Poll(float now)
    {
        var info = new LastInputInfo { Size = 8 };
        GetLastInputInfo(ref info);
        GetCursorPos(out var point);
        var moved = point.X != lastPoint.X || point.Y != lastPoint.Y;
        var anyInput = info.Tick != lastTick;
        if (moved) lastMove = now;
        if (moved || anyInput) lastInput = now;
        Pressed = anyInput && !moved;
        lastTick = info.Tick;
        lastPoint = point;
    }

    public static bool PointerMoves(float now) => now - lastMove < PointerSettleSeconds;
    public static float SecondsSinceInput(float now) => now - lastInput;
}
