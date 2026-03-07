using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class BevelCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<HalfEdge> _edges;
    private readonly float _amount;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Bevel Edges";

    public BevelCommand(HalfEdgeMesh mesh, List<HalfEdge> edges, float amount)
    {
        _mesh = mesh;
        _edges = edges;
        _amount = amount;
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        MeshOperations.BevelEdges(_mesh, _edges, _amount);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
