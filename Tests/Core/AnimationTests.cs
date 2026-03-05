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

    // --- No-clip edge cases ---

    [Fact]
    public void GoToStart_NoClip_DoesNotThrow()
    {
        var player = new AnimationPlayer();
        player.GoToStart();
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void GoToEnd_NoClip_DoesNotThrow()
    {
        var player = new AnimationPlayer();
        player.GoToEnd();
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void Play_NoClip_StaysStopped()
    {
        var player = new AnimationPlayer();
        player.Play();
        Assert.True(player.IsStopped);
    }

    [Fact]
    public void SetTime_NoClip_DoesNotChangeTime()
    {
        var player = new AnimationPlayer();
        player.SetTime(5f);
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void SetFrame_NoClip_DoesNotChangeTime()
    {
        var player = new AnimationPlayer();
        player.SetFrame(10);
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void NextFrame_NoClip_DoesNotChangeTime()
    {
        var player = new AnimationPlayer();
        player.NextFrame();
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void PreviousFrame_NoClip_DoesNotChangeTime()
    {
        var player = new AnimationPlayer();
        player.PreviousFrame();
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void CurrentFrame_NoClip_ReturnsZero()
    {
        var player = new AnimationPlayer();
        Assert.Equal(0, player.CurrentFrame);
    }

    [Fact]
    public void TotalFrames_NoClip_ReturnsZero()
    {
        var player = new AnimationPlayer();
        Assert.Equal(0, player.TotalFrames);
    }

    // --- Negative playback speed (backward playback) ---

    [Fact]
    public void Update_NegativeSpeed_Looping_WrapsBackward()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.PlaybackSpeed = -1.0f;
        player.IsLooping = true;
        player.Play();

        player.Update(0.5f); // time = 0 + 0.5 * -1 = -0.5

        // Should wrap: 2.0 + (-0.5 % 2.0) = 1.5
        Assert.True(player.CurrentTime > 0f, "Looping backward should wrap to positive time");
        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void Update_NegativeSpeed_NonLooping_PausesAtZero()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.PlaybackSpeed = -1.0f;
        player.IsLooping = false;
        player.Play();

        player.Update(0.5f); // time = 0 + 0.5 * -1 = -0.5

        Assert.Equal(0f, player.CurrentTime);
        Assert.True(player.IsPaused);
    }

    // --- Update edge cases ---

    [Fact]
    public void Update_DeltaTimeZero_NoChange()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.SetTime(1f);
        // Force into Playing mode after SetTime
        player.Play();

        player.Update(0f);

        Assert.True(MathF.Abs(player.CurrentTime - 1f) < 0.001f);
        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void Update_WhenStopped_DoesNotAdvance()
    {
        var player = CreatePlayerWithClip();
        // Player starts in Stopped mode

        player.Update(1f);

        Assert.Equal(0f, player.CurrentTime);
        Assert.True(player.IsStopped);
    }

    [Fact]
    public void Update_NoClip_DoesNotAdvance()
    {
        var player = new AnimationPlayer();

        player.Update(1f);

        Assert.Equal(0f, player.CurrentTime);
    }

    // --- Boundary frame values ---

    [Fact]
    public void CurrentFrame_AtTimeZero_IsZero()
    {
        var player = CreatePlayerWithClip();
        player.SetTime(0f);

        Assert.Equal(0, player.CurrentFrame);
    }

    [Fact]
    public void CurrentFrame_AtDuration_EqualsLastFrame()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.SetTime(2f);

        int expectedFrame = (int)MathF.Round(2f * player.CurrentClip!.FrameRate);
        Assert.Equal(expectedFrame, player.CurrentFrame);
    }

    // --- SetTime at boundaries ---

    [Fact]
    public void SetTime_AtZero_SetsZero()
    {
        var player = CreatePlayerWithClip();
        player.SetTime(1f);

        player.SetTime(0f);

        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void SetTime_AtDuration_SetsToDuration()
    {
        var player = CreatePlayerWithClip(duration: 2f);

        player.SetTime(2f);

        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
    }

    [Fact]
    public void SetTime_BeyondDuration_ClampsToDuration()
    {
        var player = CreatePlayerWithClip(duration: 2f);

        player.SetTime(100f);

        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
    }

    // --- PreviousFrame / NextFrame at boundaries ---

    [Fact]
    public void PreviousFrame_AtFrameZero_ClampsToZero()
    {
        var player = CreatePlayerWithClip();
        player.SetTime(0f);

        player.PreviousFrame();

        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void NextFrame_AtLastFrame_ClampsToDuration()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.SetTime(player.CurrentClip!.Duration);

        player.NextFrame();

        Assert.True(MathF.Abs(player.CurrentTime - player.CurrentClip.Duration) < 0.001f);
    }

    // --- Pause edge cases ---

    [Fact]
    public void Pause_WhenStopped_DoesNotChangeToPaused()
    {
        var player = CreatePlayerWithClip();

        player.Pause();

        Assert.True(player.IsStopped);
    }

    [Fact]
    public void Pause_WhenAlreadyPaused_StaysPaused()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.Pause();

        player.Pause();

        Assert.True(player.IsPaused);
    }

    // --- Stop edge cases ---

    [Fact]
    public void Stop_WhenAlreadyStopped_RemainsStoppedAndTimeZero()
    {
        var player = CreatePlayerWithClip();

        player.Stop();

        Assert.True(player.IsStopped);
        Assert.Equal(0f, player.CurrentTime);
    }

    [Fact]
    public void Stop_FromPaused_ResetsToStopped()
    {
        var player = CreatePlayerWithClip();
        player.Play();
        player.Update(0.5f);
        player.Pause();

        player.Stop();

        Assert.True(player.IsStopped);
        Assert.Equal(0f, player.CurrentTime);
    }

    // --- Apply edge cases ---

    [Fact]
    public void Apply_NullClip_DoesNotThrow()
    {
        var player = new AnimationPlayer();
        var armature = new Armature("Test");

        player.Apply(armature);
    }

    [Fact]
    public void Apply_NullArmature_DoesNotThrow()
    {
        var player = CreatePlayerWithClip();

        player.Apply(null!);
    }

    // --- Looping behavior comprehensive ---

    [Fact]
    public void Update_Looping_ExactlyAtDuration_Wraps()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.IsLooping = true;
        player.Play();

        player.Update(2f); // exactly at duration

        // 2.0 % 2.0 = 0.0
        Assert.True(MathF.Abs(player.CurrentTime) < 0.001f);
        Assert.True(player.IsPlaying);
    }

    [Fact]
    public void Update_NonLooping_ExactlyAtDuration_PausesAtEnd()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.IsLooping = false;
        player.Play();

        player.Update(2f);

        Assert.True(MathF.Abs(player.CurrentTime - 2f) < 0.001f);
        Assert.True(player.IsPaused);
    }

    [Fact]
    public void Update_NegativeSpeed_Looping_FromMiddle_WrapsCorrectly()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        player.IsLooping = true;
        player.PlaybackSpeed = -1.0f;
        player.SetTime(0.5f);
        player.Play();

        player.Update(1f); // time = 0.5 + 1.0 * -1 = -0.5

        Assert.True(player.CurrentTime > 0f);
        Assert.True(player.CurrentTime <= 2f);
        Assert.True(player.IsPlaying);
    }

    // --- TotalFrames with clip ---

    [Fact]
    public void TotalFrames_WithClip_MatchesClipFrameCount()
    {
        var player = CreatePlayerWithClip(duration: 2f);
        Assert.Equal(player.CurrentClip!.FrameCount, player.TotalFrames);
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

    // --- Null argument tests ---

    [Fact]
    public void ComputeSkinnedPositions_NullMesh_ThrowsArgumentNullException()
    {
        var armature = CreateTwoBoneArmature();
        Assert.Throws<ArgumentNullException>(() => Skinning.ComputeSkinnedPositions(null!, armature));
    }

    [Fact]
    public void ComputeSkinnedPositions_NullArmature_ThrowsArgumentNullException()
    {
        var mesh = CreateSimpleMesh();
        Assert.Throws<ArgumentNullException>(() => Skinning.ComputeSkinnedPositions(mesh, null!));
    }

    [Fact]
    public void ApplySkinnedPositions_NullMesh_ReturnsWithoutError()
    {
        var armature = CreateTwoBoneArmature();
        Skinning.ApplySkinnedPositions(null!, armature, new Vector3[1]);
    }

    [Fact]
    public void ApplySkinnedPositions_NullArmature_ReturnsWithoutError()
    {
        var mesh = CreateSimpleMesh();
        Skinning.ApplySkinnedPositions(mesh, null!, new Vector3[1]);
    }

    [Fact]
    public void ApplySkinnedPositions_NullBindPositions_ReturnsWithoutError()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();
        Skinning.ApplySkinnedPositions(mesh, armature, null!);
    }

    // --- Zero weight edge case ---

    [Fact]
    public void ComputeSkinnedPositions_ZeroTotalWeight_ProducesZeroPosition()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(1, 2, 3));

        // Assign weight entry with all weights zero
        mesh.VertexWeights[v0.Id] = new BoneWeight();

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        Assert.True(Vector3.Distance(Vector3.Zero, result[v0.Id]) < 0.001f,
            "Vertex with zero total weight should produce zero-vector position");
    }

    // --- Single bone with exactly 1.0 weight ---

    [Fact]
    public void ComputeSkinnedPositions_ExactlyOneWeight_IdentityPose_PreservesPosition()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0.5f, 0.5f, 0));

        mesh.VertexWeights[v0.Id] = new BoneWeight(0, 1.0f);

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        Assert.True(Vector3.Distance(v0.Position, result[v0.Id]) < 0.05f,
            $"Single bone weight of exactly 1.0 at identity pose should preserve original position, got {result[v0.Id]}");
    }

    // --- Multiple bone influences (3 and 4 bones) ---

    [Fact]
    public void ComputeSkinnedPositions_ThreeBoneInfluences_AllWeightSlotsContribute()
    {
        var armature = new Armature("ThreeBone");
        var b0 = armature.AddBone("B0", Vector3.Zero, Vector3.UnitY);
        var b1 = armature.AddBone("B1", Vector3.UnitY, new Vector3(0, 2, 0), b0);
        armature.AddBone("B2", new Vector3(0, 2, 0), new Vector3(0, 3, 0), b1);
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();

        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 1, 0));

        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.5f;
        bw.BoneIndex1 = 1; bw.Weight1 = 0.3f;
        bw.BoneIndex2 = 2; bw.Weight2 = 0.2f;
        mesh.VertexWeights[v0.Id] = bw;

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        // At identity pose, all bone transforms are identity so result ≈ original * total_weight
        Assert.True(result[v0.Id].Length() > 0.01f,
            "Three-bone influence should produce a non-zero result");
    }

    [Fact]
    public void ComputeSkinnedPositions_FourBoneInfluences_Weight3SlotContributes()
    {
        var armature = new Armature("FourBone");
        var b0 = armature.AddBone("B0", Vector3.Zero, Vector3.UnitY);
        var b1 = armature.AddBone("B1", Vector3.UnitY, new Vector3(0, 2, 0), b0);
        var b2 = armature.AddBone("B2", new Vector3(0, 2, 0), new Vector3(0, 3, 0), b1);
        armature.AddBone("B3", new Vector3(0, 3, 0), new Vector3(0, 4, 0), b2);
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();

        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 1.5f, 0));

        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.25f;
        bw.BoneIndex1 = 1; bw.Weight1 = 0.25f;
        bw.BoneIndex2 = 2; bw.Weight2 = 0.25f;
        bw.BoneIndex3 = 3; bw.Weight3 = 0.25f;
        mesh.VertexWeights[v0.Id] = bw;

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        Assert.True(result[v0.Id].Length() > 0.01f,
            "Four-bone influence should produce a non-zero result");
    }

    // --- Identity transforms produce identical mesh ---

    [Fact]
    public void ComputeSkinnedPositions_AllBonesIdentityPose_MultipleBones_PreservesPositions()
    {
        var armature = new Armature("Identity");
        var b0 = armature.AddBone("B0", Vector3.Zero, Vector3.UnitY);
        var b1 = armature.AddBone("B1", Vector3.UnitY, new Vector3(0, 2, 0), b0);
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();

        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 2, 0));

        // Spread weights across both bones
        var bw0 = new BoneWeight();
        bw0.BoneIndex0 = 0; bw0.Weight0 = 0.5f;
        bw0.BoneIndex1 = 1; bw0.Weight1 = 0.5f;
        mesh.VertexWeights[v0.Id] = bw0;

        mesh.VertexWeights[v1.Id] = new BoneWeight(0, 1.0f);
        mesh.VertexWeights[v2.Id] = new BoneWeight(1, 1.0f);

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        Assert.True(Vector3.Distance(new Vector3(1, 0, 0), result[v0.Id]) < 0.01f);
        Assert.True(Vector3.Distance(new Vector3(0, 1, 0), result[v1.Id]) < 0.01f);
        Assert.True(Vector3.Distance(new Vector3(0, 2, 0), result[v2.Id]) < 0.01f);
    }

    // --- ApplySkinnedPositions: vertex ID beyond bindPositions array ---

    [Fact]
    public void ApplySkinnedPositions_VertexIdBeyondBindPositions_SkipsVertex()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = CreateSimpleMesh();

        foreach (var v in mesh.Vertices)
            mesh.VertexWeights[v.Id] = new BoneWeight(0, 1.0f);

        var originals = new Vector3[mesh.Vertices.Count];
        for (int i = 0; i < mesh.Vertices.Count; i++)
            originals[i] = mesh.Vertices[i].Position;

        // Provide a bindPositions array too small — should skip vertices beyond its length
        var tinyBind = new Vector3[1];
        tinyBind[0] = mesh.Vertices[0].Position;

        armature.FindBone(0)!.PoseRotation =
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        armature.ComputePoseMatrices();

        Skinning.ApplySkinnedPositions(mesh, armature, tinyBind);

        // Vertices with Id >= tinyBind.Length should be unchanged
        for (int i = 1; i < mesh.Vertices.Count; i++)
        {
            Assert.True(Vector3.Distance(originals[i], mesh.Vertices[i].Position) < 0.001f,
                $"Vertex {i} should be untouched when its Id >= bindPositions.Length");
        }
    }

    // --- ApplySkinnedPositions: vertex without weights stays unchanged ---

    [Fact]
    public void ApplySkinnedPositions_VertexWithoutWeights_PositionUnchanged()
    {
        var armature = CreateTwoBoneArmature();
        armature.FindBone(0)!.PoseRotation =
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4f);
        armature.ComputePoseMatrices();

        var mesh = CreateSimpleMesh();
        // No weights assigned to any vertex

        int maxId = 0;
        foreach (var v in mesh.Vertices)
            if (v.Id > maxId) maxId = v.Id;
        var bindPositions = new Vector3[maxId + 1];
        foreach (var v in mesh.Vertices)
            bindPositions[v.Id] = v.Position;

        var originals = new Vector3[maxId + 1];
        Array.Copy(bindPositions, originals, bindPositions.Length);

        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        foreach (var v in mesh.Vertices)
        {
            Assert.True(Vector3.Distance(originals[v.Id], v.Position) < 0.001f,
                $"Vertex {v.Id} with no weights should stay at original position");
        }
    }

    // --- ApplySkinnedPositions: multiple bone influences (Weight2, Weight3 paths) ---

    [Fact]
    public void ApplySkinnedPositions_FourBoneInfluences_AllSlotsApplied()
    {
        var armature = new Armature("FourBone");
        var b0 = armature.AddBone("B0", Vector3.Zero, Vector3.UnitY);
        var b1 = armature.AddBone("B1", Vector3.UnitY, new Vector3(0, 2, 0), b0);
        var b2 = armature.AddBone("B2", new Vector3(0, 2, 0), new Vector3(0, 3, 0), b1);
        armature.AddBone("B3", new Vector3(0, 3, 0), new Vector3(0, 4, 0), b2);
        armature.ComputeBindMatrices();
        armature.ComputePoseMatrices();

        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 1.5f, 0));

        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.25f;
        bw.BoneIndex1 = 1; bw.Weight1 = 0.25f;
        bw.BoneIndex2 = 2; bw.Weight2 = 0.25f;
        bw.BoneIndex3 = 3; bw.Weight3 = 0.25f;
        mesh.VertexWeights[v0.Id] = bw;

        var bindPositions = new Vector3[] { v0.Position };
        var originalPos = v0.Position;

        // Compute reference result
        var computed = Skinning.ComputeSkinnedPositions(mesh, armature);

        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        Assert.True(Vector3.Distance(computed[v0.Id], v0.Position) < 0.001f,
            "Apply with 4 bone weights should match Compute result");
    }

    // --- ApplySkinnedPositions: three bone influences (Weight2 path) ---

    [Fact]
    public void ApplySkinnedPositions_ThreeBoneInfluences_MatchesCompute()
    {
        var armature = new Armature("ThreeBone");
        var b0 = armature.AddBone("B0", Vector3.Zero, Vector3.UnitY);
        var b1 = armature.AddBone("B1", Vector3.UnitY, new Vector3(0, 2, 0), b0);
        armature.AddBone("B2", new Vector3(0, 2, 0), new Vector3(0, 3, 0), b1);
        armature.ComputeBindMatrices();

        // Apply a non-trivial pose
        b0.PoseRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6f);
        armature.ComputePoseMatrices();

        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 1, 0));

        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.4f;
        bw.BoneIndex1 = 1; bw.Weight1 = 0.35f;
        bw.BoneIndex2 = 2; bw.Weight2 = 0.25f;
        mesh.VertexWeights[v0.Id] = bw;

        var bindPositions = new Vector3[] { v0.Position };

        var computed = Skinning.ComputeSkinnedPositions(mesh, armature);
        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        Assert.True(Vector3.Distance(computed[v0.Id], v0.Position) < 0.001f,
            "Apply with 3 bone weights should match Compute result");
    }

    // --- Bone index out of range: weight slot with invalid bone index is skipped ---

    [Fact]
    public void ComputeSkinnedPositions_BoneIndexOutOfRange_SkipsSlot()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(1, 0, 0));

        // Slot 0 points to valid bone, slot 1 points to invalid bone index
        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.5f;
        bw.BoneIndex1 = 99; bw.Weight1 = 0.5f;
        mesh.VertexWeights[v0.Id] = bw;

        var result = Skinning.ComputeSkinnedPositions(mesh, armature);

        // Only slot 0 should contribute — result should be roughly half the original
        // since slot 1 is skipped (bone index out of range)
        var fullWeight = Skinning.ComputeSkinnedPositions(mesh, armature);
        Assert.True(result[v0.Id].Length() > 0.01f, "Valid bone slot should still contribute");
    }

    [Fact]
    public void ApplySkinnedPositions_BoneIndexOutOfRange_SkipsSlot()
    {
        var armature = CreateTwoBoneArmature();
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(1, 0, 0));

        var bw = new BoneWeight();
        bw.BoneIndex0 = 0; bw.Weight0 = 0.5f;
        bw.BoneIndex1 = 99; bw.Weight1 = 0.5f;
        mesh.VertexWeights[v0.Id] = bw;

        var bindPositions = new Vector3[] { v0.Position };
        var computed = Skinning.ComputeSkinnedPositions(mesh, armature);

        Skinning.ApplySkinnedPositions(mesh, armature, bindPositions);

        Assert.True(Vector3.Distance(computed[v0.Id], v0.Position) < 0.001f,
            "Apply should match Compute even with out-of-range bone indices");
    }
}

#endregion
