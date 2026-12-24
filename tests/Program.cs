using System;
using System.Linq;
using HommAccelerator;

const float Frame = 1f / 60;

Check("a static scene updates once in MaxInterval frames", CountRenders(new SceneGovernor(), 120) == 30);
Check("without a homography a moving camera draws every frame", CountRenders(new SceneGovernor(), 60, cameraMoved: true) == 60);
Check("with a homography a moving camera draws every second frame", CountRenders(new SceneGovernor { CameraInterval = 2 }, 60, cameraMoved: true) == 30);
var empty = new SceneGovernor();
empty.RequireRender();
Check("without a stored scene the frame is drawn at once", empty.ShouldRender(0, Frame, false, false));
Check("a moving mouse draws every second frame", CountRenders(new SceneGovernor(), 60, pointerMoves: true) == 30);

var boosted = new SceneGovernor();
boosted.Boost(0, 0.5f);
Check("after a click every second frame is drawn", Enumerable.Range(0, 28).Count(i => boosted.ShouldRender(i * Frame, Frame, false, false)) == 14);

var attack = new SceneGovernor();
Sustain(attack, 0.05f);
Check("an attack is drawn every frame", attack.IsAction && CountRenders(attack, 10) == 10);
Check("an attack is drawn every frame while the mouse moves too", CountRenders(attack, 10, pointerMoves: true) == 10);

var calmBattle = new SceneGovernor();
Sustain(calmBattle, 1.8f * Frame);
Check("a calm battle updates 30 times per second", !calmBattle.IsAction && CountRenders(calmBattle, 60, pointerMoves: true) == 30);
Check("an idle calm battle at 30 FPS is not thinned further", Enumerable.Range(0, 30).All(i => calmBattle.ShouldRender(i * 2 * Frame, 2 * Frame, false, false)));

var medium = new SceneGovernor();
Sustain(medium, 0.008f);
Check("the step stays under the visibility threshold", medium.ShouldRender(0, Frame, false, false) == false && medium.Interval == 2);

var calming = new SceneGovernor();
Sustain(calming, 0.05f);
var peak = calming.ChangeRate;
calming.ObserveChange(0, Frame);
Check("the fall is smooth", calming.ChangeRate > peak * 0.9f);
for (var i = 0; i < 180; i++) calming.ObserveChange(0, Frame);
Check("the maximum returns after calm", !calming.ShouldRender(0, Frame, false, false) && calming.Interval == 4);

var hover = new SceneGovernor();
hover.ObserveChange(0.05f, Frame);
Check("a single spike is not an action", !hover.IsAction);

CheckHomography();
Console.WriteLine("all checks passed");

// A ground point carried by the homography must match the direct projection by the new camera.
static void CheckHomography()
{
    const double planeY = 1.5;
    var before = Camera(10, 20, -5, 0.9);
    var after = Camera(11.3, 19, -4.2, 0.87);
    var h = PlaneHomography.Between(before, after, planeY);
    var worst = 0.0;
    for (var x = -10; x <= 30; x += 5)
        for (var z = 5; z <= 40; z += 5)
        {
            var (u, v) = Project(before, x, planeY, z);
            var w = h[6] * u + h[7] * v + h[8];
            var (expectedU, expectedV) = Project(after, x, planeY, z);
            worst = Math.Max(worst, Math.Abs((h[0] * u + h[1] * v + h[2]) / w - expectedU));
            worst = Math.Max(worst, Math.Abs((h[3] * u + h[4] * v + h[5]) / w - expectedV));
        }
    Check($"the homography is exact on the plane (error {worst:E1})", worst < 1e-9);
    Check("a still camera gives the identity", Math.Abs(PlaneHomography.Between(before, before, 0)[1]) < 1e-9);
}

// A camera at (x, y, z) pitched down by pitch radians: row-major projection × view matrix.
static double[] Camera(double x, double y, double z, double pitch)
{
    double c = Math.Cos(pitch), s = Math.Sin(pitch), f = 1.7;
    double[][] view = { new[] { 1, 0, 0, -x }, new[] { 0, c, s, -(c * y + s * z) }, new[] { 0, -s, c, s * y - c * z } };
    return view[0].Select(v => v * f).Concat(view[1].Select(v => v * f)).Concat(view[2]).Concat(view[2]).ToArray();
}

static (double, double) Project(double[] m, double x, double y, double z)
{
    double Row(int r) => m[r * 4] * x + m[r * 4 + 1] * y + m[r * 4 + 2] * z + m[r * 4 + 3];
    return (Row(0) / Row(3), Row(1) / Row(3));
}

static void Sustain(SceneGovernor governor, float step)
{
    governor.ObserveChange(step, Frame);
    governor.ObserveChange(step, Frame);
}

static int CountRenders(SceneGovernor governor, int frames, bool cameraMoved = false, bool pointerMoves = false) =>
    Enumerable.Range(0, frames).Count(i => governor.ShouldRender(i * Frame, Frame, cameraMoved, pointerMoves));

static void Check(string name, bool passed)
{
    Console.WriteLine($"{(passed ? "ok  " : "FAIL")} {name}");
    if (!passed) Environment.Exit(1);
}
