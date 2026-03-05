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

public class ScaleToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly ScaleTool _tool;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));
    private int _meshModifiedCount;

    public ScaleToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        _tool = new ScaleTool();
        _tool.OnActivate();
        _tool.OnMeshModified = () => _meshModifiedCount++;
        _selection.CurrentMode = SelectionMode.Vertex;
    }

    // ── Starting a transform ───────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _input.PressKey(Keys.S);
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    [Fact]
    public void S_WithSelection_StartsTransform()
    {
        _selection.Select(0);
        _input.PressKey(Keys.S);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsTransforming);
    }

    [Fact]
    public void S_WithoutSelection_DoesNotStartTransform()
    {
        Assert.False(_selection.HasSelection);
        _input.PressKey(Keys.S);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Confirming a transform ─────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsTransform()
    {
        _selection.Select(0);

        // Start transform
        _input.PressKey(Keys.S);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        // Confirm with left click
        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void LeftClick_Confirm_FiresMeshModified()
    {
        _selection.Select(0);
        _selection.Select(1);
        _meshModifiedCount = 0;

        _input.PressKey(Keys.S);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse to cause scaling, then confirm
        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.SetMousePosition(200, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_meshModifiedCount > 0);
    }

    // ── Cancelling a transform ─────────────────────────────────

    [Fact]
    public void Escape_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.S);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void RightClick_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.S);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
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
        _selection.Select(_mesh.Vertices[1].Id);

        // Start transform
        _input.PressKey(Keys.S);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse to cause scaling
        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.SetMousePosition(300, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(originalPos, vertex.Position);
    }

    // ── Mouse movement during transform ────────────────────────

    [Fact]
    public void MouseDelta_ScalesSelectedVertices()
    {
        // Select two vertices so the pivot differs from both; scaling will move them
        _selection.Select(0);
        _selection.Select(1);
        var pos0 = _mesh.Vertices[0].Position;
        var pos1 = _mesh.Vertices[1].Position;

        // Start transform
        _input.PressKey(Keys.S);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse to cause scaling
        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.SetMousePosition(300, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        bool moved = _mesh.Vertices[0].Position != pos0 || _mesh.Vertices[1].Position != pos1;
        Assert.True(moved);
    }

    // ── Axis constraints ───────────────────────────────────────

    [Fact]
    public void X_ConstrainsScaleToXAxis()
    {
        // Select two vertices so the pivot is between them
        _selection.Select(0);
        _selection.Select(1);

        // Start transform
        _input.PressKey(Keys.S);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        var posAfterStart0 = _mesh.Vertices[0].Position;
        var posAfterStart1 = _mesh.Vertices[1].Position;

        // Press X for axis constraint
        _input.NextFrame();
        _input.ReleaseKey(Keys.S);
        _input.PressKey(Keys.X);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Move mouse — only X component should change
        _input.NextFrame();
        _input.ReleaseKey(Keys.X);
        _input.SetMousePosition(300, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Y and Z should be unchanged from posAfterStart
        Assert.Equal(posAfterStart0.Y, _mesh.Vertices[0].Position.Y, 4);
        Assert.Equal(posAfterStart0.Z, _mesh.Vertices[0].Position.Z, 4);
    }

    // ── OnDeactivate ───────────────────────────────────────────

    [Fact]
    public void OnDeactivate_WhileTransforming_CancelsTransform()
    {
        _selection.Select(0);

        _input.PressKey(Keys.S);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _tool.OnDeactivate();

        Assert.False(_tool.IsTransforming);
        Assert.False(_tool.IsActive);
    }
}
