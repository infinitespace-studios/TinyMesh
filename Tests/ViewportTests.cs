using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Tests.Fixtures;
using TinyMesh.UI.Panels;
using TinyMesh.UI;

namespace TinyMesh.Tests;
/// <summary>
/// Tests that demonstrate rendering capabilities in a headless environment.
/// These tests prove that actual drawing operations work correctly
/// </summary>
[Collection("GraphicsTest")]
public class ViewportTests
{
    private readonly GraphicsTestFixture _graphicsFixture;

    public ViewportTests(GraphicsTestFixture graphicsFixture)
    {
        _graphicsFixture = graphicsFixture;
    }

    [Fact]
    public void Viewport_GetViewport_ShouldReturnCorrectDimensions()
    {
        var viewportPanel = new ViewportPanel(_graphicsFixture.GraphicsDevice);
        var viewport = viewportPanel.GetViewport();
        Assert.NotNull(viewport);
        Assert.Equal(_graphicsFixture.GraphicsDevice.Viewport.Width, viewport.Width);
        Assert.Equal(_graphicsFixture.GraphicsDevice.Viewport.Height, viewport.Height);
    }

    [Fact]
    public void Viewport_Render_ShouldDrawToRenderTarget()
    {
        var _uiBackend = new ImGuiBackend();
        _uiBackend.Initialize(_graphicsFixture.Game);
        var viewportPanel = new ViewportPanel(_graphicsFixture.GraphicsDevice);
        _graphicsFixture.GraphicsDevice.Clear(Color.CornflowerBlue);
        var gameTime = new GameTime();
        _uiBackend.BeginFrame(gameTime);
        viewportPanel.Begin(_graphicsFixture.GraphicsDevice);
        viewportPanel.End(_graphicsFixture.GraphicsDevice);
        _uiBackend.EndFrame();
        int w = _graphicsFixture.GraphicsDevice.PresentationParameters.BackBufferWidth;
        int h = _graphicsFixture.GraphicsDevice.PresentationParameters.BackBufferHeight;
        // Read back pixels to verify drawing
        Color[] data = new Color[w * h];
        _graphicsFixture.GraphicsDevice.GetBackBufferData(data);
        // Check that the center pixel is not the clear color, indicating something was drawn
        Assert.NotEqual(Color.CornflowerBlue, data[(h / 2) * w + (w / 2)]);
    }
}