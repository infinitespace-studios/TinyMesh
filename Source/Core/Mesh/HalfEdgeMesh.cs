using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class HalfEdgeMesh
{
    public List<Vertex> Vertices { get; } = new();
    public List<HalfEdge> HalfEdges { get; } = new();
    public List<Face> Faces { get; } = new();

    private int _nextVertexId;
    private int _nextHalfEdgeId;
    private int _nextFaceId;

    // Maps (originVertexId, destVertexId) -> HalfEdge for efficient twin lookup
    private readonly Dictionary<(int, int), HalfEdge> _edgeLookup = new();

    // O(1) half-edge lookup by ID
    private readonly Dictionary<int, HalfEdge> _halfEdgeById = new();

    // Cached axis-aligned bounding box
    private Vector3 _boundsMin;
    private Vector3 _boundsMax;
    private bool _boundsDirty = true;

    // Per-face color and palette UV storage
    public Dictionary<int, Color> FaceColors { get; } = new();
    public Dictionary<int, Vector2> FacePaletteUVs { get; } = new();
    public Dictionary<int, BoneWeight> VertexWeights { get; } = new();

    // Per-face-corner UVs: halfEdgeId → UV coordinate
    public Dictionary<int, Vector2> HalfEdgeUVs { get; } = new();

    public bool HasPerVertexUVs => HalfEdgeUVs.Count > 0;

    private static readonly Color DefaultFaceColor = new(0.42f, 0.45f, 0.50f); // Theme.MeshFaceDefault

    public Color GetFaceColor(Face f)
    {
        return FaceColors.TryGetValue(f.Id, out var color) ? color : DefaultFaceColor;
    }

    public void SetFaceColor(Face f, Color color)
    {
        FaceColors[f.Id] = color;
    }

    public void SetFacePaletteUV(Face f, Vector2 uv)
    {
        FacePaletteUVs[f.Id] = uv;
    }

    // Default UV pointing to palette cell (7,0) = medium gray
    private static readonly Vector2 DefaultPaletteUV = new(0.46875f, 0.03125f);

    public Vector2 GetFacePaletteUV(Face f)
    {
        return FacePaletteUVs.TryGetValue(f.Id, out var uv) ? uv : DefaultPaletteUV;
    }

    /// <summary>
    /// Get UV for a face corner (half-edge origin vertex for that face).
    /// Falls back to face palette UV if no per-corner UV is set.
    /// </summary>
    public Vector2 GetCornerUV(HalfEdge he)
    {
        if (HalfEdgeUVs.TryGetValue(he.Id, out var uv))
            return uv;
        if (he.Face != null)
            return GetFacePaletteUV(he.Face);
        return DefaultPaletteUV;
    }

    public void SetCornerUV(HalfEdge he, Vector2 uv)
    {
        HalfEdgeUVs[he.Id] = uv;
    }

    /// <summary>
    /// Get all corner UVs for a face in winding order.
    /// </summary>
    public List<Vector2> GetFaceCornerUVs(Face f)
    {
        var uvs = new List<Vector2>();
        foreach (var he in f.GetEdges())
            uvs.Add(GetCornerUV(he));
        return uvs;
    }

    /// <summary>
    /// Set all corner UVs for a face. List count must match face vertex count.
    /// </summary>
    public void SetFaceCornerUVs(Face f, List<Vector2> uvs)
    {
        var edges = f.GetEdges().ToList();
        for (int i = 0; i < edges.Count && i < uvs.Count; i++)
            HalfEdgeUVs[edges[i].Id] = uvs[i];
    }

    public Vertex AddVertex(Vector3 position)
    {
        var v = new Vertex(_nextVertexId++, position);
        Vertices.Add(v);
        _boundsDirty = true;
        return v;
    }

    public Face AddFace(params Vertex[] vertices)
    {
        if (vertices.Length < 3)
            throw new System.ArgumentException("A face requires at least 3 vertices.");

        var face = new Face(_nextFaceId++);
        int n = vertices.Length;
        var edges = new HalfEdge[n];

        // 1. Create N half-edges
        for (int i = 0; i < n; i++)
        {
            var he = new HalfEdge(_nextHalfEdgeId++, vertices[i]);
            he.Face = face;
            edges[i] = he;
            HalfEdges.Add(he);
            _halfEdgeById[he.Id] = he;
        }

        // 2. Link Next/Previous in a cycle
        for (int i = 0; i < n; i++)
        {
            edges[i].Next = edges[(i + 1) % n];
            edges[i].Previous = edges[(i - 1 + n) % n];
        }

        // 3. Set Face edge reference
        face.Edge = edges[0];

        // 4. Find and link Twin edges
        for (int i = 0; i < n; i++)
        {
            var he = edges[i];
            int origId = vertices[i].Id;
            int destId = vertices[(i + 1) % n].Id;

            // Register this half-edge in the lookup
            _edgeLookup[(origId, destId)] = he;

            // Check if the opposite direction already exists
            if (_edgeLookup.TryGetValue((destId, origId), out var twin))
            {
                he.Twin = twin;
                twin.Twin = he;
            }
        }

        // 5. Set OutgoingEdge on vertices if not already set
        for (int i = 0; i < n; i++)
        {
            if (vertices[i].OutgoingEdge == null)
                vertices[i].OutgoingEdge = edges[i];
        }

        // Compute face normal
        face.ComputeNormal();

        Faces.Add(face);
        _boundsDirty = true;
        return face;
    }

    public void RemoveVertex(Vertex v)
    {
        // Remove all faces connected to this vertex
        var connectedFaces = GetVertexFaces(v).ToList();
        foreach (var f in connectedFaces)
            RemoveFace(f);

        Vertices.Remove(v);
    }

    public void RemoveFace(Face f)
    {
        foreach (var he in f.GetEdges().ToList())
        {
            int origId = he.Origin.Id;
            int destId = he.Destination?.Id ?? -1;

            // Remove from lookup
            _edgeLookup.Remove((origId, destId));

            // Unlink twin
            if (he.Twin != null)
            {
                he.Twin.Twin = null;
                // Twin becomes a boundary edge
            }

            // If the vertex's outgoing edge was this one, try to reassign
            if (he.Origin.OutgoingEdge == he)
            {
                // Find another outgoing half-edge from the same vertex
                var alt = HalfEdges.FirstOrDefault(
                    e => e != he && e.Origin == he.Origin && e.Face != null && e.Face != f);
                he.Origin.OutgoingEdge = alt;
            }

            HalfEdges.Remove(he);
            _halfEdgeById.Remove(he.Id);
        }

        Faces.Remove(f);
        FaceColors.Remove(f.Id);
        FacePaletteUVs.Remove(f.Id);
        _boundsDirty = true;
    }

    public IEnumerable<Vertex> GetVertexNeighbors(Vertex v)
    {
        var visited = new HashSet<int>();
        foreach (var he in HalfEdges)
        {
            if (he.Origin == v && he.Destination != null && visited.Add(he.Destination.Id))
                yield return he.Destination;
            else if (he.Destination == v && visited.Add(he.Origin.Id))
                yield return he.Origin;
        }
    }

    public IEnumerable<Face> GetVertexFaces(Vertex v)
    {
        var visited = new HashSet<int>();
        foreach (var he in HalfEdges)
        {
            if (he.Origin == v && he.Face != null && visited.Add(he.Face.Id))
                yield return he.Face;
        }
    }

    public IEnumerable<Face> GetAdjacentFaces(Face f)
    {
        var visited = new HashSet<int>();
        foreach (var he in f.GetEdges())
        {
            if (he.Twin?.Face != null && visited.Add(he.Twin.Face.Id))
                yield return he.Twin.Face;
        }
    }

    public IEnumerable<HalfEdge> GetBoundaryEdges()
    {
        foreach (var he in HalfEdges)
        {
            if (he.IsBoundary)
                yield return he;
        }
    }

    public HalfEdge FindEdge(Vertex from, Vertex to)
    {
        _edgeLookup.TryGetValue((from.Id, to.Id), out var he);
        return he;
    }

    public IEnumerable<HalfEdge> GetEdgeLoop(HalfEdge start)
    {
        if (start == null) yield break;
        var current = start;
        do
        {
            yield return current;
            current = current.Next;
        } while (current != null && current != start);
    }

    public bool IsManifold()
    {
        // Each edge pair should have exactly 0 or 2 half-edges (i.e., each half-edge
        // either has a twin or is a boundary, and no edge has more than 2 faces).
        var edgeCounts = new Dictionary<(int, int), int>();
        foreach (var he in HalfEdges)
        {
            if (he.Destination == null) continue;
            int a = System.Math.Min(he.Origin.Id, he.Destination.Id);
            int b = System.Math.Max(he.Origin.Id, he.Destination.Id);
            edgeCounts.TryGetValue((a, b), out int count);
            edgeCounts[(a, b)] = count + 1;
        }

        foreach (var count in edgeCounts.Values)
        {
            if (count != 1 && count != 2)
                return false;
        }
        return true;
    }

    public void RecalculateNormals()
    {
        foreach (var f in Faces)
            f.ComputeNormal();
    }

    public void RecalculateNormalsForFaces(IEnumerable<Face> faces)
    {
        foreach (var f in faces)
            f.ComputeNormal();
    }

    public int EdgeCount
    {
        get
        {
            int paired = 0;
            int boundary = 0;
            foreach (var he in HalfEdges)
            {
                if (he.Twin != null)
                    paired++;
                else
                    boundary++;
            }
            return paired / 2 + boundary;
        }
    }

    /// <summary>O(1) half-edge lookup by ID.</summary>
    public HalfEdge GetHalfEdgeById(int id)
    {
        _halfEdgeById.TryGetValue(id, out var he);
        return he;
    }

    /// <summary>Returns the cached axis-aligned bounding box of all vertex positions (local space).</summary>
    public (Vector3 Min, Vector3 Max) GetBoundingBox()
    {
        if (_boundsDirty)
        {
            RecomputeBounds();
            _boundsDirty = false;
        }
        return (_boundsMin, _boundsMax);
    }

    /// <summary>Mark bounding box as stale (call after moving vertex positions externally).</summary>
    public void InvalidateBounds() => _boundsDirty = true;

    private void RecomputeBounds()
    {
        if (Vertices.Count == 0)
        {
            _boundsMin = Vector3.Zero;
            _boundsMax = Vector3.Zero;
            return;
        }
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in Vertices)
        {
            var p = v.Position;
            if (p.X < min.X) min.X = p.X;
            if (p.Y < min.Y) min.Y = p.Y;
            if (p.Z < min.Z) min.Z = p.Z;
            if (p.X > max.X) max.X = p.X;
            if (p.Y > max.Y) max.Y = p.Y;
            if (p.Z > max.Z) max.Z = p.Z;
        }
        _boundsMin = min;
        _boundsMax = max;
    }

    public void Clear()
    {
        Vertices.Clear();
        HalfEdges.Clear();
        Faces.Clear();
        _edgeLookup.Clear();
        _halfEdgeById.Clear();
        FaceColors.Clear();
        FacePaletteUVs.Clear();
        HalfEdgeUVs.Clear();
        _nextVertexId = 0;
        _nextHalfEdgeId = 0;
        _nextFaceId = 0;
        _boundsDirty = true;
    }
}
