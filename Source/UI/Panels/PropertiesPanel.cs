using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Displays and edits properties of the active scene object.
/// </summary>
public static class PropertiesPanel
{
    private static byte[] _nameBuffer = new byte[256];

    public static void Render(EditorState editorState)
    {
        ImGui.SetNextWindowSizeConstraints(new Vector2(280, 100), new Vector2(400, float.MaxValue));
        ImGui.Begin("Properties");

        var obj = editorState.Scene.ActiveObject;
        if (obj == null)
        {
            ImGui.TextColored(Theme.TextMuted, "No object selected");
            ImGui.End();
            return;
        }

        // --- Name ---
        if (ImGui.CollapsingHeader("Object", ImGuiTreeNodeFlags.DefaultOpen))
        {
            System.Text.Encoding.UTF8.GetBytes(obj.Name, 0, obj.Name.Length, _nameBuffer, 0);
            _nameBuffer[obj.Name.Length] = 0;
            if (ImGui.InputText("Name", _nameBuffer, (uint)_nameBuffer.Length))
            {
                int len = System.Array.IndexOf(_nameBuffer, (byte)0);
                if (len < 0) len = _nameBuffer.Length;
                obj.Name = System.Text.Encoding.UTF8.GetString(_nameBuffer, 0, len);
            }
        }

        // --- Transform ---
        if (ImGui.CollapsingHeader("Transform", ImGuiTreeNodeFlags.DefaultOpen))
        {
            var pos = new Vector3(obj.Position.X, obj.Position.Y, obj.Position.Z);
            if (ImGui.DragFloat3("Position", ref pos, 0.05f))
            {
                obj.Position = new Microsoft.Xna.Framework.Vector3(pos.X, pos.Y, pos.Z);
                obj.UpdateTransformFromComponents();
            }

            var rot = new Vector3(obj.Rotation.X, obj.Rotation.Y, obj.Rotation.Z);
            if (ImGui.DragFloat3("Rotation", ref rot, 0.5f))
            {
                obj.Rotation = new Microsoft.Xna.Framework.Vector3(rot.X, rot.Y, rot.Z);
                obj.UpdateTransformFromComponents();
            }

            var scl = new Vector3(obj.Scale.X, obj.Scale.Y, obj.Scale.Z);
            if (ImGui.DragFloat3("Scale", ref scl, 0.01f))
            {
                obj.Scale = new Microsoft.Xna.Framework.Vector3(scl.X, scl.Y, scl.Z);
                obj.UpdateTransformFromComponents();
            }
        }

        // --- Mesh Stats ---
        if (obj.Mesh != null && ImGui.CollapsingHeader("Mesh Stats", ImGuiTreeNodeFlags.DefaultOpen))
        {
            ImGui.TextColored(Theme.TextSecondary, "Vertices:");
            ImGui.SameLine();
            ImGui.Text(obj.Mesh.Vertices.Count.ToString());

            ImGui.TextColored(Theme.TextSecondary, "Faces:");
            ImGui.SameLine();
            ImGui.Text(obj.Mesh.Faces.Count.ToString());

            ImGui.TextColored(Theme.TextSecondary, "Edges:");
            ImGui.SameLine();
            ImGui.Text(obj.Mesh.EdgeCount.ToString());
        }

        // --- Selection Info ---
        if (ImGui.CollapsingHeader("Selection", ImGuiTreeNodeFlags.DefaultOpen))
        {
            ImGui.TextColored(Theme.TextSecondary, "Mode:");
            ImGui.SameLine();
            ImGui.Text(editorState.CurrentMode.ToString());

            if (editorState.CurrentMode == EditorMode.Edit)
            {
                ImGui.TextColored(Theme.TextSecondary, "Edit Mode:");
                ImGui.SameLine();
                ImGui.Text(editorState.CurrentEditMode.ToString());
            }

            // TODO: Show selected verts/edges/faces count when selection system is available
            ImGui.TextColored(Theme.TextMuted, "Selection details N/A");
        }

        ImGui.End();
    }
}
