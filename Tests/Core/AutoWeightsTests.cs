using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Texturing;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMeshTests.Core;

[Collection("GraphicsTest")]
public class AutoWeightsTests
{
    private readonly GraphicsTestFixture _fixture;
    public AutoWeightsTests(GraphicsTestFixture fixture) { _fixture = fixture; }

    private (HalfEdgeMesh mesh, Armature armature) CreateTestSetup()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var armature = new Armature();
        // Bone along Y axis through center of cube
        armature.AddBone("Root", new Vector3(0, -1, 0), new Vector3(0, 0, 0));
        armature.AddBone("Tip", new Vector3(0, 0, 0), new Vector3(0, 1, 0), armature.Bones[0]);
        armature.ComputeBindMatrices();
        return (mesh, armature);
    }

    [Fact]
    public void AutoWeights_AssignsNonZeroWeights()
    {
        var (mesh, armature) = CreateTestSetup();
        AutoWeights.Generate(mesh, armature);

        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id),
                $"Vertex {v.Id} should have weights");
            var bw = mesh.VertexWeights[v.Id];
            float total = bw.Weight0 + bw.Weight1 + bw.Weight2 + bw.Weight3;
            Assert.True(total > 0.99f && total < 1.01f,
                $"Weights should be normalized, got {total}");
        }
    }

    [Fact]
    public void AutoWeights_CloserBoneGetsMoreWeight()
    {
        var (mesh, armature) = CreateTestSetup();
        AutoWeights.Generate(mesh, armature);

        // Bottom vertices (y < 0) should have more weight on bone 0 (Root)
        // Top vertices (y > 0) should have more weight on bone 1 (Tip)
        var bottomVert = mesh.Vertices.First(v => v.Position.Y < -0.3f);
        var topVert = mesh.Vertices.First(v => v.Position.Y > 0.3f);

        var bwBottom = mesh.VertexWeights[bottomVert.Id];
        var bwTop = mesh.VertexWeights[topVert.Id];

        // Root bone (id 0) should dominate bottom vertex
        float rootWeightBottom = bwBottom.GetWeight(armature.Bones[0].Id);
        float tipWeightBottom = bwBottom.GetWeight(armature.Bones[1].Id);
        Assert.True(rootWeightBottom > tipWeightBottom);

        // Tip bone (id 1) should dominate top vertex
        float rootWeightTop = bwTop.GetWeight(armature.Bones[0].Id);
        float tipWeightTop = bwTop.GetWeight(armature.Bones[1].Id);
        Assert.True(tipWeightTop > rootWeightTop);
    }

    [Fact]
    public void AutoWeights_SelectedVerticesOnly()
    {
        var (mesh, armature) = CreateTestSetup();
        var subset = mesh.Vertices.Take(4).Select(v => v.Id).ToHashSet();

        AutoWeights.Generate(mesh, armature, subset);

        foreach (var v in mesh.Vertices)
        {
            if (subset.Contains(v.Id))
                Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            else
                Assert.False(mesh.VertexWeights.ContainsKey(v.Id));
        }
    }

    [Fact]
    public void AutoWeights_SingleBone_AllWeightOnThatBone()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var armature = new Armature();
        armature.AddBone("Only", new Vector3(0, -1, 0), new Vector3(0, 1, 0));
        armature.ComputeBindMatrices();

        AutoWeights.Generate(mesh, armature);

        foreach (var v in mesh.Vertices)
        {
            var bw = mesh.VertexWeights[v.Id];
            Assert.Equal(1.0f, bw.Weight0, 3);
        }
    }
}
