using System;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.IO;
using TinyMesh.UI.Dialogs;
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
    private static readonly FileDialog _fileDialog = new();
    private static string _currentFilePath;

    public static void Render(EditorState editorState, ImGuiRenderer imGuiRenderer = null)
    {
        UpdateFps();

        RenderMainMenuBar(editorState);
        ToolbarPanel.Render(editorState);
        PropertiesPanel.Render(editorState);
        SceneHierarchyPanel.Render(editorState.Scene);

        if (imGuiRenderer != null && editorState.PalettePanel != null && editorState.PaletteManager != null)
        {
            // Wire load palette callback to use file dialog
            editorState.PalettePanel.OnLoadPaletteRequested ??= () =>
            {
                _fileDialog.OpenDialog(FileDialog.DialogMode.Open, "Load Palette",
                    "*.png", ".png", path =>
                    {
                        try
                        {
                            editorState.PaletteManager.LoadCustomPalette(path,
                                editorState.PaletteManager.PaletteTexture.GraphicsDevice);
                            editorState.PalettePanel.InvalidateTexture();
                            editorState.MeshRenderer.PaletteTexture = editorState.PaletteManager.PaletteTexture;
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Load palette failed: {ex.Message}");
                        }
                    });
            };
            editorState.PalettePanel.Render(editorState.PaletteManager, imGuiRenderer);
        }
        else
            RenderPalette();

        StatusBar.Render(editorState, _fps);
        RenderViewportContextMenu(editorState);
        _fileDialog.Render();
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
            if (ImGui.MenuItem("New"))
            {
                editorState.Scene.Objects.Clear();
                _currentFilePath = null;
            }
            if (ImGui.MenuItem("Open"))
            {
                _fileDialog.OpenDialog(FileDialog.DialogMode.Open, "Open File",
                    "*.tmesh|*.obj|*.gltf|*.glb", ".tmesh", path =>
                    {
                        try
                        {
                            var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                            if (ext == ".tmesh")
                            {
                                var loaded = TinyMeshFormat.Load(path);
                                editorState.Scene.Objects.Clear();
                                foreach (var obj in loaded.Objects)
                                    editorState.Scene.AddObject(obj.Name, obj.Mesh).Transform = obj.Transform;
                                _currentFilePath = path;
                            }
                            else if (ext == ".obj")
                            {
                                var mesh = ObjImporter.Import(path);
                                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                                editorState.Scene.AddObject(name, mesh);
                            }
                            else if (ext is ".gltf" or ".glb")
                            {
                                var mesh = GltfImporter.Import(path);
                                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                                editorState.Scene.AddObject(name, mesh);
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Open failed: {ex.Message}");
                        }
                    });
            }
            if (ImGui.MenuItem("Save", "Ctrl+S"))
            {
                if (!string.IsNullOrEmpty(_currentFilePath))
                {
                    try { TinyMeshFormat.Save(_currentFilePath, editorState.Scene); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Save failed: {ex.Message}"); }
                }
                else
                {
                    _fileDialog.OpenDialog(FileDialog.DialogMode.Save, "Save As",
                        "*.tmesh", ".tmesh", path =>
                        {
                            try
                            {
                                TinyMeshFormat.Save(path, editorState.Scene);
                                _currentFilePath = path;
                            }
                            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Save failed: {ex.Message}"); }
                        });
                }
            }
            if (ImGui.MenuItem("Save As"))
            {
                _fileDialog.OpenDialog(FileDialog.DialogMode.Save, "Save As",
                    "*.tmesh", ".tmesh", path =>
                    {
                        try
                        {
                            TinyMeshFormat.Save(path, editorState.Scene);
                            _currentFilePath = path;
                        }
                        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Save failed: {ex.Message}"); }
                    });
            }
            if (ImGui.MenuItem("Export (OBJ)"))
            {
                _fileDialog.OpenDialog(FileDialog.DialogMode.Export, "Export OBJ",
                    "*.obj", ".obj", path =>
                    {
                        try { ObjExporter.ExportScene(path, editorState.Scene); }
                        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Export failed: {ex.Message}"); }
                    });
            }
            if (ImGui.MenuItem("Export (glTF)"))
            {
                _fileDialog.OpenDialog(FileDialog.DialogMode.Export, "Export glTF",
                    "*.gltf|*.glb", ".gltf", path =>
                    {
                        try
                        {
                            var mesh = editorState.Scene.ActiveObject?.Mesh ?? editorState.Scene.Objects.FirstOrDefault()?.Mesh;
                            if (mesh != null)
                                GltfExporter.Export(path, mesh);
                        }
                        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Export failed: {ex.Message}"); }
                    });
            }
            ImGui.Separator();
            if (ImGui.MenuItem("Quit"))
            {
                Environment.Exit(0);
            }
            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Edit"))
        {
            if (ImGui.MenuItem("Undo", "Ctrl+Z", false, editorState.CommandStack.CanUndo))
                editorState.CommandStack.Undo();
            if (ImGui.MenuItem("Redo", "Ctrl+Shift+Z", false, editorState.CommandStack.CanRedo))
                editorState.CommandStack.Redo();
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
                    editorState.CommandStack.Execute(new ExtrudeCommand(activeMesh, selectedFaces));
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
            if (ImGui.MenuItem("Loop Cut", "Ctrl+R", false, inEditMode && activeMesh != null))
            {
                var selectedEdges = editorState.SelectionManager.GetSelectedEdges(activeMesh).ToList();
                if (selectedEdges.Count > 0)
                    editorState.CommandStack.Execute(new LoopCutCommand(activeMesh, selectedEdges[0]));
            }
            if (ImGui.MenuItem("Duplicate", "Shift+D", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                    MeshOperations.DuplicateFaces(activeMesh, selectedFaces);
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
                        if (faces.Count > 0) editorState.CommandStack.Execute(new ExtrudeCommand(ctxMesh, faces));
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
                    if (ImGui.MenuItem("Loop Cut"))
                    {
                        var edges = editorState.SelectionManager.GetSelectedEdges(ctxMesh).ToList();
                        if (edges.Count > 0) editorState.CommandStack.Execute(new LoopCutCommand(ctxMesh, edges[0]));
                    }
                    if (ImGui.MenuItem("Duplicate"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0) MeshOperations.DuplicateFaces(ctxMesh, faces);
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
