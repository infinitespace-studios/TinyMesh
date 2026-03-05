using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class MergeCommandTests
{
    private static (int vertexCount, int faceCount) GetMeshCounts(HalfEdgeMesh mesh)
        => (mesh.Vertices.Count, mesh.Faces.Count);

    [Fact]
    public void Execute_MergesVerticesAtCenter()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, _) = GetMeshCounts(mesh);
        var selected = new List<Vertex> { mesh.Vertices[0], mesh.Vertices[1] };
        var expectedCenter = (selected[0].Position + selected[1].Position) / 2f;
        var cmd = new MergeCommand(mesh, selected, MergeMode.AtCenter);

        cmd.Execute();

        Assert.Equal(origVerts - 1, mesh.Vertices.Count);
        Assert.Equal(expectedCenter, mesh.Vertices[0].Position);
    }

    [Fact]
    public void Undo_RestoresOriginalMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var selected = new List<Vertex> { mesh.Vertices[0], mesh.Vertices[1] };
        var cmd = new MergeCommand(mesh, selected, MergeMode.AtCenter);

        cmd.Execute();
        Assert.NotEqual(origVerts, mesh.Vertices.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void Redo_ReappliesMerge()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var selected = new List<Vertex> { mesh.Vertices[0], mesh.Vertices[1] };
        var cmd = new MergeCommand(mesh, selected, MergeMode.AtCenter);

        cmd.Execute();
        var (mergedVerts, mergedFaces) = GetMeshCounts(mesh);

        cmd.Undo();
        cmd.Execute();

        Assert.Equal(mergedVerts, mesh.Vertices.Count);
        Assert.Equal(mergedFaces, mesh.Faces.Count);
    }

    [Fact]
    public void Execute_WithMultipleVertices()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, _) = GetMeshCounts(mesh);
        var selected = mesh.Vertices.Take(4).ToList();
        var cmd = new MergeCommand(mesh, selected, MergeMode.AtCenter);

        cmd.Execute();

        Assert.Equal(origVerts - 3, mesh.Vertices.Count);
    }

    [Fact]
    public void Execute_PreservesFaceIntegrity()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var selected = new List<Vertex> { mesh.Vertices[0], mesh.Vertices[1] };
        var cmd = new MergeCommand(mesh, selected, MergeMode.AtCenter);

        cmd.Execute();

        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            Assert.True(verts.Count >= 3, "Face has fewer than 3 vertices after merge");
            Assert.All(verts, v => Assert.Contains(v, mesh.Vertices));
        }
    }
}
