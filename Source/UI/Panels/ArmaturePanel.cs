using System.Collections.Generic;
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

    // Cached root bones list
    private static Armature _lastArmature;
    private static int _lastBoneCount = -1;
    private static List<Bone> _cachedRoots = new();

    // Cached TreeNode ID strings: bone.Id -> (name, nodeIdString)
    private static readonly Dictionary<int, (string Name, string NodeId)> _boneNodeIdCache = new();

    // Cached selected bone info strings
    private static int _lastSelectedBoneId = -1;
    private static string _cachedBoneHeader = "";
    private static int _lastBoneLengthThousandths = -1;
    private static string _cachedBoneLength = "";
    private static int _lastChildCount = -1;
    private static string _cachedBoneChildren = "";
    private static string _lastParentName;
    private static string _cachedBoneParent = "";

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

        // Bone hierarchy tree (cache root bones list)
        bool armatureChanged = armature != _lastArmature;
        if (armatureChanged || armature.Bones.Count != _lastBoneCount)
        {
            if (armatureChanged) _boneNodeIdCache.Clear();
            _lastArmature = armature;
            _lastBoneCount = armature.Bones.Count;
            _cachedRoots = armature.Bones.FindAll(b => b.Parent == null);
        }
        foreach (var root in _cachedRoots)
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
                // Cache bone info strings, update when values change
                if (selectedBone.Id != _lastSelectedBoneId)
                {
                    _lastSelectedBoneId = selectedBone.Id;
                    _cachedBoneHeader = $"BONE: {selectedBone.Name}";
                    _lastBoneLengthThousandths = -1; // force refresh
                    _lastChildCount = -1;
                    _lastParentName = null;
                }

                ImGui.Separator();
                ImGui.TextColored(Theme.TextMuted, _cachedBoneHeader);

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

                int lengthKey = (int)(selectedBone.Length * 1000);
                if (lengthKey != _lastBoneLengthThousandths) { _lastBoneLengthThousandths = lengthKey; _cachedBoneLength = $"Length: {selectedBone.Length:F3}"; }
                ImGui.Text(_cachedBoneLength);

                int childCount = selectedBone.Children.Count;
                if (childCount != _lastChildCount) { _lastChildCount = childCount; _cachedBoneChildren = $"Children: {childCount}"; }
                ImGui.Text(_cachedBoneChildren);

                string parentName = selectedBone.Parent?.Name;
                if (parentName != _lastParentName) { _lastParentName = parentName; _cachedBoneParent = $"Parent: {parentName ?? "(none)"}"; }
                ImGui.Text(_cachedBoneParent);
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

        // Cache TreeNode ID string, update when bone name changes
        if (!_boneNodeIdCache.TryGetValue(bone.Id, out var cached) || cached.Name != bone.Name)
        {
            cached = (bone.Name, $"{bone.Name}##{bone.Id}");
            _boneNodeIdCache[bone.Id] = cached;
        }

        bool open = ImGui.TreeNodeEx(cached.NodeId, flags);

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
