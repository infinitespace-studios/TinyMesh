using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Bottom status bar showing mode, tool, stats, and FPS.
/// </summary>
public static class StatusBar
{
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
        string modeName = editorState.CurrentMode switch
        {
            EditorMode.WeightPaint => "Weight Paint",
            EditorMode.Animate => "Animate",
            _ => editorState.CurrentMode.ToString()
        };
        ImGui.TextColored(Theme.TextSecondary, modeName);
        ImGui.SameLine();

        if (editorState.CurrentMode == EditorMode.Edit)
        {
            ImGui.TextColored(Theme.TextMuted, "|");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, editorState.CurrentEditMode.ToString());
            ImGui.SameLine();
        }

        // Active tool
        ImGui.TextColored(Theme.TextMuted, "|  Tool:");
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextSecondary, editorState.ActiveTool?.Name ?? "Select");
        ImGui.SameLine();

        // Mesh stats for active object
        var active = editorState.Scene.ActiveObject;
        if (active?.Mesh != null)
        {
            ImGui.TextColored(Theme.TextMuted, "|  V:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, active.Mesh.Vertices.Count.ToString());
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextMuted, "F:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, active.Mesh.Faces.Count.ToString());
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextMuted, "E:");
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextSecondary, active.Mesh.EdgeCount.ToString());
            ImGui.SameLine();
        }

        // FPS on right side
        string fpsText = $"FPS: {fps:F0}";
        float fpsWidth = ImGui.CalcTextSize(fpsText).X;
        float availableWidth = ImGui.GetContentRegionAvail().X;
        if (availableWidth > fpsWidth)
        {
            ImGui.SameLine(ImGui.GetWindowWidth() - fpsWidth - 10);
            ImGui.TextColored(Theme.TextMuted, fpsText);
        }

        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
    }
}
