using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public enum MergeMode
{
    AtCenter,
    AtFirst,
    AtLast
}

public static class MeshOperations
{
    /// <summary>
    /// Extrudes faces by duplicating vertices along the averaged face normal,
    /// creating side quads for boundary edges, and removing original faces.
    /// </summary>
    public static List<Face> ExtrudeFaces(HalfEdgeMesh mesh, List<Face> faces)
    {
        var newTopFaces = new List<Face>();
        var faceSet = new HashSet<int>(faces.Select(f => f.Id));

        // Collect geometry data before any modification
        var faceData = new List<(List<Vertex> verts, Vector3 normal,
            List<(Vertex from, Vertex to, bool isBoundary)> edgeInfo)>();

        foreach (var face in faces)
        {
            var verts = face.GetVertices().ToList();
            var normal = face.ComputeNormal();

            var edgeInfo = new List<(Vertex from, Vertex to, bool isBoundary)>();
            foreach (var he in face.GetEdges())
            {
                var dest = he.Destination;
                if (dest == null) continue;
                bool isBoundary = he.Twin == null || he.Twin.Face == null
                    || !faceSet.Contains(he.Twin.Face.Id);
                edgeInfo.Add((he.Origin, dest, isBoundary));
            }
            faceData.Add((verts, normal, edgeInfo));
        }

        // Remove original faces
        foreach (var face in faces)
            mesh.RemoveFace(face);

        // Create new geometry for each original face
        foreach (var (verts, normal, edgeInfo) in faceData)
        {
            var offset = normal * 0.001f;

            // Create duplicated vertices offset along normal
            var vertMap = new Dictionary<int, Vertex>();
            var newVerts = new List<Vertex>();
            foreach (var v in verts)
            {
                var nv = mesh.AddVertex(v.Position + offset);
                vertMap[v.Id] = nv;
                newVerts.Add(nv);
            }

            // Create top face from duplicated vertices
            var topFace = mesh.AddFace(newVerts.ToArray());
            newTopFaces.Add(topFace);

            // Create side quad faces for boundary edges
            foreach (var (from, to, isBoundary) in edgeInfo)
            {
                if (!isBoundary) continue;
                var nFrom = vertMap[from.Id];
                var nTo = vertMap[to.Id];
                mesh.AddFace(from, to, nTo, nFrom);
            }
        }

        return newTopFaces;
    }

    /// <summary>
    /// Inserts loop cuts perpendicular to the given start edge.
    /// Walks the edge ring across adjacent faces and splits each face.
    /// </summary>
    public static List<Vertex> LoopCut(HalfEdgeMesh mesh, HalfEdge startEdge, int numCuts = 1)
    {
        var newVertices = new List<Vertex>();

        for (int cut = 0; cut < numCuts; cut++)
        {
            // Walk perpendicular edge loop collecting (face, entryEdge)
            var loopEntries = new List<(Face face, HalfEdge entryEdge)>();
            var visitedFaces = new HashSet<int>();
            var current = startEdge;

            while (current != null && current.Face != null
                && visitedFaces.Add(current.Face.Id))
            {
                var face = current.Face;
                loopEntries.Add((face, current));

                // Find opposite edge (half the vertex count away)
                int vertCount = face.VertexCount;
                var opposite = current;
                for (int i = 0; i < vertCount / 2; i++)
                    opposite = opposite.Next;

                current = opposite.Twin;
            }

            // Shared midpoint cache so adjacent faces reuse the same vertex
            var edgeMidpoints = new Dictionary<(int, int), Vertex>();

            Vertex GetOrCreateMidpoint(HalfEdge he)
            {
                var dest = he.Destination;
                if (dest == null) return null;
                int a = System.Math.Min(he.Origin.Id, dest.Id);
                int b = System.Math.Max(he.Origin.Id, dest.Id);
                if (!edgeMidpoints.TryGetValue((a, b), out var mid))
                {
                    mid = mesh.AddVertex((he.Origin.Position + dest.Position) * 0.5f);
                    edgeMidpoints[(a, b)] = mid;
                    newVertices.Add(mid);
                }
                return mid;
            }

            // Split each face along the entry edge → opposite edge
            foreach (var (face, entryEdge) in loopEntries)
            {
                var edges = face.GetEdges().ToList();
                var verts = face.GetVertices().ToList();
                int n = verts.Count;

                int entryIdx = edges.IndexOf(entryEdge);
                int exitIdx = (entryIdx + n / 2) % n;

                var entryMid = GetOrCreateMidpoint(edges[entryIdx]);
                var exitMid = GetOrCreateMidpoint(edges[exitIdx]);
                if (entryMid == null || exitMid == null) continue;

                // Face 1: entryMid → verts[entryIdx+1..exitIdx] → exitMid
                var face1Verts = new List<Vertex> { entryMid };
                for (int i = (entryIdx + 1) % n; i != (exitIdx + 1) % n; i = (i + 1) % n)
                    face1Verts.Add(verts[i]);
                face1Verts.Add(exitMid);

                // Face 2: exitMid → verts[exitIdx+1..entryIdx] → entryMid
                var face2Verts = new List<Vertex> { exitMid };
                for (int i = (exitIdx + 1) % n; i != (entryIdx + 1) % n; i = (i + 1) % n)
                    face2Verts.Add(verts[i]);
                face2Verts.Add(entryMid);

                mesh.RemoveFace(face);

                if (face1Verts.Count >= 3)
                    mesh.AddFace(face1Verts.ToArray());
                if (face2Verts.Count >= 3)
                    mesh.AddFace(face2Verts.ToArray());
            }
        }

        return newVertices;
    }

