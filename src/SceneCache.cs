using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommAccelerator;

/// Keeps the last drawn 3D scene without the interface and decides how to get the scene for the next frame:
/// draw it in full size, draw it smaller while the camera moves, or take the stored one.
internal static class SceneCache
{
    public enum Plan { RenderFull, RenderReduced, Reuse }

    private static ManualLogSource log;
    private static SceneTexture full, reduced, latest;
    private static ChangeMeter meter;
    private static SceneWarp warp;

    private static nint cachedCamera;
    private static Matrix4x4 cachedView, cachedProjection;
    private static Matrix4x4 view, projection;

    public static readonly SceneGovernor Governor = new();
    private static bool cameraMoved;

    /// The map scrolls. The game also does this by itself to show enemy turns.
    public static bool MapScrolls { get; private set; }
    public static int Rendered { get; private set; }
    public static int Reused { get; private set; }

    /// Replaces the screen as the camera target while the scene is drawn smaller.
    public static RenderTexture ReducedTarget => reduced.Target;

    public static void Initialize(ManualLogSource logger) => log = logger;

    /// flatGround: the camera looks at the flat map, so a homography describes how the picture moves.
    public static Plan BeginFrame(Camera camera, bool flatGround)
    {
        warp ??= new SceneWarp();
        EnsureTextures(camera);
        var cacheUsable = latest != null && cachedCamera == camera.Pointer;
        if (!cacheUsable) Governor.RequireRender();
        meter.Collect(Governor);

        view = camera.worldToCameraMatrix;
        projection = camera.nonJitteredProjectionMatrix;
        cameraMoved = !cacheUsable || !Close(view, cachedView) || !Close(projection, cachedProjection);
        MapScrolls = flatGround && cameraMoved;

        var now = Time.unscaledTime;
        Governor.CameraInterval = flatGround ? Mathf.Max(1, Settings.CameraSceneInterval.Value) : 1;
        var frameSeconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f) * Mathf.Max(1, OnDemandRendering.renderFrameInterval);
        if (!Governor.ShouldRender(now, frameSeconds, cameraMoved, PlayerInput.PointerMoves(now)))
        {
            Reused++;
            return Plan.Reuse;
        }
        Rendered++;
        var reduce = cameraMoved && cacheUsable && Settings.MovingScale.Value < 1;
        return reduce ? Plan.RenderReduced : Plan.RenderFull;
    }

    public static void Store(CommandBuffer commands, nint camera, bool isReduced)
    {
        latest = isReduced ? reduced : full;
        commands.CopyTexture(SceneColor, new RenderTargetIdentifier(latest.Color));
        if (cameraMoved) meter.Reset();
        meter.Record(commands, new RenderTargetIdentifier(latest.Color), Time.unscaledTime);
        (cachedCamera, cachedView, cachedProjection) = (camera, view, projection);
    }

    public static void Restore(CommandBuffer commands)
    {
        // The plain copy goes under the warped picture too: it covers a narrow strip at the screen edge.
        if (latest == full) commands.CopyTexture(new RenderTargetIdentifier(full.Color), SceneColor);
        else commands.Blit(new RenderTargetIdentifier(latest.Color), SceneColor);
        if (Close(view, cachedView) && Close(projection, cachedProjection)) return;
        warp.Record(commands, latest.Color, SceneColor, cachedProjection * cachedView, projection * view, Settings.GroundHeight.Value);
        commands.SetViewProjectionMatrices(view, projection);
    }

    /// The game's temporary texture that collects the scene colour.
    private static readonly int sceneColorId = Shader.PropertyToID("_ColorBuffer");
    private static RenderTargetIdentifier SceneColor => new(sceneColorId);

    private static void EnsureTextures(Camera camera)
    {
        int width = camera.pixelWidth, height = camera.pixelHeight;
        var scale = Mathf.Clamp(Settings.MovingScale.Value, 0.4f, 1);
        int reducedWidth = Mathf.RoundToInt(width * scale), reducedHeight = Mathf.RoundToInt(height * scale);
        if (full != null && full.Matches(width, height) && reduced.Matches(reducedWidth, reducedHeight)) return;
        full?.Release();
        reduced?.Release();
        meter?.Release();
        full = new SceneTexture(width, height);
        reduced = new SceneTexture(reducedWidth, reducedHeight);
        meter = new ChangeMeter(width, height);
        latest = null;
        log.LogInfo($"scene {width}x{height}, moving {reducedWidth}x{reducedHeight}, camera {camera.name}");
    }

    private static bool Close(Matrix4x4 a, Matrix4x4 b)
    {
        const float tolerance = 1e-4f;
        for (var i = 0; i < 16; i++)
            if (Mathf.Abs(a[i] - b[i]) > tolerance) return false;
        return true;
    }

    private sealed class SceneTexture
    {
        private RenderTexture target;

        public SceneTexture(int width, int height) => Color = Create(width, height, RenderTextureFormat.DefaultHDR);

        public RenderTexture Color { get; }

        /// Only its size matters, so the format is the cheapest one.
        public RenderTexture Target => target ??= Create(Color.width, Color.height, RenderTextureFormat.R8);

        public bool Matches(int width, int height) => Color.width == width && Color.height == height && Color.IsCreated();

        public void Release()
        {
            Color.Release();
            if (target != null) target.Release();
        }

        private static RenderTexture Create(int width, int height, RenderTextureFormat format)
        {
            var texture = new RenderTexture(width, height, 0, format) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.Create();
            return texture;
        }
    }
}
