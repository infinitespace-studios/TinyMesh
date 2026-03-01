using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

using Ray = TinyMesh.Core.Math.Ray;
using Intersection = TinyMesh.Core.Math.Intersection;

namespace TinyMesh.Tests.Core;

public class RayCastingTests
{
    #region Ray-Triangle Tests

    [Fact]
    public void RayTriangle_DirectHit_ReturnsDistance()
    {
        var ray = new Ray(new Vector3(0.25f, 0.25f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out var normal);

        Assert.NotNull(t);
        Assert.True(t.Value > 0f);
        Assert.InRange(t.Value, 4.9f, 5.1f);
    }

    [Fact]
    public void RayTriangle_Miss_ReturnsNull()
    {
        var ray = new Ray(new Vector3(5f, 5f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.Null(t);
    }

    [Fact]
    public void RayTriangle_Parallel_ReturnsNull()
    {
        var ray = new Ray(new Vector3(0, 0, -5f), Vector3.UnitX);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.Null(t);
    }

    [Fact]
    public void RayTriangle_BehindRay_ReturnsNull()
    {
        // Ray points away from triangle
        var ray = new Ray(new Vector3(0.25f, 0.25f, -5f), -Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.Null(t);
    }

    [Fact]
    public void RayTriangle_HitReturnsNormal()
    {
        var ray = new Ray(new Vector3(0.1f, 0.1f, -2f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        Intersection.RayTriangle(ray, v0, v1, v2, out var normal);

        // Normal of XY-plane triangle facing -Z
        Assert.True(normal.Z != 0f, "Normal should have Z component");
    }

    #endregion

    #region Ray-Sphere Tests

    [Fact]
    public void RaySphere_DirectHit_ReturnsDistance()
    {
        var ray = new Ray(new Vector3(0, 0, -10f), Vector3.UnitZ);
        var center = Vector3.Zero;
        float radius = 1f;

        var t = Intersection.RaySphere(ray, center, radius);

        Assert.NotNull(t);
        Assert.InRange(t.Value, 8.9f, 9.1f); // Should hit at ~9
    }

    [Fact]
    public void RaySphere_Miss_ReturnsNull()
    {
        var ray = new Ray(new Vector3(5f, 5f, -10f), Vector3.UnitZ);
        var center = Vector3.Zero;
        float radius = 1f;

        var t = Intersection.RaySphere(ray, center, radius);

        Assert.Null(t);
    }

    [Fact]
    public void RaySphere_InsideSphere_ReturnsExitDistance()
    {
        var ray = new Ray(Vector3.Zero, Vector3.UnitZ);
        var center = Vector3.Zero;
        float radius = 5f;

        var t = Intersection.RaySphere(ray, center, radius);

        Assert.NotNull(t);
        Assert.InRange(t.Value, 4.9f, 5.1f);
    }

    [Fact]
    public void RaySphere_BehindRay_ReturnsNull()
    {
        var ray = new Ray(new Vector3(0, 0, 10f), Vector3.UnitZ);
        var center = Vector3.Zero;
        float radius = 1f;

        var t = Intersection.RaySphere(ray, center, radius);

        Assert.Null(t);
    }

    #endregion

    #region Ray-LineSegment Tests

    [Fact]
    public void RayLineSegment_ClosestPoint_ReturnsSmallDistance()
    {
        var ray = new Ray(new Vector3(0, 0, -5f), Vector3.UnitZ);
        var segA = new Vector3(-1, 0, 0);
        var segB = new Vector3(1, 0, 0);

        float dist = Intersection.RayLineSegmentDistance(ray, segA, segB, out float rayT, out var closestPt);

        Assert.True(dist < 0.01f, $"Expected close distance, got {dist}");
        Assert.InRange(rayT, 4.9f, 5.1f);
    }

    [Fact]
    public void RayLineSegment_FarAway_ReturnsLargeDistance()
    {
        var ray = new Ray(new Vector3(100f, 100f, -5f), Vector3.UnitZ);
        var segA = new Vector3(-1, 0, 0);
        var segB = new Vector3(1, 0, 0);

        float dist = Intersection.RayLineSegmentDistance(ray, segA, segB, out _, out _);

        Assert.True(dist > 10f, $"Expected large distance, got {dist}");
    }

    #endregion

    #region ScreenToWorldRay Basic Validation

    [Fact]
    public void ScreenToWorldRay_CenterOfScreen_DirectionPointsForward()
    {
        var view = Matrix.CreateLookAt(new Vector3(0, 0, 10), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(
            MathHelper.PiOver4, 1.0f, 0.1f, 100f);
        var viewport = new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, 800, 600);

        var ray = TinyMesh.Editor.Selection.RayCaster.ScreenToWorldRay(
            new Vector2(400, 300), view, projection, viewport);

        // Direction should have significant -Z component (pointing toward origin)
        Assert.True(ray.Direction.Z < -0.5f, $"Expected -Z direction, got {ray.Direction}");
    }

    #endregion
}