    /// <summary>
    /// Subdivides each face into N triangles by inserting a centroid vertex
    /// and connecting it to each edge of the original face.
    /// </summary>
    public static List<Face> Subdivide(HalfEdgeMesh mesh, List<Face> faces)
    {
        var newFaces = new List<Face>();

        // Snapshot data before modification
        var faceData = faces.Select(f => (
            verts: f.GetVertices().ToList(),
            centroid: f.ComputeCentroid(),
            face: f
        )).ToList();

        foreach (var (verts, centroid, face) in faceData)
        {
            var centerVert = mesh.AddVertex(centroid);
            mesh.RemoveFace(face);

            for (int i = 0; i < verts.Count; i++)
            {
                var v0 = verts[i];
                var v1 = verts[(i + 1) % verts.Count];
                var tri = mesh.AddFace(v0, v1, centerVert);
                newFaces.Add(tri);
            }
        }

        return newFaces;
    }

    /// <summary>Removes the specified faces from the mesh.</summary>
    public static void DeleteFaces(HalfEdgeMesh mesh, List<Face> faces)
    {
        foreach (var face in faces.ToList())
            mesh.RemoveFace(face);
    }

    /// <summary>
    /// Removes faces on both sides of each edge, then cleans up isolated vertices.
    /// </summary>
    public static void DeleteEdges(HalfEdgeMesh mesh, List<HalfEdge> edges)
    {
        var facesToRemove = new HashSet<Face>();
        foreach (var he in edges)
        {
            if (he.Face != null)
                facesToRemove.Add(he.Face);
            if (he.Twin?.Face != null)
                facesToRemove.Add(he.Twin.Face);
        }

        foreach (var face in facesToRemove)
            mesh.RemoveFace(face);

        // Clean up vertices with no remaining half-edges (single-pass removal)
        var referenced = new HashSet<int>();
        foreach (var he in mesh.HalfEdges)
            referenced.Add(he.Origin.Id);

        mesh.Vertices.RemoveAll(v => !referenced.Contains(v.Id));
    }

    /// <summary>Removes vertices and all their connected faces.</summary>
    public static void DeleteVertices(HalfEdgeMesh mesh, List<Vertex> vertices)
    {
        foreach (var v in vertices.ToList())
            mesh.RemoveVertex(v);
    }

    /// <summary>
    /// Dissolves faces by removing them and merging the region into a single
    /// face formed from the outer boundary of the selection.
    /// </summary>
    public static void DissolveFaces(HalfEdgeMesh mesh, List<Face> faces)
    {
        if (faces.Count == 0) return;

        var faceSet = new HashSet<int>(faces.Select(f => f.Id));

        // Find a boundary half-edge to start the walk
        HalfEdge boundaryStart = null;
        foreach (var face in faces)
        {
            foreach (var he in face.GetEdges())
            {
                if (he.Twin == null || he.Twin.Face == null
                    || !faceSet.Contains(he.Twin.Face.Id))
                {
                    boundaryStart = he;
                    break;
                }
            }
            if (boundaryStart != null) break;
        }

        // Walk the outer boundary in winding order
        var orderedBoundary = new List<Vertex>();
        if (boundaryStart != null)
        {
            var current = boundaryStart;
            var visited = new HashSet<int>();
            do
            {
                orderedBoundary.Add(current.Origin);
                visited.Add(current.Id);

                // Advance: follow Next, skipping internal edges by crossing twins
                var next = current.Next;
                while (next != null && next != boundaryStart && !visited.Contains(next.Id))
                {
                    bool isInternal = next.Twin != null && next.Twin.Face != null
                        && faceSet.Contains(next.Twin.Face.Id);
                    if (!isInternal) break;
                    next = next.Twin.Next;
                }
                current = next;
            }
            while (current != null && current != boundaryStart
                && orderedBoundary.Count < mesh.Vertices.Count);
        }

        // Remove all selected faces
        foreach (var face in faces.ToList())
            mesh.RemoveFace(face);

        // Re-create merged face from boundary
        if (orderedBoundary.Count >= 3)
            mesh.AddFace(orderedBoundary.ToArray());
    }

