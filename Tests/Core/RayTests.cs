using Microsoft.Xna.Framework;

using Ray = TinyMesh.Core.Math.Ray;
using RaycastHit = TinyMesh.Core.Math.RaycastHit;
using Intersection = TinyMesh.Core.Math.Intersection;

namespace TinyMesh.Tests.Core;

public class RayTests
{
    private const float Tolerance = 1e-5f;

    #region Ray Constructor Tests

    [Fact]
    public void Ray_Constructor_SetsOriginAndDirection()
    {
        var origin = new Vector3(1f, 2f, 3f);
        var direction = new Vector3(0f, 0f, 1f);

        var ray = new Ray(origin, direction);

        Assert.Equal(origin, ray.Origin);
        Assert.Equal(Vector3.Normalize(direction), ray.Direction);
    }

    [Fact]
    public void Ray_Direction_IsNormalized()
    {
        var ray = new Ray(Vector3.Zero, new Vector3(3f, 4f, 0f));

        float length = ray.Direction.Length();

        Assert.InRange(length, 1f - Tolerance, 1f + Tolerance);
    }

    [Fact]
    public void Ray_Direction_IsNormalized_ForArbitraryVector()
    {
        var ray = new Ray(Vector3.Zero, new Vector3(7f, -3f, 12f));

        float length = ray.Direction.Length();

        Assert.InRange(length, 1f - Tolerance, 1f + Tolerance);
    }

    [Fact]
    public void Ray_Constructor_PreservesDirectionOrientation()
    {
        var direction = new Vector3(1f, 1f, 1f);
        var ray = new Ray(Vector3.Zero, direction);

        var expected = Vector3.Normalize(direction);
        Assert.InRange(ray.Direction.X - expected.X, -Tolerance, Tolerance);
        Assert.InRange(ray.Direction.Y - expected.Y, -Tolerance, Tolerance);
        Assert.InRange(ray.Direction.Z - expected.Z, -Tolerance, Tolerance);
    }

    #endregion

    #region Ray GetPoint Tests

    [Fact]
    public void Ray_GetPoint_AtZero_ReturnsOrigin()
    {
        var origin = new Vector3(1f, 2f, 3f);
        var ray = new Ray(origin, Vector3.UnitZ);

        var point = ray.GetPoint(0f);

        Assert.Equal(origin, point);
    }

    [Fact]
    public void Ray_GetPoint_ReturnsCorrectPosition()
    {
        var ray = new Ray(Vector3.Zero, Vector3.UnitX);

        var point = ray.GetPoint(5f);

        Assert.InRange(point.X, 5f - Tolerance, 5f + Tolerance);
        Assert.InRange(point.Y, -Tolerance, Tolerance);
        Assert.InRange(point.Z, -Tolerance, Tolerance);
    }

    [Fact]
    public void Ray_GetPoint_NegativeDistance_ReturnsPointBehind()
    {
        var ray = new Ray(Vector3.Zero, Vector3.UnitZ);

        var point = ray.GetPoint(-3f);

        Assert.InRange(point.Z, -3f - Tolerance, -3f + Tolerance);
    }

    [Fact]
    public void Ray_GetPoint_WithOffset_ReturnsCorrectPosition()
    {
        var origin = new Vector3(1f, 2f, 3f);
        var ray = new Ray(origin, Vector3.UnitY);

        var point = ray.GetPoint(10f);

        Assert.InRange(point.X, 1f - Tolerance, 1f + Tolerance);
        Assert.InRange(point.Y, 12f - Tolerance, 12f + Tolerance);
        Assert.InRange(point.Z, 3f - Tolerance, 3f + Tolerance);
    }

    #endregion

    #region RaycastHit Tests

    [Fact]
    public void RaycastHit_Constructor_StoresHitData()
    {
        var point = new Vector3(1f, 2f, 3f);
        var normal = Vector3.UnitY;
        float distance = 5f;

        var hit = new RaycastHit(distance, point, normal);

        Assert.Equal(distance, hit.Distance);
        Assert.Equal(point, hit.Point);
        Assert.Equal(normal, hit.Normal);
    }

    [Fact]
    public void RaycastHit_Constructor_DefaultsIndicesNegativeOne()
    {
        var hit = new RaycastHit(1f, Vector3.Zero, Vector3.UnitZ);

        Assert.Equal(-1, hit.FaceIndex);
        Assert.Equal(-1, hit.VertexIndex);
        Assert.Equal(-1, hit.EdgeIndex);
    }

