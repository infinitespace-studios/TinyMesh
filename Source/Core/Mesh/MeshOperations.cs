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

/// <summary>
/// Result of an InsetFaces operation, providing references needed for interactive adjustment.
/// </summary>
public class InsetResult
{
    public List<Face> InnerFaces { get; } = new();
    public List<Face> SideFaces { get; } = new();
    public Dictionary<Vertex, InsetVertexInfo> InnerVertexInfo { get; } = new();
}

public struct InsetVertexInfo
{
    public Vector3 OriginalPosition;
    public Vector3 Centroid;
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
    /// Insets each selected face individually — creates a smaller inner face connected
    /// to the original boundary by quad side-faces. Inner vertices start at the original
    /// positions (amount 0) so the caller can interactively lerp toward the centroid.
    /// </summary>
    public static InsetResult InsetFaces(HalfEdgeMesh mesh, List<Face> faces)
    {
        var result = new InsetResult();
        if (faces.Count == 0) return result;

        // Collect geometry data before any modification
        var faceData = new List<(List<Vertex> verts, Vector3 centroid, Color color, Vector2 paletteUV)>();
        foreach (var face in faces)
        {
            var verts = face.GetVertices().ToList();
            var centroid = face.ComputeCentroid();
            var color = mesh.GetFaceColor(face);
            var paletteUV = mesh.GetFacePaletteUV(face);
            faceData.Add((verts, centroid, color, paletteUV));
        }

        // Remove original faces
        foreach (var face in faces)
            mesh.RemoveFace(face);

        // Create inset geometry for each face
        foreach (var (verts, centroid, color, paletteUV) in faceData)
        {
            int n = verts.Count;

            // Create inner vertices at original positions (amount=0)
            var innerVerts = new List<Vertex>();
            for (int i = 0; i < n; i++)
            {
                var iv = mesh.AddVertex(verts[i].Position);
                innerVerts.Add(iv);
                result.InnerVertexInfo[iv] = new InsetVertexInfo
                {
                    OriginalPosition = verts[i].Position,
                    Centroid = centroid
                };
            }

            // Create inner face (same winding as original)
            var innerFace = mesh.AddFace(innerVerts.ToArray());
            mesh.SetFaceColor(innerFace, color);
            mesh.SetFacePaletteUV(innerFace, paletteUV);
            result.InnerFaces.Add(innerFace);

            // Create side quad faces connecting outer edge to inner edge
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                // Quad: outerCurrent → outerNext → innerNext → innerCurrent
                var sideFace = mesh.AddFace(verts[i], verts[next], innerVerts[next], innerVerts[i]);
                mesh.SetFaceColor(sideFace, color);
                mesh.SetFacePaletteUV(sideFace, paletteUV);
                result.SideFaces.Add(sideFace);
            }
        }

        mesh.RecalculateNormals();
        return result;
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

    /// <summary>
    /// Bevels the given edges using an edge-split approach (like Blender).
    /// For each bevel vertex, new vertices are inserted ON the non-bevel edges
    /// emanating from it. Adjacent faces naturally become n-gons. No corner faces needed.
    /// Boundary edges (only one adjacent face) are skipped.
    /// Returns the list of newly created bevel faces.
    /// </summary>
    public static List<Face> BevelEdges(HalfEdgeMesh mesh, List<HalfEdge> edges, float amount)
    {
        var bevelFaces = new List<Face>();
        if (edges.Count == 0) return bevelFaces;

        // 1. Normalize edge set and pre-capture edge data before topology changes
        var edgeSet = new HashSet<(int, int)>();
        var edgeData = new List<(int aId, int bId, int f1Id, int f2Id)>();
        foreach (var he in edges)
        {
            if (he.Face == null || he.Twin == null || he.Twin.Face == null)
                continue;
            int a = System.Math.Min(he.Origin.Id, he.Destination.Id);
            int b = System.Math.Max(he.Origin.Id, he.Destination.Id);
            if (edgeSet.Add((a, b)))
                edgeData.Add((he.Origin.Id, he.Destination.Id, he.Face.Id, he.Twin.Face.Id));
        }
        if (edgeData.Count == 0) return bevelFaces;

        // 2. Build bevel vertex info: which vertices are endpoints, and their bevel neighbors
        var bevelVertexOthers = new Dictionary<int, HashSet<int>>();
        foreach (var (aId, bId, _, _) in edgeData)
        {
            if (!bevelVertexOthers.ContainsKey(aId)) bevelVertexOthers[aId] = new HashSet<int>();
            bevelVertexOthers[aId].Add(bId);
            if (!bevelVertexOthers.ContainsKey(bId)) bevelVertexOthers[bId] = new HashSet<int>();
            bevelVertexOthers[bId].Add(aId);
        }

        // 3. Snapshot ALL faces containing any bevel vertex
        var affectedFaceIds = new HashSet<int>();
        var faceSnapshots = new Dictionary<int, (List<Vertex> verts, Color color, Vector2 uv)>();
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            var vert = mesh.Vertices.FirstOrDefault(v => v.Id == vertId);
            if (vert == null) continue;
            foreach (var f in mesh.GetVertexFaces(vert))
            {
                if (affectedFaceIds.Add(f.Id))
                {
                    faceSnapshots[f.Id] = (
                        f.GetVertices().ToList(),
                        mesh.GetFaceColor(f),
                        mesh.GetFacePaletteUV(f)
                    );
                }
            }
        }

