using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class DeleteCommandTests
{
    private static (int vertexCount, int faceCount, int edgeCount) GetMeshCounts(HalfEdgeMesh mesh)
        => (mesh.Vertices.Count, mesh.Faces.Count, mesh.HalfEdges.Count);

    // --- Face deletion ---

    [Fact]
    public void DeleteCommand_SingleFace_RemovesOneFace()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var origFaces = mesh.Faces.Count;
        var face = mesh.Faces.First();
        var cmd = new DeleteCommand(mesh, new List<Face> { face });

        cmd.Execute();

        Assert.Equal(origFaces - 1, mesh.Faces.Count);
        Assert.DoesNotContain(face, mesh.Faces);
    }

    [Fact]
    public void DeleteCommand_MultipleFaces_RemovesAllSpecified()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var origFaces = mesh.Faces.Count; // 6
        var facesToDelete = mesh.Faces.Take(3).ToList();
        var cmd = new DeleteCommand(mesh, facesToDelete);

        cmd.Execute();

        Assert.Equal(origFaces - 3, mesh.Faces.Count);
        foreach (var f in facesToDelete)
            Assert.DoesNotContain(f, mesh.Faces);
    }

    [Fact]
    public void DeleteCommand_AllFaces_LeavesEmptyMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var allFaces = mesh.Faces.ToList();
        var cmd = new DeleteCommand(mesh, allFaces);

        cmd.Execute();

        Assert.Empty(mesh.Faces);
    }

    // --- Undo / Redo ---

    [Fact]
    public void DeleteCommand_Undo_RestoresMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, origEdges) = GetMeshCounts(mesh);
        var face = mesh.Faces.First();
        var cmd = new DeleteCommand(mesh, new List<Face> { face });

        cmd.Execute();
        Assert.NotEqual(origFaces, mesh.Faces.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origEdges, mesh.HalfEdges.Count);
    }

    [Fact]
    public void DeleteCommand_Redo_DeletesAgain()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, _) = GetMeshCounts(mesh);
        var face = mesh.Faces.First();
        var cmd = new DeleteCommand(mesh, new List<Face> { face });

        // Execute
        cmd.Execute();
        var (vertsAfterDel, facesAfterDel, edgesAfterDel) = GetMeshCounts(mesh);
        Assert.Equal(origFaces - 1, facesAfterDel);

        // Undo – back to original
        cmd.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);

        // Redo – should return to deleted state
        cmd.Execute();
        Assert.Equal(vertsAfterDel, mesh.Vertices.Count);
        Assert.Equal(facesAfterDel, mesh.Faces.Count);
        Assert.Equal(edgesAfterDel, mesh.HalfEdges.Count);
    }

    [Fact]
    public void DeleteCommand_MultipleFaces_UndoRestoresAll()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, origEdges) = GetMeshCounts(mesh);
        var facesToDelete = mesh.Faces.Take(3).ToList();
        var cmd = new DeleteCommand(mesh, facesToDelete);

        cmd.Execute();
        Assert.Equal(origFaces - 3, mesh.Faces.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origEdges, mesh.HalfEdges.Count);
    }

    [Fact]
    public void DeleteCommand_AllFaces_UndoRestoresFully()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, origEdges) = GetMeshCounts(mesh);
        var allFaces = mesh.Faces.ToList();
        var cmd = new DeleteCommand(mesh, allFaces);

        cmd.Execute();
        Assert.Empty(mesh.Faces);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origEdges, mesh.HalfEdges.Count);
    }

    [Fact]
    public void DeleteCommand_AllFaces_RedoDeletesAgain()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var allFaces = mesh.Faces.ToList();
        var cmd = new DeleteCommand(mesh, allFaces);

        cmd.Execute();
        Assert.Empty(mesh.Faces);

        cmd.Undo();
        Assert.NotEmpty(mesh.Faces);

        cmd.Execute(); // redo via cached _after snapshot
        Assert.Empty(mesh.Faces);
    }

    // --- Edge deletion ---

    [Fact]
    public void DeleteCommand_Edges_RemovesFacesOnBothSides()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var origFaces = mesh.Faces.Count;
        var edge = mesh.HalfEdges.First(e => !e.IsBoundary);
        var cmd = new DeleteCommand(mesh, new List<HalfEdge> { edge }, isEdgeDelete: true);

        cmd.Execute();

        Assert.True(mesh.Faces.Count < origFaces);
    }

    [Fact]
    public void DeleteCommand_Edges_UndoRestores()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, origEdges) = GetMeshCounts(mesh);
        var edge = mesh.HalfEdges.First(e => !e.IsBoundary);
        var cmd = new DeleteCommand(mesh, new List<HalfEdge> { edge }, isEdgeDelete: true);

        cmd.Execute();
        Assert.NotEqual(origFaces, mesh.Faces.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origEdges, mesh.HalfEdges.Count);
    }

    // --- Vertex deletion ---

    [Fact]
    public void DeleteCommand_Vertices_RemovesVertexAndConnectedFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var origVerts = mesh.Vertices.Count;
        var origFaces = mesh.Faces.Count;
        var vertex = mesh.Vertices.First();
        var cmd = new DeleteCommand(mesh, new List<Vertex> { vertex }, 0);

        cmd.Execute();

        Assert.True(mesh.Vertices.Count < origVerts);
        Assert.True(mesh.Faces.Count < origFaces);
    }

    [Fact]
    public void DeleteCommand_Vertices_UndoRestores()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, origEdges) = GetMeshCounts(mesh);
        var vertex = mesh.Vertices.First();
        var cmd = new DeleteCommand(mesh, new List<Vertex> { vertex }, 0);

        cmd.Execute();
        Assert.NotEqual(origVerts, mesh.Vertices.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(origEdges, mesh.HalfEdges.Count);
    }

    // --- Description ---

    [Fact]
    public void DeleteCommand_FaceConstructor_SetsDescription()
    {
        var mesh = new HalfEdgeMesh();
        var cmd = new DeleteCommand(mesh, new List<Face>());
        Assert.Equal("Delete Faces", cmd.Description);
    }

    [Fact]
    public void DeleteCommand_EdgeConstructor_SetsDescription()
    {
        var mesh = new HalfEdgeMesh();
        var cmd = new DeleteCommand(mesh, new List<HalfEdge>(), isEdgeDelete: true);
        Assert.Equal("Delete Edges", cmd.Description);
    }

    [Fact]
    public void DeleteCommand_VertexConstructor_SetsDescription()
    {
        var mesh = new HalfEdgeMesh();
        var cmd = new DeleteCommand(mesh, new List<Vertex>(), 0);
        Assert.Equal("Delete Vertices", cmd.Description);
    }

    // --- Via CommandStack (integration-style) ---

    [Fact]
    public void DeleteCommand_ViaStack_UndoRedoCycle()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces, _) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        stack.Execute(new DeleteCommand(mesh, new List<Face> { face }));
        var facesAfterDel = mesh.Faces.Count;

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);

        stack.Redo();
        Assert.Equal(facesAfterDel, mesh.Faces.Count);
    }
}
