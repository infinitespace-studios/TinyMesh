using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class Face
{
    public int Id { get; set; }
    public HalfEdge Edge { get; set; }
    public Vector3 Normal { get; set; }

    public Face(int id)
    {
        Id = id;
    }

    public IEnumerable<Vertex> GetVertices()
    {
        if (Edge == null) yield break;
        var start = Edge;
        var current = start;
        do
        {
            yield return current.Origin;
            current = current.Next;
        } while (current != null && current != start);
    }

    public IEnumerable<HalfEdge> GetEdges()
    {
        if (Edge == null) yield break;
        var start = Edge;
        var current = start;
        do
        {
            yield return current;
            current = current.Next;
        } while (current != null && current != start);
    }

    public Vector3 ComputeNormal()
    {
        var verts = GetVertices().ToList();
        if (verts.Count < 3) return Vector3.Zero;

        var a = verts[1].Position - verts[0].Position;
        var b = verts[2].Position - verts[0].Position;
        var n = Vector3.Cross(a, b);
        if (n.LengthSquared() > 0f)
            n.Normalize();
        Normal = n;
        return n;
    }

    public Vector3 ComputeCentroid()
    {
        var sum = Vector3.Zero;
        int count = 0;
        foreach (var v in GetVertices())
        {
            sum += v.Position;
            count++;
        }
        return count > 0 ? sum / count : Vector3.Zero;
    }

    public int VertexCount
    {
        get
        {
            int count = 0;
            foreach (var _ in GetVertices()) count++;
            return count;
        }
    }

    public override string ToString() => $"Face({Id}, Verts={VertexCount})";
}
