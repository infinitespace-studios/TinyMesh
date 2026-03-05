using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class BoneSelectToolInputTests
{
    private readonly TestInputManager _input = new();
    private readonly Camera _camera;
    private readonly BoneSelectTool _tool;
    private readonly Armature _armature;
    private readonly Bone _bone;
    private readonly Matrix _worldTransform = Matrix.Identity;

    public BoneSelectToolInputTests()
    {
        _camera = new Camera(800f / 600f);
        _armature = new Armature("Test");
        _bone = _armature.AddBone("Bone1", Vector3.Zero, new Vector3(0, 1, 0));
        _armature.ComputeBindMatrices();
        _armature.ComputePoseMatrices();

        _tool = new BoneSelectTool();
        _tool.SetViewport(new Viewport(0, 0, 800, 600));
        _tool.SelectedBoneId = _bone.Id;
        _tool.OnActivate();
    }

    private void UpdatePose() =>
        _tool.UpdatePose(_input, _camera, _armature, _worldTransform, keyboardFree: true, mouseFree: true);

    // ── Null / empty armature ──────────────────────────────────

    [Fact]
    public void UpdatePose_NullArmature_DoesNothing()
    {
        _input.PressKey(Keys.G);
        _tool.UpdatePose(_input, _camera, null, _worldTransform, keyboardFree: true, mouseFree: true);

        Assert.False(_tool.IsTransforming);
    }

    // ── Starting transforms ────────────────────────────────────

    [Fact]
    public void G_WithSelectedBone_StartsMoveTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();

        Assert.True(_tool.IsTransforming);
        Assert.Equal(BoneTransformMode.Move, _tool.TransformMode);
    }

    [Fact]
    public void R_WithSelectedBone_StartsRotateTransform()
    {
        _input.PressKey(Keys.R);
        UpdatePose();

        Assert.True(_tool.IsTransforming);
        Assert.Equal(BoneTransformMode.Rotate, _tool.TransformMode);
    }

    [Fact]
    public void S_WithSelectedBone_StartsScaleTransform()
    {
        _input.PressKey(Keys.S);
        UpdatePose();

        Assert.True(_tool.IsTransforming);
        Assert.Equal(BoneTransformMode.Scale, _tool.TransformMode);
    }

    [Fact]
    public void G_WithoutSelectedBone_DoesNotStartTransform()
    {
        _tool.SelectedBoneId = -1;
        _input.PressKey(Keys.G);
        UpdatePose();

        Assert.False(_tool.IsTransforming);
    }

    // ── Confirming transforms ──────────────────────────────────

    [Fact]
    public void LeftClick_ConfirmsTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Left);
        UpdatePose();

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void Enter_ConfirmsTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Enter);
        UpdatePose();

        Assert.False(_tool.IsTransforming);
    }

    // ── Cancelling transforms ──────────────────────────────────

    [Fact]
    public void Escape_CancelsTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressKey(Keys.Escape);
        UpdatePose();

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void RightClick_CancelsTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();
        Assert.True(_tool.IsTransforming);

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.PressMouseButton(MouseButton.Right);
        UpdatePose();

        Assert.False(_tool.IsTransforming);
    }

    [Fact]
    public void Cancel_RestoresPoseTranslation()
    {
        var originalTranslation = _bone.PoseTranslation;

        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        UpdatePose();

        // Move mouse to cause displacement
        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(200, 200);
        UpdatePose();

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        UpdatePose();

        Assert.Equal(originalTranslation, _bone.PoseTranslation);
    }

    [Fact]
    public void Cancel_RestoresPoseRotation()
    {
        var originalRotation = _bone.PoseRotation;

        _input.PressKey(Keys.R);
        _input.SetMousePosition(100, 100);
        UpdatePose();

        _input.NextFrame();
        _input.ReleaseKey(Keys.R);
        _input.SetMousePosition(200, 200);
        UpdatePose();

        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        UpdatePose();

        Assert.Equal(originalRotation, _bone.PoseRotation);
    }

    [Fact]
    public void Escape_RestoresOriginalPoseValues()
    {
        var originalTranslation = _bone.PoseTranslation;
        var originalRotation = _bone.PoseRotation;
        var originalScale = _bone.PoseScale;

        // Start Move and displace
        _input.PressKey(Keys.G);
        _input.SetMousePosition(100, 100);
        UpdatePose();

        _input.NextFrame();
        _input.ReleaseKey(Keys.G);
        _input.SetMousePosition(300, 300);
        UpdatePose();

        // Cancel
        _input.NextFrame();
        _input.PressKey(Keys.Escape);
        UpdatePose();

        Assert.Equal(originalTranslation, _bone.PoseTranslation);
        Assert.Equal(originalRotation, _bone.PoseRotation);
        Assert.Equal(originalScale, _bone.PoseScale);
    }

    // ── OnDeactivate ───────────────────────────────────────────

    [Fact]
    public void OnDeactivate_WhileTransforming_CancelsTransform()
    {
        _input.PressKey(Keys.G);
        UpdatePose();
        Assert.True(_tool.IsTransforming);

        _tool.OnDeactivate();

        Assert.False(_tool.IsTransforming);
        Assert.False(_tool.IsActive);
    }
}
