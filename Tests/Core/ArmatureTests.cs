using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Animation;
using Xunit;

namespace TinyMesh.Tests.Core;

#region BoneTests

public class BoneTests
{
    [Fact]
    public void Bone_Creation_SetsIdAndName()
    {
        var bone = new Bone(5, "Spine");

        Assert.Equal(5, bone.Id);
        Assert.Equal("Spine", bone.Name);
    }

    [Fact]
    public void Bone_Creation_DefaultPoseIsIdentity()
    {
        var bone = new Bone(0, "Root");

        Assert.Equal(Quaternion.Identity, bone.PoseRotation);
        Assert.Equal(Vector3.Zero, bone.PoseTranslation);
        Assert.Equal(Vector3.One, bone.PoseScale);
        Assert.Equal(Matrix.Identity, bone.PoseMatrix);
    }

    [Fact]
    public void Bone_HeadTailPosition_LengthIsCorrect()
    {
        var bone = new Bone(0, "Arm")
        {
            HeadPosition = new Vector3(0, 0, 0),
            TailPosition = new Vector3(0, 3, 4)
        };

        Assert.True(MathF.Abs(bone.Length - 5f) < 0.001f);
    }

    [Fact]
    public void Bone_ZeroLengthBone_LengthIsZero()
    {
        var bone = new Bone(0, "Point")
        {
            HeadPosition = Vector3.One,
            TailPosition = Vector3.One
        };

        Assert.True(bone.Length < 0.001f);
    }

    [Fact]
    public void Bone_Children_StartsEmpty()
    {
        var bone = new Bone(0, "Root");
        Assert.Empty(bone.Children);
    }
}

#endregion

#region ArmatureTests

public class ArmatureTests
{
    private static Armature CreateSimpleArmature(out Bone root, out Bone child1, out Bone child2)
    {
        var armature = new Armature("TestArmature");
        root = armature.AddBone("Root", Vector3.Zero, Vector3.UnitY, null);
        child1 = armature.AddBone("UpperArm", Vector3.UnitY, new Vector3(0, 2, 0), root);
        child2 = armature.AddBone("LowerArm", new Vector3(0, 2, 0), new Vector3(0, 3, 0), child1);
        return armature;
    }

    [Fact]
    public void AddBone_SingleBone_IsRootAndInList()
    {
        var armature = new Armature("Test");
        var bone = armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);

