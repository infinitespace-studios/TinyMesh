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

    private MeshSnapshot(
        List<(int id, Vector3 pos)> vertices,
        List<(int faceId, int[] vertexIds)> faces,
        Dictionary<int, Color> faceColors,
        Dictionary<int, Vector2> facePaletteUVs)
    {
        _vertices = vertices;
        _faces = faces;
        _faceColors = faceColors;
        _facePaletteUVs = facePaletteUVs;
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

        return new MeshSnapshot(vertices, faces, faceColors, facePaletteUVs);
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
        }
    }
}
