using Microsoft.Xna.Framework;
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

public class ExtrudeToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly ExtrudeTool _tool;
    private readonly CommandStack _commandStack = new();
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));
    private int _meshModifiedCount;

    public ExtrudeToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        _tool = new ExtrudeTool(_commandStack);
        _tool.OnActivate();
        _tool.OnMeshModified = () => _meshModifiedCount++;
        _selection.CurrentMode = SelectionMode.Face;
    }

    // ── Null safety ────────────────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    // ── Starting extrude ───────────────────────────────────────

    [Fact]
    public void E_WithFaceSelection_StartsExtrude()
    {
        _selection.Select(0);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsTransforming);
    }

    [Fact]
    public void E_WithVertexSelection_DoesNothing()
    {
        _selection.CurrentMode = SelectionMode.Vertex;
        _selection.Select(0);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void E_WithEdgeSelection_DoesNothing()
    {
        _selection.CurrentMode = SelectionMode.Edge;
        _selection.Select(0);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void E_WithoutSelection_DoesNothing()
    {
        Assert.False(_selection.HasSelection);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Confirming extrude ─────────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsExtrude()
    {
        _selection.Select(0);
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Cancelling extrude ─────────────────────────────────────

    [Fact]
    public void Escape_CancelsExtrude()
    {
        _selection.Select(0);
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.PressKey(Keys.Escape);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void RightClick_CancelsExtrude()
    {
        _selection.Select(0);
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.PressMouseButton(MouseButton.Right);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_tool.IsTransforming);
    }

    // ── Mouse movement during extrude ──────────────────────────

    [Fact]
    public void MouseDelta_MovesExtrudedGeometry()
    {
        _selection.Select(0);
        _input.PressKey(Keys.E);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Capture positions after extrude
        var positions = new Vector3[_mesh.Vertices.Count];
        for (int i = 0; i < _mesh.Vertices.Count; i++)
            positions[i] = _mesh.Vertices[i].Position;

        // Move mouse
        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.SetMousePosition(200, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // At least one vertex should have moved
        bool anyMoved = false;
        for (int i = 0; i < positions.Length && i < _mesh.Vertices.Count; i++)
        {
            if (positions[i] != _mesh.Vertices[i].Position)
            {
                anyMoved = true;
                break;
            }
        }
        Assert.True(anyMoved);
    }

    // ── Callback ───────────────────────────────────────────────

    [Fact]
    public void Confirm_FiresMeshModified()
    {
        _selection.Select(0);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.PressMouseButton(MouseButton.Left);
        _meshModifiedCount = 0;
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_meshModifiedCount > 0);
    }

    // ── Double-tap E: extrude along face normal ────────────────

    [Fact]
    public void DoubleTapE_StartsNormalConstrainedExtrude()
    {
        _selection.Select(0);

        // First press starts normal extrude
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsTransforming);
        Assert.False(_tool.IsNormalConstrained);

        // Release and quickly press again (double-tap while transforming)
        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.NextFrame(0.1); // 100ms, within 300ms window
        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsNormalConstrained);
    }

    [Fact]
    public void DoubleTapE_MouseMovesAlongNormal()
    {
        _selection.Select(0);
        var face = _mesh.Faces.First(f => f.Id == 0);
        var normal = face.ComputeNormal();

        // First press starts extrude
        _input.PressKey(Keys.E);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Double-tap to switch to normal mode
        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.NextFrame(0.1);
        _input.PressKey(Keys.E);
        _input.SetMousePosition(100, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_tool.IsNormalConstrained);

        // Capture positions of extruded vertices
        var posBefore = _mesh.Vertices.Select(v => v.Position).ToArray();

        // Move mouse horizontally (right = extrude outward)
        _input.NextFrame();
        _input.ReleaseKey(Keys.E);
        _input.SetMousePosition(200, 100);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // At least one vertex should have moved
        bool anyMoved = false;
        for (int i = 0; i < posBefore.Length && i < _mesh.Vertices.Count; i++)
        {
            var delta = _mesh.Vertices[i].Position - posBefore[i];
            if (delta.LengthSquared() > 1e-10f)
            {
                anyMoved = true;
                // Movement should be along the face normal direction
                var normalizedDelta = Vector3.Normalize(delta);
                float dot = MathF.Abs(Vector3.Dot(normalizedDelta, normal));
                Assert.True(dot > 0.99f,
                    $"Vertex movement {delta} should be along normal {normal}, dot={dot}");
                break;
            }
        }
        Assert.True(anyMoved, "At least one vertex should have moved");
    }

    [Fact]
    public void SingleTapE_IsNotNormalConstrained()
    {
        _selection.Select(0);

        _input.PressKey(Keys.E);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_tool.IsTransforming);
        Assert.False(_tool.IsNormalConstrained);
    }
}
