using System.Linq;
using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Tree view of scene objects with selection, context menu, and drag-drop reparenting.
/// </summary>
public static class SceneHierarchyPanel
{
    private static SceneObject _renamingObject;
    private static byte[] _renameBuffer = new byte[256];
    private static SceneObject _dragSource;
    private static bool _treeModified;

    public static void Render(Scene scene)
    {
        ImGui.Begin("Scene Hierarchy");
        RenderContent(scene);
        ImGui.End();
    }

    public static void RenderInline(Scene scene)
    {
        if (ImGui.CollapsingHeader("Scene", ImGuiTreeNodeFlags.DefaultOpen))
        {
            RenderContent(scene);
        }
    }

    private static void RenderContent(Scene scene)
    {
        _treeModified = false;

        // Render only root objects; children are rendered recursively
        foreach (var obj in scene.GetRootObjects().ToList())
        {
            RenderObjectNode(scene, obj);
            if (_treeModified) break;
        }

        // Drop target on empty area to unparent
        if (ImGui.BeginDragDropTarget())
        {
            unsafe
            {
                var payload = ImGui.AcceptDragDropPayload("SCENE_OBJ");
                if (payload.NativePtr != null && _dragSource != null)
                {
                    if (_dragSource.Parent != null)
                    {
                        scene.Unparent(_dragSource);
                        _treeModified = true;
                    }
                    _dragSource = null;
                }
            }
            ImGui.EndDragDropTarget();
        }
    }

    private static void RenderObjectNode(Scene scene, SceneObject obj)
    {
        ImGui.PushID(obj.GetHashCode());

        bool hasChildren = obj.Children.Count > 0;
        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
        if (!hasChildren)
            flags |= ImGuiTreeNodeFlags.Leaf;
        if (obj.IsSelected)
            flags |= ImGuiTreeNodeFlags.Selected;

        // Visibility toggle
        bool visible = obj.IsVisible;
        if (ImGui.Checkbox("##vis", ref visible))
            obj.IsVisible = visible;
        ImGui.SameLine();

        // Inline rename
        if (_renamingObject == obj)
        {
            if (ImGui.InputText("##rename", _renameBuffer, (uint)_renameBuffer.Length,
                ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll))
            {
                int len = System.Array.IndexOf(_renameBuffer, (byte)0);
                if (len < 0) len = _renameBuffer.Length;
                obj.Name = System.Text.Encoding.UTF8.GetString(_renameBuffer, 0, len);
                _renamingObject = null;
            }
            if (!ImGui.IsItemActive() && _renamingObject == obj)
                _renamingObject = null;

            ImGui.PopID();
            return;
        }

        // Selected color
        bool wasSelected = obj.IsSelected;
        if (wasSelected)
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.AccentPrimary);

        bool nodeOpen = ImGui.TreeNodeEx(obj.Name, flags);

        if (wasSelected)
            ImGui.PopStyleColor();

        // Click to select
        if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
            scene.SelectObject(obj);

        // Drag source
        if (ImGui.BeginDragDropSource())
        {
            _dragSource = obj;
            ImGui.SetDragDropPayload("SCENE_OBJ", nint.Zero, 0);
            ImGui.Text(obj.Name);
            ImGui.EndDragDropSource();
        }

        // Drop target — reparent dragged object under this one
        if (ImGui.BeginDragDropTarget())
        {
            unsafe
            {
                var payload = ImGui.AcceptDragDropPayload("SCENE_OBJ");
                if (payload.NativePtr != null && _dragSource != null && _dragSource != obj)
                {
                    scene.SetParent(_dragSource, obj);
                    _treeModified = true;
                    _dragSource = null;
                }
            }
            ImGui.EndDragDropTarget();
        }

        // Context menu
        if (ImGui.BeginPopupContextItem())
        {
            if (ImGui.MenuItem("Rename"))
            {
                _renamingObject = obj;
                System.Text.Encoding.UTF8.GetBytes(obj.Name, 0, obj.Name.Length, _renameBuffer, 0);
                _renameBuffer[obj.Name.Length] = 0;
            }
            if (ImGui.MenuItem("Duplicate"))
            {
                var dup = scene.AddObject(obj.Name + " Copy", obj.Mesh);
                dup.Position = obj.Position + new Microsoft.Xna.Framework.Vector3(1, 0, 0);
                dup.Rotation = obj.Rotation;
                dup.Scale = obj.Scale;
                dup.UpdateTransformFromComponents();
                if (obj.Parent != null)
                    scene.SetParent(dup, obj.Parent);
            }
            if (obj.Parent != null && ImGui.MenuItem("Unparent"))
            {
                scene.Unparent(obj);
                _treeModified = true;
            }
            if (ImGui.MenuItem("Delete"))
            {
                scene.RemoveObject(obj);
                _treeModified = true;
                ImGui.EndPopup();
                if (nodeOpen) ImGui.TreePop();
                ImGui.PopID();
                return;
            }
            ImGui.EndPopup();
        }

        // Render children if node is open
        if (nodeOpen)
        {
            foreach (var child in obj.Children.ToList())
            {
                RenderObjectNode(scene, child);
                if (_treeModified) break;
            }
            ImGui.TreePop();
        }

        ImGui.PopID();
    }
}
