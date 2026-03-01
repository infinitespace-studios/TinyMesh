using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;

namespace TinyMesh.UI;

/// <summary>
/// Configures the ImGui docking layout and renders placeholder panels
/// for the TinyMesh 3D modelling editor.
/// </summary>
public static class DockLayout
{
    public static void Render(EditorState editorState)
    {
        ImGui.DockSpaceOverViewport();

        RenderMainMenuBar(editorState);
        RenderProperties();
        RenderSceneHierarchy();
        RenderPalette();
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

    private static void RenderViewport()
    {
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.ViewportBg);
        ImGui.Begin("Viewport");
        ImGui.Text("3D Viewport");
        ImGui.End();
        ImGui.PopStyleColor();
    }

    private static void RenderProperties()
    {
        ImGui.Begin("Properties");
        ImGui.Text("Properties Panel");
        ImGui.End();
    }

    private static void RenderSceneHierarchy()
    {
        ImGui.Begin("Scene Hierarchy");
        ImGui.Text("Scene Hierarchy");
        ImGui.End();
    }

    private static void RenderPalette()
    {
        ImGui.Begin("Palette");
        ImGui.Text("Color Palette");
        ImGui.End();
    }
}