    /// <summary>
    /// Dissolves edges by merging the two adjacent faces into one combined face.
    /// </summary>
    public static void DissolveEdges(HalfEdgeMesh mesh, List<HalfEdge> edges)
    {
        foreach (var he in edges.ToList())
        {
            var face1 = he.Face;
            var face2 = he.Twin?.Face;

            if (face1 == null && face2 == null) continue;

            if (face1 != null && face2 != null)
            {
                // Collect merged boundary: walk face1 skipping shared edge,
                // then walk face2 skipping shared twin edge
                var mergedVerts = new List<Vertex>();
                var seen = new HashSet<int>();

                var cur = he.Next;
                while (cur != null && cur != he)
                {
                    if (seen.Add(cur.Origin.Id))
                        mergedVerts.Add(cur.Origin);
                    cur = cur.Next;
                }

                if (he.Twin != null)
                {
                    cur = he.Twin.Next;
                    while (cur != null && cur != he.Twin)
                    {
                        if (seen.Add(cur.Origin.Id))
                            mergedVerts.Add(cur.Origin);
                        cur = cur.Next;
                    }
                }

                mesh.RemoveFace(face1);
                if (mesh.Faces.Contains(face2))
                    mesh.RemoveFace(face2);

                if (mergedVerts.Count >= 3)
                    mesh.AddFace(mergedVerts.ToArray());
            }
            else
            {
                var face = face1 ?? face2;
                if (face != null)
                    mesh.RemoveFace(face);
            }
        }
    }

    /// <summary>
    /// Merges all listed vertices into a single vertex at the position
    /// determined by the given merge mode.
    /// </summary>
    public static void MergeVertices(HalfEdgeMesh mesh, List<Vertex> vertices, MergeMode mode)
    {
        if (vertices.Count < 2) return;

        Vector3 targetPos = mode switch
        {
            MergeMode.AtCenter => vertices.Aggregate(Vector3.Zero,
                (sum, v) => sum + v.Position) / vertices.Count,
            MergeMode.AtFirst => vertices[0].Position,
            MergeMode.AtLast => vertices[^1].Position,
            _ => vertices[0].Position
        };

        var keep = vertices[0];
        keep.Position = targetPos;

        for (int i = 1; i < vertices.Count; i++)
        {
            var remove = vertices[i];

            // Snapshot connected faces, remapping the removed vertex to keep
            var connected = mesh.GetVertexFaces(remove).ToList();
            var rebuilt = connected.Select(f =>
                f.GetVertices().Select(v => v == remove ? keep : v).ToList()
            ).ToList();

            foreach (var f in connected)
                mesh.RemoveFace(f);

            foreach (var verts in rebuilt)
            {
                // Deduplicate (keep may appear twice after merge)
                var unique = new List<Vertex>();
                var seen = new HashSet<int>();
                foreach (var v in verts)
                {
                    if (seen.Add(v.Id))
                        unique.Add(v);
                }
                if (unique.Count >= 3)
                    mesh.AddFace(unique.ToArray());
            }

            mesh.Vertices.Remove(remove);
        }
    }

