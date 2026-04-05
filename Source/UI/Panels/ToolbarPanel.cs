using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Horizontal toolbar with mode, tool, and edit buttons, plus viewport tabs.
/// </summary>
public static class ToolbarPanel
{
    private static readonly Vector2 ButtonSize = new(32, 32);

    public static void Render(EditorState editorState)
    {
        var activeName = editorState.ActiveTool?.Name ?? "Select";

        var viewport = ImGui.GetMainViewport();
        float menuBarHeight = ImGui.GetFrameHeight();
        ImGui.SetNextWindowPos(new Vector2(viewport.WorkPos.X, viewport.WorkPos.Y + menuBarHeight));
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, 0));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(6, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.Begin("##Toolbar",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoNavFocus);

        // Mode buttons
        ImGui.TextColored(Theme.TextMuted, "Mode:");
        ImGui.SameLine();
        ToolButton("V", "Vertex (1)", editorState.CurrentEditMode == EditMode.Vertex && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Vertex));
        ImGui.SameLine();
        ToolButton("E", "Edge (2)", editorState.CurrentEditMode == EditMode.Edge && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Edge));
        ImGui.SameLine();
        ToolButton("F", "Face (3)", editorState.CurrentEditMode == EditMode.Face && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Face));
        ImGui.SameLine();
        ToolButton("P", "Pose (Ctrl+Tab)", editorState.CurrentMode == EditorMode.Pose,
            () => editorState.CurrentMode = EditorMode.Pose);
        ImGui.SameLine();
        ToolButton("W", "Weight Paint", editorState.CurrentMode == EditorMode.WeightPaint,
            () => editorState.CurrentMode = EditorMode.WeightPaint);
        ImGui.SameLine();
        ToolButton("A", "Animate", editorState.CurrentMode == EditorMode.Animate,
            () => editorState.CurrentMode = EditorMode.Animate);

        // Separator
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, " | ");
        ImGui.SameLine();

        // Tool buttons
        ImGui.TextColored(Theme.TextMuted, "Tool:");
        ImGui.SameLine();
        ToolButton("Sel", "Select", activeName == "Select", () => editorState.ActivateToolByName("Select"));
        ImGui.SameLine();
        ToolButton("Mov", "Move (G)", activeName == "Move", () => editorState.ActivateToolByName("Move"));
        ImGui.SameLine();
        ToolButton("Rot", "Rotate (R)", activeName == "Rotate", () => editorState.ActivateToolByName("Rotate"));
        ImGui.SameLine();
        ToolButton("Scl", "Scale (S)", activeName == "Scale", () => editorState.ActivateToolByName("Scale"));

        // Separator
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, " | ");
        ImGui.SameLine();

        // Edit tools
        ToolButton("Ext", "Extrude (E)", activeName == "Extrude", () => editorState.ActivateToolByName("Extrude"));
        ImGui.SameLine();
        ToolButton("LC", "Loop Cut", activeName == "Loop Cut", () => editorState.ActivateToolByName("Loop Cut"));

        ImGui.End();
        ImGui.PopStyleVar(2);
    }

    private static void ToolButton(string label, string tooltip, bool isActive, System.Action onClick)
    {
        if (isActive)
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.AccentPrimary);
        else
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgElevated);

        if (ImGui.Button(label, ButtonSize))
            onClick();

        ImGui.PopStyleColor();

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
    }
}
