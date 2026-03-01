using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class Vertex
{
    public int Id { get; set; }
    public Vector3 Position { get; set; }
    public HalfEdge OutgoingEdge { get; set; }

    public Vertex(int id, Vector3 position)
    {
        Id = id;
        Position = position;
    }

    public override string ToString() => $"Vertex({Id}, {Position})";
}