        Assert.Single(armature.Bones);
        Assert.Equal(bone, armature.RootBone);
        Assert.Null(bone.Parent);
    }

    [Fact]
    public void AddBone_WithParent_SetsHierarchy()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out var child2);

        Assert.Equal(3, armature.Bones.Count);
        Assert.Equal(root, child1.Parent);
        Assert.Contains(child1, root.Children);
        Assert.Equal(child1, child2.Parent);
        Assert.Contains(child2, child1.Children);
    }

    [Fact]
    public void AddBone_AssignsIncrementingIds()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out var child2);

        Assert.Equal(0, root.Id);
        Assert.Equal(1, child1.Id);
        Assert.Equal(2, child2.Id);
    }

    [Fact]
    public void RemoveBone_MiddleBone_ReparentsChildren()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out var child2);

        armature.RemoveBone(child1);

        Assert.Equal(2, armature.Bones.Count);
        Assert.DoesNotContain(child1, armature.Bones);
        Assert.Equal(root, child2.Parent);
        Assert.Contains(child2, root.Children);
        Assert.DoesNotContain(child1, root.Children);
    }

    [Fact]
    public void RemoveBone_Root_ReparentsChildrenToNull()
    {
        var armature = new Armature("Test");
        var root = armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        var child = armature.AddBone("Child", Vector3.UnitY, new Vector3(0, 2, 0), root);

        armature.RemoveBone(root);

        Assert.Single(armature.Bones);
        Assert.Null(child.Parent);
        Assert.Equal(child, armature.RootBone);
    }

    [Fact]
    public void FindBone_ByName_ReturnsCorrectBone()
    {
        var armature = CreateSimpleArmature(out _, out var child1, out _);

        var found = armature.FindBone("UpperArm");
        Assert.Equal(child1, found);
    }

    [Fact]
    public void FindBone_ByName_ReturnsNullWhenNotFound()
    {
        var armature = CreateSimpleArmature(out _, out _, out _);
        Assert.Null(armature.FindBone("NonExistent"));
    }

    [Fact]
    public void FindBone_ById_ReturnsCorrectBone()
    {
        var armature = CreateSimpleArmature(out _, out _, out var child2);

        var found = armature.FindBone(2);
        Assert.Equal(child2, found);
    }

    [Fact]
    public void FindBone_ById_ReturnsNullWhenNotFound()
    {
        var armature = CreateSimpleArmature(out _, out _, out _);
        Assert.Null(armature.FindBone(99));
    }

    [Fact]
    public void ComputeBindMatrices_InverseTimesBindApproxIdentity()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out var child2);
        armature.ComputeBindMatrices();

        foreach (var bone in armature.Bones)
        {
            var product = bone.BindMatrix * bone.InverseBindMatrix;
            AssertMatrixApproxEqual(Matrix.Identity, product, 0.001f);
        }
    }

    [Fact]
    public void ComputeBindMatrices_SetsNonIdentityMatrices()
    {
        var armature = CreateSimpleArmature(out var root, out _, out _);
        armature.ComputeBindMatrices();

        // Root has head at origin, tail at UnitY — bind matrix should translate to origin
        // and orient along Y. Should not be pure identity since orientation is set.
        Assert.NotEqual(Matrix.Identity, root.BindMatrix);
    }

    [Fact]
    public void ResetPose_AfterPosing_RestoresIdentityRotation()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out _);
        armature.ComputeBindMatrices();

        root.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4f);
        child1.PoseTranslation = new Vector3(1, 0, 0);
        armature.ComputePoseMatrices();

        armature.ResetPose();

        foreach (var bone in armature.Bones)
        {
            Assert.Equal(Quaternion.Identity, bone.PoseRotation);
            Assert.Equal(Vector3.Zero, bone.PoseTranslation);
            Assert.Equal(Vector3.One, bone.PoseScale);
        }
    }

    [Fact]
    public void ComputePoseMatrices_RootRotation_AffectsChild()
    {
        var armature = CreateSimpleArmature(out var root, out var child1, out _);
        armature.ComputeBindMatrices();

        // No rotation — compute base pose
        armature.ComputePoseMatrices();
        var childPoseBefore = child1.PoseMatrix;

        // Rotate root 90 degrees around Z
        root.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        armature.ComputePoseMatrices();
        var childPoseAfter = child1.PoseMatrix;

        // Child pose should have changed due to parent rotation
        Assert.False(MatricesApproxEqual(childPoseBefore, childPoseAfter, 0.001f));
    }

    [Fact]
    public void ComputePoseMatrices_NoRotation_PoseIncludesTranslation()
    {
        var armature = new Armature("Test");
        var root = armature.AddBone("Root", new Vector3(1, 2, 3), new Vector3(1, 3, 3));
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();

        // Pose matrix should incorporate the head position translation
        Assert.True(MathF.Abs(root.PoseMatrix.M41 - 1f) < 0.001f);
        Assert.True(MathF.Abs(root.PoseMatrix.M42 - 2f) < 0.001f);
        Assert.True(MathF.Abs(root.PoseMatrix.M43 - 3f) < 0.001f);
    }

    private static void AssertMatrixApproxEqual(Matrix expected, Matrix actual, float tolerance)
    {
        Assert.True(MathF.Abs(expected.M11 - actual.M11) < tolerance, $"M11: {expected.M11} vs {actual.M11}");
        Assert.True(MathF.Abs(expected.M12 - actual.M12) < tolerance, $"M12: {expected.M12} vs {actual.M12}");
        Assert.True(MathF.Abs(expected.M13 - actual.M13) < tolerance, $"M13: {expected.M13} vs {actual.M13}");
        Assert.True(MathF.Abs(expected.M14 - actual.M14) < tolerance, $"M14: {expected.M14} vs {actual.M14}");
        Assert.True(MathF.Abs(expected.M21 - actual.M21) < tolerance, $"M21: {expected.M21} vs {actual.M21}");
        Assert.True(MathF.Abs(expected.M22 - actual.M22) < tolerance, $"M22: {expected.M22} vs {actual.M22}");
        Assert.True(MathF.Abs(expected.M23 - actual.M23) < tolerance, $"M23: {expected.M23} vs {actual.M23}");
        Assert.True(MathF.Abs(expected.M24 - actual.M24) < tolerance, $"M24: {expected.M24} vs {actual.M24}");
        Assert.True(MathF.Abs(expected.M31 - actual.M31) < tolerance, $"M31: {expected.M31} vs {actual.M31}");
        Assert.True(MathF.Abs(expected.M32 - actual.M32) < tolerance, $"M32: {expected.M32} vs {actual.M32}");
        Assert.True(MathF.Abs(expected.M33 - actual.M33) < tolerance, $"M33: {expected.M33} vs {actual.M33}");
        Assert.True(MathF.Abs(expected.M34 - actual.M34) < tolerance, $"M34: {expected.M34} vs {actual.M34}");
        Assert.True(MathF.Abs(expected.M41 - actual.M41) < tolerance, $"M41: {expected.M41} vs {actual.M41}");
        Assert.True(MathF.Abs(expected.M42 - actual.M42) < tolerance, $"M42: {expected.M42} vs {actual.M42}");
        Assert.True(MathF.Abs(expected.M43 - actual.M43) < tolerance, $"M43: {expected.M43} vs {actual.M43}");
        Assert.True(MathF.Abs(expected.M44 - actual.M44) < tolerance, $"M44: {expected.M44} vs {actual.M44}");
    }

    private static bool MatricesApproxEqual(Matrix a, Matrix b, float tolerance)
    {
        return MathF.Abs(a.M11 - b.M11) < tolerance && MathF.Abs(a.M12 - b.M12) < tolerance
            && MathF.Abs(a.M13 - b.M13) < tolerance && MathF.Abs(a.M14 - b.M14) < tolerance
            && MathF.Abs(a.M21 - b.M21) < tolerance && MathF.Abs(a.M22 - b.M22) < tolerance
            && MathF.Abs(a.M23 - b.M23) < tolerance && MathF.Abs(a.M24 - b.M24) < tolerance
            && MathF.Abs(a.M31 - b.M31) < tolerance && MathF.Abs(a.M32 - b.M32) < tolerance
            && MathF.Abs(a.M33 - b.M33) < tolerance && MathF.Abs(a.M34 - b.M34) < tolerance
            && MathF.Abs(a.M41 - b.M41) < tolerance && MathF.Abs(a.M42 - b.M42) < tolerance
            && MathF.Abs(a.M43 - b.M43) < tolerance && MathF.Abs(a.M44 - b.M44) < tolerance;
    }
}

