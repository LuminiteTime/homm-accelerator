using System;

namespace HommAccelerator;

/// The projective transform of the screen that carries the image of a horizontal plane y = const from the old camera
/// position to the new one. Independent of Unity, covered by tests.
///
/// A plane point (X, y0, Z) lands on the screen as P·(X, Z, 1), where P is 3×3, made of view-projection columns.
/// So old screen → new screen is H = P_new · P_old⁻¹.
public static class PlaneHomography
{
    /// Row-major 4×4 matrices. Returns a row-major 3×3 one, or null if the plane is seen edge-on.
    public static double[] Between(double[] oldViewProjection, double[] newViewProjection, double planeY)
    {
        var inverse = Invert(ScreenFromPlane(oldViewProjection, planeY));
        return inverse == null ? null : Multiply(ScreenFromPlane(newViewProjection, planeY), inverse);
    }

    private static double[] ScreenFromPlane(double[] m, double y)
    {
        var result = new double[9];
        ReadOnlySpan<int> clipRows = stackalloc int[] { 0, 1, 3 };
        for (var row = 0; row < 3; row++)
        {
            var r = clipRows[row] * 4;
            result[row * 3] = m[r];
            result[row * 3 + 1] = m[r + 2];
            result[row * 3 + 2] = m[r + 1] * y + m[r + 3];
        }
        return result;
    }

    private static double[] Multiply(double[] a, double[] b)
    {
        var result = new double[9];
        for (var i = 0; i < 9; i++)
            for (var k = 0; k < 3; k++)
                result[i] += a[i / 3 * 3 + k] * b[k * 3 + i % 3];
        return result;
    }

    private static double[] Invert(double[] m)
    {
        double a = m[4] * m[8] - m[5] * m[7], b = m[5] * m[6] - m[3] * m[8], c = m[3] * m[7] - m[4] * m[6];
        var determinant = m[0] * a + m[1] * b + m[2] * c;
        if (Math.Abs(determinant) < 1e-12) return null;
        return new[]
        {
            a / determinant, (m[2] * m[7] - m[1] * m[8]) / determinant, (m[1] * m[5] - m[2] * m[4]) / determinant,
            b / determinant, (m[0] * m[8] - m[2] * m[6]) / determinant, (m[2] * m[3] - m[0] * m[5]) / determinant,
            c / determinant, (m[1] * m[6] - m[0] * m[7]) / determinant, (m[0] * m[4] - m[1] * m[3]) / determinant,
        };
    }
}
