using System;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Animation;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using Xunit;

namespace TinyMesh.Tests.Core;

#region AnimationClipTests

public class AnimationClipTests
{
    [Fact]
    public void Constructor_Defaults_SetsNameDurationFrameRate()
    {
        var clip = new AnimationClip();

        Assert.Equal("Animation", clip.Name);
        Assert.Equal(4f, clip.Duration);
        Assert.Equal(24f, clip.FrameRate);
        Assert.Empty(clip.Tracks);
    }

    [Fact]
    public void Constructor_CustomValues_SetsCorrectly()
    {
        var clip = new AnimationClip("Walk", 2f);

        Assert.Equal("Walk", clip.Name);
        Assert.Equal(2f, clip.Duration);
    }

    [Fact]
    public void GetOrCreateTrack_NewBone_CreatesTrack()
    {
        var clip = new AnimationClip();

        var track = clip.GetOrCreateTrack(0, "Root");

        Assert.Single(clip.Tracks);
        Assert.Equal(0, track.BoneId);
        Assert.Equal("Root", track.BoneName);
    }

    [Fact]
    public void GetOrCreateTrack_ExistingBone_ReturnsSameTrack()
    {
        var clip = new AnimationClip();
        var track1 = clip.GetOrCreateTrack(0, "Root");
        var track2 = clip.GetOrCreateTrack(0, "Root");

        Assert.Same(track1, track2);
        Assert.Single(clip.Tracks);
    }

    [Fact]
    public void FindTrack_ExistingBone_ReturnsTrack()
    {
        var clip = new AnimationClip();
        var created = clip.GetOrCreateTrack(1, "Spine");

        var found = clip.FindTrack(1);

        Assert.Same(created, found);
    }

    [Fact]
    public void FindTrack_MissingBone_ReturnsNull()
    {
        var clip = new AnimationClip();

        Assert.Null(clip.FindTrack(99));
    }

    [Fact]
    public void InsertKeyframe_AddsViaClip_TrackGetsKeyframe()
    {
        var clip = new AnimationClip();
        var kf = new BoneKeyframe(0.5f, Quaternion.Identity, new Vector3(1, 0, 0), Vector3.One);

        clip.InsertKeyframe(0, "Root", kf);

        Assert.Single(clip.Tracks);
        var track = clip.FindTrack(0);
        Assert.NotNull(track);
        Assert.Single(track.Keyframes);
        Assert.True(MathF.Abs(track.Keyframes[0].Translation.X - 1f) < 0.001f);
    }

    [Fact]
    public void DeleteKeyframe_RemovesKeyframe_RemovesEmptyTrack()
    {
        var clip = new AnimationClip();
        clip.InsertKeyframe(0, "Root", new BoneKeyframe(1f));

        bool deleted = clip.DeleteKeyframe(0, 1f);

        Assert.True(deleted);
        Assert.Empty(clip.Tracks);
    }

    [Fact]
    public void DeleteKeyframe_TrackWithMultipleKeyframes_KeepsTrack()
    {
        var clip = new AnimationClip();
        clip.InsertKeyframe(0, "Root", new BoneKeyframe(0f));
        clip.InsertKeyframe(0, "Root", new BoneKeyframe(1f));

        clip.DeleteKeyframe(0, 1f);

        Assert.Single(clip.Tracks);
        Assert.Single(clip.FindTrack(0)!.Keyframes);
    }

    [Fact]
    public void Evaluate_AppliesKeyframeData_ToArmatureBones()
    {
        var armature = new Armature("Test");
        var root = armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        armature.ComputeBindMatrices();

        var clip = new AnimationClip();
        var translation = new Vector3(5, 0, 0);
        clip.InsertKeyframe(root.Id, "Root",
            new BoneKeyframe(0f, Quaternion.Identity, translation, Vector3.One));

        clip.Evaluate(0f, armature);

        Assert.Equal(translation, root.PoseTranslation);
    }

    [Fact]
    public void TimeToFrame_ConvertsCorrectly()
    {
        var clip = new AnimationClip { FrameRate = 30f };

        Assert.Equal(30, clip.TimeToFrame(1f));
        Assert.Equal(15, clip.TimeToFrame(0.5f));
        Assert.Equal(0, clip.TimeToFrame(0f));
    }

    [Fact]
    public void FrameToTime_ConvertsCorrectly()
    {
        var clip = new AnimationClip { FrameRate = 24f };

        Assert.True(MathF.Abs(clip.FrameToTime(24) - 1f) < 0.001f);
        Assert.True(MathF.Abs(clip.FrameToTime(12) - 0.5f) < 0.001f);
        Assert.True(MathF.Abs(clip.FrameToTime(0) - 0f) < 0.001f);
    }

