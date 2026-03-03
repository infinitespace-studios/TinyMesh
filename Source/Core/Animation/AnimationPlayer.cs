using System;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Animation;

public enum PlaybackMode
{
    Stopped,
    Playing,
    Paused
}

public class AnimationPlayer
{
    public AnimationClip CurrentClip { get; set; }
    public float CurrentTime { get; set; }
    public float PlaybackSpeed { get; set; } = 1.0f;
    public bool IsLooping { get; set; } = true;
    public PlaybackMode Mode { get; private set; } = PlaybackMode.Stopped;

    public bool IsPlaying => Mode == PlaybackMode.Playing;
    public bool IsPaused => Mode == PlaybackMode.Paused;
    public bool IsStopped => Mode == PlaybackMode.Stopped;

    public int CurrentFrame => CurrentClip != null
        ? (int)MathF.Round(CurrentTime * CurrentClip.FrameRate)
        : 0;

    public int TotalFrames => CurrentClip?.FrameCount ?? 0;

    /// Update playback. Call once per frame with deltaTime in seconds.
    public void Update(float deltaTime)
    {
        if (Mode != PlaybackMode.Playing || CurrentClip == null) return;

        CurrentTime += deltaTime * PlaybackSpeed;

        if (CurrentTime >= CurrentClip.Duration)
        {
            if (IsLooping)
                CurrentTime %= CurrentClip.Duration;
            else
            {
                CurrentTime = CurrentClip.Duration;
                Mode = PlaybackMode.Paused;
            }
        }
        else if (CurrentTime < 0f)
        {
            if (IsLooping)
                CurrentTime = CurrentClip.Duration + (CurrentTime % CurrentClip.Duration);
            else
            {
                CurrentTime = 0f;
                Mode = PlaybackMode.Paused;
            }
        }
    }

    /// Evaluate the current clip at CurrentTime and apply to the armature.
    public void Apply(Armature armature)
    {
        if (CurrentClip == null || armature == null) return;
        CurrentClip.Evaluate(CurrentTime, armature);
    }

    public void Play()
    {
        if (CurrentClip == null) return;
        Mode = PlaybackMode.Playing;
    }

    public void Pause()
    {
        if (Mode == PlaybackMode.Playing)
            Mode = PlaybackMode.Paused;
    }

    public void TogglePlayPause()
    {
        if (Mode == PlaybackMode.Playing)
            Pause();
        else
            Play();
    }

    public void Stop()
    {
        Mode = PlaybackMode.Stopped;
        CurrentTime = 0f;
    }

    public void SetTime(float time)
    {
        if (CurrentClip == null) return;
        CurrentTime = MathHelper.Clamp(time, 0f, CurrentClip.Duration);
    }

    public void SetFrame(int frame)
    {
        if (CurrentClip == null) return;
        SetTime(frame / CurrentClip.FrameRate);
    }

    public void NextFrame()
    {
        if (CurrentClip == null) return;
        float frameTime = 1f / CurrentClip.FrameRate;
        SetTime(CurrentTime + frameTime);
    }

    public void PreviousFrame()
    {
        if (CurrentClip == null) return;
        float frameTime = 1f / CurrentClip.FrameRate;
        SetTime(CurrentTime - frameTime);
    }

    public void GoToStart() => SetTime(0f);
    public void GoToEnd()
    {
        if (CurrentClip != null) SetTime(CurrentClip.Duration);
    }
}
