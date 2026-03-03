using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

/// <summary>
/// Undoable command for weight painting operations.
/// Captures per-vertex bone weight state before and after painting.
/// </summary>
public class WeightPaintCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly Dictionary<int, BoneWeight> _beforeWeights;
    private Dictionary<int, BoneWeight> _afterWeights;

    public string Description => "Weight Paint";

    public WeightPaintCommand(HalfEdgeMesh mesh)
    {
        _mesh = mesh;
        _beforeWeights = new Dictionary<int, BoneWeight>(mesh.VertexWeights);
    }

    /// <summary>
    /// Capture the current mesh weights as the "after" state.
    /// Call this when the paint stroke ends.
    /// </summary>
    public void CaptureAfterState()
    {
        _afterWeights = new Dictionary<int, BoneWeight>(_mesh.VertexWeights);
    }

    public void Execute()
    {
        // On first execute the painting was already applied interactively;
        // just capture the after state if not already done.
        if (_afterWeights == null)
            CaptureAfterState();

        // Re-apply after state (used by CommandStack.Redo)
        _mesh.VertexWeights.Clear();
        foreach (var kvp in _afterWeights)
            _mesh.VertexWeights[kvp.Key] = kvp.Value;
    }

    public void Undo()
    {
        _mesh.VertexWeights.Clear();
        foreach (var kvp in _beforeWeights)
            _mesh.VertexWeights[kvp.Key] = kvp.Value;
    }
}
