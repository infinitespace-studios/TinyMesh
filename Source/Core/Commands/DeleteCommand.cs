using System.Collections.Generic;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Commands;

public class DeleteCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Face> _faces;
    private readonly List<HalfEdge> _edges;
    private readonly List<Vertex> _vertices;
    private MeshSnapshot _before;
    private MeshSnapshot _after;

    public string Description { get; }

    public DeleteCommand(HalfEdgeMesh mesh, List<Face> faces)
    {
        _mesh = mesh;
        _faces = faces;
        Description = "Delete Faces";
    }

    public DeleteCommand(HalfEdgeMesh mesh, List<HalfEdge> edges, bool isEdgeDelete)
    {
        _mesh = mesh;
        _edges = edges;
        Description = "Delete Edges";
    }

    public DeleteCommand(HalfEdgeMesh mesh, List<Vertex> vertices, int _)
    {
        _mesh = mesh;
        _vertices = vertices;
        Description = "Delete Vertices";
    }

    public void Execute()
    {
        if (_after != null)
        {
            _after.Restore(_mesh);
            return;
        }

        _before = MeshSnapshot.Capture(_mesh);

        if (_faces != null)
            MeshOperations.DeleteFaces(_mesh, _faces);
        else if (_edges != null)
            MeshOperations.DeleteEdges(_mesh, _edges);
        else if (_vertices != null)
            MeshOperations.DeleteVertices(_mesh, _vertices);

        _after = MeshSnapshot.Capture(_mesh);
    }

    public void Undo()
    {
        _before.Restore(_mesh);
    }
}