        // 4. Create edge-split vertices and corner vertices.
        // For each non-bevel edge from bevel vertex V to neighbor N,
        // insert a new vertex at V + amount * normalize(N - V).
        // This vertex is SHARED by the two faces on either side of that edge.
        // Use face vertex loops (not half-edge pointers) to find neighbors reliably.
        var allNeighbors = new Dictionary<int, HashSet<int>>();
        foreach (var vertId in bevelVertexOthers.Keys)
            allNeighbors[vertId] = new HashSet<int>();
        foreach (var (_, (verts, _, _)) in faceSnapshots)
        {
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                if (!allNeighbors.ContainsKey(v.Id)) continue;
                allNeighbors[v.Id].Add(verts[(i - 1 + verts.Count) % verts.Count].Id);
                allNeighbors[v.Id].Add(verts[(i + 1) % verts.Count].Id);
            }
        }

        var edgeSplitVertex = new Dictionary<(int, int), Vertex>();
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            var vert = mesh.Vertices.FirstOrDefault(v => v.Id == vertId);
            if (vert == null) continue;
            var otherEndpoints = bevelVertexOthers[vertId];

            foreach (var neighId in allNeighbors[vertId])
            {
                if (otherEndpoints.Contains(neighId)) continue;
                var neighVert = mesh.Vertices.FirstOrDefault(v => v.Id == neighId);
                if (neighVert == null) continue;

                var dir = neighVert.Position - vert.Position;
                if (dir.LengthSquared() > 1e-12f)
                    dir = Vector3.Normalize(dir);
                edgeSplitVertex[(vertId, neighId)] = mesh.AddVertex(vert.Position + dir * amount);
            }
        }

        // 4b. Create per-face corner vertices for bevel vertices where BOTH neighbors
        // within a face are bevel endpoints. This handles both "fully-surrounded"
        // vertices (all edges beveled) and "partially-surrounded" vertices (e.g., 2
        // of 3 edges at a cube corner beveled — the face between those 2 edges needs it).
        var fullySurrounded = new HashSet<int>();
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            var otherEndpoints = bevelVertexOthers[vertId];
            if (allNeighbors[vertId].All(n => otherEndpoints.Contains(n)))
                fullySurrounded.Add(vertId);
        }

        var cornerVertex = new Dictionary<(int vertId, int faceId), Vertex>();
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            var vert = mesh.Vertices.FirstOrDefault(v => v.Id == vertId);
            if (vert == null) continue;
            var otherEndpoints = bevelVertexOthers[vertId];

            foreach (var (faceId, (verts, _, _)) in faceSnapshots)
            {
                int idx = verts.FindIndex(v => v.Id == vertId);
                if (idx < 0) continue;

                var prev = verts[(idx - 1 + verts.Count) % verts.Count];
                var next = verts[(idx + 1) % verts.Count];

                // Only needed when BOTH face-neighbors are bevel endpoints
                if (!otherEndpoints.Contains(prev.Id) || !otherEndpoints.Contains(next.Id))
                    continue;

                var dir1 = prev.Position - vert.Position;
                var dir2 = next.Position - vert.Position;
                if (dir1.LengthSquared() > 1e-12f) dir1 = Vector3.Normalize(dir1);
                if (dir2.LengthSquared() > 1e-12f) dir2 = Vector3.Normalize(dir2);
                var avgDir = dir1 + dir2;
                if (avgDir.LengthSquared() > 1e-12f) avgDir = Vector3.Normalize(avgDir);

                cornerVertex[(vertId, faceId)] = mesh.AddVertex(vert.Position + avgDir * amount);
            }
        }

        // 5. Remove all affected faces
        foreach (var faceId in affectedFaceIds)
        {
            var face = mesh.Faces.FirstOrDefault(f => f.Id == faceId);
            if (face != null)
                mesh.RemoveFace(face);
        }

        // 6. Rebuild each affected face, expanding bevel vertices into edge-split vertices.
        // For each bevel vertex V in a face's vertex loop:
        //   prev→V edge: if prev is NOT a bevel neighbor, insert split vertex for (V, prev)
        //   V→next edge: if next is NOT a bevel neighbor, insert split vertex for (V, next)
        // Adjacent faces (one neighbor is bevel): V replaced by 1 vertex → same vertex count
        // Non-adjacent faces (no neighbor is bevel): V replaced by 2 vertices → becomes n-gon
        foreach (var (faceId, (verts, color, uv)) in faceSnapshots)
        {
            var newVerts = new List<Vertex>();
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                if (!bevelVertexOthers.ContainsKey(v.Id))
                {
                    newVerts.Add(v);
                    continue;
                }

                var otherEndpoints = bevelVertexOthers[v.Id];
                var prev = verts[(i - 1 + verts.Count) % verts.Count];
                var next = verts[(i + 1) % verts.Count];

                // Split on prev side (edge prev→V becomes prev→splitPrev)
                if (!otherEndpoints.Contains(prev.Id) &&
                    edgeSplitVertex.TryGetValue((v.Id, prev.Id), out var splitPrev))
                    newVerts.Add(splitPrev);

                // Split on next side (edge V→next becomes splitNext→next)
                if (!otherEndpoints.Contains(next.Id) &&
                    edgeSplitVertex.TryGetValue((v.Id, next.Id), out var splitNext))
                    newVerts.Add(splitNext);

                // Both neighbors are bevel endpoints — use per-face corner vertex
                if (otherEndpoints.Contains(prev.Id) && otherEndpoints.Contains(next.Id))
                {
                    if (cornerVertex.TryGetValue((v.Id, faceId), out var cv))
                        newVerts.Add(cv);
                }
            }
            if (newVerts.Count >= 3)
            {
                var newFace = mesh.AddFace(newVerts.ToArray());
                mesh.SetFaceColor(newFace, color);
                mesh.SetFacePaletteUV(newFace, uv);
            }
        }

        // 7. Create bevel face for each beveled edge.
        // For edge A→B in face F1: find A's single edge-split vertex in F1 (on non-bevel edge).
        // When shared vertices collapse (a1==a2 or b1==b2), create triangle instead of quad.
        foreach (var (aId, bId, f1Id, f2Id) in edgeData)
        {
            if (!faceSnapshots.TryGetValue(f1Id, out var snap1)) continue;
            if (!faceSnapshots.TryGetValue(f2Id, out var snap2)) continue;

            var a1 = FindBevelSplit(aId, bId, snap1.verts, edgeSplitVertex, cornerVertex, f1Id);
            var b1 = FindBevelSplit(bId, aId, snap1.verts, edgeSplitVertex, cornerVertex, f1Id);
            var a2 = FindBevelSplit(aId, bId, snap2.verts, edgeSplitVertex, cornerVertex, f2Id);
            var b2 = FindBevelSplit(bId, aId, snap2.verts, edgeSplitVertex, cornerVertex, f2Id);

            if (a1 == null || b1 == null || a2 == null || b2 == null) continue;

            // Deduplicate vertices (shared vertex may collapse two corners to one)
            var bevelVerts = new List<Vertex>();
            foreach (var v in new[] { a1, a2, b2, b1 })
                if (!bevelVerts.Any(bv => bv.Id == v.Id))
                    bevelVerts.Add(v);

            if (bevelVerts.Count >= 3)
            {
                var bevelFace = mesh.AddFace(bevelVerts.ToArray());
                bevelFaces.Add(bevelFace);
            }
        }

        // 7b. Create corner faces for fully-surrounded bevel vertices.
        // Each such vertex becomes a polygon connecting all per-face corner vertices.
        foreach (var vertId in fullySurrounded)
        {
            // Collect corner vertices ordered by walking around the vertex via face adjacency.
            // Use the edgeData to determine the face ordering around this vertex.
            var vertFaceIds = new List<int>();
            foreach (var (faceId, (verts, _, _)) in faceSnapshots)
            {
                if (verts.Any(v => v.Id == vertId))
                    vertFaceIds.Add(faceId);
            }
            if (vertFaceIds.Count < 3) continue;

            // Order faces by walking via shared bevel edges.
            // For each bevel edge from this vertex, find the two adjacent faces.
            var bevelNeighbors = bevelVertexOthers[vertId];
            var edgeFaces = new Dictionary<int, List<int>>(); // neighId → [f1Id, f2Id]
            foreach (var (aId, bId, f1Id, f2Id) in edgeData)
            {
                int other = -1;
                if (aId == vertId) other = bId;
                else if (bId == vertId) other = aId;
                if (other < 0) continue;
                edgeFaces[other] = new List<int> { f1Id, f2Id };
            }

            // Walk around the vertex: start with first face, find the bevel edge
            // that connects to the next face, and so on.
            var orderedFaces = new List<int>();
            var visitedFaces = new HashSet<int>();
            var currentFaceId = vertFaceIds[0];
            for (int step = 0; step < vertFaceIds.Count; step++)
            {
                orderedFaces.Add(currentFaceId);
                visitedFaces.Add(currentFaceId);

                // Find a bevel edge from this vertex whose face pair includes currentFaceId
                // and the other face hasn't been visited yet.
                bool found = false;
                foreach (var (neighId, facePair) in edgeFaces)
                {
                    if (!facePair.Contains(currentFaceId)) continue;
                    int otherFace = facePair[0] == currentFaceId ? facePair[1] : facePair[0];
                    if (visitedFaces.Contains(otherFace)) continue;
                    currentFaceId = otherFace;
                    found = true;
                    break;
                }
                if (!found) break;
            }

            // Build corner face from ordered corner vertices
            var cornerVerts = new List<Vertex>();
            foreach (var fid in orderedFaces)
            {
                if (cornerVertex.TryGetValue((vertId, fid), out var cv))
                    cornerVerts.Add(cv);
            }
            if (cornerVerts.Count >= 3)
            {
                var cFace = mesh.AddFace(cornerVerts.ToArray());
                bevelFaces.Add(cFace);
            }
        }

        // 8. Clean up orphaned original vertices
        var referencedVerts = new HashSet<int>();
        foreach (var he in mesh.HalfEdges)
            referencedVerts.Add(he.Origin.Id);
        mesh.Vertices.RemoveAll(v => !referencedVerts.Contains(v.Id));

        mesh.RecalculateNormals();
        return bevelFaces;
    }

    /// <summary>
    /// For a bevel vertex V in a face containing beveled edge V↔otherBevelId,
    /// find the edge-split vertex on V's non-bevel edge in this face.
    /// For fully-surrounded vertices, returns the per-face corner vertex.
    /// </summary>
    private static Vertex FindBevelSplit(int vId, int otherBevelId,
        List<Vertex> faceVerts, Dictionary<(int, int), Vertex> edgeSplitVertex,
        Dictionary<(int vertId, int faceId), Vertex> cornerVertex = null, int faceId = -1)
    {
        int idx = faceVerts.FindIndex(v => v.Id == vId);
        if (idx < 0) return null;
        var prev = faceVerts[(idx - 1 + faceVerts.Count) % faceVerts.Count];
        var next = faceVerts[(idx + 1) % faceVerts.Count];

        if (prev.Id == otherBevelId && edgeSplitVertex.TryGetValue((vId, next.Id), out var sv1))
            return sv1;
        if (next.Id == otherBevelId && edgeSplitVertex.TryGetValue((vId, prev.Id), out var sv2))
            return sv2;

        // Fully-surrounded vertex: use per-face corner vertex
        if (cornerVertex != null && faceId >= 0 &&
            cornerVertex.TryGetValue((vId, faceId), out var cv))
            return cv;

        // Legacy fallback for edge cases
        foreach (var kv in edgeSplitVertex)
            if (kv.Key.Item1 == vId) return kv.Value;
        return null;
    }

    /// <summary>
    /// Applies a mirror operation to the mesh across the given global axis.
    /// Transforms vertices to world space using the object transform, mirrors around
    /// the world origin, then transforms back to local space.
    /// Duplicates geometry to the other side, clips vertices crossing the plane, then welds seam vertices.
    /// </summary>
    /// <param name="mesh">The mesh to mirror</param>
    /// <param name="axis">0=X, 1=Y, 2=Z — the axis perpendicular to the mirror plane</param>
    /// <param name="worldTransform">The object's world transform matrix</param>
    /// <param name="weldThreshold">Distance threshold for welding seam vertices (default 0.001)</param>
    public static void ApplyMirror(HalfEdgeMesh mesh, int axis, Matrix worldTransform, float weldThreshold = 0.001f)
    {
        if (axis < 0 || axis > 2)
            throw new ArgumentOutOfRangeException(nameof(axis), "Axis must be 0 (X), 1 (Y), or 2 (Z).");

        // Transform all vertices to world space
        var inverseWorld = Matrix.Invert(worldTransform);
        foreach (var v in mesh.Vertices)
            v.Position = Vector3.Transform(v.Position, worldTransform);

        // Mirror around world origin
        ApplyMirrorLocal(mesh, axis, weldThreshold);

        // Transform all vertices back to local space
        foreach (var v in mesh.Vertices)
            v.Position = Vector3.Transform(v.Position, inverseWorld);
    }

    /// <summary>
    /// Applies a mirror operation in local space (around the mesh's local origin).
    /// </summary>
    public static void ApplyMirror(HalfEdgeMesh mesh, int axis, float weldThreshold = 0.001f)
    {
        ApplyMirrorLocal(mesh, axis, weldThreshold);
    }

    private static void ApplyMirrorLocal(HalfEdgeMesh mesh, int axis, float weldThreshold)
    {
        if (axis < 0 || axis > 2)
            throw new ArgumentOutOfRangeException(nameof(axis), "Axis must be 0 (X), 1 (Y), or 2 (Z).");

        float GetAxisVal(Vector3 p) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
        Vector3 SetAxisVal(Vector3 p, float val) => axis == 0
            ? new Vector3(val, p.Y, p.Z) : axis == 1
            ? new Vector3(p.X, val, p.Z) : new Vector3(p.X, p.Y, val);

        // Step 1: Classify vertices relative to the mirror plane.
        var positiveVerts = new HashSet<int>(); // val > threshold
        var seamVerts = new HashSet<int>();     // |val| <= threshold
        var negativeVerts = new HashSet<int>(); // val < -threshold

        foreach (var v in mesh.Vertices)
        {
            float val = GetAxisVal(v.Position);
            if (val < -weldThreshold)
                negativeVerts.Add(v.Id);
            else if (val > weldThreshold)
                positiveVerts.Add(v.Id);
            else
                seamVerts.Add(v.Id);
        }

        // Step 2: Classify faces and split those crossing the plane.
        var facesToRemove = new List<Face>();
        var newFacesToAdd = new List<(Vertex[] verts, Color color, Vector2 uv)>();

        foreach (var face in mesh.Faces.ToList())
        {
            var verts = face.GetVertices().ToList();
            bool hasPositive = verts.Any(v => positiveVerts.Contains(v.Id));
            bool hasNegative = verts.Any(v => negativeVerts.Contains(v.Id));
            bool hasSeam = verts.Any(v => seamVerts.Contains(v.Id));

            if (!hasPositive && !hasSeam)
            {
                // Entirely negative — delete
                facesToRemove.Add(face);
            }
            else if (hasNegative)
            {
                // Mixed face — cut at the mirror plane
                facesToRemove.Add(face);
                var color = mesh.GetFaceColor(face);
                var uv = mesh.GetFacePaletteUV(face);

                // Build new vertex ring for the positive side:
                // Walk edges; when crossing from positive→negative or vice versa,
                // insert an intersection vertex on the plane.
                var newRing = new List<Vertex>();
                int n = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    var curr = verts[i];
                    var next = verts[(i + 1) % n];
                    bool currNeg = negativeVerts.Contains(curr.Id);
                    bool nextNeg = negativeVerts.Contains(next.Id);

                    if (!currNeg)
                    {
                        newRing.Add(curr);
                    }

                    // If edge crosses the plane, insert intersection vertex
                    if (currNeg != nextNeg)
                    {
                        float valCurr = GetAxisVal(curr.Position);
                        float valNext = GetAxisVal(next.Position);
                        float t = valCurr / (valCurr - valNext);
                        var intersectPos = Vector3.Lerp(curr.Position, next.Position, t);
                        intersectPos = SetAxisVal(intersectPos, 0); // snap to plane
                        var iv = mesh.AddVertex(intersectPos);
                        seamVerts.Add(iv.Id);
                        newRing.Add(iv);
                    }
                }

                if (newRing.Count >= 3)
                    newFacesToAdd.Add((newRing.ToArray(), color, uv));
            }
            // else: entirely positive/seam — keep as-is
        }

        // Remove negative and mixed faces
        foreach (var f in facesToRemove)
            mesh.RemoveFace(f);

        // Remove orphaned negative vertices
        var negativeIdSet = new HashSet<int>(negativeVerts);
        mesh.Vertices.RemoveAll(v => negativeIdSet.Contains(v.Id));

        // Add cut faces
        foreach (var (verts, color, uv) in newFacesToAdd)
        {
            var f = mesh.AddFace(verts);
            if (f != null)
            {
                mesh.SetFaceColor(f, color);
                mesh.SetFacePaletteUV(f, uv);
            }
        }

        // Rebuild seam set after cuts (new intersection vertices were added)
        seamVerts.Clear();
        foreach (var v in mesh.Vertices)
        {
            if (MathF.Abs(GetAxisVal(v.Position)) <= weldThreshold)
                seamVerts.Add(v.Id);
        }

        // Step 3: Snapshot the clean positive-side geometry.
        var originalVertices = mesh.Vertices.ToList();
        var originalFaces = mesh.Faces.ToList();

        var faceVertexLists = new Dictionary<int, List<Vertex>>();
        foreach (var face in originalFaces)
            faceVertexLists[face.Id] = face.GetVertices().ToList();

        // Step 4: Create mirrored vertices (reuse seam vertices).
        var vertexMap = new Dictionary<int, Vertex>();
        foreach (var v in originalVertices)
        {
            if (seamVerts.Contains(v.Id))
            {
                vertexMap[v.Id] = v;
            }
            else
            {
                var pos = v.Position;
                var mirroredPos = axis == 0 ? new Vector3(-pos.X, pos.Y, pos.Z)
                    : axis == 1 ? new Vector3(pos.X, -pos.Y, pos.Z)
                    : new Vector3(pos.X, pos.Y, -pos.Z);
                vertexMap[v.Id] = mesh.AddVertex(mirroredPos);
            }
        }

        // Step 5: Create mirrored faces with reversed winding.
        foreach (var face in originalFaces)
        {
            var origVerts = faceVertexLists[face.Id];
            var mirroredVerts = origVerts.Select(v => vertexMap[v.Id]).Reverse().ToArray();

            var uniqueIds = new HashSet<int>(mirroredVerts.Select(v => v.Id));
            if (uniqueIds.Count < 3) continue;

            var newFace = mesh.AddFace(mirroredVerts);

            if (newFace != null)
            {
                if (mesh.FaceColors.TryGetValue(face.Id, out var color))
                    mesh.FaceColors[newFace.Id] = color;
                if (mesh.FacePaletteUVs.TryGetValue(face.Id, out var uv))
                    mesh.FacePaletteUVs[newFace.Id] = uv;
            }
        }

        // Step 6: Weld seam vertices.
        MergeByDistance(mesh, weldThreshold);

        mesh.RecalculateNormals();
    }
}