#endregion

#region BoneWeightTests

public class BoneWeightTests
{
    [Fact]
    public void Default_BoneWeight_HasZeroWeights()
    {
        var bw = new BoneWeight();

        Assert.Equal(0f, bw.Weight0);
        Assert.Equal(0f, bw.Weight1);
        Assert.Equal(0f, bw.Weight2);
        Assert.Equal(0f, bw.Weight3);
    }

    [Fact]
    public void Normalize_VariousWeights_SumToOne()
    {
        var bw = new BoneWeight();
        bw.Weight0 = 0.3f;
        bw.Weight1 = 0.5f;
        bw.Weight2 = 0.1f;
        bw.Weight3 = 0.2f;

        bw.Normalize();

        float sum = bw.Weight0 + bw.Weight1 + bw.Weight2 + bw.Weight3;
        Assert.True(MathF.Abs(sum - 1.0f) < 0.001f, $"Expected sum ~1.0 but got {sum}");
    }

    [Fact]
    public void Normalize_AllZeroWeights_SetsFirstToOne()
    {
        var bw = new BoneWeight();
        bw.Normalize();

        Assert.Equal(1f, bw.Weight0);
        Assert.Equal(0f, bw.Weight1);
        Assert.Equal(0f, bw.Weight2);
        Assert.Equal(0f, bw.Weight3);
    }

    [Fact]
    public void Normalize_PreservesWeightRatios()
    {
        var bw = new BoneWeight();
        bw.Weight0 = 2f;
        bw.Weight1 = 4f;
        bw.Weight2 = 0f;
        bw.Weight3 = 0f;

        bw.Normalize();

        // 2:4 ratio => 1/3 : 2/3
        Assert.True(MathF.Abs(bw.Weight0 - 1f / 3f) < 0.001f);
        Assert.True(MathF.Abs(bw.Weight1 - 2f / 3f) < 0.001f);
    }

    [Fact]
    public void SetWeight_NewBone_ReplacesLowestSlot()
    {
        var bw = new BoneWeight();
        bw.SetWeight(10, 0.5f);
        bw.SetWeight(20, 0.3f);
        bw.SetWeight(30, 0.1f);
        bw.SetWeight(40, 0.05f);

        // All 4 slots filled. Set a 5th bone with higher weight than lowest (0.05).
        bw.SetWeight(50, 0.4f);

        // Bone 50 should replace bone 40 (lowest weight 0.05)
        Assert.True(bw.GetWeight(50) > 0f, "Bone 50 should have been added");
        Assert.Equal(0f, bw.GetWeight(40));
    }

