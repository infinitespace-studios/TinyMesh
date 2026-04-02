using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Tools;
using Xunit;

namespace TinyMeshTests.Core;

public class WeightPaintTests
{
    [Fact]
    public void ApplyBrush_AddMode_SetsWeight()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = 0, BrushMode = WeightBrushMode.Add, Radius = 10f, Strength = 0.5f };
        tool.ApplyBrush(mesh, Vector3.Zero);

        // All vertices should have some weight for bone 0
        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }
    }

    [Fact]
    public void ApplyBrush_SubtractMode_ReducesWeight()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        // Set up two bones so normalization doesn't push single bone back to 1.0
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.8f);
            bw.SetWeight(1, 0.2f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }

        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = 0, BrushMode = WeightBrushMode.Subtract, Radius = 10f, Strength = 0.3f };
        tool.ApplyBrush(mesh, Vector3.Zero);

        foreach (var v in mesh.Vertices)
        {
            float w = mesh.VertexWeights[v.Id].GetWeight(0);
            Assert.True(w < 0.8f, $"Weight should be reduced from 0.8: {w}");
        }
    }

    [Fact]
    public void ApplyBrush_OutOfRadius_NotAffected()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = 0, BrushMode = WeightBrushMode.Add, Radius = 0.001f, Strength = 1.0f };
        tool.ApplyBrush(mesh, new Vector3(100, 0, 100));

        // All vertices are at the origin area, brush is far away
        foreach (var v in mesh.Vertices)
        {
            if (mesh.VertexWeights.TryGetValue(v.Id, out var bw))
                Assert.True(bw.GetWeight(0) == 0f);
        }
    }

    [Fact]
    public void ApplyBrushToFaces_SetsWeightOnFaceVertices()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = 0, BrushMode = WeightBrushMode.Add, Strength = 0.5f };
        var faces = new[] { mesh.Faces[0] };
        tool.ApplyBrushToFaces(mesh, faces);

        foreach (var v in mesh.Faces[0].GetVertices())
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }
    }

    [Fact]
    public void ApplyBrush_NormalizesWeights()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = 0, BrushMode = WeightBrushMode.Add, Radius = 10f, Strength = 0.5f };
        tool.ApplyBrush(mesh, Vector3.Zero);

        foreach (var v in mesh.Vertices)
        {
            if (mesh.VertexWeights.TryGetValue(v.Id, out var bw))
            {
                float sum = bw.Weight0 + bw.Weight1 + bw.Weight2 + bw.Weight3;
                Assert.InRange(sum, 0.99f, 1.01f);
            }
        }
    }

    [Fact]
    public void BoneWeight_Normalize_AllZero_DefaultsToFirst()
    {
        var bw = new BoneWeight();
        bw.Normalize();
        Assert.Equal(1f, bw.Weight0);
    }

    [Fact]
    public void ApplyBrush_NoBoneId_DoesNothing()
    {
        var mesh = PrimitiveFactory.CreatePlane();
        var tool = new WeightBrushTool(new CommandStack()) { ActiveBoneId = -1, BrushMode = WeightBrushMode.Add, Radius = 10f, Strength = 1.0f };
        tool.ApplyBrush(mesh, Vector3.Zero);

        Assert.Empty(mesh.VertexWeights);
    }
}
