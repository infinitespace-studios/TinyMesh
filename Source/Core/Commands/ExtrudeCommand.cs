using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class ExtrudeCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Face> _faces;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Extrude Faces";

    public ExtrudeCommand(HalfEdgeMesh mesh, List<Face> faces)
    {
        _mesh = mesh;
        _faces = faces;
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        MeshOperations.ExtrudeFaces(_mesh, _faces);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
