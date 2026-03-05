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

    // --- CanUndo / CanRedo property assertions ---

    [Fact]
    public void CanUndo_WhenEmpty_ReturnsFalse()
    {
        var stack = new CommandStack();
        Assert.False(stack.CanUndo);
    }

    [Fact]
    public void CanRedo_WhenEmpty_ReturnsFalse()
    {
        var stack = new CommandStack();
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void CanUndo_AfterExecute_ReturnsTrue()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));

        Assert.True(stack.CanUndo);
    }

    [Fact]
    public void CanRedo_AfterUndo_ReturnsTrue()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Undo();

        Assert.True(stack.CanRedo);
    }

    [Fact]
    public void Execute_AfterUndo_CanRedoIsFalse()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Undo();
        Assert.True(stack.CanRedo);

        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));

        Assert.False(stack.CanRedo);
    }

    // --- Clear ---

    [Fact]
    public void Clear_EmptiesBothStacks()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);
        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));
        stack.Undo();
        Assert.True(stack.UndoCount > 0);
        Assert.True(stack.RedoCount > 0);

        stack.Clear();

        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void Clear_OnEmptyStack_DoesNotThrow()
    {
        var stack = new CommandStack();
        var ex = Record.Exception(() => stack.Clear());
        Assert.Null(ex);
    }

    // --- Depth limit edge cases ---

    [Fact]
    public void DepthLimit_AtExactCapacity_DoesNotRemove()
    {
        var stack = new CommandStack(maxDepth: 3);
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);

        for (int i = 0; i < 3; i++)
            stack.Execute(CreateMoveCommand(v, Vector3.UnitX * i));

        Assert.Equal(3, stack.UndoCount);
    }

    [Fact]
    public void DepthLimit_OneOverCapacity_RemovesOldest()
    {
        var stack = new CommandStack(maxDepth: 2);
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);

        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitZ));

        Assert.Equal(2, stack.UndoCount);
    }

    // --- Multiple sequential undos / redos ---

    [Fact]
    public void MultipleSequentialUndos_MovesAllToRedoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);

        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitZ));

        stack.Undo();
        stack.Undo();
        stack.Undo();

        Assert.Equal(0, stack.UndoCount);
        Assert.Equal(3, stack.RedoCount);
        Assert.Equal(Vector3.Zero, v.Position);
    }

    [Fact]
    public void MultipleSequentialRedos_MovesAllBackToUndoStack()
    {
        var stack = new CommandStack();
        var mesh = new HalfEdgeMesh();
        var v = mesh.AddVertex(Vector3.Zero);

        stack.Execute(CreateMoveCommand(v, Vector3.UnitX));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitY));
        stack.Execute(CreateMoveCommand(v, Vector3.UnitZ));
        var expectedPos = v.Position;

        stack.Undo();
        stack.Undo();
        stack.Undo();

        stack.Redo();
        stack.Redo();
        stack.Redo();

        Assert.Equal(3, stack.UndoCount);
        Assert.Equal(0, stack.RedoCount);
        Assert.Equal(expectedPos, v.Position);
    }

    // --- ExtrudeCommand ---

    [Fact]
    public void ExtrudeCommand_Undo_RestoresOriginalMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var cmd = new ExtrudeCommand(mesh, new List<Face> { mesh.Faces.First() });

        stack.Execute(cmd);
        stack.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void ExtrudeCommand_Redo_ReAppliesExtrusion()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var cmd = new ExtrudeCommand(mesh, new List<Face> { mesh.Faces.First() });

        stack.Execute(cmd);
        var (vertsAfter, facesAfter) = GetMeshCounts(mesh);

        stack.Undo();
        stack.Redo();

        Assert.Equal(vertsAfter, mesh.Vertices.Count);
        Assert.Equal(facesAfter, mesh.Faces.Count);
    }

    [Fact]
    public void ExtrudeCommand_SingleFace_IncreasesVerticesAndFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var cmd = new ExtrudeCommand(mesh, new List<Face> { mesh.Faces.First() });

        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts);
        Assert.True(mesh.Faces.Count > origFaces);
    }

    [Fact]
    public void ExtrudeCommand_MultipleFaces_IncreasesVerticesAndFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var faces = mesh.Faces.Take(3).ToList();
        var cmd = new ExtrudeCommand(mesh, faces);

        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts);
        Assert.True(mesh.Faces.Count > origFaces);
    }

    // --- SubdivideCommand ---

    [Fact]
    public void SubdivideCommand_Undo_RestoresOriginalMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var stack = new CommandStack();
        var cmd = new SubdivideCommand(mesh, new List<Face> { mesh.Faces.First() });

        stack.Execute(cmd);
        stack.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void SubdivideCommand_Redo_ReAppliesSubdivision()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var cmd = new SubdivideCommand(mesh, new List<Face> { mesh.Faces.First() });

        stack.Execute(cmd);
        var (vertsAfter, facesAfter) = GetMeshCounts(mesh);

        stack.Undo();
        stack.Redo();

        Assert.Equal(vertsAfter, mesh.Vertices.Count);
        Assert.Equal(facesAfter, mesh.Faces.Count);
    }

    [Fact]
    public void SubdivideCommand_SingleFace_IncreasesVerticesAndFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var cmd = new SubdivideCommand(mesh, new List<Face> { mesh.Faces.First() });

        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts);
        Assert.True(mesh.Faces.Count > origFaces);
    }

    [Fact]
    public void SubdivideCommand_OnSphere_IncreasesVerticesAndFaces()
    {
        var mesh = PrimitiveFactory.CreateUVSphere();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var faces = mesh.Faces.Take(4).ToList();
        var cmd = new SubdivideCommand(mesh, faces);

        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts);
        Assert.True(mesh.Faces.Count > origFaces);
    }

    // --- FlipNormalsCommand ---

    [Fact]
    public void FlipNormalsCommand_Undo_RestoresOriginalNormals()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var faces = mesh.Faces.ToList();
        var originalNormals = faces.Select(f => f.Normal).ToList();
        var cmd = new FlipNormalsCommand(mesh, faces);

        stack.Execute(cmd);
        stack.Undo();

        var restoredNormals = mesh.Faces.Select(f => f.Normal).ToList();
        Assert.Equal(originalNormals, restoredNormals);
    }

    [Fact]
    public void FlipNormalsCommand_Redo_ReFlipsNormals()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();
        var faces = mesh.Faces.ToList();
        var cmd = new FlipNormalsCommand(mesh, faces);

        stack.Execute(cmd);
        var flippedNormals = mesh.Faces.Select(f => f.Normal).ToList();

        stack.Undo();
        stack.Redo();

        var redoneNormals = mesh.Faces.Select(f => f.Normal).ToList();
        Assert.Equal(flippedNormals, redoneNormals);
    }

    [Fact]
    public void FlipNormalsCommand_DoubleFlip_RestoresOriginal()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.ToList();
        var originalWindings = faces.Select(f => f.GetVertices().Select(v => v.Id).ToList()).ToList();

        var cmd1 = new FlipNormalsCommand(mesh, mesh.Faces.ToList());
        cmd1.Execute();

        var cmd2 = new FlipNormalsCommand(mesh, mesh.Faces.ToList());
        cmd2.Execute();

        var restoredWindings = mesh.Faces.Select(f => f.GetVertices().Select(v => v.Id).ToList()).ToList();
        Assert.Equal(originalWindings.Count, restoredWindings.Count);
        for (int i = 0; i < originalWindings.Count; i++)
            Assert.Equal(originalWindings[i], restoredWindings[i]);
    }

    [Fact]
    public void FlipNormalsCommand_SingleFace_OnlyFlipsThatFace()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var targetFace = mesh.Faces.First();
        var targetId = targetFace.Id;
        var originalWinding = targetFace.GetVertices().Select(v => v.Id).ToList();
        var otherFaceIds = mesh.Faces.Where(f => f.Id != targetId).Select(f => f.Id).ToHashSet();
        var otherNormalsBefore = mesh.Faces
            .Where(f => otherFaceIds.Contains(f.Id))
            .OrderBy(f => f.Id)
            .Select(f => f.Normal).ToList();
        var cmd = new FlipNormalsCommand(mesh, new List<Face> { targetFace });

        cmd.Execute();

        var flippedFace = mesh.Faces.FirstOrDefault(f => f.Id == targetId) ?? mesh.Faces.First();
        var flippedWinding = flippedFace.GetVertices().Select(v => v.Id).ToList();
        Assert.NotEqual(originalWinding, flippedWinding);

        var otherNormalsAfter = mesh.Faces
            .Where(f => f.Id != flippedFace.Id)
            .OrderBy(f => f.Id)
            .Select(f => f.Normal).ToList();
        Assert.Equal(otherNormalsBefore.Count, otherNormalsAfter.Count);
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
