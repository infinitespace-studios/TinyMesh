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

public class BevelToolTests
{
    private static Camera CreateCamera() => new Camera(800f / 600f);

    private static (BevelTool tool, CommandStack stack) CreateTool()
    {
        var stack = new CommandStack();
        var tool = new BevelTool(stack);
        tool.OnActivate();
        return (tool, stack);
    }

    private static HalfEdgeMesh CreateTwoQuadMesh(out HalfEdge sharedEdge)
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(1, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v4 = mesh.AddVertex(new Vector3(2, 0, 0));
        var v5 = mesh.AddVertex(new Vector3(2, 1, 0));
        mesh.AddFace(v0, v1, v2, v3);
        mesh.AddFace(v1, v4, v5, v2);
        mesh.RecalculateNormals();
        sharedEdge = mesh.FindEdge(v1, v2);
        return mesh;
    }

    // ── Activation guards ──────────────────────────────────────

    [Fact]
    public void BKey_InEdgeMode_WithEdgeSelected_StartsTransform()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);

        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.True(tool.IsTransforming);
    }

    [Fact]
    public void BKey_InVertexMode_DoesNotStart()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);

        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void BKey_NoSelection_DoesNotStart()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out _);

        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void BKey_NullMesh_DoesNotStart()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };

        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, null, new GameTime());

        Assert.False(tool.IsTransforming);
    }

    // ── Confirm / cancel ───────────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsBevel()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());
        Assert.True(tool.IsTransforming);

        // Confirm
        input.NextFrame().ReleaseKey(Keys.B).PressMouseButton(MouseButton.Left);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.False(tool.IsTransforming);
        Assert.True(mesh.Faces.Count > 2, "Bevel should have been applied");
    }

    [Fact]
    public void Escape_CancelsBevel_RestoresMesh()
    {
        var (tool, stack) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);
        int origVerts = mesh.Vertices.Count;
        int origFaces = mesh.Faces.Count;

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        // Cancel
        input.NextFrame().ReleaseKey(Keys.B).PressKey(Keys.Escape);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.False(tool.IsTransforming);
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void RightClick_CancelsBevel()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);
        int origVerts = mesh.Vertices.Count;

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        // Cancel with right click
        input.NextFrame().ReleaseKey(Keys.B).PressMouseButton(MouseButton.Right);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.False(tool.IsTransforming);
        Assert.Equal(origVerts, mesh.Vertices.Count);
    }

    // ── Mouse interaction ──────────────────────────────────────

    [Fact]
    public void MouseMovement_ChangesBevelAmount()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        // Move mouse right — should increase bevel amount
        input.NextFrame().ReleaseKey(Keys.B).SetMousePosition(500, 300);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.True(tool.BevelAmount > 0f, "Mouse movement should increase bevel amount");
    }

    [Fact]
    public void BevelAmount_ClampedToNonNegative()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        // Move mouse left aggressively — should clamp at 0
        input.NextFrame().ReleaseKey(Keys.B).SetMousePosition(0, 300);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.True(tool.BevelAmount >= 0f, "Bevel amount should not go negative");
    }

    // ── OnMeshModified callback ────────────────────────────────

    [Fact]
    public void Confirm_FiresOnMeshModified()
    {
        var (tool, _) = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();
        var selection = new SelectionManager { CurrentMode = SelectionMode.Edge };
        var mesh = CreateTwoQuadMesh(out var edge);
        selection.Select(edge.Id);
        int callCount = 0;
        tool.OnMeshModified = () => callCount++;

        // Start bevel
        input.SetMousePosition(400, 300).PressKey(Keys.B);
        tool.Update(input, camera, selection, mesh, new GameTime());

        // Confirm
        input.NextFrame().ReleaseKey(Keys.B).PressMouseButton(MouseButton.Left);
        tool.Update(input, camera, selection, mesh, new GameTime());

        Assert.True(callCount > 0, "OnMeshModified should fire on confirm");
    }

    // ── Tool properties ────────────────────────────────────────

    [Fact]
    public void Name_IsBevel()
    {
        var (tool, _) = CreateTool();
        Assert.Equal("Bevel", tool.Name);
    }

    [Fact]
    public void IsActive_TrueAfterActivate()
    {
        var (tool, _) = CreateTool();
        Assert.True(tool.IsActive);
    }

    [Fact]
    public void IsActive_FalseAfterDeactivate()
    {
        var (tool, _) = CreateTool();
        tool.OnDeactivate();
        Assert.False(tool.IsActive);
    }
}