    [Fact]
    public void RaycastHit_Fields_AreWritable()
    {
        var hit = new RaycastHit(0f, Vector3.Zero, Vector3.Zero);

        hit.FaceIndex = 42;
        hit.VertexIndex = 7;
        hit.EdgeIndex = 13;
        hit.Distance = 3.5f;
        hit.Point = new Vector3(1f, 2f, 3f);
        hit.Normal = Vector3.UnitX;

        Assert.Equal(42, hit.FaceIndex);
        Assert.Equal(7, hit.VertexIndex);
        Assert.Equal(13, hit.EdgeIndex);
        Assert.Equal(3.5f, hit.Distance);
        Assert.Equal(new Vector3(1f, 2f, 3f), hit.Point);
        Assert.Equal(Vector3.UnitX, hit.Normal);
    }

    #endregion

    #region IntersectsAABB Tests

    [Fact]
    public void Ray_IntersectsAABB_DirectHit_ReturnsTrue()
    {
        var ray = new Ray(new Vector3(0f, 0f, -5f), Vector3.UnitZ);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.True(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_Miss_ReturnsFalse()
    {
        var ray = new Ray(new Vector3(10f, 10f, -5f), Vector3.UnitZ);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.False(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_OriginInsideBox_ReturnsTrue()
    {
        var ray = new Ray(Vector3.Zero, Vector3.UnitX);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.True(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_BoxBehindRay_ReturnsFalse()
    {
        var ray = new Ray(new Vector3(0f, 0f, 5f), Vector3.UnitZ);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.False(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_ParallelToFace_OriginOutside_ReturnsFalse()
    {
        // Ray parallel to X-axis, but origin outside AABB in Y
        var ray = new Ray(new Vector3(-5f, 5f, 0f), Vector3.UnitX);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.False(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_ParallelToFace_OriginInside_ReturnsTrue()
    {
        // Ray parallel to X-axis, origin within AABB Y/Z range
        var ray = new Ray(new Vector3(-5f, 0f, 0f), Vector3.UnitX);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.True(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_DiagonalHit_ReturnsTrue()
    {
        var ray = new Ray(new Vector3(-5f, -5f, -5f), Vector3.Normalize(new Vector3(1f, 1f, 1f)));
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.True(ray.IntersectsAABB(min, max));
    }

    [Fact]
    public void Ray_IntersectsAABB_GrazingEdge_ReturnsFalse()
    {
        // Ray just barely misses the box corner
        var ray = new Ray(new Vector3(1.01f, 1.01f, -5f), Vector3.UnitZ);
        var min = new Vector3(-1f, -1f, -1f);
        var max = new Vector3(1f, 1f, 1f);

        Assert.False(ray.IntersectsAABB(min, max));
    }

    #endregion

    #region Ray-Triangle Integration Tests

    [Fact]
    public void Ray_IntersectsTriangle_DirectHit()
    {
        var ray = new Ray(new Vector3(0.25f, 0.25f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out var normal);

        Assert.NotNull(t);
        Assert.InRange(t.Value, 4.9f, 5.1f);

        var hitPoint = ray.GetPoint(t.Value);
        Assert.InRange(hitPoint.Z, -Tolerance, Tolerance);
    }

    [Fact]
    public void Ray_MissesTriangle()
    {
        var ray = new Ray(new Vector3(5f, 5f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.Null(t);
    }

    [Fact]
    public void Ray_ParallelToTriangle()
    {
        var ray = new Ray(new Vector3(0, 0, -5f), Vector3.UnitX);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.Null(t);
    }

    [Fact]
    public void Ray_IntersectsAtEdge()
    {
        // Point on edge v0-v1 at (0.5, 0, 0)
        var ray = new Ray(new Vector3(0.5f, 0f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        Assert.NotNull(t);
        Assert.InRange(t.Value, 4.9f, 5.1f);
    }

    [Fact]
    public void Ray_IntersectsAtVertex()
    {
        var ray = new Ray(new Vector3(0f, 0f, -5f), Vector3.UnitZ);
        var v0 = new Vector3(0, 0, 0);
        var v1 = new Vector3(1, 0, 0);
        var v2 = new Vector3(0, 1, 0);

        var t = Intersection.RayTriangle(ray, v0, v1, v2, out _);

        // Vertex hit may or may not register depending on implementation
        // Möller–Trumbore considers u=0, v=0 as valid (inside boundary)
        Assert.NotNull(t);
    }

    #endregion
}
