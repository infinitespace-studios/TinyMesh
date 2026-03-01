namespace TinyMesh.Core.Mesh;

public class HalfEdge
{
    public int Id { get; set; }
    public Vertex Origin { get; set; }
    public HalfEdge Twin { get; set; }
    public HalfEdge Next { get; set; }
    public HalfEdge Previous { get; set; }
    public Face Face { get; set; }

    public Vertex Destination => Twin?.Origin ?? Next?.Origin;
    public bool IsBoundary => Face == null;

    public HalfEdge(int id, Vertex origin)
    {
        Id = id;
        Origin = origin;
    }

    public override string ToString() =>
        $"HalfEdge({Id}, {Origin?.Id} -> {Destination?.Id}, Face={Face?.Id})";
}