    [Fact]
    public void Duration_AutoExtends_WhenKeyframeExceedsIt()
    {
        var clip = new AnimationClip("Short", 1f);
        Assert.Equal(1f, clip.Duration);

        clip.InsertKeyframe(0, "Root", new BoneKeyframe(5f));

        Assert.True(clip.Duration >= 5f);
    }

    [Fact]
    public void Duration_DoesNotShrink_WhenKeyframeDeleted()
    {
        var clip = new AnimationClip("Test", 1f);
        clip.InsertKeyframe(0, "Root", new BoneKeyframe(3f));
        Assert.True(clip.Duration >= 3f);

        clip.DeleteKeyframe(0, 3f);

        // Duration should not shrink below original
        Assert.True(clip.Duration >= 3f);
    }

    [Fact]
    public void FrameCount_MatchesDurationTimesFrameRate()
    {
        var clip = new AnimationClip("Test", 2f) { FrameRate = 30f };

        Assert.Equal((int)MathF.Ceiling(2f * 30f), clip.FrameCount);
    }
}

#endregion

#region AnimationPlayerTests

public class AnimationPlayerTests
{
    private static AnimationPlayer CreatePlayerWithClip(float duration = 2f)
    {
        var clip = new AnimationClip("Test", duration) { FrameRate = 24f };
        clip.InsertKeyframe(0, "Root", new BoneKeyframe(0f));
        clip.InsertKeyframe(0, "Root",
            new BoneKeyframe(duration, Quaternion.Identity, new Vector3(10, 0, 0), Vector3.One));
        return new AnimationPlayer { CurrentClip = clip };
    }

