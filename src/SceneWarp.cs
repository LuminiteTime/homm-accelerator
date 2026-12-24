using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommAccelerator;

/// Draws the stored scene the way the moved camera would see it.
internal sealed class SceneWarp
{
    private readonly Material material;
    private readonly Mesh quad;

    public SceneWarp()
    {
        var shader = Shader.Find("Hidden/BlitCopy") ?? throw new InvalidOperationException("the game has no Hidden/BlitCopy shader");
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        quad = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        quad.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
    }

    /// Leaves the target as it is when the transform cannot be built.
    public void Record(CommandBuffer commands, Texture scene, RenderTargetIdentifier target, Matrix4x4 oldViewProjection, Matrix4x4 newViewProjection, float planeY)
    {
        var h = PlaneHomography.Between(ToArray(oldViewProjection), ToArray(newViewProjection), planeY);
        if (h == null) return;
        material.mainTexture = scene;
        commands.SetRenderTarget(target);
        commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
        commands.DrawMesh(quad, Embed(h), material, 0, 0);
    }

    /// The 3×3 matrix over (x, y, w) inside a 4×4 one. The GPU divides by w itself, so every pixel is exact.
    private static Matrix4x4 Embed(double[] h)
    {
        var m = Matrix4x4.zero;
        m.m00 = (float)h[0]; m.m01 = (float)h[1]; m.m03 = (float)h[2];
        m.m10 = (float)h[3]; m.m11 = (float)h[4]; m.m13 = (float)h[5];
        m.m30 = (float)h[6]; m.m31 = (float)h[7]; m.m33 = (float)h[8];
        return m;
    }

    private static double[] ToArray(Matrix4x4 m)
    {
        var result = new double[16];
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
                result[row * 4 + column] = m[row, column];
        return result;
    }
}