    [Fact]
    public void SetWeight_NewBoneLowerWeight_DoesNotReplace()
    {
        var bw = new BoneWeight();
        bw.SetWeight(10, 0.5f);
        bw.SetWeight(20, 0.3f);
        bw.SetWeight(30, 0.2f);
        bw.SetWeight(40, 0.1f);

        // Try to set a weight lower than the current minimum (0.1)
        bw.SetWeight(50, 0.05f);

        Assert.Equal(0f, bw.GetWeight(50));
        Assert.True(bw.GetWeight(40) > 0f);
    }

    [Fact]
    public void SetWeight_ExistingBone_UpdatesWeight()
    {
        var bw = new BoneWeight();
        bw.SetWeight(10, 0.5f);
        bw.SetWeight(10, 0.9f);

        Assert.True(MathF.Abs(bw.GetWeight(10) - 0.9f) < 0.001f);
    }

    [Fact]
    public void GetWeight_NonExistentBone_ReturnsZero()
    {
        var bw = new BoneWeight();
        bw.SetWeight(10, 0.5f);

        Assert.Equal(0f, bw.GetWeight(99));
    }

    [Fact]
    public void GetWeight_AllSlots_ReturnsCorrectValues()
    {
        var bw = new BoneWeight();
        bw.SetWeight(1, 0.4f);
        bw.SetWeight(2, 0.3f);
        bw.SetWeight(3, 0.2f);
        bw.SetWeight(4, 0.1f);

        Assert.True(MathF.Abs(bw.GetWeight(1) - 0.4f) < 0.001f);
        Assert.True(MathF.Abs(bw.GetWeight(2) - 0.3f) < 0.001f);
        Assert.True(MathF.Abs(bw.GetWeight(3) - 0.2f) < 0.001f);
        Assert.True(MathF.Abs(bw.GetWeight(4) - 0.1f) < 0.001f);
    }
}

#endregion

#region BoneKeyframeTests

public class BoneKeyframeTests
{
    [Fact]
    public void Lerp_Midpoint_InterpolatesCorrectly()
    {
        var kfA = new BoneKeyframe(0f,
            Quaternion.Identity,
            Vector3.Zero,
            Vector3.One);

        var kfB = new BoneKeyframe(1f,
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
            new Vector3(10, 0, 0),
            new Vector3(2, 2, 2));

        var mid = BoneKeyframe.Lerp(kfA, kfB, 0.5f);

        Assert.True(MathF.Abs(mid.Time - 0.5f) < 0.001f);
        Assert.True(MathF.Abs(mid.Translation.X - 5f) < 0.001f);
        Assert.True(MathF.Abs(mid.Scale.X - 1.5f) < 0.001f);
        Assert.True(MathF.Abs(mid.Scale.Y - 1.5f) < 0.001f);
    }

    [Fact]
    public void Lerp_AtZero_ReturnsFirstKeyframe()
    {
        var kfA = new BoneKeyframe(0f, Quaternion.Identity, new Vector3(1, 2, 3), Vector3.One);
        var kfB = new BoneKeyframe(1f, Quaternion.Identity, new Vector3(4, 5, 6), Vector3.One);

        var result = BoneKeyframe.Lerp(kfA, kfB, 0f);

        Assert.True(MathF.Abs(result.Translation.X - 1f) < 0.001f);
        Assert.True(MathF.Abs(result.Translation.Y - 2f) < 0.001f);
        Assert.True(MathF.Abs(result.Translation.Z - 3f) < 0.001f);
    }

    [Fact]
    public void Lerp_AtOne_ReturnsSecondKeyframe()
    {
        var kfA = new BoneKeyframe(0f, Quaternion.Identity, new Vector3(1, 2, 3), Vector3.One);
        var kfB = new BoneKeyframe(1f, Quaternion.Identity, new Vector3(4, 5, 6), Vector3.One);

        var result = BoneKeyframe.Lerp(kfA, kfB, 1f);

        Assert.True(MathF.Abs(result.Translation.X - 4f) < 0.001f);
        Assert.True(MathF.Abs(result.Translation.Y - 5f) < 0.001f);
        Assert.True(MathF.Abs(result.Translation.Z - 6f) < 0.001f);
    }

    [Fact]
    public void Keyframe_DefaultConstructor_HasIdentityValues()
    {
        var kf = new BoneKeyframe();

        Assert.Equal(Quaternion.Identity, kf.Rotation);
        Assert.Equal(Vector3.Zero, kf.Translation);
        Assert.Equal(Vector3.One, kf.Scale);
    }
}

#endregion

#region BoneTrackTests

