using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class LoopCutToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly LoopCutTool _tool;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));

    public LoopCutToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        var commandStack = new CommandStack();
        _tool = new LoopCutTool(commandStack);
        _tool.SetViewport(new Viewport(0, 0, 800, 600));
        _tool.OnActivate();
        _selection.CurrentMode = SelectionMode.Edge;
    }

    // ── Null mesh ──────────────────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _input.SetMousePosition(400, 300);
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    // ── Escape cancels preview ─────────────────────────────────

    [Fact]
    public void Escape_CancelsPreview()
    {
        Assert.True(_tool.IsPreview);

        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsPreview);
        Assert.Empty(_tool.PreviewLoop);
    }

    // ── Right-click cancels preview ────────────────────────────

    [Fact]
    public void RightClick_CancelsPreview()
    {
        Assert.True(_tool.IsPreview);

        _input.PressMouseButton(MouseButton.Right);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsPreview);
        Assert.Empty(_tool.PreviewLoop);
    }

    // ── After cancel, Update returns early ─────────────────────

    [Fact]
    public void AfterCancel_UpdateReturnsEarly_NoCrash()
    {
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.False(_tool.IsPreview);

        // Advance frame and call Update again — should not crash
        _input.NextFrame();
        _input.ReleaseKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsPreview);
    }

    // ── OnActivate / OnDeactivate ──────────────────────────────

    [Fact]
    public void OnActivate_SetsIsPreviewTrue_AndClearsState()
    {
        // Cancel first to set IsPreview = false
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.False(_tool.IsPreview);

        // Re-activate
        _tool.OnActivate();

        Assert.True(_tool.IsPreview);
        Assert.Empty(_tool.PreviewLoop);
    }

    [Fact]
    public void OnDeactivate_SetsIsPreviewFalse()
    {
        Assert.True(_tool.IsPreview);

        _tool.OnDeactivate();

        Assert.False(_tool.IsPreview);
        Assert.False(_tool.IsActive);
        Assert.Empty(_tool.PreviewLoop);
    }

    // ── Scroll doesn't crash ───────────────────────────────────

    [Fact]
    public void ScrollUp_DoesNotCrash()
    {
        _input.SetScrollValue(120);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
    }

    [Fact]
    public void ScrollDown_DoesNotCrash()
    {
        _input.SetScrollValue(-120);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
    }

    // ── Update after deactivate ────────────────────────────────

    [Fact]
    public void Update_AfterDeactivate_DoesNotCrash()
    {
        _tool.OnDeactivate();
        Assert.False(_tool.IsPreview);

        _input.SetMousePosition(400, 300);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
    }

    // ── Left-click with no hovered edge ────────────────────────

    [Fact]
    public void LeftClick_NoHoveredEdge_DoesNotChangeIsPreview()
    {
        Assert.True(_tool.IsPreview);

        // Click far from geometry — no edge will be hovered
        _input.SetMousePosition(1, 1);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsPreview);
    }
}
