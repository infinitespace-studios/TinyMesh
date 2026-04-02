using System.Collections.Generic;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class UVTransformCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly Dictionary<int, Vector2> _beforeUVs;
    private readonly Dictionary<int, Vector2> _afterUVs;

    public string Description { get; }

    public UVTransformCommand(HalfEdgeMesh mesh, Dictionary<int, Vector2> beforeUVs, string description = "UV Transform")
    {
        _mesh = mesh;
        _beforeUVs = new Dictionary<int, Vector2>(beforeUVs);
        _afterUVs = new Dictionary<int, Vector2>();
        Description = description;

        // Capture current state as "after"
        foreach (var id in _beforeUVs.Keys)
        {
            if (_mesh.HalfEdgeUVs.TryGetValue(id, out var uv))
                _afterUVs[id] = uv;
        }
    }

    public void Execute()
    {
        foreach (var (id, uv) in _afterUVs)
            _mesh.HalfEdgeUVs[id] = uv;
    }

    public void Undo()
    {
        foreach (var (id, uv) in _beforeUVs)
            _mesh.HalfEdgeUVs[id] = uv;
    }
}