public class BoneTrackTests
{
    private static BoneTrack CreateTrackWithKeyframes()
    {
        var track = new BoneTrack(0, "Root");
        track.InsertKeyframe(new BoneKeyframe(0f, Quaternion.Identity, Vector3.Zero, Vector3.One));
        track.InsertKeyframe(new BoneKeyframe(1f, Quaternion.Identity, new Vector3(10, 0, 0), Vector3.One));
        track.InsertKeyframe(new BoneKeyframe(2f, Quaternion.Identity, new Vector3(20, 0, 0), Vector3.One));
        return track;
    }

    [Fact]
    public void Evaluate_EmptyTrack_ReturnsDefaultKeyframe()
    {
        var track = new BoneTrack(0, "Root");
        var result = track.Evaluate(0.5f);

        Assert.True(MathF.Abs(result.Time - 0.5f) < 0.001f);
        Assert.Equal(Quaternion.Identity, result.Rotation);
    }

    [Fact]
    public void Evaluate_BeforeFirstKeyframe_ReturnsFirst()
    {
        var track = CreateTrackWithKeyframes();
        var result = track.Evaluate(-1f);

        Assert.True(MathF.Abs(result.Translation.X - 0f) < 0.001f);
    }

    [Fact]
    public void Evaluate_AfterLastKeyframe_ReturnsLast()
    {
        var track = CreateTrackWithKeyframes();
        var result = track.Evaluate(5f);

        Assert.True(MathF.Abs(result.Translation.X - 20f) < 0.001f);
    }

    [Fact]
    public void Evaluate_AtExactKeyframeTime_ReturnsKeyframe()
    {
        var track = CreateTrackWithKeyframes();
        var result = track.Evaluate(1f);

        Assert.True(MathF.Abs(result.Translation.X - 10f) < 0.001f);
    }

    [Fact]
    public void Evaluate_BetweenKeyframes_Interpolates()
    {
        var track = CreateTrackWithKeyframes();
        var result = track.Evaluate(0.5f);

        // Midpoint between 0 and 10
        Assert.True(MathF.Abs(result.Translation.X - 5f) < 0.001f);
    }

    [Fact]
    public void Evaluate_SingleKeyframe_ReturnsThatKeyframe()
    {
        var track = new BoneTrack(0, "Root");
        track.InsertKeyframe(new BoneKeyframe(1f, Quaternion.Identity, new Vector3(7, 0, 0), Vector3.One));

        var before = track.Evaluate(0f);
        var after = track.Evaluate(5f);

        Assert.True(MathF.Abs(before.Translation.X - 7f) < 0.001f);
        Assert.True(MathF.Abs(after.Translation.X - 7f) < 0.001f);
    }

    [Fact]
    public void InsertKeyframe_MaintainsSortedOrder()
    {
        var track = new BoneTrack(0, "Root");
        track.InsertKeyframe(new BoneKeyframe(2f));
        track.InsertKeyframe(new BoneKeyframe(0f));
        track.InsertKeyframe(new BoneKeyframe(1f));

        Assert.Equal(3, track.Keyframes.Count);
        Assert.True(track.Keyframes[0].Time < track.Keyframes[1].Time);
        Assert.True(track.Keyframes[1].Time < track.Keyframes[2].Time);
    }

    [Fact]
    public void InsertKeyframe_SameTime_ReplacesExisting()
    {
        var track = new BoneTrack(0, "Root");
        track.InsertKeyframe(new BoneKeyframe(1f, Quaternion.Identity, new Vector3(5, 0, 0), Vector3.One));
        track.InsertKeyframe(new BoneKeyframe(1f, Quaternion.Identity, new Vector3(99, 0, 0), Vector3.One));

        Assert.Single(track.Keyframes);
        Assert.True(MathF.Abs(track.Keyframes[0].Translation.X - 99f) < 0.001f);
    }

    [Fact]
    public void DeleteKeyframe_ExistingKeyframe_ReturnsTrue()
    {
        var track = CreateTrackWithKeyframes();

        bool deleted = track.DeleteKeyframe(1f);

        Assert.True(deleted);
        Assert.Equal(2, track.Keyframes.Count);
    }

    [Fact]
    public void DeleteKeyframe_NonExistent_ReturnsFalse()
    {
        var track = CreateTrackWithKeyframes();

        bool deleted = track.DeleteKeyframe(5f);

        Assert.False(deleted);
        Assert.Equal(3, track.Keyframes.Count);
    }

    [Fact]
    public void DeleteKeyframe_WithinTolerance_Deletes()
    {
        var track = new BoneTrack(0, "Root");
        track.InsertKeyframe(new BoneKeyframe(1f));

        bool deleted = track.DeleteKeyframe(1.005f, 0.01f);

        Assert.True(deleted);
        Assert.Empty(track.Keyframes);
    }
}

#endregion
