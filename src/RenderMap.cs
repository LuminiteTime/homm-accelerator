using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;

namespace HommAccelerator;

/// Finds the game's render passes without knowing their names, which are scrambled differently in every build.
///
/// The obfuscator keeps parameter types and Unity overrides, and adds decoy copies with the same signatures.
/// Nothing calls the decoys, so the real passes are the ones reachable from RenderPipeline.Render, and passes that
/// share a signature are told apart by the order in which the camera pass calls them.
/// Any mismatch throws: an exact signature is what makes a native hook safe.
internal sealed unsafe class RenderMap
{
    private const string Context = "ScriptableRenderContext", Commands = "CommandBuffer", Camera = "Camera", Flag = "Boolean",
        Data = "CameraData&", Culling = "CullingResults&";

    private readonly Dictionary<nint, List<MethodInfo>> passes = new();

    public readonly nint RenderCamera, Shadows, DepthPrepass, Sky, AmbientOcclusion, Geometry, PostProcessing, LateTransparency, Interface;

    public RenderMap()
    {
        var types = LoadTypes();
        foreach (var method in types.SelectMany(DeclaredMethods).Where(DrawsSomething)) Add(method);

        var entries = types.Where(t => t.BaseType?.FullName == "UnityEngine.Rendering.RenderPipeline")
            .SelectMany(DeclaredMethods).Where(m => m.Name == "Render").Select(NativeCode);
        RenderCamera = Single("camera", Reachable(entries), Context, Commands, Camera, Data);

        var calls = CallsFrom(RenderCamera).ToList();
        Shadows = Single("shadows", calls, Flag, Context, Commands, "Int32", Data, Culling, "ShadowsSettings");
        AmbientOcclusion = Single("ambient occlusion", calls, Commands, Camera, Flag, "Single", "RenderTargetIdentifier");
        PostProcessing = Single("post-processing", calls, Commands, Camera, "PostProcessLayer", "RenderTargetIdentifier", Flag);
        Interface = Single("interface", calls, Context, Commands, Camera);
        Sky = Ordered("sky", 2, calls, Context, Commands, Camera, Culling)[1];
        var drawing = Ordered("geometry", 3, calls, Context, Commands, Camera, Data, Culling);
        (DepthPrepass, Geometry, LateTransparency) = (drawing[0], drawing[1], drawing[2]);
    }

    /// Offset of a CameraData field inside the native struct. Field names are not scrambled.
    public static int CameraDataOffset(string field)
    {
        const int boxedHeaderSize = 0x10;
        var type = LoadTypes().Single(t => t.FullName == "Hex.Render.CameraData");
        var info = type.GetField($"NativeFieldInfoPtr_{field}", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new MissingFieldException("CameraData", field);
        return (int)IL2CPP.il2cpp_field_get_offset((IntPtr)info.GetValue(null)) - boxedHeaderSize;
    }

    /// Scrambled names of the found passes, for the log.
    public string Describe() => string.Join(", ", new[] { RenderCamera, Shadows, Sky, DepthPrepass, AmbientOcclusion, Geometry, PostProcessing, LateTransparency, Interface }
        .Select(code => $"{passes[code][0].DeclaringType?.Name}.{passes[code][0].Name}"));

    private static Type[] cachedTypes;

    private static Type[] LoadTypes()
    {
        if (cachedTypes != null) return cachedTypes;
        try { return cachedTypes = Assembly.Load("Hex").GetTypes(); }
        catch (ReflectionTypeLoadException partial) { return cachedTypes = partial.Types.Where(t => t != null).ToArray(); }
    }

    private static IEnumerable<MethodInfo> DeclaredMethods(Type type) => type.GetMethods(
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

    private static bool DrawsSomething(MethodInfo method) =>
        method.GetParameters().Any(p => p.ParameterType.Name is Context or Commands);

    private void Add(MethodInfo method)
    {
        var code = NativeCode(method);
        if (code == 0) return;
        if (!passes.TryGetValue(code, out var sameCode)) passes[code] = sameCode = new List<MethodInfo>();
        sameCode.Add(method);
    }

    private static nint NativeCode(MethodInfo method)
    {
        var field = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method);
        var methodInfo = field == null ? 0 : (nint)(IntPtr)field.GetValue(null);
        return methodInfo == 0 ? 0 : *(nint*)methodInfo;
    }

    private HashSet<nint> Reachable(IEnumerable<nint> entries)
    {
        var found = new HashSet<nint>();
        var queue = new Queue<nint>(entries);
        while (queue.Count > 0)
            foreach (var target in CallsFrom(queue.Dequeue()))
                if (found.Add(target)) queue.Enqueue(target);
        return found;
    }

    private nint Single(string role, IEnumerable<nint> calls, params string[] signature) => Ordered(role, 1, calls, signature)[0];

    private List<nint> Ordered(string role, int count, IEnumerable<nint> calls, params string[] signature)
    {
        var found = calls.Where(code => passes[code].Any(m => HasSignature(m, signature))).Distinct().ToList();
        return found.Count == count ? found : throw new NotSupportedException($"{role}: expected {count} passes, found {found.Count}");
    }

    private static bool HasSignature(MethodInfo method, string[] signature) =>
        method.ReturnType == typeof(void) && method.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(signature);

    /// Direct calls to known passes in code order: E8 (call) or E9 (tail call) with a 32-bit relative target.
    private IEnumerable<nint> CallsFrom(nint code)
    {
        const int instructionSize = 5;
        var end = FunctionEnd(code);
        for (var at = code; at + instructionSize <= end; at++)
        {
            var target = CallTarget(at);
            if (target != code && passes.ContainsKey(target)) yield return target;
        }
    }

    private static nint CallTarget(nint at) => *(byte*)at is 0xE8 or 0xE9 ? at + 5 + *(int*)(at + 1) : 0;

    /// Windows keeps the bounds of every function for exception handling; long functions are split into chained parts.
    private static nint FunctionEnd(nint code)
    {
        const int chainedFlag = 0x4 << 3;
        var end = code;
        for (var part = RtlLookupFunctionEntry(code, out var image, 0); part != null; part = RtlLookupFunctionEntry(end, out image, 0))
        {
            if (end != code && (*(byte*)(image + (nint)part->UnwindInfo) & chainedFlag) == 0) break;
            end = image + (nint)part->End;
        }
        return end;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RuntimeFunction { public uint Begin, End, UnwindInfo; }

    [DllImport("kernel32.dll")]
    private static extern RuntimeFunction* RtlLookupFunctionEntry(nint address, out nint imageBase, nint historyTable);
}
