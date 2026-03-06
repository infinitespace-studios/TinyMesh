using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Input;

namespace TinyMesh.Tests.Editor;

public class BoneHoverTests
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

    private static BoneSelectTool CreateTool()
    {
        var tool = new BoneSelectTool();
        tool.SetViewport(new Viewport(0, 0, 800, 600));
        tool.OnActivate();
        return tool;
    }

    [Fact]
    public void HoveredBoneId_DefaultsToNegativeOne()
    {
        var tool = CreateTool();
        Assert.Equal(-1, tool.HoveredBoneId);
    }

    [Fact]
    public void UpdateWithArmature_SetsHoveredBoneId_WhenMouseOverBone()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Position mouse roughly over center of the root bone (0,0,0)→(0,1,0)
        // Camera default: Yaw=PiOver4, Pitch~22.5°, Distance=10, Target=Zero
        // The root bone is at origin pointing up — screen center should be near it
        input.SetMousePosition(400, 300);

        tool.UpdateWithArmature(input, camera, armature, Matrix.Identity);

        // Should have a hovered bone (may be root or child depending on projection)
        Assert.True(tool.HoveredBoneId >= 0, "Should hover over a bone near screen center");
    }

    [Fact]
    public void UpdateWithArmature_ClearsHoveredBoneId_WhenMouseNotOverBone()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Position mouse far from any bone (extreme corner)
        input.SetMousePosition(0, 0);

        tool.UpdateWithArmature(input, camera, armature, Matrix.Identity);

        Assert.Equal(-1, tool.HoveredBoneId);
    }

    [Fact]
    public void UpdatePose_SetsHoveredBoneId_EachFrame()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // First frame: mouse over bone area
        input.SetMousePosition(400, 300);
        tool.UpdatePose(input, camera, armature, Matrix.Identity, true, true);
        int firstHover = tool.HoveredBoneId;

        // Second frame: mouse far away
        input.NextFrame();
        input.SetMousePosition(0, 0);
        tool.UpdatePose(input, camera, armature, Matrix.Identity, true, true);

        Assert.Equal(-1, tool.HoveredBoneId);
    }

    [Fact]
    public void HoveredBoneId_IndependentFromSelectedBoneId()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = CreateTestArmature();
        var input = new TestInputManager();

        // Select a bone first
        tool.SelectedBoneId = 0;

        // Hover doesn't change selection
        input.SetMousePosition(400, 300);
        tool.UpdateWithArmature(input, camera, armature, Matrix.Identity);

        Assert.Equal(0, tool.SelectedBoneId);
        // Hovered may or may not match selected — they're independent
    }

    [Fact]
    public void UpdateWithArmature_NullArmature_NoException()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var input = new TestInputManager();

        var ex = Record.Exception(() => tool.UpdateWithArmature(input, camera, null, Matrix.Identity));
        Assert.Null(ex);
        Assert.Equal(-1, tool.HoveredBoneId);
    }

    [Fact]
    public void UpdateWithArmature_EmptyArmature_NoHover()
    {
        var tool = CreateTool();
        var camera = CreateCamera();
        var armature = new Armature("Empty");
        var input = new TestInputManager();

        input.SetMousePosition(400, 300);
        tool.UpdateWithArmature(input, camera, armature, Matrix.Identity);

        Assert.Equal(-1, tool.HoveredBoneId);
    }
}
