using System.Collections.Generic;
using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Commands;
using TinyMesh.Editor;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Displays and edits properties of the active scene object.
/// </summary>
public static class PropertiesPanel
{
    private static byte[] _nameBuffer = new byte[256];

    // Armature cached state
    private static string _newBoneName = "Bone";
    private static Armature _lastArmature;
    private static int _lastBoneCount = -1;
    private static List<Bone> _cachedRoots = new();
    private static readonly Dictionary<int, (string Name, string NodeId)> _boneNodeIdCache = new();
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
        ImGui.SetNextWindowSizeConstraints(new Vector2(280, 100), new Vector2(400, float.MaxValue));
        ImGui.Begin("Properties");
        RenderContent(editorState);
        ImGui.End();
    }

    public static void RenderInline(EditorState editorState)
    {
        if (ImGui.CollapsingHeader("Properties", ImGuiTreeNodeFlags.DefaultOpen))
        {
            RenderContent(editorState);
        }
    }

    private static void RenderContent(EditorState editorState)
    {
        var obj = editorState.Scene.ActiveObject;
        if (obj == null)
        {
            ImGui.TextColored(Theme.TextMuted, "No object selected");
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

        // --- Mirror ---
        if (ImGui.CollapsingHeader("Mirror"))
        {
            bool mirrorEnabled = obj.MirrorEnabled;
            if (ImGui.Checkbox("Enable Mirror", ref mirrorEnabled))
                obj.MirrorEnabled = mirrorEnabled;

            if (obj.MirrorEnabled)
            {
                int axisInt = (int)obj.MirrorAxis;
                string[] axisNames = { "X", "Y", "Z" };
                if (ImGui.Combo("Mirror Axis", ref axisInt, axisNames, axisNames.Length))
                    obj.MirrorAxis = (MirrorAxis)axisInt;

                if (ImGui.Button("Apply Mirror"))
                {
                    editorState.CommandStack.Execute(new ApplyMirrorCommand(obj.Mesh, axisInt, obj.Transform));
                    obj.Mesh.RecalculateNormals();
                    editorState.MeshRenderer.MarkDirty(obj);
                    obj.MirrorEnabled = false;
                }
            }
        }

        // --- Pivot ---
        if (ImGui.CollapsingHeader("Origin / Pivot"))
        {
            var pivot = new Vector3(obj.PivotOffset.X, obj.PivotOffset.Y, obj.PivotOffset.Z);
            if (ImGui.DragFloat3("Pivot Offset", ref pivot, 0.05f))
            {
                obj.PivotOffset = new Microsoft.Xna.Framework.Vector3(pivot.X, pivot.Y, pivot.Z);
                obj.UpdateTransformFromComponents();
            }

            if (ImGui.Button("Origin to Geometry Center") && obj.Mesh != null)
            {
                var verts = obj.Mesh.Vertices;
                if (verts.Count > 0)
                {
                    var min = verts[0].Position;
                    var max = verts[0].Position;
                    foreach (var v in verts)
                    {
                        min = Microsoft.Xna.Framework.Vector3.Min(min, v.Position);
                        max = Microsoft.Xna.Framework.Vector3.Max(max, v.Position);
                    }
                    var center = (min + max) * 0.5f;
                    foreach (var v in obj.Mesh.Vertices)
                        v.Position -= center;
                    obj.PivotOffset = Microsoft.Xna.Framework.Vector3.Zero;
                    obj.Position += Microsoft.Xna.Framework.Vector3.Transform(center,
                        Microsoft.Xna.Framework.Matrix.CreateScale(obj.Scale)
                        * Microsoft.Xna.Framework.Matrix.CreateRotationX(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.X))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationY(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Y))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationZ(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Z)));
                    obj.UpdateTransformFromComponents();
                    editorState.MeshRenderer.MarkDirty(obj);
                }
            }

            if (ImGui.Button("Origin to World Origin") && obj.Mesh != null)
            {
                var verts = obj.Mesh.Vertices;
                if (verts.Count > 0)
                {
                    // Move vertices so the origin shifts to world (0,0,0)
                    // while the mesh stays visually in the same place
                    var worldOffset = obj.Position + Microsoft.Xna.Framework.Vector3.Transform(obj.PivotOffset,
                        Microsoft.Xna.Framework.Matrix.CreateScale(obj.Scale)
                        * Microsoft.Xna.Framework.Matrix.CreateRotationX(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.X))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationY(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Y))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationZ(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Z)));

                    // Transform the world offset back into local mesh space
                    var invRotScale = Microsoft.Xna.Framework.Matrix.Invert(
                        Microsoft.Xna.Framework.Matrix.CreateScale(obj.Scale)
                        * Microsoft.Xna.Framework.Matrix.CreateRotationX(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.X))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationY(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Y))
                        * Microsoft.Xna.Framework.Matrix.CreateRotationZ(Microsoft.Xna.Framework.MathHelper.ToRadians(obj.Rotation.Z)));
                    var localOffset = Microsoft.Xna.Framework.Vector3.Transform(worldOffset, invRotScale);

                    foreach (var v in verts)
                        v.Position += localOffset;

                    obj.PivotOffset = Microsoft.Xna.Framework.Vector3.Zero;
                    obj.Position = Microsoft.Xna.Framework.Vector3.Zero;
                    obj.UpdateTransformFromComponents();
                    editorState.MeshRenderer.MarkDirty(obj);
                }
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

        // --- Snap Settings ---
        if (ImGui.CollapsingHeader("Snap Settings"))
        {
            var snap = editorState.SnapSettings;
            bool snapEnabled = snap.IsEnabled;
            if (ImGui.Checkbox("Enable Snap (Ctrl+Shift+S)", ref snapEnabled))
                snap.IsEnabled = snapEnabled;

            float transInc = snap.TranslationIncrement;
            if (ImGui.DragFloat("Translation", ref transInc, 0.01f, 0.01f, 10f, "%.2f"))
                snap.TranslationIncrement = transInc;

            float rotInc = snap.RotationIncrementDegrees;
            if (ImGui.DragFloat("Rotation (°)", ref rotInc, 1f, 1f, 90f, "%.0f"))
                snap.RotationIncrementDegrees = rotInc;

            float scaleInc = snap.ScaleIncrement;
            if (ImGui.DragFloat("Scale", ref scaleInc, 0.01f, 0.01f, 1f, "%.2f"))
                snap.ScaleIncrement = scaleInc;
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

        // --- Armature ---
        if (obj.Armature != null && ImGui.CollapsingHeader("Armature"))
        {
            var armature = obj.Armature;

            ImGui.TextColored(Theme.TextSecondary, "Name:");
            ImGui.SameLine();
            ImGui.Text(armature.Name);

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
            ImGui.InputText("Bone Name", ref _newBoneName, 64);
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

            // Delete bone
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

            // Reset pose
            if (ImGui.Button("Reset Pose"))
                armature.ResetPose();

            // Selected bone properties
            if (editorState.SelectedBoneId >= 0)
            {
                var selectedBone = armature.FindBone(editorState.SelectedBoneId);
                if (selectedBone != null)
                {
                    if (selectedBone.Id != _lastSelectedBoneId)
                    {
                        _lastSelectedBoneId = selectedBone.Id;
                        _cachedBoneHeader = $"BONE: {selectedBone.Name}";
                        _lastBoneLengthThousandths = -1;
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
        }
    }

    private static void RenderBoneTree(Bone bone, EditorState editorState)
    {
        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth;
        if (bone.Children.Count == 0)
            flags |= ImGuiTreeNodeFlags.Leaf;
        if (bone.Id == editorState.SelectedBoneId)
            flags |= ImGuiTreeNodeFlags.Selected;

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
