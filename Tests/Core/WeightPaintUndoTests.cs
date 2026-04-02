using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class WeightPaintUndoTests
{
    private static (HalfEdgeMesh mesh, Armature armature, CommandStack stack) Setup()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var armature = new Armature("TestArmature");
        armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        armature.AddBone("Child", Vector3.UnitY, new Vector3(0, 2, 0), armature.Bones[0]);
        armature.ComputeBindMatrices();
        return (mesh, armature, new CommandStack());
    }

    [Fact]
    public void WeightPaint_Undo_RestoresWeights()
    {
        var (mesh, _, stack) = Setup();

        // Set initial weights on all vertices
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.6f);
            bw.SetWeight(1, 0.4f);
            mesh.VertexWeights[v.Id] = bw;
        }

        var originalWeights = new Dictionary<int, BoneWeight>(mesh.VertexWeights);

        // Simulate a paint stroke via command
        var cmd = new WeightPaintCommand(mesh);
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.2f);
            bw.SetWeight(1, 0.8f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }
        cmd.CaptureAfterState();
        stack.Execute(cmd);

        // Verify weights changed
        foreach (var v in mesh.Vertices)
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(1) > 0.6f);

        // Undo
        stack.Undo();

        // Verify original weights restored
        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            var expected = originalWeights[v.Id];
            var actual = mesh.VertexWeights[v.Id];
            Assert.Equal(expected.GetWeight(0), actual.GetWeight(0));
            Assert.Equal(expected.GetWeight(1), actual.GetWeight(1));
        }
    }

    [Fact]
    public void WeightPaint_Redo_ReappliesWeights()
    {
        var (mesh, _, stack) = Setup();

        // Set initial weights
        foreach (var v in mesh.Vertices)
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);

        // Paint stroke
        var cmd = new WeightPaintCommand(mesh);
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.3f);
            bw.SetWeight(1, 0.7f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }
        cmd.CaptureAfterState();
        stack.Execute(cmd);

        var paintedWeights = new Dictionary<int, BoneWeight>(mesh.VertexWeights);

        // Undo
        stack.Undo();
        foreach (var v in mesh.Vertices)
            Assert.Equal(1.0f, mesh.VertexWeights[v.Id].GetWeight(0));

        // Redo
        stack.Redo();
        foreach (var v in mesh.Vertices)
        {
            var expected = paintedWeights[v.Id];
            var actual = mesh.VertexWeights[v.Id];
            Assert.Equal(expected.GetWeight(0), actual.GetWeight(0));
            Assert.Equal(expected.GetWeight(1), actual.GetWeight(1));
        }
    }

    [Fact]
    public void WeightPaintCommand_CapturesFullState()
    {
        var (mesh, _, stack) = Setup();
        var vertexIds = mesh.Vertices.Select(v => v.Id).ToList();

        // Assign weights to only some vertices
        var subset = vertexIds.Take(vertexIds.Count / 2).ToList();
        foreach (var id in subset)
            mesh.VertexWeights[id] = new BoneWeight(0, 1.0f);

        // Create command capturing partial state
        var cmd = new WeightPaintCommand(mesh);

        // Paint all vertices
        foreach (var id in vertexIds)
        {
            var bw = new BoneWeight(1, 1.0f);
            mesh.VertexWeights[id] = bw;
        }
        cmd.CaptureAfterState();
        stack.Execute(cmd);

        // All vertices should have bone 1 weight
        Assert.Equal(vertexIds.Count, mesh.VertexWeights.Count);

        // Undo should restore the partial state
        stack.Undo();
        Assert.Equal(subset.Count, mesh.VertexWeights.Count);
        foreach (var id in subset)
            Assert.Equal(1.0f, mesh.VertexWeights[id].GetWeight(0));

        // Vertices not in subset should have no weights
        foreach (var id in vertexIds.Except(subset))
            Assert.False(mesh.VertexWeights.ContainsKey(id));
    }
}