    [Fact]
    public void InitialState_IsStopped_TimeIsZero()
    {
        var player = new AnimationPlayer();

        Assert.True(player.IsStopped);
        Assert.Equal(PlaybackMode.Stopped, player.Mode);
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void Play_SetsPlayingMode()
    {
        var player = CreatePlayerWithClip();

        player.Play();

        Assert.True(player.IsPlaying);
        Assert.Equal(PlaybackMode.Playing, player.Mode);
    }

    [Fact]
    public void Pause_FromPlaying_SetsPausedMode()
    {
        var player = CreatePlayerWithClip();
        player.Play();

        player.Pause();

        Assert.True(player.IsPaused);
        Assert.Equal(PlaybackMode.Paused, player.Mode);
    }

    [Fact]
    public void Stop_ResetsTimeToZero()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.Update(0.5f);

        player.Stop();

        Assert.True(player.IsStopped);
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void TogglePlayPause_FromStopped_Plays()
    {
        var player = CreatePlayerWithClip();

        player.TogglePlayPause();

        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void TogglePlayPause_FromPlaying_Pauses()
    {
        var player = CreatePlayerWithClip();
        player.Play();

        player.TogglePlayPause();

        Assert.True(player.IsPaused);
    }

    [Fact]
    public void TogglePlayPause_FromPaused_Plays()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.Pause();

        player.TogglePlayPause();

        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void Update_AdvancesTime()
    {
        var player = CreatePlayerWithClip();
        player.Play();

        player.Update(0.5f);

        Assert.True(MathF.Abs(player.CurrentTime - 0.5f) < 0.001f);
    }

    [Fact]
    public void Update_RespectsPlaybackSpeed()
    {
        var player = CreatePlayerWithClip();
        player.PlaybackSpeed = 2.0f;
        player.Play();

        player.Update(0.25f);

        Assert.True(MathF.Abs(player.CurrentTime - 0.5f) < 0.001f);
    }

    [Fact]
    public void Update_WhenPaused_DoesNotAdvance()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.Pause();

        player.Update(1f);

        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void Update_Looping_WrapsTime()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.IsLooping = true;
        player.Play();

        player.Update(2.5f);

        // Should wrap: 2.5 % 2.0 = 0.5
        Assert.True(MathF.Abs(player.CurrentTime - 0.5f) < 0.001f);
        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void Update_NonLooping_PausesAtEnd()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.IsLooping = false;
        player.Play();

        player.Update(3f);

        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
        Assert.True(player.IsPaused);
    }

    [Fact]
    public void NextFrame_AdvancesByOneFrame()
    {
        var player = CreatePlayerWithClip();
        float frameTime = 1f / player.CurrentClip!.FrameRate;

        player.NextFrame();

        Assert.True(MathF.Abs(player.CurrentTime - frameTime) < 0.001f);
    }

    [Fact]
    public void PreviousFrame_GoesBackByOneFrame()
    {
        var player = CreatePlayerWithClip();
        float frameTime = 1f / player.CurrentClip!.FrameRate;
        player.SetTime(1f);

        player.PreviousFrame();

        Assert.True(MathF.Abs(player.CurrentTime - (1f - frameTime)) < 0.001f);
    }

    [Fact]
    public void SetTime_ClampsToRange()
    {
        var player = CreatePlayerWithClip(duration: 2f);

        player.SetTime(-1f);
        Assert.Equal(0f, player.CurrentTime);

        player.SetTime(99f);
        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
    }

    [Fact]
    public void SetFrame_ConvertsToTimeCorrectly()
    {
        var player = CreatePlayerWithClip();
        float frameRate = player.CurrentClip!.FrameRate;

        player.SetFrame(12);

        float expected = 12f / frameRate;
        Assert.True(MathF.Abs(player.CurrentTime - expected) < 0.001f);
    }

    [Fact]
    public void GoToStart_SetsTimeToZero()
    {
        var player = CreatePlayerWithClip();
        player.SetTime(1f);

        player.GoToStart();

        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void GoToEnd_SetsTimeToDuration()
    {
        var player = CreatePlayerWithClip(duration: 2f);

        player.GoToEnd();

        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
    }

    [Fact]
    public void Apply_EvaluatesClipOntoArmature()
    {
        var armature = new Armature("Test");
        var root = armature.AddBone("Root", Vector3.Zero, Vector3.UnitY);
        armature.ComputeBindMatrices();

        var clip = new AnimationClip("Move", 1f);
        clip.InsertKeyframe(root.Id, "Root",
            new BoneKeyframe(0f, Quaternion.Identity, Vector3.Zero, Vector3.One));
        clip.InsertKeyframe(root.Id, "Root",
            new BoneKeyframe(1f, Quaternion.Identity, new Vector3(10, 0, 0), Vector3.One));

        var player = new AnimationPlayer { CurrentClip = clip };
        player.SetTime(0.5f);
        player.Apply(armature);

        // At t=0.5, translation should be ~(5,0,0)
        Assert.True(MathF.Abs(root.PoseTranslation.X - 5f) < 0.001f);
    }

    [Fact]
    public void CurrentFrame_MatchesTimeAndFrameRate()
    {
        var player = CreatePlayerWithClip();
        player.SetTime(1f);

        int expected = (int)MathF.Round(1f * player.CurrentClip!.FrameRate);
        Assert.Equal(expected, player.CurrentFrame);
    }
}

#endregion

#region SkinningTests

public class SkinningTests
{
    /// Create a simple armature with 2 bones along the Y axis:
    /// Bone0: (0,0,0) -> (0,1,0), Bone1: (0,1,0) -> (0,2,0)
    private static Armature CreateTwoBoneArmature()
    {
        var armature = new Armature("SkinTest");
        var root = armature.AddBone("Bone0", Vector3.Zero, Vector3.UnitY);
        armature.AddBone("Bone1", Vector3.UnitY, new Vector3(0, 2, 0), root);
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();
        return armature;
    }

    /// Create a simple mesh with 4 vertices forming a plane along Y.
    private static HalfEdgeMesh CreateSimpleMesh()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(-0.5f, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(0.5f, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0.5f, 2, 0));
        var v3 = mesh.AddVertex(new Vector3(-0.5f, 2, 0));
        mesh.AddFace(v0, v1, v2, v3);
        return mesh;
    }

    [Fact]
    public void ComputeSkinnedPositions_NoWeights_ReturnsOriginalPositions()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();
        // No weights assigned

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        foreach (var v in mesh.Vertices)
        {
            Assert.True(Vector3.Distance(v.Position, result[v.Id]) < 0.001f,
                $"Vertex {v.Id}: expected {v.Position}, got {result[v.Id]}");
        }
    }

    [Fact]
    public void ComputeSkinnedPositions_SingleBoneFullWeight_IdentityPose_ReturnsOriginal()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();

