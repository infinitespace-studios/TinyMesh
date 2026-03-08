using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class InsetCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Face> _faces;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Inset Faces";

    /// <summary>
    /// The result of the inset operation, available after Execute().
    /// Contains inner vertex info needed for interactive adjustment.
    /// </summary>
    public InsetResult Result { get; private set; }

    public InsetCommand(HalfEdgeMesh mesh, List<Face> faces)
    {
        _mesh = mesh;
        _faces = new List<Face>(faces);
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        Result = MeshOperations.InsetFaces(_mesh, _faces);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
