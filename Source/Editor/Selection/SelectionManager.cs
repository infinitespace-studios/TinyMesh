using System.Collections.Generic;
using System.Linq;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Selection;

public class SelectionManager
{
    public SelectionMode CurrentMode { get; set; } = SelectionMode.Vertex;

    public HashSet<int> SelectedVertexIds { get; } = new();
    public HashSet<int> SelectedEdgeIds { get; } = new();
    public HashSet<int> SelectedFaceIds { get; } = new();

    /// <summary>Element currently under the mouse cursor (preview before click).</summary>
    public int? HoveredElementId { get; set; }

    public bool HasSelection => ActiveSet.Count > 0;

    private HashSet<int> ActiveSet => CurrentMode switch
    {
        SelectionMode.Vertex => SelectedVertexIds,
        SelectionMode.Edge => SelectedEdgeIds,
        SelectionMode.Face => SelectedFaceIds,
        _ => SelectedVertexIds
    };

    public void Select(int id)
    {
        ActiveSet.Add(id);
    }

    public void Deselect(int id)
    {
        ActiveSet.Remove(id);
    }

    public void ToggleSelect(int id)
    {
        if (!ActiveSet.Remove(id))
            ActiveSet.Add(id);
    }

    public void SelectAll(HalfEdgeMesh mesh)
    {
        switch (CurrentMode)
        {
            case SelectionMode.Vertex:
                foreach (var v in mesh.Vertices)
                    SelectedVertexIds.Add(v.Id);
                break;
            case SelectionMode.Edge:
                var visited = new HashSet<(int, int)>();
                foreach (var he in mesh.HalfEdges)
                {
                    var dest = he.Destination;
                    if (dest == null) continue;
                    int a = System.Math.Min(he.Origin.Id, dest.Id);
                    int b = System.Math.Max(he.Origin.Id, dest.Id);
                    if (visited.Add((a, b)))
                        SelectedEdgeIds.Add(he.Id);
                }
                break;
            case SelectionMode.Face:
                foreach (var f in mesh.Faces)
                    SelectedFaceIds.Add(f.Id);
                break;
        }
    }

    public void DeselectAll()
    {
        SelectedVertexIds.Clear();
        SelectedEdgeIds.Clear();
        SelectedFaceIds.Clear();
    }

    public bool IsSelected(int id)
    {
        return ActiveSet.Contains(id);
    }

    public IEnumerable<Vertex> GetSelectedVertices(HalfEdgeMesh mesh)
    {
        return mesh.Vertices.Where(v => SelectedVertexIds.Contains(v.Id));
    }

    public IEnumerable<HalfEdge> GetSelectedEdges(HalfEdgeMesh mesh)
    {
        return mesh.HalfEdges.Where(e => SelectedEdgeIds.Contains(e.Id));
    }

    public IEnumerable<Face> GetSelectedFaces(HalfEdgeMesh mesh)
    {
        return mesh.Faces.Where(f => SelectedFaceIds.Contains(f.Id));
    }

    public void ConvertSelection(SelectionMode newMode, HalfEdgeMesh mesh)
    {
        if (newMode == CurrentMode) return;

        var oldMode = CurrentMode;

        switch (oldMode)
        {
            case SelectionMode.Face when newMode == SelectionMode.Vertex:
                // Selected faces → their vertices
                var faceVerts = new HashSet<int>();
                foreach (var face in GetSelectedFaces(mesh))
                    foreach (var v in face.GetVertices())
                        faceVerts.Add(v.Id);
                SelectedVertexIds.Clear();
                foreach (var id in faceVerts)
                    SelectedVertexIds.Add(id);
                SelectedFaceIds.Clear();
                break;

            case SelectionMode.Face when newMode == SelectionMode.Edge:
                // Selected faces → their edges
                var faceEdges = new HashSet<int>();
                foreach (var face in GetSelectedFaces(mesh))
                    foreach (var he in face.GetEdges())
                        faceEdges.Add(he.Id);
                SelectedEdgeIds.Clear();
                foreach (var id in faceEdges)
                    SelectedEdgeIds.Add(id);
                SelectedFaceIds.Clear();
                break;

            case SelectionMode.Vertex when newMode == SelectionMode.Face:
                // Selected vertices → faces that have all vertices selected
                var selectedVerts = new HashSet<int>(SelectedVertexIds);
                var resultFaces = new HashSet<int>();
                foreach (var face in mesh.Faces)
                {
                    if (face.GetVertices().All(v => selectedVerts.Contains(v.Id)))
                        resultFaces.Add(face.Id);
                }
                SelectedFaceIds.Clear();
                foreach (var id in resultFaces)
                    SelectedFaceIds.Add(id);
                SelectedVertexIds.Clear();
                break;

            case SelectionMode.Vertex when newMode == SelectionMode.Edge:
                // Selected vertices → edges where both endpoints are selected
                var selVerts2 = new HashSet<int>(SelectedVertexIds);
                var resultEdges = new HashSet<int>();
                foreach (var he in mesh.HalfEdges)
                {
                    var dest = he.Destination;
                    if (dest != null && selVerts2.Contains(he.Origin.Id) && selVerts2.Contains(dest.Id))
                        resultEdges.Add(he.Id);
                }
                SelectedEdgeIds.Clear();
                foreach (var id in resultEdges)
                    SelectedEdgeIds.Add(id);
                SelectedVertexIds.Clear();
                break;

            case SelectionMode.Edge when newMode == SelectionMode.Vertex:
                // Selected edges → their vertices
                var edgeVerts = new HashSet<int>();
                foreach (var he in GetSelectedEdges(mesh))
                {
                    edgeVerts.Add(he.Origin.Id);
                    if (he.Destination != null)
                        edgeVerts.Add(he.Destination.Id);
                }
                SelectedVertexIds.Clear();
                foreach (var id in edgeVerts)
                    SelectedVertexIds.Add(id);
                SelectedEdgeIds.Clear();
                break;

            case SelectionMode.Edge when newMode == SelectionMode.Face:
                // Selected edges → faces where all edges are selected
                var selEdges = new HashSet<int>(SelectedEdgeIds);
                var resultFaces2 = new HashSet<int>();
                foreach (var face in mesh.Faces)
                {
                    if (face.GetEdges().All(he => selEdges.Contains(he.Id)))
                        resultFaces2.Add(face.Id);
                }
                SelectedFaceIds.Clear();
                foreach (var id in resultFaces2)
                    SelectedFaceIds.Add(id);
                SelectedEdgeIds.Clear();
                break;
        }

        CurrentMode = newMode;
    }
}
