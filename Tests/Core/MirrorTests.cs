using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class MirrorTests
{
    /// <summary>
    /// Creates a simple quad mesh with all vertices at X > 0, suitable for X-axis mirror tests.
    /// </summary>
    private static HalfEdgeMesh CreatePositiveXQuad()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0.5f, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1.0f, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1.0f, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0.5f, 1, 0));
        mesh.AddFace(v0, v1, v2, v3);
        return mesh;
    }

    /// <summary>
    /// Creates a quad mesh with two vertices sitting on the X=0 seam plane.
    /// </summary>
    private static HalfEdgeMesh CreateQuadOnSeam()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));   // on seam
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));   // on seam
        mesh.AddFace(v0, v1, v2, v3);
        return mesh;
    }

    /// <summary>
    /// Creates a triangle mesh where one vertex crosses the mirror plane (X &lt; 0).
    /// </summary>
    private static HalfEdgeMesh CreateMeshCrossingPlane()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(-0.5f, 0, 0)); // crosses X=0 plane
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        mesh.AddFace(v0, v1, v2);
        return mesh;
    }

    [Fact]
    public void ApplyMirror_XAxis_DoublesFaceCount()
    {
        var mesh = CreatePositiveXQuad();
        int originalFaceCount = mesh.Faces.Count;

        MeshOperations.ApplyMirror(mesh, 0);

        Assert.Equal(originalFaceCount * 2, mesh.Faces.Count);
    }

    [Fact]
    public void ApplyMirror_XAxis_MirroredVerticesHaveNegatedX()
    {
        var mesh = CreatePositiveXQuad();
        var originalPositions = mesh.Vertices.Select(v => v.Position).ToList();

        MeshOperations.ApplyMirror(mesh, 0);

        // For each original positive-X vertex, there should be a corresponding vertex with negated X
        foreach (var pos in originalPositions)
        {
            var expected = new Vector3(-pos.X, pos.Y, pos.Z);
            bool found = mesh.Vertices.Any(v =>
                Math.Abs(v.Position.X - expected.X) < 0.001f &&
                Math.Abs(v.Position.Y - expected.Y) < 0.001f &&
                Math.Abs(v.Position.Z - expected.Z) < 0.001f);
            Assert.True(found,
                $"Expected mirrored vertex at {expected} but none found.");
        }
    }

    [Fact]
    public void ApplyMirror_WeldsSeamVertices()
    {
        var mesh = CreateQuadOnSeam();
        // Two vertices sit on X=0 — they should NOT be duplicated after mirror
        int seamVertexCount = mesh.Vertices.Count(v => Math.Abs(v.Position.X) < 0.001f);

        MeshOperations.ApplyMirror(mesh, 0);

        // After welding, vertices at X=0 should remain the same count (not doubled)
        int postMirrorSeamCount = mesh.Vertices.Count(v => Math.Abs(v.Position.X) < 0.001f);
        Assert.Equal(seamVertexCount, postMirrorSeamCount);
        Assert.True(mesh.IsManifold(), "Mesh should remain manifold after mirror with seam welding.");
    }

    [Fact]
    public void ApplyMirror_ClipsVerticesCrossingPlane()
    {
        var mesh = CreateMeshCrossingPlane();

        MeshOperations.ApplyMirror(mesh, 0);

        // No vertex should have X < 0 on the original side after clipping
        // (the mirrored side will have X < 0, but the clipped original vertex should be at X=0)
        // We verify that the previously negative vertex was clipped to the plane
        bool anyOriginalCrossing = mesh.Vertices.Any(v => v.Position.X < -0.001f);
        // Mirrored vertices will be at negative X, so we check that
        // no vertex is at exactly -0.5 (the original un-clipped position on the wrong side)
        // Instead, verify the original negative vertex was moved to X=0 by checking
        // that we have vertices at X=0 where there were none before at that Y,Z
        var clippedVertices = mesh.Vertices.Where(v =>
            Math.Abs(v.Position.X) < 0.001f).ToList();
        Assert.NotEmpty(clippedVertices);
    }

    [Fact]
    public void ApplyMirror_YAxis_MirrorsAcrossXZPlane()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0.5f, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0.5f, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1.0f, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1.0f, 0));
        mesh.AddFace(v0, v1, v2, v3);

        MeshOperations.ApplyMirror(mesh, 1); // Y axis

        // Should have vertices with negated Y values
        bool hasNegativeY = mesh.Vertices.Any(v => v.Position.Y < -0.001f);
        Assert.True(hasNegativeY, "Mirroring on Y axis should create vertices with negative Y.");
    }

    [Fact]
    public void ApplyMirror_ZAxis_MirrorsAcrossXYPlane()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0.5f));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0.5f));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 1.0f));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 1.0f));
        mesh.AddFace(v0, v1, v2, v3);

        MeshOperations.ApplyMirror(mesh, 2); // Z axis

        bool hasNegativeZ = mesh.Vertices.Any(v => v.Position.Z < -0.001f);
        Assert.True(hasNegativeZ, "Mirroring on Z axis should create vertices with negative Z.");
    }

    [Fact]
    public void ApplyMirror_PreservesFaceColors()
    {
        var mesh = CreatePositiveXQuad();
        var originalFace = mesh.Faces[0];
        var color = new Color(255, 0, 0);
        mesh.SetFaceColor(originalFace, color);

        MeshOperations.ApplyMirror(mesh, 0);

        // All faces (original + mirrored) should have the same color
        Assert.All(mesh.Faces, face =>
        {
            var faceColor = mesh.GetFaceColor(face);
            Assert.Equal(color, faceColor);
        });
    }

    [Fact]
    public void ApplyMirror_MeshRemainsManifold()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Cube is centered at origin so it spans negative and positive on all axes.
        // A proper mirror should clip, mirror, and weld to produce a manifold result.

        MeshOperations.ApplyMirror(mesh, 0);

        Assert.True(mesh.IsManifold(), "Mesh should be manifold after mirror and weld.");
    }
}
