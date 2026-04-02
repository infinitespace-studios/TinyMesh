using System.Numerics;
using ImGuiNET;
using TinyMesh.Editor;
using TinyMesh.Editor.Tools;
using TinyMesh.Editor.Texturing;
using TinyMesh.Core.Mesh;
using TinyMesh.UI;

namespace TinyMesh.UI.Panels;

public static class WeightPaintPanel
{
    private static float _brushRadius = 0.5f;
    private static float _brushStrength = 0.3f;
    private static float _brushFalloff = 1.0f;
    private static int _brushModeIndex;
    private static readonly string[] BrushModeNames = { "Add", "Subtract", "Smooth" };
    private static readonly string[] _axisNames = { "X", "Y", "Z" };

    public static void Render(EditorState editorState, WeightBrushTool brushTool)
    {
        if (editorState.CurrentMode != EditorMode.WeightPaint) return;

        ImGui.Begin("Weight Paint");
        RenderContent(editorState, brushTool);
        ImGui.End();
    }

    public static void RenderInline(EditorState editorState, WeightBrushTool brushTool)
    {
        if (editorState.CurrentMode != EditorMode.WeightPaint) return;

        if (ImGui.CollapsingHeader("Weight Paint", ImGuiTreeNodeFlags.DefaultOpen))
        {
            RenderContent(editorState, brushTool);
        }
    }

    private static void RenderContent(EditorState editorState, WeightBrushTool brushTool)
    {
        var active = editorState.Scene.ActiveObject;
        if (active?.Armature == null)
        {
            ImGui.TextColored(Theme.TextMuted, "No armature on selected object.");
            ImGui.TextWrapped("Select an object with an armature and enter Weight Paint mode.");
            return;
        }

        var armature = active.Armature;

        // Active bone selector
        ImGui.TextColored(Theme.TextMuted, "ACTIVE BONE");
        ImGui.Separator();

        int selectedBoneId = brushTool?.ActiveBoneId ?? -1;
        string currentBoneName = selectedBoneId >= 0
            ? armature.FindBone(selectedBoneId)?.Name ?? "(none)"
            : "(none)";

        if (ImGui.BeginCombo("Bone", currentBoneName))
        {
            foreach (var bone in armature.Bones)
            {
                bool isSelected = bone.Id == selectedBoneId;
                if (ImGui.Selectable(bone.Name, isSelected))
                {
                    if (brushTool != null)
                        brushTool.ActiveBoneId = bone.Id;
                }
                if (isSelected)
                    ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "BRUSH SETTINGS");
        ImGui.Separator();

        // Brush mode
        if (ImGui.Combo("Mode", ref _brushModeIndex, BrushModeNames, BrushModeNames.Length))
        {
            if (brushTool != null)
                brushTool.BrushMode = (WeightBrushMode)_brushModeIndex;
        }

        // Radius
        if (ImGui.SliderFloat("Radius", ref _brushRadius, 0.05f, 5.0f))
        {
            if (brushTool != null)
                brushTool.Radius = _brushRadius;
        }

        // Strength
        if (ImGui.SliderFloat("Strength", ref _brushStrength, 0.01f, 1.0f))
        {
            if (brushTool != null)
                brushTool.Strength = _brushStrength;
        }

        // Falloff
        if (ImGui.SliderFloat("Falloff", ref _brushFalloff, 0.1f, 2.0f))
        {
            if (brushTool != null)
                brushTool.Falloff = _brushFalloff;
        }

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "SYMMETRY");
        ImGui.Separator();

        bool symmetry = brushTool?.SymmetryEnabled ?? false;
        if (ImGui.Checkbox("Mirror Painting", ref symmetry))
        {
            if (brushTool != null)
                brushTool.SymmetryEnabled = symmetry;
        }

        if (symmetry)
        {
            int axisIndex = (int)(brushTool?.SymmetryAxis ?? MirrorAxis.X);
            if (ImGui.Combo("Mirror Axis", ref axisIndex, _axisNames, _axisNames.Length))
            {
                if (brushTool != null)
                    brushTool.SymmetryAxis = (MirrorAxis)axisIndex;
            }
        }

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, "ACTIONS");
        ImGui.Separator();

        // Normalize all weights
        if (ImGui.Button("Normalize All Weights"))
        {
            if (active.Mesh != null)
            {
                var keys = new System.Collections.Generic.List<int>(active.Mesh.VertexWeights.Keys);
                foreach (var vertId in keys)
                {
                    var bw = active.Mesh.VertexWeights[vertId];
                    bw.Normalize();
                    active.Mesh.VertexWeights[vertId] = bw;
                }
            }
        }

        // Clear all weights
        if (ImGui.Button("Clear All Weights"))
        {
            active.Mesh?.VertexWeights.Clear();
        }

        // Auto weights from bones
        if (ImGui.Button("Auto Weights From Bones") && active.Mesh != null)
        {
            AutoWeights.Generate(active.Mesh, armature);
        }

        // Flood fill selected bone
        if (ImGui.Button("Fill All (Active Bone)") && selectedBoneId >= 0 && active.Mesh != null)
        {
            foreach (var vertex in active.Mesh.Vertices)
            {
                var bw = new BoneWeight(selectedBoneId, 1.0f);
                active.Mesh.VertexWeights[vertex.Id] = bw;
            }
        }

        ImGui.Spacing();

        // Weight info
        if (selectedBoneId >= 0)
        {
            ImGui.TextColored(Theme.TextMuted, "INFO");
            ImGui.Separator();
            int weightedVerts = 0;
            if (active.Mesh != null)
            {
                foreach (var kvp in active.Mesh.VertexWeights)
                {
                    if (kvp.Value.GetWeight(selectedBoneId) > 0.001f)
                        weightedVerts++;
                }
            }
            ImGui.Text($"Vertices with weight: {weightedVerts}");
            ImGui.Text($"Total vertices: {active.Mesh?.Vertices.Count ?? 0}");
        }

        if (ImGui.Button("Exit Weight Paint"))
            editorState.CurrentMode = EditorMode.Object;
    }
}
