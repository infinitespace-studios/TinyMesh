using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.Editor.Tools;
using Xunit;

namespace TinyMeshTests.Core;

public class WeightSymmetryTests
{
    private static WeightBrushTool CreateBrush(
        bool symmetry = true,
        MirrorAxis axis = MirrorAxis.X,
        float radius = 0.3f,
        float strength = 1.0f)
    {
        return new WeightBrushTool(new CommandStack())
        {
            ActiveBoneId = 0,
            BrushMode = WeightBrushMode.Add,
            Radius = radius,
            Strength = strength,
            Falloff = 1.0f,
            SymmetryEnabled = symmetry,
            SymmetryAxis = axis,
        };
    }

    [Fact]
    public void SymmetryPaint_MirrorsAcrossX()
    {
        // Cube vertices are at ±0.5 on each axis. Brush at (0.5,0,0) with
        // radius 1.0 reaches +X verts (~0.71 away) but not -X verts (~1.22 away).
        var mesh = PrimitiveFactory.CreateCube();
        var brush = CreateBrush(symmetry: true, axis: MirrorAxis.X, radius: 1.0f);

        brush.ApplyBrush(mesh, new Vector3(0.5f, 0f, 0f));

        var positiveX = mesh.Vertices.Where(v => v.Position.X > 0.4f).ToList();
        var negativeX = mesh.Vertices.Where(v => v.Position.X < -0.4f).ToList();

        Assert.NotEmpty(positiveX);
        Assert.NotEmpty(negativeX);

        foreach (var v in positiveX)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id),
                $"Vertex at {v.Position} on +X should have weight");
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }

        foreach (var v in negativeX)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id),
                $"Mirrored vertex at {v.Position} on -X should have weight");
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }
    }

    [Fact]
    public void SymmetryPaint_MirrorsAcrossY()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var brush = CreateBrush(symmetry: true, axis: MirrorAxis.Y, radius: 1.0f);

        brush.ApplyBrush(mesh, new Vector3(0f, 0.5f, 0f));

        var positiveY = mesh.Vertices.Where(v => v.Position.Y > 0.4f).ToList();
        var negativeY = mesh.Vertices.Where(v => v.Position.Y < -0.4f).ToList();

        Assert.NotEmpty(positiveY);
        Assert.NotEmpty(negativeY);

        foreach (var v in positiveY)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }

        foreach (var v in negativeY)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }
    }

    [Fact]
    public void SymmetryPaint_MirrorsAcrossZ()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var brush = CreateBrush(symmetry: true, axis: MirrorAxis.Z, radius: 1.0f);

        brush.ApplyBrush(mesh, new Vector3(0f, 0f, 0.5f));

        var positiveZ = mesh.Vertices.Where(v => v.Position.Z > 0.4f).ToList();
        var negativeZ = mesh.Vertices.Where(v => v.Position.Z < -0.4f).ToList();

        Assert.NotEmpty(positiveZ);
        Assert.NotEmpty(negativeZ);

        foreach (var v in positiveZ)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }

        foreach (var v in negativeZ)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }
    }

    [Fact]
    public void SymmetryDisabled_OnlyPaintsOriginal()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var brush = CreateBrush(symmetry: false, radius: 1.0f);

        brush.ApplyBrush(mesh, new Vector3(0.5f, 0f, 0f));

        var positiveX = mesh.Vertices.Where(v => v.Position.X > 0.4f).ToList();
        var negativeX = mesh.Vertices.Where(v => v.Position.X < -0.4f).ToList();

        Assert.NotEmpty(positiveX);
        Assert.NotEmpty(negativeX);

        // Only +X side should be painted
        foreach (var v in positiveX)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) > 0f);
        }

        // -X side should NOT be painted (radius 1.0 from (0.5,0,0) doesn't reach (-0.5,±0.5,±0.5) at ~1.22 dist)
        foreach (var v in negativeX)
        {
            bool hasWeight = mesh.VertexWeights.TryGetValue(v.Id, out var bw)
                             && bw.GetWeight(0) > 0f;
            Assert.False(hasWeight,
                $"Vertex at {v.Position} on -X should not have weight when symmetry is off");
        }
    }

    [Fact]
    public void SymmetryPaint_CenterVertex_PaintedOnce()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var brush = CreateBrush(symmetry: true, axis: MirrorAxis.X, radius: 10f);

        brush.ApplyBrush(mesh, Vector3.Zero);

        // All vertices should have weights (large radius covers everything)
        foreach (var v in mesh.Vertices)
        {
            Assert.True(mesh.VertexWeights.ContainsKey(v.Id));
            float w = mesh.VertexWeights[v.Id].GetWeight(0);
            Assert.True(w > 0f);
            // Weight should still be normalized
            var bw = mesh.VertexWeights[v.Id];
            float sum = bw.Weight0 + bw.Weight1 + bw.Weight2 + bw.Weight3;
            Assert.InRange(sum, 0.99f, 1.01f);
        }
    }

    [Fact]
    public void SymmetryPaint_SubtractMode_MirrorsBothSides()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Pre-fill weights with two bones so subtract is meaningful
        foreach (var v in mesh.Vertices)
        {
            var bw = new BoneWeight(0, 0.8f);
            bw.SetWeight(1, 0.2f);
            bw.Normalize();
            mesh.VertexWeights[v.Id] = bw;
        }

        var brush = CreateBrush(symmetry: true, axis: MirrorAxis.X, radius: 1.0f);
        brush.BrushMode = WeightBrushMode.Subtract;
        brush.ApplyBrush(mesh, new Vector3(0.5f, 0f, 0f));

        var positiveX = mesh.Vertices.Where(v => v.Position.X > 0.4f).ToList();
        var negativeX = mesh.Vertices.Where(v => v.Position.X < -0.4f).ToList();

        // Both sides should have reduced weight
        foreach (var v in positiveX)
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) < 0.8f);

        foreach (var v in negativeX)
            Assert.True(mesh.VertexWeights[v.Id].GetWeight(0) < 0.8f);
    }
}
