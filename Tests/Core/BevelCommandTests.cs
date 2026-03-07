using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Tests.Core;

public class BevelCommandTests
{
    private static HalfEdgeMesh CreateTwoQuadMesh(out HalfEdge sharedEdge)
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v4 = mesh.AddVertex(new Vector3(2, 0, 0));
        var v5 = mesh.AddVertex(new Vector3(2, 1, 0));
        mesh.AddFace(v0, v1, v2, v3);
        mesh.AddFace(v1, v4, v5, v2);
        mesh.RecalculateNormals();
        sharedEdge = mesh.FindEdge(v1, v2);
        return mesh;
    }

    [Fact]
    public void Execute_AppliesBevel()
    {
        var mesh = CreateTwoQuadMesh(out var edge);
        int origVerts = mesh.Vertices.Count;
        int origFaces = mesh.Faces.Count;

        var cmd = new BevelCommand(mesh, new List<HalfEdge> { edge }, 0.2f);
        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts);
        Assert.True(mesh.Faces.Count > origFaces);
    }

    [Fact]
    public void Undo_RestoresOriginalMesh()
    {
        var mesh = CreateTwoQuadMesh(out var edge);
        int origVerts = mesh.Vertices.Count;
        int origFaces = mesh.Faces.Count;

        var cmd = new BevelCommand(mesh, new List<HalfEdge> { edge }, 0.2f);
        cmd.Execute();

        Assert.NotEqual(origVerts, mesh.Vertices.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void Redo_ReappliesBevel()
    {
        var mesh = CreateTwoQuadMesh(out var edge);

        var cmd = new BevelCommand(mesh, new List<HalfEdge> { edge }, 0.2f);
        cmd.Execute();
        int beveledVerts = mesh.Vertices.Count;
        int beveledFaces = mesh.Faces.Count;

        cmd.Undo();
        Assert.NotEqual(beveledVerts, mesh.Vertices.Count);

        cmd.Execute(); // redo
        Assert.Equal(beveledVerts, mesh.Vertices.Count);
        Assert.Equal(beveledFaces, mesh.Faces.Count);
    }

    [Fact]
    public void CommandStack_UndoRedo_RoundTrip()
    {
        var mesh = CreateTwoQuadMesh(out var edge);
        int origVerts = mesh.Vertices.Count;
        var stack = new CommandStack();

        var cmd = new BevelCommand(mesh, new List<HalfEdge> { edge }, 0.2f);
        stack.Execute(cmd);

        Assert.True(mesh.Vertices.Count > origVerts);

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);

        stack.Redo();
        Assert.True(mesh.Vertices.Count > origVerts);
    }
}
