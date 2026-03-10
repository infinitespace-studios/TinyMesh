using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Vertical toolbar with mode, tool, and primitive buttons.
/// </summary>
public static class ToolbarPanel
{
    private static readonly Vector2 ButtonSize = new(36, 36);
    private const float ToolbarWidth = 52;

    public static void Render(EditorState editorState)
    {
        var activeName = editorState.ActiveTool?.Name ?? "Select";

        ImGui.SetNextWindowSizeConstraints(new Vector2(ToolbarWidth, 200), new Vector2(ToolbarWidth, float.MaxValue));
        ImGui.Begin("Toolbar", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse);

        ImGui.TextColored(Theme.TextMuted, "MODE");
        ImGui.Separator();

        // Selection mode buttons
        ToolButton("V", "Vertex (1)", editorState.CurrentEditMode == EditMode.Vertex && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Vertex));
        ToolButton("E", "Edge (2)", editorState.CurrentEditMode == EditMode.Edge && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Edge));
        ToolButton("F", "Face (3)", editorState.CurrentEditMode == EditMode.Face && editorState.CurrentMode == EditorMode.Edit,
            () => editorState.SetEditMode(EditMode.Face));
        ToolButton("P", "Pose (Ctrl+Tab)", editorState.CurrentMode == EditorMode.Pose,
            () => editorState.CurrentMode = EditorMode.Pose);
        ToolButton("W", "Weight Paint (Ctrl+Shift+Tab)", editorState.CurrentMode == EditorMode.WeightPaint,
            () => editorState.CurrentMode = EditorMode.WeightPaint);
        ToolButton("A", "Animate", editorState.CurrentMode == EditorMode.Animate,
            () => editorState.CurrentMode = EditorMode.Animate);

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "TOOL");
        ImGui.Separator();

        // Transform tools — clicking activates via EditorState
        ToolButton("S", "Select", activeName == "Select", () => editorState.ActivateToolByName("Select"));
        ToolButton("M", "Move (G)", activeName == "Move", () => editorState.ActivateToolByName("Move"));
        ToolButton("R", "Rotate (R)", activeName == "Rotate", () => editorState.ActivateToolByName("Rotate"));
        ToolButton("Sc", "Scale (S)", activeName == "Scale", () => editorState.ActivateToolByName("Scale"));

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "SNAP");
        ImGui.Separator();

        ToolButton("Sn", "Snap to Grid (Ctrl+Shift+S)", editorState.SnapSettings.IsEnabled,
            () => editorState.SnapSettings.IsEnabled = !editorState.SnapSettings.IsEnabled);

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "EDIT");
        ImGui.Separator();

        // Mesh operations
        ToolButton("Ex", "Extrude (E)", activeName == "Extrude", () => editorState.ActivateToolByName("Extrude"));
        ToolButton("LC", "Loop Cut", activeName == "Loop Cut", () => editorState.ActivateToolByName("Loop Cut"));

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "ADD");
        ImGui.Separator();

        // Primitive creation
        PrimitiveButton("Cu", "Cube", editorState);
        PrimitiveButton("Sp", "Sphere", editorState);
        PrimitiveButton("Cy", "Cylinder", editorState);
        PrimitiveButton("Pl", "Plane", editorState);
        PrimitiveButton("Co", "Cone", editorState);
        PrimitiveButton("To", "Torus", editorState);

        ImGui.End();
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

    private static void PrimitiveButton(string label, string primitiveName, EditorState editorState)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.BgElevated);
        if (ImGui.Button(label, ButtonSize))
        {
            var mesh = primitiveName switch
            {
                "Cube" => Core.Primitives.PrimitiveFactory.CreateCube(),
                "Sphere" => Core.Primitives.PrimitiveFactory.CreateUVSphere(),
                "Cylinder" => Core.Primitives.PrimitiveFactory.CreateCylinder(),
                "Plane" => Core.Primitives.PrimitiveFactory.CreatePlane(),
                "Cone" => Core.Primitives.PrimitiveFactory.CreateCone(),
                "Torus" => Core.Primitives.PrimitiveFactory.CreateTorus(),
                _ => null
            };
            if (mesh != null)
                editorState.Scene.AddObject(primitiveName, mesh);
        }
        ImGui.PopStyleColor();

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Add {primitiveName}");
    }
}
