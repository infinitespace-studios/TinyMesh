using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class CommandStackTests
{
    private static TransformCommand CreateMoveCommand(Vertex vertex, Vector3 offset)
    {
        var before = vertex.Position;
        var after = vertex.Position + offset;
        return new TransformCommand("Move", new List<(Vertex, Vector3, Vector3)>
        {
            (vertex, before, after)
        });
    }

    private static (int vertexCount, int faceCount) GetMeshCounts(HalfEdgeMesh mesh)
        => (mesh.Vertices.Count, mesh.Faces.Count);

    // --- CommandStack basic behavior ---

    [Fact]
    public void Execute_AddsToUndoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        var cmd = CreateMoveCommand(v, Vector3.UnitX);

        stack.Execute(cmd);

        Assert.Equal(1, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
    }

    [Fact]
    public void Undo_MovesCommandToRedoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));

        stack.Undo();

        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(1, stack.RedoCount);
    }

    [Fact]
    public void Redo_MovesCommandBackToUndoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Undo();

        stack.Redo();

        Assert.Equal(1, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
    }

    [Fact]
    public void Undo_WhenEmpty_DoesNothing()
    {
        var stack = new CommandStack();

        stack.Undo();

        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
    }

    [Fact]
    public void Redo_WhenEmpty_DoesNothing()
    {
        var stack = new CommandStack();

        stack.Redo();

        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
    }

    [Fact]
    public void Execute_AfterUndo_ClearsRedoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Undo();
        Assert.Equal(1, stack.RedoCount);

        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));

        Assert.Equal(1, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
    }

    [Fact]
    public void DepthLimit_RemovesOldestCommand()
    {
        var stack = new CommandStack(maxDepth: 3);
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);

        for (int i = 0; i < 5; i++)
            stack.Execute(CreateMoveCommand(v, Vector3.UnitX * i));

        Assert.Equal(3, stack.UndoCount);
    }

    // --- TransformCommand ---

    [Fact]
    public void TransformCommand_Execute_MovesVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        var cmd = CreateMoveCommand(v, new Vector3(1, 2, 3));

        cmd.Execute();

        Assert.Equal(new Vector3(1, 2, 3), v.Position);
    }

    [Fact]
    public void TransformCommand_Undo_RestoresPositions()
    {
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        var cmd = CreateMoveCommand(v, new Vector3(1, 2, 3));
        cmd.Execute();

        cmd.Undo();

        Assert.Equal(Vector3.Zero, v.Position);
    }

    [Fact]
    public void TransformCommand_UndoRedo_RoundTrip()
    {
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        var cmd = CreateMoveCommand(v, new Vector3(5, 0, 0));
        cmd.Execute();
        Assert.Equal(new Vector3(5, 0, 0), v.Position);

        cmd.Undo();
        Assert.Equal(Vector3.Zero, v.Position);

        cmd.Execute();
        Assert.Equal(new Vector3(5, 0, 0), v.Position);
    }

    // --- Mesh command tests (test via CommandStack) ---

    [Fact]
    public void ExtrudeCommand_UndoRestoresMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        var cmd = new ExtrudeCommand(mesh, new List<Face> { face });

        stack.Execute(cmd);
        Assert.NotEqual(origFaces, mesh.Faces.Count);

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void SubdivideCommand_UndoRestoresMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        var cmd = new SubdivideCommand(mesh, new List<Face> { face });

        stack.Execute(cmd);
        Assert.NotEqual(origFaces, mesh.Faces.Count);

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void DeleteCommand_UndoRestoresMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        var cmd = new DeleteCommand(mesh, new List<Face> { face });

        stack.Execute(cmd);
        Assert.Equal(origFaces - 1, mesh.Faces.Count);

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void FlipNormalsCommand_UndoRestoresNormals()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        var originalWindingOrder = face.GetVertices().Select(v => v.Id).ToList();
        var cmd = new FlipNormalsCommand(mesh, new List<Face> { face });

        stack.Execute(cmd);
        // After flip, the face was replaced; get the face at the same position
        var flippedFace = mesh.Faces.First();
        var flippedOrder = flippedFace.GetVertices().Select(v => v.Id).ToList();
        Assert.NotEqual(originalWindingOrder, flippedOrder);

        stack.Undo();
        var restoredFace = mesh.Faces.First();
        var restoredOrder = restoredFace.GetVertices().Select(v => v.Id).ToList();
        Assert.Equal(originalWindingOrder, restoredOrder);
    }

    [Fact]
    public void DuplicateCommand_UndoRemovesDuplicate()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var face = mesh.Faces.First();
        var cmd = new DuplicateCommand(mesh, new List<Face> { face });

        stack.Execute(cmd);
        Assert.True(mesh.Faces.Count > origFaces);
        Assert.True(mesh.Vertices.Count > origVerts);

        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    // --- Multi-step undo/redo ---

    [Fact]
    public void MultipleCommands_UndoAll_RestoresOriginal()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();

        // Command 1: Delete a face
        var face1 = mesh.Faces.First();
        stack.Execute(new DeleteCommand(mesh, new List<Face> { face1 }));

        // Command 2: Subdivide a face
        var face2 = mesh.Faces.First();
        stack.Execute(new SubdivideCommand(mesh, new List<Face> { face2 }));

        // Command 3: Duplicate a face
        var face3 = mesh.Faces.First();
        stack.Execute(new DuplicateCommand(mesh, new List<Face> { face3 }));

        Assert.Equal(3, stack.UndoCount);

        // Undo all 3
        stack.Undo();
        stack.Undo();
        stack.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(3, stack.RedoCount);
    }

    [Fact]
    public void UndoRedo_Interleaved_MaintainsCorrectState()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var (origVerts, origFaces) = GetMeshCounts(mesh);

        // Execute A: delete a face
        var faceA = mesh.Faces.First();
        stack.Execute(new DeleteCommand(mesh, new List<Face> { faceA }));
        var (vertsAfterA, facesAfterA) = GetMeshCounts(mesh);
        Assert.Equal(origFaces - 1, facesAfterA);

        // Execute B: duplicate a face
        var faceB = mesh.Faces.First();
        stack.Execute(new DuplicateCommand(mesh, new List<Face> { faceB }));
        var (vertsAfterB, facesAfterB) = GetMeshCounts(mesh);

        // Undo B -> back to state after A
        stack.Undo();
        Assert.Equal(vertsAfterA, mesh.Vertices.Count);
        Assert.Equal(facesAfterA, mesh.Faces.Count);

        // Redo B -> back to state after B
        stack.Redo();
        Assert.Equal(vertsAfterB, mesh.Vertices.Count);
        Assert.Equal(facesAfterB, mesh.Faces.Count);

        // Undo B again
        stack.Undo();
        Assert.Equal(vertsAfterA, mesh.Vertices.Count);
        Assert.Equal(facesAfterA, mesh.Faces.Count);

        // Undo A -> back to original
        stack.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }
}
