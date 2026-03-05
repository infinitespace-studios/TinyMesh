using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class SlideToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly SlideTool _tool;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));

    public SlideToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        _tool = new SlideTool();
        _tool.OnActivate();
        _selection.CurrentMode = SelectionMode.Vertex;
    }

    private void DoubleTapG()
    {
        _input.PressKey(Keys.G);
        _input.NextFrame(0.05);
        _input.ReleaseKey(Keys.G);
        _input.NextFrame(0.05);
        _input.PressKey(Keys.G);
    }

    // ── Null safety ────────────────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        DoubleTapG();
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    // ── Starting a slide ───────────────────────────────────────

    [Fact]
    public void DoubleTapG_WithSelection_StartsSlide()
    {
        _selection.Select(0);
        DoubleTapG();

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsTransforming);
    }

    [Fact]
    public void DoubleTapG_WithoutSelection_DoesNotStartSlide()
    {
        Assert.False(_selection.HasSelection);
        DoubleTapG();

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void SingleG_DoesNotStartSlide()
    {
        _selection.Select(0);
        _input.PressKey(Keys.G);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Confirming a slide ─────────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsSlide()
    {
        _selection.Select(0);
        DoubleTapG();
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Cancelling a slide ─────────────────────────────────────

    [Fact]
    public void Escape_CancelsSlide()
    {
        _selection.Select(0);
        DoubleTapG();
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void RightClick_CancelsSlide()
    {
        _selection.Select(0);
        DoubleTapG();
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Right);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void Cancel_RestoresOriginalPositions()
    {
        var vertex = _mesh.Vertices[0];
        var originalPos = vertex.Position;
        _selection.Select(vertex.Id);

        // Start slide
        DoubleTapG();
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse to cause slide
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(300, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(originalPos, vertex.Position);
    }

    [Fact]
    public void OnDeactivate_WhileSliding_CancelsSlide()
    {
        _selection.Select(0);
        DoubleTapG();
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _tool.OnDeactivate();

        Assert.False(_tool.IsTransforming);
    }
}
