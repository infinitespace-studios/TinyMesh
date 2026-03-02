using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Tree view of scene objects with selection and context menu.
/// </summary>
public static class SceneHierarchyPanel
{
    private static SceneObject _renamingObject;
    private static byte[] _renameBuffer = new byte[256];

    public static void Render(Scene scene)
    {
        ImGui.Begin("Scene Hierarchy");

        for (int i = 0; i < scene.Objects.Count; i++)
        {
            var obj = scene.Objects[i];
            ImGui.PushID(i);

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
                // Cancel on loss of focus
                if (!ImGui.IsItemActive() && _renamingObject == obj)
                    _renamingObject = null;
            }
            else
            {
                // Highlight selected object
                bool wasSelected = obj.IsSelected;
                if (wasSelected)
                    ImGui.PushStyleColor(ImGuiCol.Text, Theme.AccentPrimary);

                bool selected = obj.IsSelected;
                if (ImGui.Selectable(obj.Name, ref selected))
                    scene.SelectObject(obj);

                if (wasSelected)
                    ImGui.PopStyleColor();
            }

            // Right-click context menu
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
                    // Create a copy with same mesh type name
                    var dup = scene.AddObject(obj.Name + " Copy", obj.Mesh);
                    dup.Position = obj.Position + new Microsoft.Xna.Framework.Vector3(1, 0, 0);
                    dup.Rotation = obj.Rotation;
                    dup.Scale = obj.Scale;
                    dup.UpdateTransformFromComponents();
                }
                if (ImGui.MenuItem("Delete"))
                {
                    scene.RemoveObject(obj);
                    ImGui.EndPopup();
                    ImGui.PopID();
                    break; // List modified, exit loop
                }
                ImGui.EndPopup();
            }

            ImGui.PopID();
        }

        ImGui.End();
    }
}
