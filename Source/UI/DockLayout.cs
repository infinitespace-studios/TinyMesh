using System.Linq;
using System.Numerics;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Core.Mesh;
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
            bool inEditMode = editorState.CurrentMode == EditorMode.Edit;
            var activeMesh = editorState.Scene.ActiveObject?.Mesh;

            if (ImGui.MenuItem("Extrude", "E", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                    MeshOperations.ExtrudeFaces(activeMesh, selectedFaces);
            }
            if (ImGui.MenuItem("Subdivide", "", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                    MeshOperations.Subdivide(activeMesh, selectedFaces);
            }
            if (ImGui.MenuItem("Delete", "X", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                    MeshOperations.DeleteFaces(activeMesh, selectedFaces);
            }
            if (ImGui.MenuItem("Merge", "M", false, inEditMode && activeMesh != null))
            {
                var selectedVerts = editorState.SelectionManager.GetSelectedVertices(activeMesh).ToList();
                if (selectedVerts.Count > 1)
                    MeshOperations.MergeVertices(activeMesh, selectedVerts, MergeMode.AtCenter);
            }
            if (ImGui.MenuItem("Flip Normals", "", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                    MeshOperations.FlipNormals(activeMesh, selectedFaces);
            }
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("View"))
        {
            ImGui.MenuItem("Toggle Viewport");
            ImGui.MenuItem("Toggle Properties");
            ImGui.MenuItem("Toggle Hierarchy");
            ImGui.MenuItem("Toggle Palette");
            ImGui.Separator();
            if (ImGui.MenuItem("Reset Layout"))
            {
                // Delete imgui.ini to reset layout on next launch
            }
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
                var ctxMesh = editorState.Scene.ActiveObject?.Mesh;
                if (ctxMesh != null)
                {
                    if (ImGui.MenuItem("Extrude"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0) MeshOperations.ExtrudeFaces(ctxMesh, faces);
                    }
                    if (ImGui.MenuItem("Subdivide"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0) MeshOperations.Subdivide(ctxMesh, faces);
                    }
                    if (ImGui.MenuItem("Delete"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0) MeshOperations.DeleteFaces(ctxMesh, faces);
                    }
                    if (ImGui.MenuItem("Merge"))
                    {
                        var verts = editorState.SelectionManager.GetSelectedVertices(ctxMesh).ToList();
                        if (verts.Count > 1) MeshOperations.MergeVertices(ctxMesh, verts, MergeMode.AtCenter);
                    }
                    if (ImGui.MenuItem("Flip Normals"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0) MeshOperations.FlipNormals(ctxMesh, faces);
                    }
                }
                else
                {
                    ImGui.TextDisabled("No active mesh");
                }
            }

            ImGui.EndPopup();
        }
    }
}