        // All vertices fully weighted to bone 0
        foreach (var v in mesh.Vertices)
        {
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);
        }

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        // With identity pose, skinned positions should match originals
        foreach (var v in mesh.Vertices)
        {
            Assert.True(Vector3.Distance(v.Position, result[v.Id]) < 0.01f,
                $"Vertex {v.Id}: expected ~{v.Position}, got {result[v.Id]}");
        }
    }

    [Fact]
    public void ComputeSkinnedPositions_SingleBoneFullWeight_RotatedBone_DeformsVertices()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();

        // All vertices weighted to bone 0
        foreach (var v in mesh.Vertices)
        {
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);
        }

        // Save original positions
        var originals = new Vector3[mesh.Vertices.Count];
        for (int i = 0; i < mesh.Vertices.Count; i++)
            originals[i] = mesh.Vertices[i].Position;

        // Rotate bone 0 by 90 degrees around Z
        var bone0 = armature.FindBone(0)!;
        bone0.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        armature.ComputePoseMatrices();

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        // At least some vertices should have moved
        bool anyMoved = false;
        foreach (var v in mesh.Vertices)
        {
            if (Vector3.Distance(originals[v.Id], result[v.Id]) > 0.01f)
                anyMoved = true;
        }
        Assert.True(anyMoved, "Rotating a bone should deform weighted vertices");
    }

    [Fact]
    public void ComputeSkinnedPositions_BlendedWeights_InterpolatesBetweenBones()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 1, 0));

        // Rotate bone1 so the two bones produce different skinning results
        var bone1 = armature.FindBone(1)!;
        bone1.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        armature.ComputePoseMatrices();

        // Compute with full weight on bone0
        mesh.VertexWeights[v0.Id] = new BoneWeight(0, 1.0f);
        var resultBone0Only = Skinning.ComputeSkinnedPositions(mesh, armature);

        // Compute with full weight on bone1
        mesh.VertexWeights[v0.Id] = new BoneWeight(1, 1.0f);
        var resultBone1Only = Skinning.ComputeSkinnedPositions(mesh, armature);

        // Compute with 50/50 blend
        var bw = new BoneWeight();
        bw.BoneIndex0 = 0;
        bw.Weight0 = 0.5f;
        bw.BoneIndex1 = 1;
        bw.Weight1 = 0.5f;
        mesh.VertexWeights[v0.Id] = bw;
        var resultBlended = Skinning.ComputeSkinnedPositions(mesh, armature);

        // Blended result should be the average of the two single-bone results
        var expected = (resultBone0Only[v0.Id] + resultBone1Only[v0.Id]) * 0.5f;
        Assert.True(Vector3.Distance(resultBlended[v0.Id], expected) < 0.01f,
            $"Blended result {resultBlended[v0.Id]} should be average of bone0 {resultBone0Only[v0.Id]} and bone1 {resultBone1Only[v0.Id]}, expected {expected}");
    }

    [Fact]
    public void ApplySkinnedPositions_MutatesVertexPositions()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();

        // Weight all vertices to bone 0
        foreach (var v in mesh.Vertices)
        {
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);
        }

        // Save bind positions
        int maxId = 0;
        foreach (var v in mesh.Vertices)
            if (v.Id > maxId) maxId = v.Id;
        var bindPositions = new Vector3[maxId + 1];
        foreach (var v in mesh.Vertices)
            bindPositions[v.Id] = v.Position;

        // Rotate bone to deform
        var bone0 = armature.FindBone(0)!;
        bone0.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        armature.ComputePoseMatrices();

        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        // Verify vertex positions were mutated
        bool anyChanged = false;
        foreach (var v in mesh.Vertices)
        {
            if (Vector3.Distance(bindPositions[v.Id], v.Position) > 0.01f)
                anyChanged = true;
        }
        Assert.True(anyChanged, "ApplySkinnedPositions should mutate vertex positions");
    }

    [Fact]
    public void ApplySkinnedPositions_MatchesComputeSkinnedPositions()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();

        foreach (var v in mesh.Vertices)
        {
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);
        }

        // Save bind positions
        int maxId = 0;
        foreach (var v in mesh.Vertices)
            if (v.Id > maxId) maxId = v.Id;
        var bindPositions = new Vector3[maxId + 1];
        foreach (var v in mesh.Vertices)
            bindPositions[v.Id] = v.Position;

        // Apply a pose
        var bone0 = armature.FindBone(0)!;
        bone0.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4f);
        armature.ComputePoseMatrices();

        var computed = Skinning.ComputeSkinnedPositions(mesh, armature);
        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        foreach (var v in mesh.Vertices)
        {
            Assert.True(Vector3.Distance(computed[v.Id], v.Position) < 0.001f,
                $"Vertex {v.Id}: Apply and Compute should produce the same result");
        }
    }
}

#endregion
