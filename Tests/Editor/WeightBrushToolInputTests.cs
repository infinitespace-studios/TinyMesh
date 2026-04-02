using System.Linq;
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

public class WeightBrushToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly SelectionManager _selection = new();
    private readonly Camera _camera;
    private readonly WeightBrushTool _tool;
    private readonly HalfEdgeMesh _mesh;
    private readonly GameTime _gameTime = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));

    public WeightBrushToolInputTests()
    {
        _camera = new Camera(800f / 600f);
        _mesh = PrimitiveFactory.CreateCube();
        foreach (var v in _mesh.Vertices)
            _mesh.VertexWeights[v.Id] = new BoneWeight();

        _tool = new WeightBrushTool(new CommandStack());
        _tool.SetViewport(new Viewport(0, 0, 800, 600));
        _tool.OnActivate();
    }

    // ── Null / invalid state ───────────────────────────────────

    [Fact]
    public void Update_NullMesh_DoesNotThrow()
    {
        _tool.ActiveBoneId = 0;
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, null, _gameTime);
    }

    [Fact]
    public void Update_NegativeActiveBoneId_DoesNotThrow()
    {
        _tool.ActiveBoneId = -1;
        _input.PressMouseButton(MouseButton.Left);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);
    }

    [Fact]
    public void Update_MouseNotDown_DoesNotPaint()
    {
        _tool.ActiveBoneId = 0;
        // No mouse button pressed — should not modify any weights
        var weightsBefore = _mesh.Vertices.Select(v => _mesh.VertexWeights[v.Id].GetWeight(0)).ToArray();

        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        var weightsAfter = _mesh.Vertices.Select(v => _mesh.VertexWeights[v.Id].GetWeight(0)).ToArray();
        Assert.Equal(weightsBefore, weightsAfter);
    }

    // ── ApplyBrush direct tests ────────────────────────────────

    [Fact]
    public void ApplyBrush_AddMode_IncreasesWeights()
    {
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Add;
        _tool.Radius = 10f;
        _tool.Strength = 0.5f;

        // Pick a vertex position as brush center so at least that vertex is affected
        var center = _mesh.Vertices[0].Position;
        _tool.ApplyBrush(_mesh, center);

        float weight = _mesh.VertexWeights[_mesh.Vertices[0].Id].GetWeight(0);
        Assert.True(weight > 0f);
    }

    [Fact]
    public void ApplyBrush_SubtractMode_DecreasesWeights()
    {
        _tool.Radius = 10f;
        _tool.Strength = 0.5f;
        var center = _mesh.Vertices[0].Position;
        var vid = _mesh.Vertices[0].Id;

        // Set up two bones so Normalize doesn't collapse a single weight to 1.0
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Add;
        _tool.ApplyBrush(_mesh, center);
        _tool.ActiveBoneId = 1;
        _tool.ApplyBrush(_mesh, center);

        float bone0Before = _mesh.VertexWeights[vid].GetWeight(0);

        // Subtract from bone 0
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Subtract;
        _tool.ApplyBrush(_mesh, center);
        float bone0After = _mesh.VertexWeights[vid].GetWeight(0);

        Assert.True(bone0After < bone0Before);
    }

    [Fact]
    public void ApplyBrush_NegativeActiveBoneId_DoesNothing()
    {
        _tool.ActiveBoneId = -1;
        _tool.Radius = 10f;
        _tool.Strength = 0.5f;
        _tool.BrushMode = WeightBrushMode.Add;

        var center = _mesh.Vertices[0].Position;
        _tool.ApplyBrush(_mesh, center);

        float weight = _mesh.VertexWeights[_mesh.Vertices[0].Id].GetWeight(0);
        Assert.Equal(0f, weight);
    }

    // ── ApplyBrushToFaces ──────────────────────────────────────

    [Fact]
    public void ApplyBrushToFaces_AddMode_AffectsFaceVertices()
    {
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Add;
        _tool.Strength = 0.5f;

        var face = _mesh.Faces[0];
        _tool.ApplyBrushToFaces(_mesh, new[] { face });

        foreach (var vertex in face.GetVertices())
        {
            float weight = _mesh.VertexWeights[vertex.Id].GetWeight(0);
            Assert.True(weight > 0f);
        }
    }

    [Fact]
    public void ApplyBrushToFaces_SubtractMode_DecreasesWeights()
    {
        _tool.Strength = 0.5f;
        var face = _mesh.Faces[0];
        var vertex = face.GetVertices().First();

        // Set up two bones so Normalize doesn't collapse a single weight to 1.0
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Add;
        _tool.ApplyBrushToFaces(_mesh, new[] { face });
        _tool.ActiveBoneId = 1;
        _tool.ApplyBrushToFaces(_mesh, new[] { face });

        float bone0Before = _mesh.VertexWeights[vertex.Id].GetWeight(0);

        // Subtract from bone 0
        _tool.ActiveBoneId = 0;
        _tool.BrushMode = WeightBrushMode.Subtract;
        _tool.ApplyBrushToFaces(_mesh, new[] { face });
        float bone0After = _mesh.VertexWeights[vertex.Id].GetWeight(0);

        Assert.True(bone0After < bone0Before);
    }

    // ── Activate / Deactivate ──────────────────────────────────

    [Fact]
    public void OnActivate_SetsIsActive()
    {
        var tool = new WeightBrushTool(new CommandStack());
        Assert.False(tool.IsActive);

        tool.OnActivate();
        Assert.True(tool.IsActive);
    }

    [Fact]
    public void OnDeactivate_ClearsIsActive()
    {
        _tool.OnDeactivate();
        Assert.False(_tool.IsActive);
    }

    // ── Brush cursor preview ──────────────────────────────────

    [Fact]
    public void BrushCursor_NullWhenNoBoneSelected()
    {
        _tool.ActiveBoneId = -1;
        _input.SetMousePosition(400, 300);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Null(_tool.BrushCursorPosition);
        Assert.Null(_tool.BrushCursorNormal);
    }

    [Fact]
    public void BrushCursor_SetWhenOverMesh()
    {
        _tool.ActiveBoneId = 0;
        // Point camera at cube center; screen center should hit the cube
        _input.SetMousePosition(400, 300);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.NotNull(_tool.BrushCursorPosition);
        Assert.NotNull(_tool.BrushCursorNormal);
    }

    [Fact]
    public void BrushCursor_NullWhenNotOverMesh()
    {
        _tool.ActiveBoneId = 0;
        // Far corner of screen shouldn't hit the cube
        _input.SetMousePosition(0, 0);
        _tool.Update(_input, _camera, _selection, _mesh, _gameTime);

        Assert.Null(_tool.BrushCursorPosition);
        Assert.Null(_tool.BrushCursorNormal);
    }
}
