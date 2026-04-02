using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Texturing;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Core;

[Collection("GraphicsTest")]
public class UVUnwrapCommandTests
{
    private readonly GraphicsTestFixture _fixture;
    public UVUnwrapCommandTests(GraphicsTestFixture fixture) { _fixture = fixture; }

    [Fact]
    public void Execute_AppliesUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), "box");
        cmd.Execute();
        Assert.True(mesh.HasPerVertexUVs);
    }

    [Fact]
    public void Undo_RestoresOriginalState()
    {
        var mesh = PrimitiveFactory.CreateCube();
        Assert.False(mesh.HasPerVertexUVs);

        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), "box");
        cmd.Execute();
        Assert.True(mesh.HasPerVertexUVs);

        cmd.Undo();
        Assert.False(mesh.HasPerVertexUVs);
    }

    [Fact]
    public void Redo_ReappliesUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), "planar");
        cmd.Execute();
        var uvAfter = mesh.HalfEdgeUVs.ToDictionary(kv => kv.Key, kv => kv.Value);

        cmd.Undo();
        Assert.False(mesh.HasPerVertexUVs);

        cmd.Execute(); // redo
        Assert.True(mesh.HasPerVertexUVs);
        foreach (var (id, uv) in uvAfter)
            Assert.Equal(uv, mesh.HalfEdgeUVs[id]);
    }

    [Fact]
    public void CommandStack_UndoRedo_Works()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var stack = new CommandStack();

        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), "box");
        stack.Execute(cmd);
        Assert.True(mesh.HasPerVertexUVs);

        stack.Undo();
        Assert.False(mesh.HasPerVertexUVs);

        stack.Redo();
        Assert.True(mesh.HasPerVertexUVs);
    }

    [Theory]
    [InlineData("planar")]
    [InlineData("box")]
    [InlineData("cylindrical")]
    [InlineData("spherical")]
    [InlineData("reset")]
    public void AllMethods_ProduceUVs(string method)
    {
        var mesh = PrimitiveFactory.CreateCube();
        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), method);
        cmd.Execute();
        Assert.True(mesh.HasPerVertexUVs);
    }

    [Fact]
    public void PlanarWithAxis_Works()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var cmd = new UVUnwrapCommand(mesh, mesh.Faces.ToList(), "planar", ProjectionAxis.X);
        cmd.Execute();
        Assert.True(mesh.HasPerVertexUVs);
    }
}
