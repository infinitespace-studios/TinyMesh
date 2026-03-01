using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class MeshOperationsTests
{
    private static HalfEdgeMesh CreateTriangleMesh(out Vertex v0, out Vertex v1, out Vertex v2, out Face face)
    {
        var mesh = new HalfEdgeMesh();
        v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        face = mesh.AddFace(v0, v1, v2);
        return mesh;
    }

    private static HalfEdgeMesh CreateQuadMesh(out Vertex v0, out Vertex v1, out Vertex v2, out Vertex v3, out Face face)
    {
        var mesh = new HalfEdgeMesh();
        v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        face = mesh.AddFace(v0, v1, v2, v3);
        return mesh;
    }

    // --- Extrude Tests ---

    [Fact]
    public void ExtrudeFaces_SingleFace_CreatesNewTopFaceAndSideFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faceToExtrude = mesh.Faces[0];
        var originalVerts = faceToExtrude.GetVertices().Select(v => v.Position).ToList();
        var originalNormal = faceToExtrude.ComputeNormal();

        var newTopFaces = MeshOperations.ExtrudeFaces(mesh, new List<Face> { faceToExtrude });

        // Returns exactly 1 new top face
        Assert.Single(newTopFaces);
        // 6 - 1 removed + 1 top + 4 sides = 10
        Assert.Equal(10, mesh.Faces.Count);
        // 8 + 4 duplicated vertices = 12
        Assert.Equal(12, mesh.Vertices.Count);
        Assert.True(mesh.IsManifold());

        // New top face vertices should be offset from originals along normal
        var topFace = newTopFaces[0];
        foreach (var v in topFace.GetVertices())
        {
            // Each new vertex should be close to one of the original positions but offset
            bool hasNearby = originalVerts.Any(op =>
                (v.Position - op - originalNormal * 0.001f).LengthSquared() < 0.0001f);
            Assert.True(hasNearby);
        }
    }

    [Fact]
    public void ExtrudeFaces_EmptyList_DoesNothing()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int faceCount = mesh.Faces.Count;
        int vertexCount = mesh.Vertices.Count;

        var result = MeshOperations.ExtrudeFaces(mesh, new List<Face>());

        Assert.Empty(result);
        Assert.Equal(faceCount, mesh.Faces.Count);
        Assert.Equal(vertexCount, mesh.Vertices.Count);
    }

    // --- Subdivide Tests ---

    [Fact]
    public void Subdivide_SingleTriangle_CreatesThreeTriangles()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);
        int originalVertexCount = mesh.Vertices.Count;

        var newFaces = MeshOperations.Subdivide(mesh, new List<Face> { face });

        Assert.Equal(3, newFaces.Count);
        Assert.Equal(3, mesh.Faces.Count);
        Assert.Equal(originalVertexCount + 1, mesh.Vertices.Count);
        Assert.All(newFaces, f => Assert.Equal(3, f.VertexCount));
    }

    [Fact]
    public void Subdivide_QuadFace_CreatesFourTriangles()
    {
        var mesh = CreateQuadMesh(out _, out _, out _, out _, out var face);
        int originalVertexCount = mesh.Vertices.Count;

        var newFaces = MeshOperations.Subdivide(mesh, new List<Face> { face });

        Assert.Equal(4, newFaces.Count);
        Assert.Equal(4, mesh.Faces.Count);
        Assert.Equal(originalVertexCount + 1, mesh.Vertices.Count);
        Assert.All(newFaces, f => Assert.Equal(3, f.VertexCount));
    }

    // --- Delete Tests ---

    [Fact]
    public void DeleteFaces_RemoveOneFace_ReducesFaceCount()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int originalFaceCount = mesh.Faces.Count;
        var faceToDelete = mesh.Faces[0];

        MeshOperations.DeleteFaces(mesh, new List<Face> { faceToDelete });

        Assert.Equal(originalFaceCount - 1, mesh.Faces.Count);
        Assert.DoesNotContain(faceToDelete, mesh.Faces);
    }

    [Fact]
    public void DeleteVertices_RemovesConnectedFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var vertexToDelete = mesh.Vertices[0];
        int originalFaceCount = mesh.Faces.Count;
        var connectedFaces = mesh.GetVertexFaces(vertexToDelete).ToList();

        MeshOperations.DeleteVertices(mesh, new List<Vertex> { vertexToDelete });

        Assert.DoesNotContain(vertexToDelete, mesh.Vertices);
        Assert.Equal(originalFaceCount - connectedFaces.Count, mesh.Faces.Count);
    }

    [Fact]
    public void DeleteEdges_RemovesAdjacentFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var edge = mesh.HalfEdges.First(he => he.Twin != null);
        var face1 = edge.Face;
        var face2 = edge.Twin!.Face;
        int originalFaceCount = mesh.Faces.Count;

        MeshOperations.DeleteEdges(mesh, new List<HalfEdge> { edge });

        Assert.DoesNotContain(face1, mesh.Faces);
        Assert.DoesNotContain(face2, mesh.Faces);
        Assert.True(mesh.Faces.Count <= originalFaceCount - 2);
    }

    // --- Dissolve Tests ---

    [Fact]
    public void DissolveEdges_MergesTwoAdjacentFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int originalFaceCount = mesh.Faces.Count;
        var edge = mesh.HalfEdges.First(he =>
            he.Twin != null && he.Face != null && he.Twin.Face != null);

        MeshOperations.DissolveEdges(mesh, new List<HalfEdge> { edge });

        // Two faces merged into one: 6 - 2 + 1 = 5
        Assert.Equal(originalFaceCount - 1, mesh.Faces.Count);
    }

    // --- Merge Tests ---

    [Fact]
    public void MergeVertices_AtCenter_MovesToAverage()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(2, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(2, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v4 = mesh.AddVertex(new Vector3(1, 1, 0));
        mesh.AddFace(v0, v1, v4, v3); // left quad
        mesh.AddFace(v1, v2, v4);     // right triangle

        var expectedCenter = (v0.Position + v1.Position) / 2; // (1, 0, 0)
        int originalVertexCount = mesh.Vertices.Count;

        MeshOperations.MergeVertices(mesh, new List<Vertex> { v0, v1 }, MergeMode.AtCenter);

        Assert.Equal(expectedCenter.X, v0.Position.X, precision: 5);
        Assert.Equal(expectedCenter.Y, v0.Position.Y, precision: 5);
        Assert.Equal(expectedCenter.Z, v0.Position.Z, precision: 5);
        Assert.Equal(originalVertexCount - 1, mesh.Vertices.Count);
    }

    [Fact]
    public void MergeVertices_AtFirst_MovesToFirstPosition()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(2, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(2, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v4 = mesh.AddVertex(new Vector3(1, 1, 0));
        mesh.AddFace(v0, v1, v4, v3);
        mesh.AddFace(v1, v2, v4);

        var firstPosition = v0.Position;

        MeshOperations.MergeVertices(mesh, new List<Vertex> { v0, v1 }, MergeMode.AtFirst);

        Assert.Equal(firstPosition.X, v0.Position.X, precision: 5);
        Assert.Equal(firstPosition.Y, v0.Position.Y, precision: 5);
        Assert.Equal(firstPosition.Z, v0.Position.Z, precision: 5);
    }

    [Fact]
    public void MergeByDistance_RemovesDuplicates()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(0.001f, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v2, v3);
        mesh.AddFace(v1, v3, v2);

        int originalVertexCount = mesh.Vertices.Count;

        int removed = MeshOperations.MergeByDistance(mesh, 0.01f);

        Assert.Equal(1, removed);
        Assert.Equal(originalVertexCount - 1, mesh.Vertices.Count);
    }

    // --- Normals Tests ---

    [Fact]
    public void FlipNormals_ReversesNormalDirection()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);
        var originalNormal = face.ComputeNormal();

        MeshOperations.FlipNormals(mesh, new List<Face> { face });

        var newFace = mesh.Faces[0];
        var flippedNormal = newFace.ComputeNormal();

        Assert.Equal(-originalNormal.X, flippedNormal.X, precision: 5);
        Assert.Equal(-originalNormal.Y, flippedNormal.Y, precision: 5);
        Assert.Equal(-originalNormal.Z, flippedNormal.Z, precision: 5);
    }

    [Fact]
    public void RecalculateNormals_UpdatesAllFaceNormals()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out var v2, out var face);
        var originalNormal = face.Normal;
        Assert.Equal(1f, originalNormal.Z, precision: 5);

        // Move v2 to change face geometry
        v2.Position = new Vector3(0, 0, 1);

        MeshOperations.RecalculateNormals(mesh);

        // (1,0,0) × (0,0,1) = (0,-1,0)
        var updatedNormal = face.Normal;
        Assert.Equal(0f, updatedNormal.X, precision: 5);
        Assert.Equal(-1f, updatedNormal.Y, precision: 5);
        Assert.Equal(0f, updatedNormal.Z, precision: 5);
    }

    // --- Duplicate Tests ---

    [Fact]
    public void DuplicateFaces_CreatesDisconnectedCopy()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int originalFaceCount = mesh.Faces.Count;
        int originalVertexCount = mesh.Vertices.Count;
        var faceToDuplicate = mesh.Faces[0];
        int faceVertCount = faceToDuplicate.VertexCount;

        var (newVerts, newFaces) = MeshOperations.DuplicateFaces(
            mesh, new List<Face> { faceToDuplicate });

        Assert.Single(newFaces);
        Assert.Equal(faceVertCount, newVerts.Count);
        Assert.Equal(originalFaceCount + 1, mesh.Faces.Count);
        Assert.Equal(originalVertexCount + faceVertCount, mesh.Vertices.Count);
        Assert.Contains(faceToDuplicate, mesh.Faces);

        // New vertices at same positions as originals
        var originalPositions = faceToDuplicate.GetVertices()
            .Select(v => v.Position).ToHashSet();
        foreach (var nv in newVerts)
            Assert.Contains(nv.Position, originalPositions);
    }

    // --- Loop Cut Tests ---

    [Fact]
    public void LoopCut_AddsVerticesAlongEdgeLoop()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int originalFaceCount = mesh.Faces.Count;
        int originalVertexCount = mesh.Vertices.Count;
        var startEdge = mesh.Faces[0].Edge;

        var newVertices = MeshOperations.LoopCut(mesh, startEdge);

        // Loop cut on a cube traverses 4 faces, creating 4 midpoint vertices
        Assert.Equal(4, newVertices.Count);
        // 4 faces split into 8 + 2 unchanged = 10
        Assert.Equal(10, mesh.Faces.Count);
        Assert.Equal(originalVertexCount + 4, mesh.Vertices.Count);
    }
}
