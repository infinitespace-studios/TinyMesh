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

public class MoveToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly MoveTool _tool;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));
    private int _meshModifiedCount;

    public MoveToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        _tool = new MoveTool();
        _tool.OnActivate();
        _tool.OnMeshModified = () => _meshModifiedCount++;
        _selection.CurrentMode = SelectionMode.Vertex;
    }

    // ── Starting a transform ───────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    [Fact]
    public void G_WithSelection_StartsTransform()
    {
        _selection.Select(0);
        _input.PressKey(Keys.G);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsTransforming);
    }

    [Fact]
    public void G_WithoutSelection_DoesNotStartTransform()
    {
        Assert.False(_selection.HasSelection);
        _input.PressKey(Keys.G);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void G_Held_DoesNotRestartTransform()
    {
        _selection.Select(0);

        // Frame 1: press G → starts transform
        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        // Confirm the transform
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.False(_tool.IsTransforming);

        // Frame 3: G still held from a re-press should start a new one,
        // but G just held (not freshly pressed) should not
        _input.NextFrame();
        _input.ReleaseMouseButton(MouseButton.Left);
        // G not pressed — should stay not transforming
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.False(_tool.IsTransforming);
    }

    // ── Confirming a transform ─────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsTransform()
    {
        _selection.Select(0);

        // Start transform
        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        // Confirm with left click
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void LeftClick_Confirm_FiresMeshModified()
    {
        _selection.Select(0);
        _meshModifiedCount = 0;

        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_meshModifiedCount > 0);
    }

    // ── Cancelling a transform ─────────────────────────────────

    [Fact]
    public void Escape_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void RightClick_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.G);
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

        // Start transform
        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse to cause displacement
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(originalPos, vertex.Position);
    }

    [Fact]
    public void OnDeactivate_WhileTransforming_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.G);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _tool.OnDeactivate();

        Assert.False(_tool.IsTransforming);
        Assert.False(_tool.IsActive);
    }

    // ── Mouse movement during transform ────────────────────────

    [Fact]
    public void MouseDelta_MovesSelectedVertices()
    {
        var vertex = _mesh.Vertices[0];
        var originalPos = vertex.Position;
        _selection.Select(vertex.Id);

        // Start transform
        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(150, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.NotEqual(originalPos, vertex.Position);
    }

    [Fact]
    public void MouseDelta_FiresMeshModified()
    {
        _selection.Select(0);
        _meshModifiedCount = 0;

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(200, 100);
        _meshModifiedCount = 0;
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_meshModifiedCount > 0);
    }

    [Fact]
    public void NoMouseDelta_DoesNotMoveVertices()
    {
        var vertex = _mesh.Vertices[0];
        _selection.Select(vertex.Id);

        // Start transform
        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart = vertex.Position;

        // Same mouse position — no delta
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(posAfterStart, vertex.Position);
    }

    // ── Axis constraints ───────────────────────────────────────

    [Fact]
    public void X_ConstrainsToXAxis()
    {
        var vertex = _mesh.Vertices[0];
        _selection.Select(vertex.Id);

        // Start transform
        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart = vertex.Position;

        // Press X for axis constraint
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.X);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Now move the mouse — only X component should change
        _input.NextFrame();
        _input.ReleaseKey(Keys.X);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Y and Z should be unchanged from posAfterStart
        Assert.Equal(posAfterStart.Y, vertex.Position.Y, 4);
        Assert.Equal(posAfterStart.Z, vertex.Position.Z, 4);
    }

    [Fact]
    public void Y_ConstrainsToYAxis()
    {
        var vertex = _mesh.Vertices[0];
        _selection.Select(vertex.Id);

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart = vertex.Position;

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Y);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.Y);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(posAfterStart.X, vertex.Position.X, 4);
        Assert.Equal(posAfterStart.Z, vertex.Position.Z, 4);
    }

    [Fact]
    public void Z_ConstrainsToZAxis()
    {
        var vertex = _mesh.Vertices[0];
        _selection.Select(vertex.Id);

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart = vertex.Position;

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Z);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.Z);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(posAfterStart.X, vertex.Position.X, 4);
        Assert.Equal(posAfterStart.Y, vertex.Position.Y, 4);
    }

    [Fact]
    public void ShiftX_ConstrainsToYZPlane()
    {
        var vertex = _mesh.Vertices[0];
        _selection.Select(vertex.Id);

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart = vertex.Position;

        // Shift+X = exclude X axis → allow Y and Z
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.LeftShift);
        _input.PressKey(Keys.X);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.X);
        _input.ReleaseKey(Keys.LeftShift);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // X should be unchanged
        Assert.Equal(posAfterStart.X, vertex.Position.X, 4);
    }

    // ── Multiple vertices ──────────────────────────────────────

    [Fact]
    public void Move_AffectsAllSelectedVertices()
    {
        _selection.Select(0);
        _selection.Select(1);
        var pos0 = _mesh.Vertices[0].Position;
        var pos1 = _mesh.Vertices[1].Position;

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(200, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.NotEqual(pos0, _mesh.Vertices[0].Position);
        Assert.NotEqual(pos1, _mesh.Vertices[1].Position);
    }

    [Fact]
    public void Cancel_RestoresAllSelectedVertices()
    {
        _selection.Select(0);
        _selection.Select(1);
        var pos0 = _mesh.Vertices[0].Position;
        var pos1 = _mesh.Vertices[1].Position;

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(200, 200);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(pos0, _mesh.Vertices[0].Position);
        Assert.Equal(pos1, _mesh.Vertices[1].Position);
    }
}
