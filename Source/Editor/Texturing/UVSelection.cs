using System.Collections.Generic;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Tracks selected UV vertices (half-edge IDs) in the UV editor.
/// </summary>
public class UVSelection
{
    public HashSet<int> SelectedHalfEdgeIds { get; } = new();
    public HashSet<int> PinnedHalfEdgeIds { get; } = new();

    public bool HasSelection => SelectedHalfEdgeIds.Count > 0;

    public void Select(int halfEdgeId) => SelectedHalfEdgeIds.Add(halfEdgeId);

    public void Deselect(int halfEdgeId) => SelectedHalfEdgeIds.Remove(halfEdgeId);

    public void Toggle(int halfEdgeId)
    {
        if (!SelectedHalfEdgeIds.Remove(halfEdgeId))
            SelectedHalfEdgeIds.Add(halfEdgeId);
    }

    public void DeselectAll() => SelectedHalfEdgeIds.Clear();

    public void Pin(int halfEdgeId) => PinnedHalfEdgeIds.Add(halfEdgeId);

    public void Unpin(int halfEdgeId) => PinnedHalfEdgeIds.Remove(halfEdgeId);

    public void TogglePin(int halfEdgeId)
    {
        if (!PinnedHalfEdgeIds.Remove(halfEdgeId))
            PinnedHalfEdgeIds.Add(halfEdgeId);
    }

    public bool IsPinned(int halfEdgeId) => PinnedHalfEdgeIds.Contains(halfEdgeId);
}
