using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Editor;
using TinyMesh.Editor.Texturing;
using TinyMesh.Core.Primitives;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Core;

[Collection("GraphicsTest")]
public class TextureManagerTests
{
    private readonly GraphicsTestFixture _fixture;

    public TextureManagerTests(GraphicsTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void NewObject_UsesPaletteMode()
    {
        var obj = new SceneObject("Test", PrimitiveFactory.CreateCube());
        Assert.True(obj.UsesPaletteMode);
        Assert.Null(obj.Texture);
    }

    [Fact]
    public void AssignTexture_DisablesPaletteMode()
    {
        var obj = new SceneObject("Test", PrimitiveFactory.CreateCube());
        var tex = new Texture2D(_fixture.Game.GraphicsDevice, 2, 2);
        obj.Texture = tex;
        Assert.False(obj.UsesPaletteMode);
        tex.Dispose();
    }

    [Fact]
    public void UnassignTexture_RevertsToPalette()
    {
        var obj = new SceneObject("Test", PrimitiveFactory.CreateCube());
        var tex = new Texture2D(_fixture.Game.GraphicsDevice, 2, 2);
        obj.Texture = tex;
        Assert.False(obj.UsesPaletteMode);

        obj.Texture = null;
        Assert.True(obj.UsesPaletteMode);
        tex.Dispose();
    }

    [Fact]
    public void TextureManager_Dispose_CleansUp()
    {
        using var manager = new TextureManager(_fixture.Game.GraphicsDevice);
        // Just verify it doesn't throw
    }
}
