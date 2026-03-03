using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Animation;

/// A collection of bone tracks representing a complete animation.
public class AnimationClip
{
    public string Name { get; set; }
    public float Duration { get; set; }
    public float FrameRate { get; set; } = 24f;
    public List<BoneTrack> Tracks { get; } = new();

    public int FrameCount => (int)MathF.Ceiling(Duration * FrameRate);

    public AnimationClip(string name = "Animation", float duration = 4f)
    {
        Name = name;
        Duration = duration;
    }

    /// Get or create a track for the specified bone.
    public BoneTrack GetOrCreateTrack(int boneId, string boneName)
    {
        var track = Tracks.FirstOrDefault(t => t.BoneId == boneId);
        if (track == null)
        {
            track = new BoneTrack(boneId, boneName);
            Tracks.Add(track);
        }
        return track;
    }

    /// Find the track for a bone, or null if none.
    public BoneTrack FindTrack(int boneId)
    {
        return Tracks.FirstOrDefault(t => t.BoneId == boneId);
    }

    /// Evaluate all tracks at the given time and apply to an armature.
    public void Evaluate(float time, Armature armature)
    {
        foreach (var track in Tracks)
        {
            var bone = armature.FindBone(track.BoneId);
            if (bone == null) continue;

            var kf = track.Evaluate(time);
            bone.PoseRotation = kf.Rotation;
            bone.PoseTranslation = kf.Translation;
            bone.PoseScale = kf.Scale;
        }
        armature.ComputePoseMatrices();
    }

    /// Insert a keyframe for a specific bone at a specific time.
    public void InsertKeyframe(int boneId, string boneName, BoneKeyframe keyframe)
    {
        var track = GetOrCreateTrack(boneId, boneName);
        track.InsertKeyframe(keyframe);
        UpdateDuration();
    }

    /// Delete a keyframe for a specific bone at a specific time.
    public bool DeleteKeyframe(int boneId, float time, float tolerance = 0.01f)
    {
        var track = FindTrack(boneId);
        if (track == null) return false;
        bool removed = track.DeleteKeyframe(time, tolerance);
        if (removed && track.Keyframes.Count == 0)
            Tracks.Remove(track);
        UpdateDuration();
        return removed;
    }

    /// Convert time to frame number.
    public int TimeToFrame(float time) => (int)MathF.Round(time * FrameRate);

    /// Convert frame number to time.
    public float FrameToTime(int frame) => frame / FrameRate;

    private void UpdateDuration()
    {
        float maxTime = 0f;
        foreach (var track in Tracks)
        {
            if (track.Keyframes.Count > 0)
            {
                float lastTime = track.Keyframes[^1].Time;
                if (lastTime > maxTime) maxTime = lastTime;
            }
        }
        if (maxTime > Duration) Duration = maxTime;
    }
}
