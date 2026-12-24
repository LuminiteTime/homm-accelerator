using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommAccelerator;

/// Measures how much consecutive scene renders differ: mean luminance of screen tiles, then the mean over the tiles
/// that changed most. Averaging hides swaying leaves but not moving armies.
/// The small copy is read back from the GPU asynchronously, so no frame waits for it.
internal sealed unsafe class ChangeMeter
{
    private const int MipLevel = 4, BytesPerPixel = 4, StrongestTiles = 6;

    private readonly RenderTexture reduced;
    private readonly float[] previous;
    private readonly float[] strongest = new float[StrongestTiles];
    private AsyncGPUReadbackRequest request;
    private bool pending, stale, recorded, hasPrevious;
    private float recordedAt, requestedAt, previousAt;

    public ChangeMeter(int sceneWidth, int sceneHeight)
    {
        int width = sceneWidth / 2, height = sceneHeight / 2;
        previous = new float[(width >> MipLevel) * (height >> MipLevel)];
        reduced = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
        };
        reduced.Create();
    }

    /// The commands run later, so this requests the picture of the previous record with its own time.
    public void Record(CommandBuffer commands, RenderTargetIdentifier scene, float now)
    {
        if (!pending && recorded)
        {
            request = AsyncGPUReadback.Request(reduced, MipLevel, null);
            (pending, stale, requestedAt) = (true, false, recordedAt);
        }
        commands.Blit(scene, new RenderTargetIdentifier(reduced));
        commands.GenerateMips(reduced);
        (recorded, recordedAt) = (true, now);
    }

    public void Collect(SceneGovernor governor)
    {
        if (!pending || !request.done) return;
        pending = false;
        if (stale || request.hasError) return;
        var step = CompareWithPrevious((byte*)request.GetDataRaw(0));
        if (hasPrevious) governor.ObserveChange(step, requestedAt - previousAt);
        hasPrevious = true;
        previousAt = requestedAt;
    }

    /// The camera moved: old pictures cannot be compared with new ones.
    public void Reset() => (recorded, hasPrevious, stale) = (false, false, true);

    public void Release() => reduced.Release();

    private float CompareWithPrevious(byte* pixels)
    {
        Array.Clear(strongest, 0, StrongestTiles);
        for (var i = 0; i < previous.Length; i++)
        {
            var p = pixels + i * BytesPerPixel;
            var luminance = (0.2126f * p[0] + 0.7152f * p[1] + 0.0722f * p[2]) / 255f;
            KeepStrongest(MathF.Abs(luminance - previous[i]));
            previous[i] = luminance;
        }
        var sum = 0f;
        foreach (var value in strongest) sum += value;
        return sum / StrongestTiles;
    }

    private void KeepStrongest(float difference)
    {
        if (difference <= strongest[0]) return;
        var slot = 0;
        for (; slot + 1 < StrongestTiles && strongest[slot + 1] < difference; slot++) strongest[slot] = strongest[slot + 1];
        strongest[slot] = difference;
    }
}
