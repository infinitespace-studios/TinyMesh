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
    private static uint _dockspaceId;

    /// <summary>
    /// Returns true if the mouse is over a real UI panel (not the passthrough viewport area).
    /// With DockingEnable + PassthruCentralNode, WantCaptureMouse should be false
    /// over the viewport. Falls back to checking if any named panel is hovered.
    /// </summary>
    public static bool IsMouseOverUI()
    {
        var io = ImGui.GetIO();

        // Primary check: ImGui's own capture flag (respects PassthruCentralNode with DockingEnable)
        if (!io.WantCaptureMouse)
            return false;

        // Fallback: if WantCaptureMouse is true, verify a real window (not the dockspace) is hovered
        return ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow);
    }

    private static string _newBoneName = "Bone";

    public static void Render(EditorState editorState, ImGuiRenderer imGuiRenderer = null)
    {
        UpdateFps();

        // Create dockspace that avoids the fixed-position Timeline and StatusBar
        var viewport = ImGui.GetMainViewport();
        float statusBarHeight = 26f;
        float timelineHeight = TimelinePanel.IsVisible(editorState) ? TimelinePanel.TimelineHeight : 0f;
        float reservedBottom = statusBarHeight + timelineHeight;

        ImGui.SetNextWindowPos(viewport.WorkPos);
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, viewport.WorkSize.Y - reservedBottom));
        ImGui.Begin("##DockHost", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoBringToFrontOnFocus
            | ImGuiWindowFlags.NoNavFocus | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoInputs);
        _dockspaceId = ImGui.GetID("MainDockspace");
        ImGui.DockSpace(_dockspaceId, Vector2.Zero, ImGuiDockNodeFlags.PassthruCentralNode);
        ImGui.End();

        RenderMainMenuBar(editorState);
        ToolbarPanel.Render(editorState);

        // Wire load palette callback (lazy, once)
        if (imGuiRenderer != null && editorState.PalettePanel != null && editorState.PaletteManager != null)
        {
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
        }

        SidebarPanel.Render(editorState, imGuiRenderer);

        RenderViewportTabBar(editorState);

        TimelinePanel.Render(editorState);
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
                                var result = ObjImporter.ImportWithMaterial(path);
                                foreach (var obj in result.Objects)
                                    editorState.Scene.AddObject(obj.Name, obj.Mesh);
                                if (result.TexturePath != null && editorState.PaletteManager != null)
                                {
                                    editorState.PaletteManager.LoadCustomPalette(result.TexturePath,
                                        editorState.PaletteManager.PaletteTexture.GraphicsDevice);
                                    editorState.MeshRenderer.PaletteTexture = editorState.PaletteManager.PaletteTexture;
                                }
                            }
                            else if (ext is ".gltf" or ".glb")
                            {
                                var result = GltfImporter.ImportWithMaterial(path);
                                foreach (var obj in result.Objects)
                                {
                                    var sceneObj = editorState.Scene.AddObject(obj.Name, obj.Mesh);
                                    sceneObj.Transform = obj.Transform;
                                }
                                if (result.TextureData != null && editorState.PaletteManager != null)
                                {
                                    var tempPng = System.IO.Path.GetTempFileName() + ".png";
                                    try
                                    {
                                        System.IO.File.WriteAllBytes(tempPng, result.TextureData);
                                        editorState.PaletteManager.LoadCustomPalette(tempPng,
                                            editorState.PaletteManager.PaletteTexture.GraphicsDevice);
                                        editorState.MeshRenderer.PaletteTexture = editorState.PaletteManager.PaletteTexture;
                                    }
                                    finally { try { System.IO.File.Delete(tempPng); } catch { } }
                                }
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
                        try { ObjExporter.ExportScene(path, editorState.Scene, editorState.PaletteManager?.PaletteTexture); }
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
                            GltfExporter.ExportScene(path, editorState.Scene, editorState.PaletteManager?.PaletteTexture);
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
                {
                    editorState.CommandStack.Execute(new ExtrudeCommand(activeMesh, selectedFaces));
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Inset", "I", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                {
                    editorState.CommandStack.Execute(new InsetCommand(activeMesh, selectedFaces));
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Subdivide", "", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                {
                    MeshOperations.Subdivide(activeMesh, selectedFaces);
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Delete", "X", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                {
                    MeshOperations.DeleteFaces(activeMesh, selectedFaces);
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Merge", "M", false, inEditMode && activeMesh != null))
            {
                var selectedVerts = editorState.SelectionManager.GetSelectedVertices(activeMesh).ToList();
                if (selectedVerts.Count > 1)
                {
                    MeshOperations.MergeVertices(activeMesh, selectedVerts, MergeMode.AtCenter);
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Flip Normals", "", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                {
                    MeshOperations.FlipNormals(activeMesh, selectedFaces);
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Loop Cut", "Ctrl+R", false, inEditMode && activeMesh != null))
            {
                var selectedEdges = editorState.SelectionManager.GetSelectedEdges(activeMesh).ToList();
                if (selectedEdges.Count > 0)
                {
                    editorState.CommandStack.Execute(new LoopCutCommand(activeMesh, selectedEdges[0]));
                    InvalidateAfterMeshOp(editorState);
                }
            }
            if (ImGui.MenuItem("Duplicate", "Shift+D", false, inEditMode && activeMesh != null))
            {
                var selectedFaces = editorState.SelectionManager.GetSelectedFaces(activeMesh).ToList();
                if (selectedFaces.Count > 0)
                {
                    MeshOperations.DuplicateFaces(activeMesh, selectedFaces);
                    InvalidateAfterMeshOp(editorState);
                }
            }
            ImGui.EndMenu();
        }

        // Armature menu
        if (ImGui.BeginMenu("Armature"))
        {
            var active = editorState.Scene.ActiveObject;
            bool hasObject = active != null;
            bool hasArmature = active?.Armature != null;
            bool hasBoneSelected = hasArmature && editorState.SelectedBoneId >= 0;

            if (ImGui.MenuItem("Add Armature", "", false, hasObject && !hasArmature))
            {
                active.Armature = new Armature($"{active.Name}_Armature");
                active.Armature.AddBone("Root",
                    new Microsoft.Xna.Framework.Vector3(0, 0, 0),
                    new Microsoft.Xna.Framework.Vector3(0, 1, 0));
                active.Armature.ComputeBindMatrices();
            }
            if (ImGui.MenuItem("Remove Armature", "", false, hasArmature))
            {
                active.Armature = null;
                editorState.SelectedBoneId = -1;
            }

            ImGui.Separator();

            if (ImGui.MenuItem("Add Bone", "", false, hasArmature))
            {
                Bone parent = null;
                if (editorState.SelectedBoneId >= 0)
                    parent = active.Armature.FindBone(editorState.SelectedBoneId);
                var head = parent?.TailPosition ?? new Microsoft.Xna.Framework.Vector3(0, 0, 0);
                var tail = head + new Microsoft.Xna.Framework.Vector3(0, 1, 0);
                active.Armature.AddBone(_newBoneName, head, tail, parent);
                active.Armature.ComputeBindMatrices();
            }
            if (ImGui.MenuItem("Delete Bone", "", false, hasBoneSelected))
            {
                var bone = active.Armature.FindBone(editorState.SelectedBoneId);
                if (bone != null)
                {
                    active.Armature.RemoveBone(bone);
                    editorState.SelectedBoneId = -1;
                }
            }

            ImGui.Separator();

            if (editorState.CurrentMode != EditorMode.Pose)
            {
                if (ImGui.MenuItem("Enter Pose Mode", "", false, hasArmature))
                    editorState.CurrentMode = EditorMode.Pose;
            }
            else
            {
                if (ImGui.MenuItem("Exit Pose Mode"))
                    editorState.CurrentMode = EditorMode.Object;
            }

            if (editorState.CurrentMode != EditorMode.WeightPaint)
            {
                if (ImGui.MenuItem("Enter Weight Paint", "", false, hasArmature))
                    editorState.CurrentMode = EditorMode.WeightPaint;
            }
            else
            {
                if (ImGui.MenuItem("Exit Weight Paint"))
                    editorState.CurrentMode = EditorMode.Object;
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Reset Pose", "", false, hasArmature))
                active.Armature.ResetPose();

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("View"))
        {
            if (ImGui.MenuItem("Toggle Sidebar", "Ctrl+T", editorState.SidebarVisible))
            {
                editorState.SidebarVisible = !editorState.SidebarVisible;
            }
            if (ImGui.MenuItem("UV Editor", null, editorState.ActiveViewportTab == ViewportTab.UVEditor,
                editorState.CurrentMode == EditorMode.Edit))
            {
                editorState.ActiveViewportTab = editorState.ActiveViewportTab == ViewportTab.UVEditor
                    ? ViewportTab.Viewport3D
                    : ViewportTab.UVEditor;
            }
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

    private static void RenderViewportTabBar(EditorState editorState)
    {
        // Force back to 3D viewport if not in Edit mode
        if (editorState.CurrentMode != EditorMode.Edit &&
            editorState.ActiveViewportTab == ViewportTab.UVEditor)
        {
            editorState.ActiveViewportTab = ViewportTab.Viewport3D;
        }

        // Position the tab bar at the top of the central viewport area
        var viewport = ImGui.GetMainViewport();
        float menuBarHeight = ImGui.GetFrameHeight();
        ImGui.SetNextWindowPos(new Vector2(viewport.WorkPos.X, viewport.WorkPos.Y + menuBarHeight));
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, 0));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 2));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.Begin("##ViewportTabs",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoNavFocus);

        if (ImGui.BeginTabBar("ViewportTabs"))
        {
            if (ImGui.BeginTabItem("3D Viewport"))
            {
                editorState.ActiveViewportTab = ViewportTab.Viewport3D;
                ImGui.EndTabItem();
            }

            if (editorState.CurrentMode == EditorMode.Edit)
            {
                if (ImGui.BeginTabItem("UV Editor"))
                {
                    editorState.ActiveViewportTab = ViewportTab.UVEditor;
                    ImGui.EndTabItem();
                }
            }

            ImGui.EndTabBar();
        }

        ImGui.End();
        ImGui.PopStyleVar(2);

        // When UV Editor tab is active, overlay the viewport with placeholder content
        if (editorState.ActiveViewportTab == ViewportTab.UVEditor)
        {
            RenderUVEditorOverlay(editorState);
        }
    }

    private static void RenderUVEditorOverlay(EditorState editorState)
    {
        var viewport = ImGui.GetMainViewport();
        float menuBarHeight = ImGui.GetFrameHeight();
        float tabBarHeight = ImGui.GetFrameHeight() + 8;
        float yOffset = menuBarHeight + tabBarHeight;

        ImGui.SetNextWindowPos(new Vector2(viewport.WorkPos.X, viewport.WorkPos.Y + yOffset));
        ImGui.SetNextWindowSize(new Vector2(viewport.WorkSize.X, viewport.WorkSize.Y - yOffset));

        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.15f, 0.15f, 0.15f, 1.0f));
        ImGui.Begin("##UVEditorOverlay",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.NoBringToFrontOnFocus);

        var contentSize = ImGui.GetContentRegionAvail();
        var text = "UV Editor — Coming Soon";
        var textSize = ImGui.CalcTextSize(text);
        ImGui.SetCursorPos(new Vector2(
            (contentSize.X - textSize.X) * 0.5f,
            (contentSize.Y - textSize.Y) * 0.5f));
        ImGui.TextColored(new Vector4(0.6f, 0.6f, 0.6f, 1.0f), text);

        ImGui.End();
        ImGui.PopStyleColor();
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

                // Armature context items
                var ctxActive = editorState.Scene.ActiveObject;
                bool ctxHasArmature = ctxActive?.Armature != null;
                if (ImGui.MenuItem("Add Armature", "", false, ctxActive != null && !ctxHasArmature))
                {
                    ctxActive.Armature = new Armature($"{ctxActive.Name}_Armature");
                    ctxActive.Armature.AddBone("Root",
                        new Microsoft.Xna.Framework.Vector3(0, 0, 0),
                        new Microsoft.Xna.Framework.Vector3(0, 1, 0));
                    ctxActive.Armature.ComputeBindMatrices();
                }
                if (ImGui.MenuItem("Remove Armature", "", false, ctxHasArmature))
                {
                    ctxActive.Armature = null;
                    editorState.SelectedBoneId = -1;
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
                        if (faces.Count > 0)
                        {
                            editorState.CommandStack.Execute(new ExtrudeCommand(ctxMesh, faces));
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Inset"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0)
                        {
                            editorState.CommandStack.Execute(new InsetCommand(ctxMesh, faces));
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Subdivide"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0)
                        {
                            MeshOperations.Subdivide(ctxMesh, faces);
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Delete"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0)
                        {
                            MeshOperations.DeleteFaces(ctxMesh, faces);
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Merge"))
                    {
                        var verts = editorState.SelectionManager.GetSelectedVertices(ctxMesh).ToList();
                        if (verts.Count > 1)
                        {
                            MeshOperations.MergeVertices(ctxMesh, verts, MergeMode.AtCenter);
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Flip Normals"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0)
                        {
                            MeshOperations.FlipNormals(ctxMesh, faces);
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Loop Cut"))
                    {
                        var edges = editorState.SelectionManager.GetSelectedEdges(ctxMesh).ToList();
                        if (edges.Count > 0)
                        {
                            editorState.CommandStack.Execute(new LoopCutCommand(ctxMesh, edges[0]));
                            InvalidateAfterMeshOp(editorState);
                        }
                    }
                    if (ImGui.MenuItem("Duplicate"))
                    {
                        var faces = editorState.SelectionManager.GetSelectedFaces(ctxMesh).ToList();
                        if (faces.Count > 0)
                        {
                            MeshOperations.DuplicateFaces(ctxMesh, faces);
                            InvalidateAfterMeshOp(editorState);
                        }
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

    /// <summary>
    /// Recalculates normals, marks GPU buffers dirty, and clears stale selection
    /// after any topology-changing mesh operation.
    /// </summary>
    private static void InvalidateAfterMeshOp(EditorState editorState)
    {
        var activeObj = editorState.Scene.ActiveObject;
        if (activeObj?.Mesh == null) return;

        activeObj.Mesh.RecalculateNormals();
        editorState.MeshRenderer.MarkDirty(activeObj);
        editorState.SelectionManager.DeselectAll();
    }
}
