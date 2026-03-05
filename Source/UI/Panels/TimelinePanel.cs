using System;
using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Animation;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;
using TinyMesh.UI;

namespace TinyMesh.UI.Panels;

public static class TimelinePanel
{
    public const float TimelineHeight = 200f;

    private static float _zoom = 1.0f;
    private static float _scrollX;

    // Cached display strings
    private static int _lastFrame = -1;
    private static int _lastTotalFrames = -1;
    private static string _cachedFrameStr = "";
    private static int _lastTimeCentis = int.MinValue;
    private static string _cachedTimeStr = "";
    private static int _lastClipFpsRounded = -1;
    private static string _cachedClipFpsStr = "";

    public static void Render(EditorState editorState)
    {
        if (editorState.CurrentMode != EditorMode.Animate && editorState.CurrentMode != EditorMode.Pose) return;

        var player = editorState.AnimationPlayer;
        if (player == null) return;

        var viewport = ImGui.GetMainViewport();
        float statusBarHeight = 26f;
        ImGui.SetNextWindowPos(new Vector2(viewport.WorkPos.X, viewport.WorkPos.Y + viewport.WorkSize.Y - statusBarHeight - TimelineHeight));
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, TimelineHeight));
        ImGui.Begin("Timeline", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings);

        // Playback controls row
        RenderPlaybackControls(player, editorState);

        ImGui.Separator();

        // Scrubber and dopesheet
        var clip = player.CurrentClip;
        if (clip != null)
        {
            RenderScrubber(player, clip);
            ImGui.Separator();
            RenderDopesheet(player, clip, editorState);
        }
        else
        {
            ImGui.TextColored(Theme.TextMuted, "No animation clip. Enter Animate mode and insert keyframes (I).");
            if (ImGui.Button("Create New Clip"))
            {
                player.CurrentClip = new AnimationClip("Action");
            }
        }

        ImGui.End();
    }

    public static bool IsVisible(EditorState editorState)
    {
        return (editorState.CurrentMode == EditorMode.Animate || editorState.CurrentMode == EditorMode.Pose)
            && editorState.AnimationPlayer != null;
    }

    private static void RenderPlaybackControls(AnimationPlayer player, EditorState editorState)
    {
        var clip = player.CurrentClip;
        float fps = clip?.FrameRate ?? 24f;

        // Transport buttons
        if (ImGui.Button("|<")) player.GoToStart();
        ImGui.SameLine();
        if (ImGui.Button("<")) player.PreviousFrame();
        ImGui.SameLine();

        string playLabel = player.IsPlaying ? "||" : ">";
        if (ImGui.Button(playLabel)) player.TogglePlayPause();
        ImGui.SameLine();

        if (ImGui.Button(">|")) player.NextFrame();
        ImGui.SameLine();
        if (ImGui.Button(">>|")) player.GoToEnd();
        ImGui.SameLine();
        if (ImGui.Button("[]")) player.Stop();

        ImGui.SameLine();
        ImGui.Spacing();
        ImGui.SameLine();

        // Frame/time display (cached)
        int currentFrame = player.CurrentFrame;
        int totalFrames = player.TotalFrames;
        if (currentFrame != _lastFrame || totalFrames != _lastTotalFrames)
        {
            _lastFrame = currentFrame; _lastTotalFrames = totalFrames;
            _cachedFrameStr = $"Frame: {currentFrame}/{totalFrames}";
        }
        ImGui.Text(_cachedFrameStr);
        ImGui.SameLine();

        int timeCentis = (int)(player.CurrentTime * 100);
        if (timeCentis != _lastTimeCentis) { _lastTimeCentis = timeCentis; _cachedTimeStr = $"Time: {player.CurrentTime:F2}s"; }
        ImGui.Text(_cachedTimeStr);

        if (clip != null)
        {
            ImGui.SameLine();
            int clipFpsRounded = (int)(clip.FrameRate + 0.5f);
            if (clipFpsRounded != _lastClipFpsRounded) { _lastClipFpsRounded = clipFpsRounded; _cachedClipFpsStr = $"FPS: {clip.FrameRate:F0}"; }
            ImGui.Text(_cachedClipFpsStr);

            ImGui.SameLine();
            float duration = clip.Duration;
            ImGui.SetNextItemWidth(80);
            if (ImGui.DragFloat("Dur", ref duration, 0.1f, 0.1f, 300f))
                clip.Duration = duration;
        }

        // Loop toggle
        ImGui.SameLine();
        bool loop = player.IsLooping;
        if (ImGui.Checkbox("Loop", ref loop))
            player.IsLooping = loop;

        // Speed control
        ImGui.SameLine();
        float speed = player.PlaybackSpeed;
        ImGui.SetNextItemWidth(60);
        if (ImGui.DragFloat("Speed", ref speed, 0.05f, -4f, 4f))
            player.PlaybackSpeed = speed;
    }

    private static void RenderScrubber(AnimationPlayer player, AnimationClip clip)
    {
        float duration = clip.Duration;
        if (duration <= 0f) return;

        var avail = ImGui.GetContentRegionAvail();
        float width = avail.X;
        float height = 24f;

        var cursorPos = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();

        // Background
        drawList.AddRectFilled(cursorPos, cursorPos + new Vector2(width, height),
            ImGui.GetColorU32(Theme.BgBase));

        // Frame markers
        float pixelsPerSecond = width / duration * _zoom;
        float majorInterval = 1f; // Every second

        // Major tick marks (seconds)
        for (float t = 0; t <= duration; t += majorInterval)
        {
            float x = (t - _scrollX) * pixelsPerSecond;
            if (x < 0 || x > width) continue;
            drawList.AddLine(
                cursorPos + new Vector2(x, 0),
                cursorPos + new Vector2(x, height),
                ImGui.GetColorU32(new Vector4(0.4f, 0.4f, 0.4f, 0.5f)));

            string label = $"{t:F0}s";
            drawList.AddText(cursorPos + new Vector2(x + 2, 2), ImGui.GetColorU32(Theme.TextMuted), label);
        }

        // Current time indicator (red line)
        float playheadX = (player.CurrentTime - _scrollX) * pixelsPerSecond;
        if (playheadX >= 0 && playheadX <= width)
        {
            drawList.AddLine(
                cursorPos + new Vector2(playheadX, 0),
                cursorPos + new Vector2(playheadX, height),
                ImGui.GetColorU32(new Vector4(1f, 0.3f, 0.3f, 1f)), 2f);

            // Playhead triangle
            drawList.AddTriangleFilled(
                cursorPos + new Vector2(playheadX - 5, 0),
                cursorPos + new Vector2(playheadX + 5, 0),
                cursorPos + new Vector2(playheadX, 8),
                ImGui.GetColorU32(new Vector4(1f, 0.3f, 0.3f, 1f)));
        }

        // Invisible button for click-to-scrub
        ImGui.InvisibleButton("scrubber", new Vector2(width, height));
        if (ImGui.IsItemActive())
        {
            var mousePos = ImGui.GetMousePos();
            float clickX = mousePos.X - cursorPos.X;
            float time = (clickX / pixelsPerSecond) + _scrollX;
            player.SetTime(MathF.Max(0f, MathF.Min(time, duration)));
        }

        // Zoom with scroll wheel when hovering
        if (ImGui.IsItemHovered())
        {
            float scroll = ImGui.GetIO().MouseWheel;
            if (scroll != 0)
            {
                _zoom = MathF.Max(0.1f, MathF.Min(10f, _zoom + scroll * 0.1f));
            }
        }
    }

    private static void RenderDopesheet(AnimationPlayer player, AnimationClip clip, EditorState editorState)
    {
        var active = editorState.Scene.ActiveObject;
        var armature = active?.Armature;
        if (armature == null || armature.Bones.Count == 0)
        {
            ImGui.TextColored(Theme.TextMuted, "No armature bones.");
            return;
        }

        float duration = clip.Duration;
        if (duration <= 0f) return;

        var avail = ImGui.GetContentRegionAvail();
        float totalWidth = avail.X;
        float labelWidth = 100f;
        float trackWidth = totalWidth - labelWidth;
        float rowHeight = 20f;
        float pixelsPerSecond = trackWidth / duration * _zoom;

        ImGui.BeginChild("dopesheet", new Vector2(0, 0), false, ImGuiWindowFlags.HorizontalScrollbar);

        foreach (var bone in armature.Bones)
        {
            var cursorPos = ImGui.GetCursorScreenPos();
            var drawList = ImGui.GetWindowDrawList();

            // Bone label
            bool isSelected = bone.Id == editorState.SelectedBoneId;
            if (isSelected)
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.AccentPrimary);

            ImGui.Text(bone.Name);

            if (isSelected)
                ImGui.PopStyleColor();

            ImGui.SameLine();
            ImGui.SetCursorPosX(labelWidth);

            // Track area
            var trackStart = ImGui.GetCursorScreenPos();

            // Track background
            drawList.AddRectFilled(trackStart, trackStart + new Vector2(trackWidth, rowHeight),
                ImGui.GetColorU32(isSelected ? new Vector4(0.2f, 0.25f, 0.3f, 0.5f) : new Vector4(0.15f, 0.15f, 0.18f, 0.5f)));

            // Draw keyframes as diamonds
            var track = clip.FindTrack(bone.Id);
            if (track != null)
            {
                foreach (var kf in track.Keyframes)
                {
                    float x = (kf.Time - _scrollX) * pixelsPerSecond;
                    if (x < -10 || x > trackWidth + 10) continue;

                    float cx = trackStart.X + x;
                    float cy = trackStart.Y + rowHeight / 2;
                    float size = 4f;

                    uint color = ImGui.GetColorU32(new Vector4(1f, 0.8f, 0.2f, 1f)); // gold
                    drawList.AddQuadFilled(
                        new Vector2(cx, cy - size),
                        new Vector2(cx + size, cy),
                        new Vector2(cx, cy + size),
                        new Vector2(cx - size, cy),
                        color);
                }
            }

            // Current time indicator on track
            float playX = (player.CurrentTime - _scrollX) * pixelsPerSecond;
            if (playX >= 0 && playX <= trackWidth)
            {
                drawList.AddLine(
                    trackStart + new Vector2(playX, 0),
                    trackStart + new Vector2(playX, rowHeight),
                    ImGui.GetColorU32(new Vector4(1f, 0.3f, 0.3f, 0.5f)));
            }

            // Invisible button for row interaction
            ImGui.InvisibleButton($"track_{bone.Id}", new Vector2(trackWidth, rowHeight));

            // Right-click to add keyframe
            if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                var mousePos = ImGui.GetMousePos();
                float clickX = mousePos.X - trackStart.X;
                float time = (clickX / pixelsPerSecond) + _scrollX;
                time = MathF.Max(0f, MathF.Min(time, duration));

                var boneRef = armature.FindBone(bone.Id);
                if (boneRef != null)
                {
                    var kf = new BoneKeyframe(time, boneRef.PoseRotation, boneRef.PoseTranslation, boneRef.PoseScale);
                    clip.InsertKeyframe(bone.Id, bone.Name, kf);
                }
            }

            // Click to select bone
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                editorState.SelectedBoneId = bone.Id;
        }

        ImGui.EndChild();
    }
}
