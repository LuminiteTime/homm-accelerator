using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP.Hook;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommAccelerator;

/// Hooks on the game's render passes. The camera pass calls them in this order:
/// shadows, sky, depth, ambient occlusion, geometry, post-processing, late transparency, interface.
/// The interface pass runs the same passes for its own cameras, so nothing is skipped inside it.
internal static unsafe class RenderHooks
{
    private delegate void Pass(nint a, nint b, nint c, nint d, nint e, nint f, nint g, nint h, nint i);
    private delegate void AmbientOcclusion(nint commands, nint camera, byte flag, float scale, nint target, nint method);

    /// What the current camera pass does. SceneOnly draws a smaller scene without the interface,
    /// InterfaceOnly puts the stored scene in place and draws the interface over it.
    private enum Stage { Untouched, SceneAndInterface, SceneOnly, InterfaceOnly }

    private const int FramesToTrust = 60;

    // Field offsets in Hex.Render.CameraData.
    private static int renderToTexture, mainCameraTag, isRenderingToTexture, isMapCamera, pixelRect;

    private static readonly List<object> alive = new();
    private static ManualLogSource log;
    private static int framesSurvived;
    private static Pass renderCamera, renderInterface, lateTransparency;
    private static AmbientOcclusion ambientOcclusion;
    private static Stage stage;
    private static bool insideInterface;

    private static bool SkipsScene => stage == Stage.InterfaceOnly && !insideInterface;

    public static void Install(ManualLogSource logger)
    {
        log = logger;
        var map = new RenderMap();
        log.LogInfo($"render passes: {map.Describe()}");
        renderToTexture = RenderMap.CameraDataOffset("RenderToTexture");
        mainCameraTag = RenderMap.CameraDataOffset("MainCameraTag");
        isRenderingToTexture = RenderMap.CameraDataOffset("IsRenderingToTexture");
        isMapCamera = RenderMap.CameraDataOffset("IsMapCamera");
        pixelRect = RenderMap.CameraDataOffset("PixelRect");

        renderCamera = Hook<Pass>(map.RenderCamera, OnRenderCamera);
        renderInterface = Hook<Pass>(map.Interface, OnRenderInterface);
        lateTransparency = Hook<Pass>(map.LateTransparency, OnLateTransparency);
        ambientOcclusion = Hook<AmbientOcclusion>(map.AmbientOcclusion, OnAmbientOcclusion);
        foreach (var pass in new[] { map.Shadows, map.Sky, map.DepthPrepass, map.Geometry, map.PostProcessing }) SkipOnReuse(pass);
    }

    private static void OnRenderCamera(nint self, nint context, nint commands, nint camera, nint data, nint method, nint g, nint h, nint i)
    {
        void Run(Stage next)
        {
            stage = next;
            renderCamera(self, context, commands, camera, data, method, g, h, i);
            stage = Stage.Untouched;
        }

        switch (ChoosePlan(camera, (byte*)data))
        {
            case null: Run(Stage.Untouched); break;
            case SceneCache.Plan.RenderFull: Run(Stage.SceneAndInterface); break;
            case SceneCache.Plan.Reuse:
                // Without the pause a light frame catches up with the heavy one: 8 and 25 ms on screen instead of an even 16.7.
                Thread.Sleep(Math.Clamp(Settings.LightFrameDelay.Value, 0, 12));
                Run(Stage.InterfaceOnly);
                break;
            case SceneCache.Plan.RenderReduced:
                RenderReduced(new Camera(camera), (Rect*)((byte*)data + pixelRect), () => Run(Stage.SceneOnly));
                Run(Stage.InterfaceOnly);
                break;
        }
    }

    /// The game sizes all its textures by the camera, so a smaller camera target is enough.
    private static void RenderReduced(Camera camera, Rect* cameraRect, Action render)
    {
        var target = SceneCache.ReducedTarget;
        var (originalRect, originalViewport) = (*cameraRect, camera.rect);
        camera.targetTexture = target;
        camera.rect = new Rect(0, 0, 1, 1);  // the game letterboxes the screen, a texture needs no bars
        *cameraRect = new Rect(0, 0, target.width, target.height);
        render();
        *cameraRect = originalRect;
        camera.rect = originalViewport;
        camera.targetTexture = null;
    }

    private static SceneCache.Plan? ChoosePlan(nint camera, byte* data)
    {
        if (!Status.IsOn || !IsMainScene(data)) return null;
        if (++framesSurvived == FramesToTrust) CrashGuard.Passed();
        try
        {
            return SceneCache.BeginFrame(new Camera(camera), data[isMapCamera] != 0);
        }
        catch (Exception error)
        {
            Disable(error);
            return null;
        }
    }

    private static bool IsMainScene(byte* data) =>
        (data[isMapCamera] != 0 || data[mainCameraTag] != 0) && data[renderToTexture] == 0 && data[isRenderingToTexture] == 0;

    private static void OnRenderInterface(nint a, nint b, nint c, nint d, nint e, nint f, nint g, nint h, nint i)
    {
        if (stage == Stage.SceneOnly) return;
        insideInterface = true;
        renderInterface(a, b, c, d, e, f, g, h, i);
        insideInterface = false;
    }

    /// The last scene pass before the interface: here the picture is stored or put in place.
    private static void OnLateTransparency(nint self, nint context, nint commands, nint camera, nint data, nint culling, nint method, nint h, nint i)
    {
        if (!SkipsScene) lateTransparency(self, context, commands, camera, data, culling, method, h, i);
        if (stage == Stage.Untouched || insideInterface) return;
        try
        {
            if (stage == Stage.InterfaceOnly) SceneCache.Restore(new CommandBuffer(commands));
            else SceneCache.Store(new CommandBuffer(commands), camera, isReduced: stage == Stage.SceneOnly);
        }
        catch (Exception error)
        {
            Disable(error);
        }
    }

    private static void OnAmbientOcclusion(nint commands, nint camera, byte flag, float scale, nint target, nint method)
    {
        if (!SkipsScene) ambientOcclusion(commands, camera, flag, scale, target, method);
    }

    private static void SkipOnReuse(nint code)
    {
        Pass original = null;
        original = Hook<Pass>(code, (a, b, c, d, e, f, g, h, i) =>
        {
            if (!SkipsScene) original(a, b, c, d, e, f, g, h, i);
        });
    }

    private static T Hook<T>(nint code, T gate) where T : Delegate
    {
        var detour = INativeDetour.CreateAndApply(code, gate, out T original);
        alive.Add(detour);
        alive.Add(gate);
        return original;
    }

    private static void Disable(Exception error)
    {
        Status.Fail(Problem.Error);
        log.LogError($"switched off after an error: {error}");
    }
}
