using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class WeightPaintCommandTests
{
    private static (HalfEdgeMesh mesh, Armature armature) CreateMeshWithArmature()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var armature = new Armature("TestArmature");
        armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        armature.AddBone("Child", Vector3.UnitY, new Vector3(0, 2, 0), armature.Bones[0]);
        armature.ComputeBindMatrices();
        return (mesh, armature);
    }

    private static void ApplyWeightsToMesh(HalfEdgeMesh mesh, int boneIndex, float weight)
    {
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(boneIndex, weight);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }
    }

    [Fact]
    public void Execute_AppliesWeightsToVertices()
    {
        var (mesh, _) = CreateMeshWithArmature();

        // Create command capturing initial (empty) state
        var cmd = new WeightPaintCommand(mesh);

        // Simulate painting: assign weights to all vertices
        ApplyWeightsToMesh(mesh, 0, 0.7f);

        cmd.CaptureAfterState();

        // Clear weights to simulate a fresh state, then re-execute
        mesh.VertexWeights.Clear();
        cmd.Execute();

        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id), $"Vertex {v.Id} should have weights after Execute");
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f, "Bone 0 weight should be positive");
        }
    }

    [Fact]
    public void Undo_RestoresPreviousWeights()
    {
        var (mesh, _) = CreateMeshWithArmature();

        // Set initial weights: bone 0 = 0.6, bone 1 = 0.4
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.6f);
            bw.SetWeight(1, 0.4f);
            mesh.VertexWeights[v.Id] = bw;
        }

        var originalWeights = new Dictionary<int, BoneWeight>(mesh.VertexWeights);

        // Create command (captures before state)
        var cmd = new WeightPaintCommand(mesh);

        // Simulate painting: change weights
        ApplyWeightsToMesh(mesh, 1, 0.9f);
        cmd.CaptureAfterState();

        // Undo should restore original weights
        cmd.Undo();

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
    public void Redo_ReappliesWeights()
    {
        var (mesh, _) = CreateMeshWithArmature();
        ApplyWeightsToMesh(mesh, 0, 1.0f);

        var cmd = new WeightPaintCommand(mesh);

        // Simulate painting: change bone 1 weight
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.3f);
            bw.SetWeight(1, 0.7f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }
        cmd.CaptureAfterState();

        var paintedWeights = new Dictionary<int, BoneWeight>(mesh.VertexWeights);

        // Undo -> Redo cycle
        cmd.Undo();
        foreach (var v in mesh.Vertices)
            Assert.Equal(1.0f, mesh.VertexWeights[v.Id].GetWeight(0));

        // Redo (re-execute)
        cmd.Execute();
        foreach (var v in mesh.Vertices)
        {
            var expected = paintedWeights[v.Id];
            var actual = mesh.VertexWeights[v.Id];
            Assert.Equal(expected.GetWeight(0), actual.GetWeight(0));
            Assert.Equal(expected.GetWeight(1), actual.GetWeight(1));
        }
    }

    [Fact]
    public void Execute_NormalizesWeights()
    {
        var (mesh, _) = CreateMeshWithArmature();

        var cmd = new WeightPaintCommand(mesh);

        // Assign pre-normalized weights then normalize
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.5f);
            bw.SetWeight(1, 0.3f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }
        cmd.CaptureAfterState();

        mesh.VertexWeights.Clear();
        cmd.Execute();

        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            var bw = mesh.VertexWeights[v.Id];
            float sum = bw.Weight0 + bw.Weight1 + bw.Weight2 + bw.Weight3;
            Assert.InRange(sum, 0.99f, 1.01f);
        }
    }

    [Fact]
    public void Execute_WithEmptyVertexList()
    {
        var mesh = new HalfEdgeMesh();

        var cmd = new WeightPaintCommand(mesh);
        cmd.CaptureAfterState();
        cmd.Execute();

        Assert.Empty(mesh.VertexWeights);

        // Undo on empty should be safe
        cmd.Undo();
        Assert.Empty(mesh.VertexWeights);
    }
}
