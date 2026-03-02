using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Vertical toolbar with mode, tool, and primitive buttons.
/// </summary>
public static class ToolbarPanel
{
    private static string _activeTool = "Select";
    private static readonly Vector2 ButtonSize = new(32, 32);
    private const float ToolbarWidth = 48;

    public static string ActiveTool => _activeTool;

    public static void Render(EditorState editorState)
    {
        // Pin toolbar to left edge, below menu bar
        ImGui.SetNextWindowPos(new Vector2(0, 22), ImGuiCond.Always);
        ImGui.SetNextWindowSizeConstraints(new Vector2(ToolbarWidth, 200), new Vector2(ToolbarWidth, float.MaxValue));
        ImGui.Begin("Toolbar", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize
            | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoCollapse);

        ImGui.TextColored(Theme.TextMuted, "MODE");
        ImGui.Separator();

        // Selection mode buttons
        ToolButton("V", "Vertex (1)", editorState.CurrentEditMode == EditMode.Vertex && editorState.CurrentMode == EditorMode.Edit,
            () => { editorState.CurrentMode = EditorMode.Edit; editorState.CurrentEditMode = EditMode.Vertex; });
        ToolButton("E", "Edge (2)", editorState.CurrentEditMode == EditMode.Edge && editorState.CurrentMode == EditorMode.Edit,
            () => { editorState.CurrentMode = EditorMode.Edit; editorState.CurrentEditMode = EditMode.Edge; });
        ToolButton("F", "Face (3)", editorState.CurrentEditMode == EditMode.Face && editorState.CurrentMode == EditorMode.Edit,
            () => { editorState.CurrentMode = EditorMode.Edit; editorState.CurrentEditMode = EditMode.Face; });

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "TOOL");
        ImGui.Separator();

        // Transform tools
        ToolButton("S", "Select", _activeTool == "Select", () => _activeTool = "Select");
        ToolButton("M", "Move (G)", _activeTool == "Move", () => _activeTool = "Move");
        ToolButton("R", "Rotate (R)", _activeTool == "Rotate", () => _activeTool = "Rotate");
        ToolButton("Sc", "Scale (S)", _activeTool == "Scale", () => _activeTool = "Scale");

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "EDIT");
        ImGui.Separator();

        // Mesh operations
        ToolButton("Ex", "Extrude (E)", _activeTool == "Extrude", () => _activeTool = "Extrude");
        ToolButton("LC", "Loop Cut", _activeTool == "Loop Cut", () => _activeTool = "Loop Cut");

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
