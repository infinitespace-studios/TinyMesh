using System.Collections.Generic;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class TransformCommand : ICommand
{
    private readonly List<(Vertex vertex, Vector3 before, Vector3 after)> _transforms;

    public string Description { get; }

    public TransformCommand(string description, List<(Vertex vertex, Vector3 before, Vector3 after)> transforms)
    {
        Description = description;
        _transforms = transforms;
    }

    public void Execute()
    {
        foreach (var (vertex, _, after) in _transforms)
            vertex.Position = after;
    }

    public void Undo()
    {
        foreach (var (vertex, before, _) in _transforms)
            vertex.Position = before;
    }
}
