using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class LoopCutCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly HalfEdge _startEdge;
    private readonly int _numCuts;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Loop Cut";

    public LoopCutCommand(HalfEdgeMesh mesh, HalfEdge startEdge, int numCuts = 1)
    {
        _mesh = mesh;
        _startEdge = startEdge;
        _numCuts = numCuts;
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        MeshOperations.LoopCut(_mesh, _startEdge, _numCuts);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
