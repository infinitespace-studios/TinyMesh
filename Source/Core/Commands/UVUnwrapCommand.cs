using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Texturing;

namespace TinyMesh.Core.Commands;

public class UVUnwrapCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Face> _faces;
    private readonly string _method;
    private readonly ProjectionAxis _axis;
    private Dictionary<int, Vector2> _beforeUVs;
    private Dictionary<int, Vector2> _afterUVs;

    public string Description => $"UV Unwrap ({_method})";

    public UVUnwrapCommand(HalfEdgeMesh mesh, List<Face> faces, string method, ProjectionAxis axis = ProjectionAxis.Y)
    {
        _mesh = mesh;
        _faces = faces;
        _method = method;
        _axis = axis;
    }

    public void Execute()
    {
        if (_afterUVs != null)
        {
            RestoreUVs(_afterUVs);
            return;
        }

        _beforeUVs = CaptureUVs();

        switch (_method.ToLower())
        {
            case "planar": UVUnwrapper.PlanarProject(_mesh, _faces, _axis); break;
            case "box": UVUnwrapper.BoxProject(_mesh, _faces); break;
            case "cylindrical": UVUnwrapper.CylindricalProject(_mesh, _faces); break;
            case "spherical": UVUnwrapper.SphericalProject(_mesh, _faces); break;
            case "reset": UVUnwrapper.PerFaceReset(_mesh, _faces); break;
        }

        _afterUVs = CaptureUVs();
    }

    public void Undo()
    {
        RestoreUVs(_beforeUVs);
    }

    private Dictionary<int, Vector2> CaptureUVs()
    {
        var snapshot = new Dictionary<int, Vector2>();
        foreach (var face in _faces)
            foreach (var he in face.GetEdges())
                if (_mesh.HalfEdgeUVs.TryGetValue(he.Id, out var uv))
                    snapshot[he.Id] = uv;
        return snapshot;
    }

    private void RestoreUVs(Dictionary<int, Vector2> uvs)
    {
        foreach (var face in _faces)
            foreach (var he in face.GetEdges())
                _mesh.HalfEdgeUVs.Remove(he.Id);

        foreach (var (id, uv) in uvs)
            _mesh.HalfEdgeUVs[id] = uv;
    }
}