    /// <summary>
    /// Finds vertex pairs closer than the given threshold and merges them.
    /// Returns the number of vertices removed.
    /// </summary>
    public static int MergeByDistance(HalfEdgeMesh mesh, float threshold)
    {
        int removed = 0;
        float thresholdSq = threshold * threshold;
        var merged = new HashSet<int>();

        // Spatial hash grid: cell size = threshold for O(V) average lookup
        float cellSize = threshold > 0 ? threshold : 1f;
        float invCell = 1f / cellSize;
        var grid = new Dictionary<(int, int, int), List<Vertex>>();

        var verts = mesh.Vertices.ToList();
        foreach (var v in verts)
        {
            var key = ((int)MathF.Floor(v.Position.X * invCell),
                        (int)MathF.Floor(v.Position.Y * invCell),
                        (int)MathF.Floor(v.Position.Z * invCell));
            if (!grid.TryGetValue(key, out var bucket))
            {
                bucket = new List<Vertex>();
                grid[key] = bucket;
            }
            bucket.Add(v);
        }

        foreach (var v in verts)
        {
            if (merged.Contains(v.Id)) continue;

            var group = new List<Vertex> { v };
            var cx = (int)MathF.Floor(v.Position.X * invCell);
            var cy = (int)MathF.Floor(v.Position.Y * invCell);
            var cz = (int)MathF.Floor(v.Position.Z * invCell);

            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue((cx + dx, cy + dy, cz + dz), out var bucket))
                    continue;
                foreach (var other in bucket)
                {
                    if (other.Id <= v.Id || merged.Contains(other.Id)) continue;
                    if ((v.Position - other.Position).LengthSquared() < thresholdSq)
                    {
                        group.Add(other);
                        merged.Add(other.Id);
                    }
                }
            }

            if (group.Count > 1)
            {
                MergeVertices(mesh, group, MergeMode.AtCenter);
                removed += group.Count - 1;
            }
        }

        return removed;
    }

    /// <summary>
    /// Reverses the winding order of the specified faces and recalculates their normals.
    /// </summary>
    public static void FlipNormals(HalfEdgeMesh mesh, List<Face> faces)
    {
        foreach (var face in faces.ToList())
        {
            var verts = face.GetVertices().ToList();
            if (verts.Count < 3) continue;

            // Preserve visual attributes
            var color = mesh.GetFaceColor(face);
            var uv = mesh.GetFacePaletteUV(face);

            mesh.RemoveFace(face);

            verts.Reverse();
            var newFace = mesh.AddFace(verts.ToArray());
            mesh.SetFaceColor(newFace, color);
            mesh.SetFacePaletteUV(newFace, uv);
        }
    }

    /// <summary>Recalculates all face normals in the mesh.</summary>
    public static void RecalculateNormals(HalfEdgeMesh mesh)
    {
        mesh.RecalculateNormals();
    }

    /// <summary>
    /// Deep-copies selected faces as disconnected geometry within the same mesh.
    /// New vertices are created at the same positions as the originals.
    /// </summary>
    public static (List<Vertex> newVerts, List<Face> newFaces) DuplicateFaces(
        HalfEdgeMesh mesh, List<Face> faces)
    {
        var newVerts = new List<Vertex>();
        var newFaces = new List<Face>();
        var vertMap = new Dictionary<int, Vertex>();

        foreach (var face in faces)
        {
            var origVerts = face.GetVertices().ToList();

            foreach (var v in origVerts)
            {
                if (!vertMap.ContainsKey(v.Id))
                {
                    var nv = mesh.AddVertex(v.Position);
                    vertMap[v.Id] = nv;
                    newVerts.Add(nv);
                }
            }

            var faceVerts = origVerts.Select(v => vertMap[v.Id]).ToArray();
            var newFace = mesh.AddFace(faceVerts);
            newFaces.Add(newFace);
        }

        return (newVerts, newFaces);
    }

    /// <summary>
    /// Slides selected vertices along adjacent edges by a factor (-1 to 1).
    /// Each vertex moves toward the neighbor whose direction best aligns
    /// (or anti-aligns) with the given slide direction.
    /// </summary>
    public static void EdgeSlide(HalfEdgeMesh mesh, List<Vertex> vertices, float factor, Vector3 slideDirection)
    {
        if (MathF.Abs(factor) < 1e-6f) return;

        var selectedIds = new HashSet<int>(vertices.Select(v => v.Id));

        foreach (var vertex in vertices)
        {
            // Find connected neighbors via outgoing half-edges
            var edge = vertex.OutgoingEdge;
            if (edge == null) continue;

            Vertex bestNeighbor = null;
            float bestDot = float.MinValue;

            var current = edge;
            do
            {
                var dest = current.Destination;
                if (dest != null && !selectedIds.Contains(dest.Id))
                {
                    var dir = Vector3.Normalize(dest.Position - vertex.Position);
                    float dot = factor > 0
                        ? Vector3.Dot(dir, slideDirection)
                        : -Vector3.Dot(dir, slideDirection);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        bestNeighbor = dest;
                    }
                }
                current = current.Twin?.Next;
            } while (current != null && current != edge);

            if (bestNeighbor != null)
            {
                var toNeighbor = bestNeighbor.Position - vertex.Position;
                vertex.Position += toNeighbor * MathF.Abs(factor);
            }
        }
    }
}
