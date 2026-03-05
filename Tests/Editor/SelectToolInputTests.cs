using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class SelectToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly HalfEdgeMesh _mesh;
    private readonly Camera _camera;
    private readonly SelectTool _tool;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));

    public SelectToolInputTests()
    {
        _mesh = PrimitiveFactory.CreateCube();
        _camera = new Camera(800f / 600f);
        _tool = new SelectTool();
        _tool.SetViewport(new Viewport(0, 0, 800, 600));
        _tool.OnActivate();
        _selection.CurrentMode = SelectionMode.Vertex;
    }

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _input.SetMousePosition(400, 300);
        _input.PressMouseButton(MouseButton.Left);
        // current has Left+pos, previous is empty → IsMouseButtonPressed = true
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    [Fact]
    public void PressA_SelectsAllVertices()
    {
        Assert.False(_selection.HasSelection);

        // A in current, not in previous (clean initial state) → IsKeyPressed = true
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_selection.HasSelection);
        Assert.Equal(_mesh.Vertices.Count, _selection.SelectedVertexIds.Count);
    }

    [Fact]
    public void ShiftA_DeselectsAll()
    {
        _selection.SelectAll(_mesh);
        Assert.True(_selection.HasSelection);

        _input.PressKey(Keys.LeftShift);
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_selection.HasSelection);
    }

    [Fact]
    public void RightShiftA_AlsoDeselectsAll()
    {
        _selection.SelectAll(_mesh);

        _input.PressKey(Keys.RightShift);
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_selection.HasSelection);
    }

    [Fact]
    public void LeftClick_EmptySpace_DeselectsAll()
    {
        _selection.Select(0);
        Assert.True(_selection.HasSelection);

        // Click far off to the side — unlikely to hit any mesh geometry
        _input.SetMousePosition(1, 1);
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_selection.HasSelection);
    }

    [Fact]
    public void ShiftLeftClick_EmptySpace_KeepsSelection()
    {
        _selection.Select(0);
        Assert.True(_selection.HasSelection);

        _input.SetMousePosition(1, 1);
        _input.PressMouseButton(MouseButton.Left);
        _input.PressKey(Keys.LeftShift);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        // Shift+click on empty space should NOT deselect
        Assert.True(_selection.HasSelection);
        Assert.Contains(0, _selection.SelectedVertexIds);
    }

    [Fact]
    public void NoInput_DoesNotChangeSelection()
    {
        _selection.Select(0);

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Single(_selection.SelectedVertexIds);
        Assert.Contains(0, _selection.SelectedVertexIds);
    }

    [Fact]
    public void SelectAll_WorksInFaceMode()
    {
        _selection.CurrentMode = SelectionMode.Face;

        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Equal(_mesh.Faces.Count, _selection.SelectedFaceIds.Count);
    }

    [Fact]
    public void SelectAll_WorksInEdgeMode()
    {
        _selection.CurrentMode = SelectionMode.Edge;

        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.True(_selection.SelectedEdgeIds.Count > 0);
    }

    [Fact]
    public void SelectAll_ThenDeselectAll_ClearsEverything()
    {
        // Frame 1: press A (selects all)
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_selection.HasSelection);

        // Advance frame: A is now in previous too
        _input.NextFrame();
        // Release A then press Shift+A for deselect
        _input.ReleaseKey(Keys.A);
        _input.NextFrame();
        _input.PressKey(Keys.LeftShift);
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_selection.HasSelection);
    }

    [Fact]
    public void KeyHeld_NotPressed_DoesNotTriggerSelectAll()
    {
        // Frame 1: press A (selects all)
        _input.PressKey(Keys.A);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
        Assert.True(_selection.HasSelection);

        // Clear selection manually
        _selection.DeselectAll();

        // Frame 2: advance — A now in previous too, so IsKeyPressed = false (held)
        _input.NextFrame();
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.False(_selection.HasSelection);
    }
}
