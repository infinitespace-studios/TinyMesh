using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class BevelTests
{
    /// <summary>Helper: creates a simple 2-quad mesh sharing one edge for bevel testing.</summary>
    private static HalfEdgeMesh CreateTwoQuadMesh(
        out Vertex v0, out Vertex v1, out Vertex v2, out Vertex v3,
        out Vertex v4, out Vertex v5, out Face f1, out Face f2)
    {
        // Two quads sharing edge v1-v2:
        //  v3---v2---v5
        //  |  f1 |  f2 |
        //  v0---v1---v4
        var mesh = new HalfEdgeMesh();
        v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        v4 = mesh.AddVertex(new Vector3(2, 0, 0));
        v5 = mesh.AddVertex(new Vector3(2, 1, 0));
        f1 = mesh.AddFace(v0, v1, v2, v3);
        f2 = mesh.AddFace(v1, v4, v5, v2);
        mesh.RecalculateNormals();
        return mesh;
    }

    // ── Single edge bevel ──────────────────────────────────────────

    [Fact]
    public void BevelEdges_SingleEdge_IncreasesVertexCount()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out _, out _);
        var edge = mesh.FindEdge(v1, v2);
        Assert.NotNull(edge);
        int origVerts = mesh.Vertices.Count;

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        // Beveling one edge splits 2 endpoints into 2 each → 4 new verts, 2 originals may be removed or kept
        Assert.True(mesh.Vertices.Count > origVerts, "Bevel should add vertices");
    }

    [Fact]
    public void BevelEdges_SingleEdge_CreatesBevelFace()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out _, out _);
        var edge = mesh.FindEdge(v1, v2);
        int origFaces = mesh.Faces.Count;

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        // Should create at least one new bevel face (the chamfer strip)
        Assert.NotEmpty(bevelFaces);
        // 2 original faces rebuilt + 1 bevel face = 3 total (was 2)
        Assert.True(mesh.Faces.Count > origFaces, "Should have more faces after bevel");
    }

    [Fact]
    public void BevelEdges_SingleEdge_PreservesManifold()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out _, out _);
        var edge = mesh.FindEdge(v1, v2);

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        Assert.True(mesh.IsManifold(), "Mesh should remain manifold after bevel");
    }

    [Fact]
    public void BevelEdges_ZeroAmount_CreatesZeroWidthBevel()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out _, out _);
        var edge = mesh.FindEdge(v1, v2);

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0f);

        // Even at zero amount, topology changes (new face exists but is degenerate)
        Assert.NotEmpty(bevelFaces);
        Assert.True(mesh.IsManifold());
    }

    // ── Cube bevel ─────────────────────────────────────────────────

    [Fact]
    public void BevelEdges_CubeEdge_PreservesManifold()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var edge = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.1f);

        Assert.True(mesh.IsManifold(), "Cube should remain manifold after single edge bevel");
    }

    [Fact]
    public void BevelEdges_CubeEdge_IncreasesTotalFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int origFaces = mesh.Faces.Count; // 6
        var edge = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.1f);

        Assert.True(mesh.Faces.Count > origFaces);
    }

    [Fact]
    public void BevelEdges_CubeEdge_RebuildsFacesAtBevelVertices()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var edge = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);
        int origVertId = edge.Origin.Id;

        // On a cube, each vertex is shared by 3 faces
        int facesBeforeBevel = mesh.GetVertexFaces(edge.Origin).Count();
        Assert.Equal(3, facesBeforeBevel);

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.1f);

        // After bevel, the original vertex should NOT exist (it was fully split)
        // All faces that used the original vertex should now use split vertices
        var origVert = mesh.Vertices.FirstOrDefault(v => v.Id == origVertId);
        // Original vertex is either removed or no longer used by half-edges
        var referencedIds = new HashSet<int>(mesh.HalfEdges.Select(he => he.Origin.Id));
        if (origVert != null)
            Assert.DoesNotContain(origVertId, referencedIds);
    }

    [Fact]
    public void BevelEdges_CubeMultipleEdges_NoNullRef()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Select 3 edges
        var edges = mesh.HalfEdges
            .Where(he => he.Twin != null && he.Face != null && he.Twin.Face != null)
            .Take(3)
            .ToList();

        // This previously caused a NullReferenceException
        var bevelFaces = MeshOperations.BevelEdges(mesh, edges, 0.1f);

        Assert.NotEmpty(bevelFaces);
        Assert.True(mesh.IsManifold(), "Cube with multiple edges beveled should remain manifold");
    }

    [Fact]
    public void BevelEdges_CubeSingleEdge_CreatesExpectedFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var edge = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.1f);

        // Edge-split approach: 1 bevel face (quad strip), no corner faces needed
        // Non-adjacent faces become pentagons absorbing the extra vertices
        Assert.True(bevelFaces.Count >= 1, $"Expected ≥1 bevel face, got {bevelFaces.Count}");
        Assert.True(mesh.IsManifold(), "Cube should remain manifold after bevel");
    }

    // ── Multiple edges ─────────────────────────────────────────────

    [Fact]
    public void BevelEdges_TwoParallelEdges_BothGetBeveled()
    {
        // Cube: bevel two parallel edges
        var mesh = PrimitiveFactory.CreateCube();
        int origFaces = mesh.Faces.Count;

        // Find two edges that don't share a vertex
        var e1 = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);
        var e1Verts = new HashSet<int> { e1.Origin.Id, e1.Destination.Id };
        var e2 = mesh.HalfEdges.First(he =>
            he.Twin != null && he.Face != null && he.Twin.Face != null
            && !e1Verts.Contains(he.Origin.Id) && !e1Verts.Contains(he.Destination.Id));

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { e1, e2 }, 0.1f);

        Assert.True(bevelFaces.Count >= 2, "Should create at least 2 bevel faces");
        Assert.True(mesh.IsManifold());
    }

    [Fact]
    public void BevelEdges_AdjacentEdges_CreatesCornerFace()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Find two edges sharing a vertex (adjacent)
        var e1 = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);
        var sharedVertId = e1.Origin.Id;
        var e2 = mesh.HalfEdges.First(he =>
            he != e1 && he.Twin != null && he.Face != null && he.Twin.Face != null
            && (he.Origin.Id == sharedVertId || he.Destination.Id == sharedVertId));

        int origFaces = mesh.Faces.Count;

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { e1, e2 }, 0.1f);

        // Adjacent edges create bevel strips + corner fill
        Assert.True(bevelFaces.Count >= 2, "Should create bevel faces for both edges");
        Assert.True(mesh.Faces.Count > origFaces);
        Assert.True(mesh.IsManifold());
    }

    [Fact]
    public void BevelEdges_TwoAdjacentEdges_SharedVertexNotAtOriginalPosition()
    {
        var mesh = PrimitiveFactory.CreateCube();

        // Find two edges sharing a vertex
        var e1 = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);
        var sharedVert = e1.Origin;
        var sharedPos = sharedVert.Position;
        var sharedVertId = sharedVert.Id;
        var e2 = mesh.HalfEdges.First(he =>
            he != e1 && he.Twin != null && he.Face != null && he.Twin.Face != null
            && (he.Origin.Id == sharedVertId || he.Destination.Id == sharedVertId));

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { e1, e2 }, 0.2f);

        // The shared vertex should be removed or no longer referenced
        var referencedIds = new HashSet<int>(mesh.HalfEdges.Select(he => he.Origin.Id));
        Assert.DoesNotContain(sharedVertId, referencedIds);

        // No vertex should sit at the original shared position
        foreach (var v in mesh.Vertices.Where(v => referencedIds.Contains(v.Id)))
        {
            Assert.True((v.Position - sharedPos).Length() > 0.01f,
                $"Vertex {v.Id} at {v.Position} is at original shared vertex position {sharedPos}");
        }
    }

    [Fact]
    public void BevelEdges_TwoAdjacentEdges_NoZeroAreaFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var e1 = mesh.HalfEdges.First(he => he.Twin != null && he.Face != null && he.Twin.Face != null);
        var sharedVertId = e1.Origin.Id;
        var e2 = mesh.HalfEdges.First(he =>
            he != e1 && he.Twin != null && he.Face != null && he.Twin.Face != null
            && (he.Origin.Id == sharedVertId || he.Destination.Id == sharedVertId));

        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { e1, e2 }, 0.2f);

        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().Select(v => v.Position).ToList();
            Assert.True(verts.Count >= 3, $"Face {face.Id} has fewer than 3 vertices");

            float area = 0f;
            for (int i = 1; i < verts.Count - 1; i++)
            {
                var cross = Vector3.Cross(verts[i] - verts[0], verts[i + 1] - verts[0]);
                area += cross.Length() * 0.5f;
            }
            Assert.True(area > 1e-6f, $"Face {face.Id} has zero/degenerate area ({area})");
        }
    }

    // ── Boundary edge ──────────────────────────────────────────────

    [Fact]
    public void BevelEdges_BoundaryEdge_IsSkippedGracefully()
    {
        // Create a single quad (all edges are boundary)
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2, v3);

        var edge = mesh.FindEdge(v0, v1);
        int origFaces = mesh.Faces.Count;
        int origVerts = mesh.Vertices.Count;

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        // Boundary edges can't be beveled (no face on both sides)
        Assert.Empty(bevelFaces);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origVerts, mesh.Vertices.Count);
    }

    // ── Empty list ─────────────────────────────────────────────────

    [Fact]
    public void BevelEdges_EmptyList_DoesNothing()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int origFaces = mesh.Faces.Count;
        int origVerts = mesh.Vertices.Count;

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge>(), 0.2f);

        Assert.Empty(bevelFaces);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origVerts, mesh.Vertices.Count);
    }

    // ── Bevel amount affects geometry ──────────────────────────────

    [Fact]
    public void BevelEdges_LargerAmount_WiderBevelFace()
    {
        // Create two meshes, bevel same edge with different amounts
        var mesh1 = CreateTwoQuadMesh(out _, out var v1a, out var v2a, out _, out _, out _, out _, out _);
        var edge1 = mesh1.FindEdge(v1a, v2a);
        var bevelFaces1 = MeshOperations.BevelEdges(mesh1, new List<HalfEdge> { edge1 }, 0.1f);

        var mesh2 = CreateTwoQuadMesh(out _, out var v1b, out var v2b, out _, out _, out _, out _, out _);
        var edge2 = mesh2.FindEdge(v1b, v2b);
        var bevelFaces2 = MeshOperations.BevelEdges(mesh2, new List<HalfEdge> { edge2 }, 0.4f);

        // Both should produce bevel faces
        Assert.NotEmpty(bevelFaces1);
        Assert.NotEmpty(bevelFaces2);

        // The bevel face at amount=0.4 should be wider than at amount=0.1
        // Measure width via the bevel face's vertex spread
        float Width(Face f)
        {
            var verts = f.GetVertices().Select(v => v.Position).ToList();
            float maxDist = 0;
            for (int i = 0; i < verts.Count; i++)
                for (int j = i + 1; j < verts.Count; j++)
                    maxDist = MathF.Max(maxDist, (verts[i] - verts[j]).Length());
            return maxDist;
        }

        // Compare average bevel face width
        float avgWidth1 = bevelFaces1.Average(f => Width(f));
        float avgWidth2 = bevelFaces2.Average(f => Width(f));
        Assert.True(avgWidth2 > avgWidth1, $"Larger bevel amount should produce wider face ({avgWidth2} > {avgWidth1})");
    }

    // ── Return value ───────────────────────────────────────────────

    [Fact]
    public void BevelEdges_ReturnsBevelFacesOnly()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out _, out _);
        var edge = mesh.FindEdge(v1, v2);

        var bevelFaces = MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        // Returned faces should all exist in the mesh
        foreach (var f in bevelFaces)
            Assert.Contains(f, mesh.Faces);
    }

    // ── Corner vertex bevel (all edges at vertex are beveled) ──

    [Fact]
    public void BevelEdges_ThreeEdgesAtCubeCorner_ProducesManifoldMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();

        // Find a vertex and select all 3 edges emanating from it
        var corner = mesh.Vertices.First();
        var cornerEdges = mesh.HalfEdges
            .Where(he => he.Twin != null && he.Face != null && he.Twin.Face != null
                && (he.Origin.Id == corner.Id || he.Destination.Id == corner.Id))
            .ToList();
        // A cube vertex has exactly 3 edges
        Assert.True(cornerEdges.Count >= 3, $"Expected ≥3 edges at cube corner, got {cornerEdges.Count}");

        MeshOperations.BevelEdges(mesh, cornerEdges, 0.2f);

        Assert.True(mesh.IsManifold(), "Mesh must remain manifold when beveling all edges at a corner");
    }

    [Fact]
    public void BevelEdges_ThreeEdgesAtCubeCorner_OriginalVertexRemoved()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var corner = mesh.Vertices.First();
        int cornerId = corner.Id;
        var cornerEdges = mesh.HalfEdges
            .Where(he => he.Twin != null && he.Face != null && he.Twin.Face != null
                && (he.Origin.Id == cornerId || he.Destination.Id == cornerId))
            .ToList();

        MeshOperations.BevelEdges(mesh, cornerEdges, 0.2f);

        // The original corner vertex should no longer be referenced by any half-edge
        var referencedIds = new HashSet<int>(mesh.HalfEdges.Select(he => he.Origin.Id));
        Assert.DoesNotContain(cornerId, referencedIds);
    }

    [Fact]
    public void BevelEdges_ThreeEdgesAtCubeCorner_SplitVerticesNotAtOriginalPosition()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var corner = mesh.Vertices.First();
        var cornerPos = corner.Position;
        var cornerEdges = mesh.HalfEdges
            .Where(he => he.Twin != null && he.Face != null && he.Twin.Face != null
                && (he.Origin.Id == corner.Id || he.Destination.Id == corner.Id))
            .ToList();

        int vertsBefore = mesh.Vertices.Count;
        MeshOperations.BevelEdges(mesh, cornerEdges, 0.2f);

        // New vertices should have been added
        Assert.True(mesh.Vertices.Count > vertsBefore, "Bevel should create new vertices");

        // No referenced vertex should sit exactly at the original corner position
        var referencedIds = new HashSet<int>(mesh.HalfEdges.Select(he => he.Origin.Id));
        var referencedVerts = mesh.Vertices.Where(v => referencedIds.Contains(v.Id));
        foreach (var v in referencedVerts)
        {
            float dist = (v.Position - cornerPos).Length();
            if (dist < 1e-6f)
                Assert.Fail($"Vertex {v.Id} still sits at original corner position {cornerPos} — corner was not beveled");
        }
    }

    [Fact]
    public void BevelEdges_AllTwelveCubeEdges_ProducesCornerFacesAndManifold()
    {
        var mesh = PrimitiveFactory.CreateCube();

        // Select ALL edges of the cube (12 unique undirected edges)
        var edgeSet = new HashSet<(int, int)>();
        var allEdges = new List<HalfEdge>();
        foreach (var he in mesh.HalfEdges)
        {
            if (he.Twin == null || he.Face == null || he.Twin.Face == null) continue;
            int a = Math.Min(he.Origin.Id, he.Destination.Id);
            int b = Math.Max(he.Origin.Id, he.Destination.Id);
            if (edgeSet.Add((a, b)))
                allEdges.Add(he);
        }
        Assert.Equal(12, allEdges.Count);

        var bevelFaces = MeshOperations.BevelEdges(mesh, allEdges, 0.15f);

        // Should be manifold
        Assert.True(mesh.IsManifold(), "Cube with all edges beveled must remain manifold");

        // Original cube: 8 vertices, 6 faces, 12 edges
        // After full bevel: each of 8 corners creates a triangle corner face,
        // each of 12 edges creates a bevel quad, original 6 faces shrink.
        // Total faces = 6 (shrunk originals) + 12 (bevel strips) + 8 (corner triangles) = 26
        Assert.True(mesh.Faces.Count >= 26,
            $"Expected ≥26 faces (6 originals + 12 bevel + 8 corners), got {mesh.Faces.Count}");

        // No vertex should be at an original cube corner position (all corners beveled)
        var origCorners = new[]
        {
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
            new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
            new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
        };
        var referencedIds = new HashSet<int>(mesh.HalfEdges.Select(he => he.Origin.Id));
        foreach (var v in mesh.Vertices.Where(v => referencedIds.Contains(v.Id)))
        {
            foreach (var c in origCorners)
            {
                Assert.True((v.Position - c).Length() > 0.01f,
                    $"Vertex {v.Id} at {v.Position} is at original corner {c} — corner not beveled");
            }
        }
    }

    [Fact]
    public void BevelEdges_AllTwelveCubeEdges_NoZeroAreaFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var edgeSet = new HashSet<(int, int)>();
        var allEdges = new List<HalfEdge>();
        foreach (var he in mesh.HalfEdges)
        {
            if (he.Twin == null || he.Face == null || he.Twin.Face == null) continue;
            int a = Math.Min(he.Origin.Id, he.Destination.Id);
            int b = Math.Max(he.Origin.Id, he.Destination.Id);
            if (edgeSet.Add((a, b)))
                allEdges.Add(he);
        }

        MeshOperations.BevelEdges(mesh, allEdges, 0.15f);

        // Every face should have non-zero area
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().Select(v => v.Position).ToList();
            if (verts.Count < 3) Assert.Fail($"Face {face.Id} has fewer than 3 vertices");

            // Compute area via cross products of triangle fan
            float area = 0f;
            for (int i = 1; i < verts.Count - 1; i++)
            {
                var cross = Vector3.Cross(verts[i] - verts[0], verts[i + 1] - verts[0]);
                area += cross.Length() * 0.5f;
            }
            Assert.True(area > 1e-6f, $"Face {face.Id} has zero/degenerate area ({area})");
        }
    }

    // ── Face color preservation ────────────────────────────────

    [Fact]
    public void BevelEdges_PreservesFaceColors()
    {
        var mesh = CreateTwoQuadMesh(out _, out var v1, out var v2, out _, out _, out _, out var f1, out var f2);
        var customColor = new Color(255, 0, 0);
        mesh.SetFaceColor(f1, customColor);
        mesh.SetFaceColor(f2, customColor);

        var edge = mesh.FindEdge(v1, v2);
        MeshOperations.BevelEdges(mesh, new List<HalfEdge> { edge }, 0.2f);

        // The rebuilt faces (not bevel faces) should preserve original colors
        var facesWithColor = mesh.Faces.Where(f => mesh.GetFaceColor(f) == customColor).ToList();
        Assert.True(facesWithColor.Count >= 2, "Rebuilt faces should preserve face colors");
    }
}
