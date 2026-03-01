using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class MergeCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Vertex> _vertices;
    private readonly MergeMode _mode;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Merge Vertices";

    public MergeCommand(HalfEdgeMesh mesh, List<Vertex> vertices, MergeMode mode)
    {
        _mesh = mesh;
        _vertices = vertices;
        _mode = mode;
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        MeshOperations.MergeVertices(_mesh, _vertices, _mode);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
