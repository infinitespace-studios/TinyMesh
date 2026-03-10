using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Bottom status bar showing mode, tool, stats, and FPS.
/// </summary>
public static class StatusBar
{
    // Cached per-frame strings
    private static EditorMode _lastMode;
    private static string _cachedModeName = "";
    private static EditMode _lastEditMode;
    private static string _cachedEditModeName = "";
    private static int _lastVertexCount = -1;
    private static string _cachedVertexCount = "";
    private static int _lastFaceCount = -1;
    private static string _cachedFaceCount = "";
    private static int _lastEdgeCount = -1;
    private static string _cachedEdgeCount = "";
    private static int _lastFpsRounded = -1;
    private static string _cachedFpsText = "";

    public static void Render(EditorState editorState, float fps)
    {
        var viewport = ImGui.GetMainViewport();
        float barHeight = 26;
        ImGui.SetNextWindowPos(new Vector2(viewport.WorkPos.X, viewport.WorkPos.Y + viewport.WorkSize.Y - barHeight));
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, barHeight));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 2));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.BgBase);

        ImGui.Begin("##StatusBar", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize
            | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoDocking
            | ImGuiWindowFlags.NoSavedSettings);

        // Mode
        ImGui.TextColored(Theme.TextMuted, "Mode:");
        ImGui.SameLine();
        if (editorState.CurrentMode != _lastMode)
        {
            _lastMode = editorState.CurrentMode;
            _cachedModeName = editorState.CurrentMode switch
            {
                EditorMode.WeightPaint => "Weight Paint",
                EditorMode.Animate => "Animate",
                _ => editorState.CurrentMode.ToString()
            };
        }
        ImGui.TextColored(Theme.TextSecondary, _cachedModeName);
        ImGui.SameLine();

        if (editorState.CurrentMode == EditorMode.Edit)
        {
            ImGui.TextColored(Theme.TextMuted, "|");
            ImGui.SameLine();
            if (editorState.CurrentEditMode != _lastEditMode)
            {
                _lastEditMode = editorState.CurrentEditMode;
                _cachedEditModeName = editorState.CurrentEditMode.ToString();
            }
            ImGui.TextColored(Theme.TextSecondary, _cachedEditModeName);
            ImGui.SameLine();
        }

        // Active tool
        ImGui.TextColored(Theme.TextMuted, "|  Tool:");
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextSecondary, editorState.ActiveTool?.Name ?? "Select");
        ImGui.SameLine();

        // Snap status
        ImGui.TextColored(Theme.TextMuted, "|  Snap:");
        ImGui.SameLine();
        if (editorState.SnapSettings.IsEnabled)
            ImGui.TextColored(Theme.AccentPrimary, $"On ({editorState.SnapSettings.TranslationIncrement:G})");
        else
            ImGui.TextColored(Theme.TextSecondary, "Off");
        ImGui.SameLine();

        // Mesh stats for active object
        var active = editorState.Scene.ActiveObject;
        if (active?.Mesh != null)
        {
            int vertCount = active.Mesh.Vertices.Count;
            int faceCount = active.Mesh.Faces.Count;
            int edgeCount = active.Mesh.EdgeCount;
            if (vertCount != _lastVertexCount) { _lastVertexCount = vertCount; _cachedVertexCount = vertCount.ToString(); }
            if (faceCount != _lastFaceCount) { _lastFaceCount = faceCount; _cachedFaceCount = faceCount.ToString(); }
            if (edgeCount != _lastEdgeCount) { _lastEdgeCount = edgeCount; _cachedEdgeCount = edgeCount.ToString(); }

            ImGui.TextColored(Theme.TextMuted, "|  V:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, _cachedVertexCount);
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextMuted, "F:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, _cachedFaceCount);
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextMuted, "E:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, _cachedEdgeCount);
            ImGui.SameLine();
        }

        // FPS on right side
        int fpsRounded = (int)(fps + 0.5f);
        if (fpsRounded != _lastFpsRounded) { _lastFpsRounded = fpsRounded; _cachedFpsText = $"FPS: {fps:F0}"; }
        float fpsWidth = ImGui.CalcTextSize(_cachedFpsText).X;
        float availableWidth = ImGui.GetContentRegionAvail().X;
        if (availableWidth > fpsWidth)
        {
            ImGui.SameLine(ImGui.GetWindowWidth() - fpsWidth - 10);
            ImGui.TextColored(Theme.TextMuted, _cachedFpsText);
        }

        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
    }
}
