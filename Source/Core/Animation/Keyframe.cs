using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Animation;

/// <summary>A single keyframe for a bone's transform at a specific time.</summary>
public class BoneKeyframe
{
    public float Time { get; set; }
    public Quaternion Rotation { get; set; } = Quaternion.Identity;
    public Vector3 Translation { get; set; } = Vector3.Zero;
    public Vector3 Scale { get; set; } = Vector3.One;

    public BoneKeyframe() { }

    public BoneKeyframe(float time, Quaternion rotation, Vector3 translation, Vector3 scale)
    {
        Time = time;
        Rotation = rotation;
        Translation = translation;
        Scale = scale;
    }

    public BoneKeyframe(float time)
    {
        Time = time;
    }

    /// <summary>Linearly interpolate between two keyframes.</summary>
    public static BoneKeyframe Lerp(BoneKeyframe a, BoneKeyframe b, float t)
    {
        return new BoneKeyframe
        {
            Time = MathHelper.Lerp(a.Time, b.Time, t),
            Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t),
            Translation = Vector3.Lerp(a.Translation, b.Translation, t),
            Scale = Vector3.Lerp(a.Scale, b.Scale, t)
        };
    }
}

/// <summary>A track of keyframes for a single bone over time.</summary>
public class BoneTrack
{
    public int BoneId { get; set; }
    public string BoneName { get; set; }
    public List<BoneKeyframe> Keyframes { get; } = new();

    public BoneTrack(int boneId, string boneName)
    {
        BoneId = boneId;
        BoneName = boneName;
    }

    /// <summary>Evaluate the track at a given time, interpolating between keyframes.</summary>
    public BoneKeyframe Evaluate(float time)
    {
        if (Keyframes.Count == 0)
            return new BoneKeyframe(time);

        if (Keyframes.Count == 1 || time <= Keyframes[0].Time)
            return Keyframes[0];

        if (time >= Keyframes[^1].Time)
            return Keyframes[^1];

        // Binary search for the surrounding keyframes
        int lo = 0, hi = Keyframes.Count - 1;
        while (lo < hi - 1)
        {
            int mid = (lo + hi) / 2;
            if (Keyframes[mid].Time <= time)
                lo = mid;
            else
                hi = mid;
        }

        var kA = Keyframes[lo];
        var kB = Keyframes[hi];
        float range = kB.Time - kA.Time;
        float t = range > 1e-6f ? (time - kA.Time) / range : 0f;

        return BoneKeyframe.Lerp(kA, kB, t);
    }

    /// <summary>Insert a keyframe, maintaining time-sorted order.
    /// If a keyframe at the same time exists, it is replaced.</summary>
    public void InsertKeyframe(BoneKeyframe keyframe)
    {
        for (int i = 0; i < Keyframes.Count; i++)
        {
            if (MathF.Abs(Keyframes[i].Time - keyframe.Time) < 1e-6f)
            {
                Keyframes[i] = keyframe;
                return;
            }
            if (Keyframes[i].Time > keyframe.Time)
            {
                Keyframes.Insert(i, keyframe);
                return;
            }
        }
        Keyframes.Add(keyframe);
    }

    /// <summary>Delete the keyframe closest to the given time (within tolerance).</summary>
    public bool DeleteKeyframe(float time, float tolerance = 0.01f)
    {
        for (int i = 0; i < Keyframes.Count; i++)
        {
            if (MathF.Abs(Keyframes[i].Time - time) < tolerance)
            {
                Keyframes.RemoveAt(i);
                return true;
            }
        }
        return false;
    }
}
