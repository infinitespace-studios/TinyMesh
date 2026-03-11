using System.Collections.Generic;
using System.Numerics;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Editor;
using TinyMesh.Editor.Selection;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Unified right sidebar containing Scene, Properties, Palette, and Weight Paint
/// as collapsible sections within a single fixed-position window.
/// </summary>
public static class SidebarPanel
{
    public const float SidebarWidth = 300f;

    public static void Render(EditorState editorState, ImGuiRenderer imGuiRenderer = null)
    {
        if (!editorState.SidebarVisible)
        {
            RenderShowButton(editorState);
            return;
        }

        var viewport = ImGui.GetMainViewport();
        float statusBarHeight = 26f;
        float timelineHeight = TimelinePanel.IsVisible(editorState) ? TimelinePanel.TimelineHeight : 0f;
        float reservedBottom = statusBarHeight + timelineHeight;
        float menuBarHeight = ImGui.GetFrameHeight();

        float sidebarHeight = viewport.WorkSize.Y - reservedBottom - menuBarHeight;
        float sidebarX = viewport.WorkPos.X + viewport.WorkSize.X - SidebarWidth;
        float sidebarY = viewport.WorkPos.Y + menuBarHeight;

        ImGui.SetNextWindowPos(new Vector2(sidebarX, sidebarY));
        ImGui.SetNextWindowSize(new Vector2(SidebarWidth, sidebarHeight));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 6));
        ImGui.Begin("##Sidebar", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoSavedSettings);

        // Collapse button at top
        if (ImGui.Button("<", new Vector2(22, 22)))
            editorState.SidebarVisible = false;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Hide Sidebar (Ctrl+T)");
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, "SIDEBAR");
        ImGui.Separator();

        // Scrollable content area
        ImGui.BeginChild("##SidebarContent", Vector2.Zero, false, ImGuiWindowFlags.None);

        SceneHierarchyPanel.RenderInline(editorState.Scene);
        ImGui.Spacing();

        PropertiesPanel.RenderInline(editorState);
        ImGui.Spacing();

        if (imGuiRenderer != null && editorState.PalettePanel != null && editorState.PaletteManager != null)
        {
            // Gather selected face UVs for palette highlighting
            var highlightUVs = GatherSelectedFaceUVs(editorState);
            editorState.PalettePanel.HighlightedUVs = highlightUVs;
            editorState.PalettePanel.RenderInline(editorState.PaletteManager, imGuiRenderer);
        }
        ImGui.Spacing();

        WeightPaintPanel.RenderInline(editorState, editorState.WeightBrushTool);

        ImGui.EndChild();

        ImGui.End();
        ImGui.PopStyleVar();
    }

    /// <summary>
    /// Renders a small arrow button on the right edge when the sidebar is hidden.
    /// </summary>
    private static void RenderShowButton(EditorState editorState)
    {
        var viewport = ImGui.GetMainViewport();
        float menuBarHeight = ImGui.GetFrameHeight();
        float buttonWidth = 20f;
        float buttonHeight = 60f;
        float buttonX = viewport.WorkPos.X + viewport.WorkSize.X - buttonWidth;
        float buttonY = viewport.WorkPos.Y + menuBarHeight + 40f;

        ImGui.SetNextWindowPos(new Vector2(buttonX, buttonY));
        ImGui.SetNextWindowSize(new Vector2(buttonWidth, buttonHeight));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.Zero);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.BgElevated);

        ImGui.Begin("##SidebarToggle", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoDocking
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing);

        if (ImGui.Button("<", new Vector2(buttonWidth, buttonHeight)))
            editorState.SidebarVisible = true;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Show Sidebar (Ctrl+T)");

        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
    }

    private static List<Vector2> GatherSelectedFaceUVs(EditorState editorState)
    {
        if (editorState.CurrentMode != EditorMode.Edit
            || editorState.CurrentEditMode != EditMode.Face
            || !editorState.SelectionManager.HasSelection)
            return null;

        var mesh = editorState.Scene.ActiveObject?.Mesh;
        if (mesh == null) return null;

        var uvs = new List<Vector2>();
        foreach (var face in editorState.SelectionManager.GetSelectedFaces(mesh))
        {
            var uv = mesh.GetFacePaletteUV(face);
            uvs.Add(new Vector2(uv.X, uv.Y));
        }
        return uvs.Count > 0 ? uvs : null;
    }
}
