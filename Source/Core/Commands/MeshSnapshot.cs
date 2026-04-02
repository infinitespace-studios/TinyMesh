using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

/// <summary>
/// Captures and restores the full state of a HalfEdgeMesh.
/// Used by topology-changing commands for reliable undo/redo.
/// </summary>
public class MeshSnapshot
{
    private readonly List<(int id, Vector3 pos)> _vertices;
    private readonly List<(int faceId, int[] vertexIds)> _faces;
    private readonly Dictionary<int, Color> _faceColors;
    private readonly Dictionary<int, Vector2> _facePaletteUVs;
    private readonly Dictionary<int, List<(int vertexId, Vector2 uv)>> _halfEdgeUVs;

    private MeshSnapshot(
        List<(int id, Vector3 pos)> vertices,
        List<(int faceId, int[] vertexIds)> faces,
        Dictionary<int, Color> faceColors,
        Dictionary<int, Vector2> facePaletteUVs,
        Dictionary<int, List<(int vertexId, Vector2 uv)>> halfEdgeUVs)
    {
        _vertices = vertices;
        _faces = faces;
        _faceColors = faceColors;
        _facePaletteUVs = facePaletteUVs;
        _halfEdgeUVs = halfEdgeUVs;
    }

    public static MeshSnapshot Capture(HalfEdgeMesh mesh)
    {
        var vertices = new List<(int Id, Vector3 Position)>(mesh.Vertices.Count);
        foreach (var v in mesh.Vertices)
            vertices.Add((v.Id, v.Position));

        var faces = new List<(int faceId, int[] vertexIds)>(mesh.Faces.Count);
        foreach (var f in mesh.Faces)
            faces.Add((f.Id, f.GetVertices().Select(v => v.Id).ToArray()));

        var faceColors = new Dictionary<int, Color>(mesh.FaceColors);
        var facePaletteUVs = new Dictionary<int, Vector2>(mesh.FacePaletteUVs);

        // Capture per-corner UVs grouped by face
        var halfEdgeUVs = new Dictionary<int, List<(int vertexId, Vector2 uv)>>();
        foreach (var f in mesh.Faces)
        {
            List<(int vertexId, Vector2 uv)> entries = null;
            foreach (var he in f.GetEdges())
            {
                if (mesh.HalfEdgeUVs.TryGetValue(he.Id, out var uv))
                {
                    entries ??= new List<(int vertexId, Vector2 uv)>();
                    entries.Add((he.Origin.Id, uv));
                }
            }
            if (entries != null)
                halfEdgeUVs[f.Id] = entries;
        }

        return new MeshSnapshot(vertices, faces, faceColors, facePaletteUVs, halfEdgeUVs);
    }

    public void Restore(HalfEdgeMesh mesh)
    {
        mesh.Clear();

        // Rebuild vertices
        var vertexMap = new Dictionary<int, Vertex>();
        foreach (var (id, pos) in _vertices)
        {
            var v = mesh.AddVertex(pos);
            vertexMap[id] = v;
        }

        // Build reverse map: new vertex Id → old vertex Id
        var reverseVertexMap = new Dictionary<int, int>();
        foreach (var (oldId, newVertex) in vertexMap)
            reverseVertexMap[newVertex.Id] = oldId;

        // Rebuild faces
        foreach (var (faceId, vertexIds) in _faces)
        {
            var verts = vertexIds.Select(id => vertexMap[id]).ToArray();
            if (verts.Length < 3) continue;
            var face = mesh.AddFace(verts);

            if (_faceColors.TryGetValue(faceId, out var color))
                mesh.SetFaceColor(face, color);
            if (_facePaletteUVs.TryGetValue(faceId, out var uv))
                mesh.SetFacePaletteUV(face, uv);

            // Restore per-corner UVs
            if (_halfEdgeUVs.TryGetValue(faceId, out var cornerUVEntries))
            {
                var uvLookup = new Dictionary<int, Vector2>();
                foreach (var (vertexId, cornerUV) in cornerUVEntries)
                    uvLookup[vertexId] = cornerUV;

                foreach (var he in face.GetEdges())
                {
                    if (reverseVertexMap.TryGetValue(he.Origin.Id, out var oldVertexId) &&
                        uvLookup.TryGetValue(oldVertexId, out var restoredUV))
                    {
                        mesh.HalfEdgeUVs[he.Id] = restoredUV;
                    }
                }
            }
        }
    }
}
