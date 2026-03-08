using System.Collections.Generic;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class ApplyMirrorCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly int _axis;
    private readonly Matrix _worldTransform;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description => "Apply Mirror";

    public ApplyMirrorCommand(HalfEdgeMesh mesh, int axis, Matrix worldTransform)
    {
        _mesh = mesh;
        _axis = axis;
        _worldTransform = worldTransform;
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);
        MeshOperations.ApplyMirror(_mesh, _axis, _worldTransform);
        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
