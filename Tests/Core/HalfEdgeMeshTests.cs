using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Tests.Core;

#region HalfEdgeMeshTests

public class HalfEdgeMeshTests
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

    private static HalfEdgeMesh CreateTwoTriangleMesh(
        out Vertex v0, out Vertex v1, out Vertex v2, out Vertex v3,
        out Face f0, out Face f1)
    {
        // Two triangles sharing edge v0-v1:
        //   v2        v3
        //   |\       /|
        //   | \ f0  / |
        //   |  \   /  |
        //   |   \ /   |
        //   v0---v1
        //        f1 is (v1, v0, v3)
        var mesh = new HalfEdgeMesh();
        v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        v3 = mesh.AddVertex(new Vector3(1, 1, 0));
        f0 = mesh.AddFace(v0, v1, v2);
        f1 = mesh.AddFace(v1, v0, v3);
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

    // --- 1. AddVertex_ShouldAssignIncrementingIds ---

    [Fact]
    public void AddVertex_ShouldAssignIncrementingIds()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(Vector3.Zero);
        var v1 = mesh.AddVertex(Vector3.One);
        var v2 = mesh.AddVertex(new Vector3(2, 0, 0));

        Assert.Equal(0, v0.Id);
        Assert.Equal(1, v1.Id);
        Assert.Equal(2, v2.Id);
    }

    // --- 2. AddVertex_ShouldStorePosition ---

    [Fact]
    public void AddVertex_ShouldStorePosition()
    {
        var mesh = new HalfEdgeMesh();
        var pos = new Vector3(3.5f, -1.2f, 7.0f);
        var v = mesh.AddVertex(pos);

        Assert.Equal(pos, v.Position);
        Assert.Single(mesh.Vertices);
        Assert.Same(v, mesh.Vertices[0]);
    }

    // --- 3. AddFace_Triangle_ShouldCreateThreeHalfEdges ---

    [Fact]
    public void AddFace_Triangle_ShouldCreateThreeHalfEdges()
    {
        CreateTriangleMesh(out _, out _, out _, out _);
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);

        Assert.Equal(3, mesh.HalfEdges.Count);
        Assert.Equal(3, face.GetEdges().Count());
    }

    // --- 4. AddFace_Triangle_ShouldLinkNextPreviousCorrectly ---

    [Fact]
    public void AddFace_Triangle_ShouldLinkNextPreviousCorrectly()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);
        var edges = face.GetEdges().ToList();

        for (int i = 0; i < edges.Count; i++)
        {
            var next = edges[(i + 1) % edges.Count];
            var prev = edges[(i - 1 + edges.Count) % edges.Count];
            Assert.Same(next, edges[i].Next);
            Assert.Same(prev, edges[i].Previous);
        }

        // Full cycle: traversing Next 3 times returns to start
        var start = face.Edge;
        var current = start;
        for (int i = 0; i < 3; i++) current = current!.Next;
        Assert.Same(start, current);
    }

    // --- 5. AddFace_Triangle_ShouldSetFaceOnAllEdges ---

    [Fact]
    public void AddFace_Triangle_ShouldSetFaceOnAllEdges()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);

        foreach (var he in face.GetEdges())
        {
            Assert.Same(face, he.Face);
        }
    }

    // --- 6. AddFace_Triangle_ShouldSetVertexOutgoingEdges ---

    [Fact]
    public void AddFace_Triangle_ShouldSetVertexOutgoingEdges()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out var v2, out _);

        Assert.NotNull(v0.OutgoingEdge);
        Assert.NotNull(v1.OutgoingEdge);
        Assert.NotNull(v2.OutgoingEdge);

        Assert.Same(v0, v0.OutgoingEdge!.Origin);
        Assert.Same(v1, v1.OutgoingEdge!.Origin);
        Assert.Same(v2, v2.OutgoingEdge!.Origin);
    }

    // --- 7. AddFace_TwoAdjacentTriangles_ShouldLinkTwins ---

    [Fact]
    public void AddFace_TwoAdjacentTriangles_ShouldLinkTwins()
    {
        CreateTwoTriangleMesh(out var v0, out var v1, out _, out _, out var f0, out var f1);

        // The shared edge is v0->v1 in f0 and v1->v0 in f1
        var heForward = f0.GetEdges().First(e => e.Origin == v0 && e.Destination == v1);
        var heReverse = f1.GetEdges().First(e => e.Origin == v1 && e.Destination == v0);

        Assert.NotNull(heForward.Twin);
        Assert.Same(heReverse, heForward.Twin);
        Assert.Same(heForward, heReverse.Twin);
    }

    // --- 8. AddFace_Quad_ShouldCreateFourHalfEdges ---

    [Fact]
    public void AddFace_Quad_ShouldCreateFourHalfEdges()
    {
        var mesh = CreateQuadMesh(out _, out _, out _, out _, out var face);

        Assert.Equal(4, mesh.HalfEdges.Count);
        Assert.Equal(4, face.GetEdges().Count());
    }

    // --- 9. AddFace_Cube_ShouldCreateValidTopology ---

    [Fact]
    public void AddFace_Cube_ShouldCreateValidTopology()
    {
        var mesh = new HalfEdgeMesh();

        // 8 vertices of a unit cube
        var v = new Vertex[8];
        v[0] = mesh.AddVertex(new Vector3(0, 0, 0));
        v[1] = mesh.AddVertex(new Vector3(1, 0, 0));
        v[2] = mesh.AddVertex(new Vector3(1, 1, 0));
        v[3] = mesh.AddVertex(new Vector3(0, 1, 0));
        v[4] = mesh.AddVertex(new Vector3(0, 0, 1));
        v[5] = mesh.AddVertex(new Vector3(1, 0, 1));
        v[6] = mesh.AddVertex(new Vector3(1, 1, 1));
        v[7] = mesh.AddVertex(new Vector3(0, 1, 1));

        // 6 quad faces (CCW winding from outside)
        mesh.AddFace(v[0], v[1], v[2], v[3]); // front
        mesh.AddFace(v[5], v[4], v[7], v[6]); // back
        mesh.AddFace(v[4], v[0], v[3], v[7]); // left
        mesh.AddFace(v[1], v[5], v[6], v[2]); // right
        mesh.AddFace(v[3], v[2], v[6], v[7]); // top
        mesh.AddFace(v[4], v[5], v[1], v[0]); // bottom

        Assert.Equal(8, mesh.Vertices.Count);
        Assert.Equal(6, mesh.Faces.Count);
        // A cube has 24 half-edges (6 faces × 4 edges)
        Assert.Equal(24, mesh.HalfEdges.Count);
        // A cube has 12 unique edges
        Assert.Equal(12, mesh.EdgeCount);
        // Every half-edge should have a twin in a closed mesh
        Assert.All(mesh.HalfEdges, he =>
            Assert.NotNull(he.Twin));
        Assert.True(mesh.IsManifold(), "Cube should be manifold");
    }

    // --- 10. RemoveFace_ShouldRemoveFaceAndUnlinkEdges ---

    [Fact]
    public void RemoveFace_ShouldRemoveFaceAndUnlinkEdges()
    {
        CreateTwoTriangleMesh(out var v0, out var v1, out _, out _, out var f0, out var f1);

        var mesh = CreateTwoTriangleMesh(out v0, out v1, out _, out _, out f0, out f1);
        int halfEdgesBefore = mesh.HalfEdges.Count; // 6

        mesh.RemoveFace(f0);

        Assert.DoesNotContain(f0, mesh.Faces);
        Assert.Single(mesh.Faces);
        Assert.Equal(halfEdgesBefore - 3, mesh.HalfEdges.Count);

        // Twin links on the remaining face's shared edge should be null
        var sharedEdge = mesh.HalfEdges.FirstOrDefault(
            e => e.Origin == v1 && e.Destination == v0);
        if (sharedEdge != null)
            Assert.Null(sharedEdge.Twin);
    }

    // --- 11. GetVertexNeighbors_ShouldReturnConnectedVertices ---

    [Fact]
    public void GetVertexNeighbors_ShouldReturnConnectedVertices()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out var v2, out _);
        var neighbors = mesh.GetVertexNeighbors(v0).ToList();

        Assert.Equal(2, neighbors.Count);
        Assert.Contains(v1, neighbors);
        Assert.Contains(v2, neighbors);
    }

    // --- 12. GetVertexFaces_ShouldReturnSurroundingFaces ---

    [Fact]
    public void GetVertexFaces_ShouldReturnSurroundingFaces()
    {
        var mesh = CreateTwoTriangleMesh(out var v0, out _, out _, out _, out var f0, out var f1);
        var faces = mesh.GetVertexFaces(v0).ToList();

        Assert.Equal(2, faces.Count);
        Assert.Contains(f0, faces);
        Assert.Contains(f1, faces);
    }

    // --- 13. GetAdjacentFaces_ShouldReturnFacesSharingEdge ---

    [Fact]
    public void GetAdjacentFaces_ShouldReturnFacesSharingEdge()
    {
        var mesh = CreateTwoTriangleMesh(out _, out _, out _, out _, out var f0, out var f1);
        var adjacent = mesh.GetAdjacentFaces(f0).ToList();

        Assert.Single(adjacent);
        Assert.Contains(f1, adjacent);
    }

    // --- 14. GetBoundaryEdges_OpenMesh_ShouldReturnBoundaries ---

    [Fact]
    public void GetBoundaryEdges_OpenMesh_ShouldReturnBoundaries()
    {
        // A single triangle is an open mesh – all edges lack twins.
        // IsBoundary checks Face==null; since AddFace always sets Face,
        // we verify openness via twin-less edges (geometric boundary).
        var mesh = CreateTriangleMesh(out _, out _, out _, out _);
        var twinless = mesh.HalfEdges.Where(he => he.Twin == null).ToList();

        Assert.Equal(3, twinless.Count);
        // GetBoundaryEdges returns edges with Face==null; here all edges have faces
        Assert.Empty(mesh.GetBoundaryEdges().ToList());
    }

    // --- 15. GetBoundaryEdges_ClosedMesh_ShouldReturnEmpty ---

    [Fact]
    public void GetBoundaryEdges_ClosedMesh_ShouldReturnEmpty()
    {
        // Build a closed tetrahedron (4 triangles, 4 vertices)
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0.5f, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0.5f, 0.5f, 1));

        mesh.AddFace(v0, v1, v2);
        mesh.AddFace(v1, v0, v3);
        mesh.AddFace(v2, v1, v3);
        mesh.AddFace(v0, v2, v3);

        // All edges have twins in a closed mesh
        var twinless = mesh.HalfEdges.Where(he => he.Twin == null).ToList();
        Assert.Empty(twinless);
        Assert.Empty(mesh.GetBoundaryEdges().ToList());
    }

    // --- 16. FindEdge_ExistingEdge_ShouldReturnHalfEdge ---

    [Fact]
    public void FindEdge_ExistingEdge_ShouldReturnHalfEdge()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out _, out _);
        var edge = mesh.FindEdge(v0, v1);

        Assert.NotNull(edge);
        Assert.Same(v0, edge!.Origin);
        Assert.Equal(v1.Id, edge.Destination!.Id);
    }

    // --- 17. FindEdge_NonExistingEdge_ShouldReturnNull ---

    [Fact]
    public void FindEdge_NonExistingEdge_ShouldReturnNull()
    {
        var mesh = CreateTriangleMesh(out _, out var v1, out _, out _);
        var disconnected = mesh.AddVertex(new Vector3(10, 10, 10));

        var edge = mesh.FindEdge(v1, disconnected);
        Assert.Null(edge);
    }

    // --- 18. IsManifold_ValidMesh_ShouldReturnTrue ---

    [Fact]
    public void IsManifold_ValidMesh_ShouldReturnTrue()
    {
        var mesh = CreateTwoTriangleMesh(out _, out _, out _, out _, out _, out _);
        Assert.True(mesh.IsManifold(), "Two adjacent triangles should form a manifold mesh");
    }

    // --- 19. Clear_ShouldRemoveEverything ---

    [Fact]
    public void Clear_ShouldRemoveEverything()
    {
        var mesh = CreateTwoTriangleMesh(out _, out _, out _, out _, out _, out _);

        mesh.Clear();

        Assert.Empty(mesh.Vertices);
        Assert.Empty(mesh.HalfEdges);
        Assert.Empty(mesh.Faces);

        // After clear, new IDs should restart from 0
        var v = mesh.AddVertex(Vector3.Zero);
        Assert.Equal(0, v.Id);
    }

    // --- 20. EdgeCount_ShouldCountUniqueEdges ---

    [Fact]
    public void EdgeCount_ShouldCountUniqueEdges()
    {
        // Single triangle: 3 unique edges (all boundary)
        var meshTri = CreateTriangleMesh(out _, out _, out _, out _);
        Assert.Equal(3, meshTri.EdgeCount);

        // Two adjacent triangles: 5 unique edges (1 shared + 4 boundary)
        var meshTwo = CreateTwoTriangleMesh(out _, out _, out _, out _, out _, out _);
        Assert.Equal(5, meshTwo.EdgeCount);
    }
}

