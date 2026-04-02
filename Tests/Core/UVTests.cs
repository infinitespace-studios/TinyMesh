using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Core;

[Collection("GraphicsTest")]
public class UVTests
{
    private readonly GraphicsTestFixture _fixture;

    public UVTests(GraphicsTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void SetAndGetCornerUV()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces[0];
        var he = face.Edge;
        var uv = new Vector2(0.25f, 0.75f);

        mesh.SetCornerUV(he, uv);
        var result = mesh.GetCornerUV(he);

        Assert.Equal(uv, result);
    }

    [Fact]
    public void FallbackToPaletteUV()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces[0];
        var he = face.Edge;
        var paletteUV = new Vector2(0.5f, 0.5f);

        mesh.SetFacePaletteUV(face, paletteUV);
        // No corner UV set — should fall back to face palette UV
        var result = mesh.GetCornerUV(he);

        Assert.Equal(paletteUV, result);
    }

    [Fact]
    public void SeamVertices_DifferentUVsPerFace()
    {
        var mesh = PrimitiveFactory.CreateCube();

        // Find two faces that share a vertex
        HalfEdge he0 = null;
        HalfEdge he1 = null;

        foreach (var f0 in mesh.Faces)
        {
            if (he0 != null) break;
            var f0Verts = new HashSet<int>();
            foreach (var v in f0.GetVertices())
                f0Verts.Add(v.Id);

            foreach (var f1 in mesh.Faces)
            {
                if (f1.Id == f0.Id) continue;
                foreach (var he in f1.GetEdges())
                {
                    if (f0Verts.Contains(he.Origin.Id))
                    {
                        he1 = he;
                        foreach (var he0Candidate in f0.GetEdges())
                        {
                            if (he0Candidate.Origin.Id == he.Origin.Id)
                            {
                                he0 = he0Candidate;
                                break;
                            }
                        }
                        break;
                    }
                }
                if (he0 != null) break;
            }
        }

        Assert.NotNull(he0);
        Assert.NotNull(he1);
        Assert.Equal(he0.Origin.Id, he1.Origin.Id);

        var uv0 = new Vector2(0.0f, 0.0f);
        var uv1 = new Vector2(1.0f, 1.0f);

        mesh.SetCornerUV(he0, uv0);
        mesh.SetCornerUV(he1, uv1);

        // Same vertex, different UVs per face
        Assert.Equal(uv0, mesh.GetCornerUV(he0));
        Assert.Equal(uv1, mesh.GetCornerUV(he1));
        Assert.NotEqual(mesh.GetCornerUV(he0), mesh.GetCornerUV(he1));
    }

    [Fact]
    public void GetFaceCornerUVs_ReturnsAllCorners()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces[0];
        var edges = face.GetEdges().ToList();

        // Set unique UV for each corner
        for (int i = 0; i < edges.Count; i++)
            mesh.SetCornerUV(edges[i], new Vector2(i * 0.25f, i * 0.1f));

        var uvs = mesh.GetFaceCornerUVs(face);

        Assert.Equal(edges.Count, uvs.Count);
        for (int i = 0; i < edges.Count; i++)
            Assert.Equal(new Vector2(i * 0.25f, i * 0.1f), uvs[i]);
    }

    [Fact]
    public void SetFaceCornerUVs_SetsAllCorners()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces[0];
        var edges = face.GetEdges().ToList();

        var uvs = new List<Vector2>
        {
            new(0.0f, 0.0f),
            new(1.0f, 0.0f),
            new(1.0f, 1.0f),
            new(0.0f, 1.0f)
        };

        mesh.SetFaceCornerUVs(face, uvs);

        for (int i = 0; i < edges.Count; i++)
            Assert.Equal(uvs[i], mesh.GetCornerUV(edges[i]));
    }

    [Fact]
    public void HasPerVertexUVs_FalseWhenEmpty()
    {
        var mesh = PrimitiveFactory.CreateCube();
        Assert.False(mesh.HasPerVertexUVs);
    }

    [Fact]
    public void HasPerVertexUVs_TrueWhenSet()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces[0];
        var he = face.Edge;

        mesh.SetCornerUV(he, new Vector2(0.5f, 0.5f));

        Assert.True(mesh.HasPerVertexUVs);
    }

    [Fact]
    public void MeshSnapshot_PreservesCornerUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();

        // Set corner UVs on two different faces
        var face0 = mesh.Faces[0];
        var face1 = mesh.Faces[1];
        var edges0 = face0.GetEdges().ToList();
        var edges1 = face1.GetEdges().ToList();

        var uvs0 = new List<Vector2>
        {
            new(0.1f, 0.2f),
            new(0.3f, 0.4f),
            new(0.5f, 0.6f),
            new(0.7f, 0.8f)
        };
        var uvs1 = new List<Vector2>
        {
            new(0.9f, 0.0f),
            new(0.0f, 0.9f),
            new(0.8f, 0.1f),
            new(0.2f, 0.7f)
        };

        mesh.SetFaceCornerUVs(face0, uvs0);
        mesh.SetFaceCornerUVs(face1, uvs1);

        // Capture and restore
        var snapshot = MeshSnapshot.Capture(mesh);
        snapshot.Restore(mesh);

        // Verify corner UVs are preserved
        Assert.True(mesh.HasPerVertexUVs);

        var restoredFace0 = mesh.Faces[0];
        var restoredFace1 = mesh.Faces[1];
        var restoredUVs0 = mesh.GetFaceCornerUVs(restoredFace0);
        var restoredUVs1 = mesh.GetFaceCornerUVs(restoredFace1);

        Assert.Equal(4, restoredUVs0.Count);
        Assert.Equal(4, restoredUVs1.Count);

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(uvs0[i], restoredUVs0[i]);
            Assert.Equal(uvs1[i], restoredUVs1[i]);
        }
    }
}
