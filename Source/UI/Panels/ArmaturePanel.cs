using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Displays armature bone hierarchy, bone properties, and armature controls.
/// </summary>
public static class ArmaturePanel
{
    private static string _newBoneName = "Bone";

    public static void Render(EditorState editorState)
    {
        ImGui.Begin("Armature");

        var active = editorState.Scene.ActiveObject;
        if (active == null)
        {
            ImGui.TextColored(Theme.TextMuted, "No object selected.");
            ImGui.End();
            return;
        }

        // Attach armature
        if (active.Armature == null)
        {
            if (ImGui.Button("Add Armature"))
            {
                active.Armature = new Armature($"{active.Name}_Armature");
                active.Armature.AddBone("Root",
                    new Microsoft.Xna.Framework.Vector3(0, 0, 0),
                    new Microsoft.Xna.Framework.Vector3(0, 1, 0));
                active.Armature.ComputeBindMatrices();
            }
            ImGui.End();
            return;
        }

        var armature = active.Armature;

        // Mode buttons
        if (editorState.CurrentMode != EditorMode.Pose)
        {
            if (ImGui.Button("Enter Pose Mode"))
                editorState.CurrentMode = EditorMode.Pose;
        }
        else
        {
            if (ImGui.Button("Exit Pose Mode"))
                editorState.CurrentMode = EditorMode.Object;
        }

        ImGui.SameLine();
        if (editorState.CurrentMode != EditorMode.WeightPaint)
        {
            if (ImGui.Button("Weight Paint"))
                editorState.CurrentMode = EditorMode.WeightPaint;
        }
        else
        {
            if (ImGui.Button("Exit Weight Paint"))
                editorState.CurrentMode = EditorMode.Object;
        }

        ImGui.Separator();
        ImGui.TextColored(Theme.TextMuted, "BONES");

        // Bone hierarchy tree
        var roots = armature.Bones.FindAll(b => b.Parent == null);
        foreach (var root in roots)
            RenderBoneTree(root, editorState);

        ImGui.Separator();

        // Add bone controls
        ImGui.InputText("Name", ref _newBoneName, 64);
        if (ImGui.Button("Add Bone"))
        {
            Bone parent = null;
            if (editorState.SelectedBoneId >= 0)
                parent = armature.FindBone(editorState.SelectedBoneId);

            var head = parent?.TailPosition ?? new Microsoft.Xna.Framework.Vector3(0, 0, 0);
            var tail = head + new Microsoft.Xna.Framework.Vector3(0, 1, 0);
            armature.AddBone(_newBoneName, head, tail, parent);
            armature.ComputeBindMatrices();
            _newBoneName = "Bone";
        }

        ImGui.SameLine();
        if (ImGui.Button("Delete Bone") && editorState.SelectedBoneId >= 0)
        {
            var bone = armature.FindBone(editorState.SelectedBoneId);
            if (bone != null)
            {
                armature.RemoveBone(bone);
                editorState.SelectedBoneId = -1;
            }
        }

        ImGui.Separator();
        if (ImGui.Button("Reset Pose"))
            armature.ResetPose();

        ImGui.SameLine();
        if (ImGui.Button("Remove Armature"))
        {
            active.Armature = null;
            editorState.SelectedBoneId = -1;
        }

        // Selected bone properties
        if (editorState.SelectedBoneId >= 0)
        {
            var selectedBone = armature.FindBone(editorState.SelectedBoneId);
            if (selectedBone != null)
            {
                ImGui.Separator();
                ImGui.TextColored(Theme.TextMuted, $"BONE: {selectedBone.Name}");

                var headPos = new Vector3(selectedBone.HeadPosition.X, selectedBone.HeadPosition.Y, selectedBone.HeadPosition.Z);
                if (ImGui.DragFloat3("Head", ref headPos, 0.01f))
                {
                    selectedBone.HeadPosition = new Microsoft.Xna.Framework.Vector3(headPos.X, headPos.Y, headPos.Z);
                    armature.ComputeBindMatrices();
                }

                var tailPos = new Vector3(selectedBone.TailPosition.X, selectedBone.TailPosition.Y, selectedBone.TailPosition.Z);
                if (ImGui.DragFloat3("Tail", ref tailPos, 0.01f))
                {
                    selectedBone.TailPosition = new Microsoft.Xna.Framework.Vector3(tailPos.X, tailPos.Y, tailPos.Z);
                    armature.ComputeBindMatrices();
                }

                ImGui.Text($"Length: {selectedBone.Length:F3}");
                ImGui.Text($"Children: {selectedBone.Children.Count}");
                ImGui.Text($"Parent: {selectedBone.Parent?.Name ?? "(none)"}");
            }
        }

        ImGui.End();
    }

    private static void RenderBoneTree(Bone bone, EditorState editorState)
    {
        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
        if (bone.Children.Count == 0)
            flags |= ImGuiTreeNodeFlags.Leaf;
        if (bone.Id == editorState.SelectedBoneId)
            flags |= ImGuiTreeNodeFlags.Selected;

        bool open = ImGui.TreeNodeEx($"{bone.Name}##{bone.Id}", flags);

        if (ImGui.IsItemClicked())
            editorState.SelectedBoneId = bone.Id;

        if (open)
        {
            foreach (var child in bone.Children)
                RenderBoneTree(child, editorState);
            ImGui.TreePop();
        }
    }
}