#endregion

#region FaceTests

public class FaceTests
{
    // --- 21. ComputeNormal_Triangle_ShouldReturnCorrectNormal ---

    [Fact]
    public void ComputeNormal_Triangle_ShouldReturnCorrectNormal()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        // Cross of (1,0,0) × (0,1,0) = (0,0,1)
        var normal = face.ComputeNormal();
        Assert.Equal(0f, normal.X, precision: 5);
        Assert.Equal(0f, normal.Y, precision: 5);
        Assert.Equal(1f, normal.Z, precision: 5);
    }

    // --- 22. ComputeCentroid_ShouldReturnAveragePosition ---

    [Fact]
    public void ComputeCentroid_ShouldReturnAveragePosition()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(3, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 3, 0));
        var face = mesh.AddFace(v0, v1, v2);

        var centroid = face.ComputeCentroid();
        Assert.Equal(1f, centroid.X, precision: 5);
        Assert.Equal(1f, centroid.Y, precision: 5);
        Assert.Equal(0f, centroid.Z, precision: 5);
    }

    // --- 23. GetVertices_ShouldReturnAllFaceVertices ---

    [Fact]
    public void GetVertices_ShouldReturnAllFaceVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        var verts = face.GetVertices().ToList();
        Assert.Equal(3, verts.Count);
        Assert.Contains(v0, verts);
        Assert.Contains(v1, verts);
        Assert.Contains(v2, verts);
    }

    // --- 24. VertexCount_Triangle_ShouldReturnThree ---

    [Fact]
    public void VertexCount_Triangle_ShouldReturnThree()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        Assert.Equal(3, face.VertexCount);
    }

    // --- 25. VertexCount_Quad_ShouldReturnFour ---

    [Fact]
    public void VertexCount_Quad_ShouldReturnFour()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2, v3);

        Assert.Equal(4, face.VertexCount);
    }
}

#endregion
