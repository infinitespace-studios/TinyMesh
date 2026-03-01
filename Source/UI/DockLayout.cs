using System.Numerics;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.UI.Panels;

namespace TinyMesh.UI;

/// <summary>
/// Configures the ImGui docking layout and renders all editor panels.
/// </summary>
public static class DockLayout
{
    private static float _fps;
    private static float _fpsTimer;
    private static int _frameCount;

    public static void Render(EditorState editorState, ImGuiRenderer imGuiRenderer = null)
    {
        UpdateFps();

        ImGui.DockSpaceOverViewport();

        RenderMainMenuBar(editorState);
        ToolbarPanel.Render(editorState);
        PropertiesPanel.Render(editorState);
        SceneHierarchyPanel.Render(editorState.Scene);

        if (imGuiRenderer != null && editorState.PalettePanel != null && editorState.PaletteManager != null)
            editorState.PalettePanel.Render(editorState.PaletteManager, imGuiRenderer);
        else
            RenderPalette();

        StatusBar.Render(editorState, _fps);
        RenderViewportContextMenu(editorState);
    }

    private static void UpdateFps()
    {
        _frameCount++;
        _fpsTimer += ImGui.GetIO().DeltaTime;
        if (_fpsTimer >= 0.5f)
        {
            _fps = _frameCount / _fpsTimer;
            _frameCount = 0;
            _fpsTimer = 0;
        }
    }

    private static void RenderMainMenuBar(EditorState editorState)
    {
        if (!ImGui.BeginMainMenuBar())
            return;

        if (ImGui.BeginMenu("File"))
        {
            ImGui.MenuItem("New");
            ImGui.MenuItem("Open");
            ImGui.MenuItem("Save");
            ImGui.MenuItem("Save As");
            ImGui.MenuItem("Export (OBJ)");
            ImGui.MenuItem("Export (glTF)");
            ImGui.Separator();
            ImGui.MenuItem("Quit");
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Edit"))
        {
            ImGui.MenuItem("Undo", "Ctrl+Z");
            ImGui.MenuItem("Redo", "Ctrl+Shift+Z");
            ImGui.Separator();
            ImGui.MenuItem("Preferences");
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Mesh"))
        {
            if (ImGui.BeginMenu("Add Primitive"))
            {
                if (ImGui.MenuItem("Cube"))
                    editorState.Scene.AddObject("Cube", PrimitiveFactory.CreateCube());
                if (ImGui.MenuItem("Sphere"))
                    editorState.Scene.AddObject("Sphere", PrimitiveFactory.CreateUVSphere());
                if (ImGui.MenuItem("Cylinder"))
                    editorState.Scene.AddObject("Cylinder", PrimitiveFactory.CreateCylinder());
                if (ImGui.MenuItem("Plane"))
                    editorState.Scene.AddObject("Plane", PrimitiveFactory.CreatePlane());
                if (ImGui.MenuItem("Cone"))
                    editorState.Scene.AddObject("Cone", PrimitiveFactory.CreateCone());
                if (ImGui.MenuItem("Torus"))
                    editorState.Scene.AddObject("Torus", PrimitiveFactory.CreateTorus());
                ImGui.EndMenu();
            }
            ImGui.Separator();
            ImGui.MenuItem("Extrude");
            ImGui.MenuItem("Loop Cut");
            ImGui.MenuItem("Subdivide");
            ImGui.MenuItem("Delete");
            ImGui.MenuItem("Merge");
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("View"))
        {
            ImGui.MenuItem("Toggle Viewport");
            ImGui.MenuItem("Toggle Properties");
            ImGui.MenuItem("Toggle Hierarchy");
            ImGui.MenuItem("Toggle Palette");
            ImGui.Separator();
            ImGui.MenuItem("Reset Layout");
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Help"))
        {
            ImGui.MenuItem("Keyboard Shortcuts");
            ImGui.MenuItem("About TinyMesh");
            ImGui.EndMenu();
        }

        ImGui.EndMainMenuBar();
    }

    private static void RenderPalette()
    {
        ImGui.Begin("Palette");
        ImGui.Text("Color Palette");
        ImGui.End();
    }

    private static void RenderViewportContextMenu(EditorState editorState)
    {
        // Context menu is triggered from the viewport area
        if (ImGui.BeginPopupContextVoid("ViewportContext"))
        {
            if (editorState.CurrentMode == EditorMode.Object)
            {
                if (ImGui.BeginMenu("Add Primitive"))
                {
                    if (ImGui.MenuItem("Cube"))
                        editorState.Scene.AddObject("Cube", PrimitiveFactory.CreateCube());
                    if (ImGui.MenuItem("Sphere"))
                        editorState.Scene.AddObject("Sphere", PrimitiveFactory.CreateUVSphere());
                    if (ImGui.MenuItem("Cylinder"))
                        editorState.Scene.AddObject("Cylinder", PrimitiveFactory.CreateCylinder());
                    if (ImGui.MenuItem("Plane"))
                        editorState.Scene.AddObject("Plane", PrimitiveFactory.CreatePlane());
                    if (ImGui.MenuItem("Cone"))
                        editorState.Scene.AddObject("Cone", PrimitiveFactory.CreateCone());
                    if (ImGui.MenuItem("Torus"))
                        editorState.Scene.AddObject("Torus", PrimitiveFactory.CreateTorus());
                    ImGui.EndMenu();
                }
                ImGui.Separator();
                if (ImGui.MenuItem("Select All"))
                {
                    foreach (var obj in editorState.Scene.Objects)
                        obj.IsSelected = true;
                }
                if (ImGui.MenuItem("Deselect All"))
                    editorState.Scene.DeselectAll();
            }
            else // Edit mode
            {
                ImGui.MenuItem("Extrude");
                ImGui.MenuItem("Loop Cut");
                ImGui.MenuItem("Subdivide");
                ImGui.MenuItem("Delete");
                ImGui.MenuItem("Merge");
                if (ImGui.BeginMenu("Separate"))
                {
                    ImGui.MenuItem("Selection");
                    ImGui.MenuItem("By Material");
                    ImGui.MenuItem("By Loose Parts");
                    ImGui.EndMenu();
                }
            }

            ImGui.EndPopup();
        }
    }
}
