using System.Collections.Generic;
using System.Linq;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Selection;

/// <summary>
/// Resolves selected elements to their affected vertices regardless of selection mode.
/// </summary>
public static class SelectionHelper
{
    public static List<Vertex> GetAffectedVertices(SelectionManager selection, HalfEdgeMesh mesh)
    {
        var result = new HashSet<int>();
        var vertices = new List<Vertex>();

        switch (selection.CurrentMode)
        {
            case SelectionMode.Vertex:
                foreach (var v in selection.GetSelectedVertices(mesh))
                {
                    if (result.Add(v.Id))
                        vertices.Add(v);
                }
                break;

            case SelectionMode.Edge:
                foreach (var he in selection.GetSelectedEdges(mesh))
                {
                    if (result.Add(he.Origin.Id))
                        vertices.Add(he.Origin);
                    var dest = he.Destination;
                    if (dest != null && result.Add(dest.Id))
                        vertices.Add(dest);
                }
                break;

            case SelectionMode.Face:
                foreach (var face in selection.GetSelectedFaces(mesh))
                {
                    foreach (var v in face.GetVertices())
                    {
                        if (result.Add(v.Id))
                            vertices.Add(v);
                    }
                }
                break;
        }

        return vertices;
    }
}
