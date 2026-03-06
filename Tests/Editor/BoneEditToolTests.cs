using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Tools;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class BoneEditToolTests
{
    private static Armature CreateTestArmature()
    {
        var arm = new Armature("Test");
        var root = arm.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        arm.AddBone("Child", Vector3.UnitY, new Vector3(0, 2, 0), root);
        arm.ComputeBindMatrices();
        return arm;
    }

    private static Camera CreateCamera() => new Camera(800f / 600f);

    private static BoneEditTool CreateTool()
    {
        var tool = new BoneEditTool();
        tool.SetViewport(new Viewport(0, 0, 800, 600));
        tool.OnActivate();
        return tool;
    }

    // ── Selection ─────────────────────────────────────────

    [Fact]
    public void Defaults_NoSelection()
    {
        var tool = CreateTool();
        Assert.Equal(-1, tool.SelectedBoneId);
        Assert.False(tool.IsTailSelected);
        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void ClickOnBone_SelectsJoint()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Click near screen center where bones are
        input.SetMousePosition(400, 300).PressMouseButton(TinyMesh.Input.MouseButton.Left);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.True(tool.SelectedBoneId >= 0, "Should select a bone joint");
    }

    [Fact]
    public void ClickEmpty_DeselectsJoint()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // First select something
        tool.SelectedBoneId = 0;
        tool.IsTailSelected = false;

        // Click far from any bone
        input.SetMousePosition(0, 0).PressMouseButton(TinyMesh.Input.MouseButton.Left);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.Equal(-1, tool.SelectedBoneId);
    }

    // ── G key move ────────────────────────────────────────

    [Fact]
    public void GKey_WithSelection_StartsTransform()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        tool.SelectedBoneId = 0;
        tool.IsTailSelected = true;

        input.PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.True(tool.IsTransforming);
    }

    [Fact]
    public void GKey_WithoutSelection_DoesNothing()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        input.PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void MoveTransform_MovesTailPosition()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Select root bone tail (which is at 0,1,0)
        tool.SelectedBoneId = 0;
        tool.IsTailSelected = true;
        var originalTail = armature.Bones[0].TailPosition;

        // Start grab
        input.SetMousePosition(400, 300).PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);
        Assert.True(tool.IsTransforming);

        // Move mouse
        input.NextFrame().ReleaseKey(Keys.G);
        input.SetMousePosition(450, 300);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.NotEqual(originalTail, armature.Bones[0].TailPosition);
    }

    // ── Axis constraints ──────────────────────────────────

    [Fact]
    public void AxisConstraint_XKey_ConstrainsToX()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        tool.SelectedBoneId = 0;
        tool.IsTailSelected = true;

        // Start grab
        input.SetMousePosition(400, 300).PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        // Press X for axis constraint
        input.NextFrame().ReleaseKey(Keys.G).PressKey(Keys.X);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.Equal(Vector3.UnitX, tool.AxisConstraint);
    }

    // ── Confirm / Cancel ──────────────────────────────────

    [Fact]
    public void Escape_CancelsTransform_RestoresPosition()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        tool.SelectedBoneId = 0;
        tool.IsTailSelected = true;
        var originalTail = armature.Bones[0].TailPosition;

        // Start grab and move
        input.SetMousePosition(400, 300).PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        input.NextFrame().ReleaseKey(Keys.G).SetMousePosition(500, 250);
        tool.Update(input, camera, armature, Matrix.Identity);
        Assert.NotEqual(originalTail, armature.Bones[0].TailPosition);

        // Cancel with Escape
        input.NextFrame().PressKey(Keys.Escape);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.False(tool.IsTransforming);
        Assert.Equal(originalTail, armature.Bones[0].TailPosition);
    }

    [Fact]
    public void Enter_ConfirmsTransform()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        tool.SelectedBoneId = 0;
        tool.IsTailSelected = true;

        // Start grab and move
        input.SetMousePosition(400, 300).PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        input.NextFrame().ReleaseKey(Keys.G).SetMousePosition(500, 250);
        tool.Update(input, camera, armature, Matrix.Identity);
        var movedTail = armature.Bones[0].TailPosition;

        // Confirm with Enter
        input.NextFrame().PressKey(Keys.Enter);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.False(tool.IsTransforming);
        Assert.Equal(movedTail, armature.Bones[0].TailPosition);
    }

    [Fact]
    public void MoveHead_UpdatesChildBoneConnection()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Select child bone head (which is same as root tail at 0,1,0)
        tool.SelectedBoneId = 1;
        tool.IsTailSelected = false;
        var originalHead = armature.Bones[1].HeadPosition;

        // Start grab and move
        input.SetMousePosition(400, 300).PressKey(Keys.G);
        tool.Update(input, camera, armature, Matrix.Identity);

        input.NextFrame().ReleaseKey(Keys.G).SetMousePosition(450, 300);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.NotEqual(originalHead, armature.Bones[1].HeadPosition);
    }

    // ── Null safety ───────────────────────────────────────

    [Fact]
    public void Update_NullArmature_NoException()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();

        var ex = Record.Exception(() => tool.Update(input, camera, null, Matrix.Identity));
        Assert.Null(ex);
    }

    // ── Hover ─────────────────────────────────────────────

    [Fact]
    public void HoveredBoneId_SetOnMouseMove()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        input.SetMousePosition(400, 300);
        tool.Update(input, camera, armature, Matrix.Identity);

        Assert.True(tool.HoveredBoneId >= 0);
    }
}
