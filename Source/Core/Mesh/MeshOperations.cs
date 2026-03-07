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

    /// <summary>
    /// Bevels the given edges by replacing each edge with a new face (chamfer strip).
    /// Adjacent faces are rebuilt with split vertices pushed inward by <paramref name="amount"/>.
    /// Boundary edges (only one adjacent face) are skipped.
    /// Returns the list of newly created bevel faces.
    /// </summary>
    public static List<Face> BevelEdges(HalfEdgeMesh mesh, List<HalfEdge> edges, float amount)
    {
        var bevelFaces = new List<Face>();
        if (edges.Count == 0) return bevelFaces;

        // Normalize edge set: store as unordered pairs (minId, maxId) and pick canonical half-edge
        var edgeSet = new HashSet<(int, int)>();
        var canonicalEdges = new List<HalfEdge>();
        // Pre-capture edge data (vertex + face IDs) before any topology changes
        var edgeData = new List<(int aId, int bId, int f1Id, int f2Id)>();
        foreach (var he in edges)
        {
            if (he.Face == null || he.Twin == null || he.Twin.Face == null)
                continue; // skip boundary edges
            int a = System.Math.Min(he.Origin.Id, he.Destination.Id);
            int b = System.Math.Max(he.Origin.Id, he.Destination.Id);
            if (edgeSet.Add((a, b)))
            {
                canonicalEdges.Add(he);
                edgeData.Add((he.Origin.Id, he.Destination.Id, he.Face.Id, he.Twin.Face.Id));
            }
        }
        if (canonicalEdges.Count == 0) return bevelFaces;

        // For each vertex touched by a beveled edge, track which beveled edges meet there
        // vertexBevelEdges[vertexId] = list of (edgeKey, otherVertexId)
        var vertexBevelEdges = new Dictionary<int, List<(int, int)>>();
        foreach (var he in canonicalEdges)
        {
            int aId = he.Origin.Id;
            int bId = he.Destination.Id;
            if (!vertexBevelEdges.ContainsKey(aId))
                vertexBevelEdges[aId] = new List<(int, int)>();
            vertexBevelEdges[aId].Add((aId, bId));
            if (!vertexBevelEdges.ContainsKey(bId))
                vertexBevelEdges[bId] = new List<(int, int)>();
            vertexBevelEdges[bId].Add((aId, bId));
        }

        // Snapshot all affected faces: not just faces adjacent to beveled edges,
        // but ALL faces containing any bevel vertex. This ensures split vertices
        // replace the original vertex in every face, creating a clean closed mesh.
        var affectedFaceIds = new HashSet<int>();
        var faceSnapshots = new Dictionary<int, (List<Vertex> verts, Color color, Vector2 uv)>();

        void SnapshotFace(Face f)
        {
            if (f != null && affectedFaceIds.Add(f.Id))
            {
                faceSnapshots[f.Id] = (
                    f.GetVertices().ToList(),
                    mesh.GetFaceColor(f),
                    mesh.GetFacePaletteUV(f)
                );
            }
        }

        // Include directly adjacent faces
        foreach (var he in canonicalEdges)
        {
            SnapshotFace(he.Face);
            SnapshotFace(he.Twin.Face);
        }

        // Build set of bevel vertex IDs that are endpoints of beveled edges
        var bevelVertexOthers = new Dictionary<int, HashSet<int>>(); // vertexId → set of other endpoint IDs
        foreach (var he in canonicalEdges)
        {
            int aId = he.Origin.Id;
            int bId = he.Destination.Id;
            if (!bevelVertexOthers.ContainsKey(aId)) bevelVertexOthers[aId] = new HashSet<int>();
            bevelVertexOthers[aId].Add(bId);
            if (!bevelVertexOthers.ContainsKey(bId)) bevelVertexOthers[bId] = new HashSet<int>();
            bevelVertexOthers[bId].Add(aId);
        }

        // Expand to ALL faces containing any bevel vertex
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            var vert = mesh.Vertices.FirstOrDefault(v => v.Id == vertId);
            if (vert == null) continue;
            foreach (var f in mesh.GetVertexFaces(vert))
                SnapshotFace(f);
        }

        // For each (originalVertex, face) pair, compute the replacement vertex.
        // splitVertexMap[(vertexId, faceId)] → new Vertex
        // If a vertex is NOT touched by any bevel edge, it stays as-is.
        // If touched, it gets a new split vertex per face, offset along the non-beveled
        // edge of that face (sliding away from the beveled edge).
        var splitVertexMap = new Dictionary<(int, int), Vertex>();

        foreach (var (faceId, (verts, _, _)) in faceSnapshots)
        {
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                if (!bevelVertexOthers.ContainsKey(v.Id))
                    continue; // not a bevel vertex — stays as original

                var otherEndpoints = bevelVertexOthers[v.Id];

                // Find the non-beveled neighbor in this face.
                // In the face vertex loop, v has two neighbors: prev and next.
                // One (or more) may be the other endpoint of a beveled edge — skip those.
                // Slide toward the non-beveled neighbors.
                var prev = verts[(i - 1 + verts.Count) % verts.Count];
                var next = verts[(i + 1) % verts.Count];

                var offsetDir = Vector3.Zero;
                int slideCount = 0;
                if (!otherEndpoints.Contains(prev.Id))
                {
                    offsetDir += Vector3.Normalize(prev.Position - v.Position);
                    slideCount++;
                }
                if (!otherEndpoints.Contains(next.Id))
                {
                    offsetDir += Vector3.Normalize(next.Position - v.Position);
                    slideCount++;
                }

                if (slideCount > 0 && offsetDir.LengthSquared() > 1e-12f)
                {
                    offsetDir = Vector3.Normalize(offsetDir);
                    var newPos = v.Position + offsetDir * amount;
                    var newVert = mesh.AddVertex(newPos);
                    splitVertexMap[(v.Id, faceId)] = newVert;
                }
                else
                {
                    // All neighbors are bevel endpoints — degenerate, duplicate in place
                    var newVert = mesh.AddVertex(v.Position);
                    splitVertexMap[(v.Id, faceId)] = newVert;
                }
            }
        }

        // Remove all affected faces
        foreach (var faceId in affectedFaceIds)
        {
            var face = mesh.Faces.FirstOrDefault(f => f.Id == faceId);
            if (face != null)
                mesh.RemoveFace(face);
        }

        // Rebuild each affected face with split vertices substituted
        foreach (var (faceId, (verts, color, uv)) in faceSnapshots)
        {
            var newVerts = new List<Vertex>();
            foreach (var v in verts)
            {
                if (splitVertexMap.TryGetValue((v.Id, faceId), out var sv))
                    newVerts.Add(sv);
                else
                    newVerts.Add(v); // untouched vertex
            }
            if (newVerts.Count >= 3)
            {
                var newFace = mesh.AddFace(newVerts.ToArray());
                mesh.SetFaceColor(newFace, color);
                mesh.SetFacePaletteUV(newFace, uv);
            }
        }

        // Create bevel face for each beveled edge using pre-captured edge data
        // (canonicalEdges half-edge objects are stale after face removal)
        foreach (var (aId, bId, f1Id, f2Id) in edgeData)
        {
            // Get the 4 split vertices
            if (!splitVertexMap.TryGetValue((aId, f1Id), out var a1)) continue;
            if (!splitVertexMap.TryGetValue((bId, f1Id), out var b1)) continue;
            if (!splitVertexMap.TryGetValue((bId, f2Id), out var b2)) continue;
            if (!splitVertexMap.TryGetValue((aId, f2Id), out var a2)) continue;

            // Create bevel quad: a1 → a2 → b2 → b1
            var bevelFace = mesh.AddFace(a1, a2, b2, b1);
            bevelFaces.Add(bevelFace);
        }

        // Create corner faces to fill gaps at bevel vertices.
        // Any bevel vertex split into 3+ copies needs a corner face to close the mesh.
        // (Previously only ran when ≥2 edges met, but even 1 edge on a cube corner
        // splits the vertex into 3 copies — one per face — leaving a triangular gap.)
        foreach (var vertId in bevelVertexOthers.Keys)
        {
            // Collect all split vertices for this original vertex
            var cornerVerts = new List<Vertex>();
            var addedIds = new HashSet<int>();

            foreach (var (faceId, _) in faceSnapshots)
            {
                if (splitVertexMap.TryGetValue((vertId, faceId), out var sv) && addedIds.Add(sv.Id))
                    cornerVerts.Add(sv);
            }

            if (cornerVerts.Count < 3) continue;

            // Sort vertices angularly around the original vertex position
            // Use the average of split positions as center (original vertex may be orphaned)
            Vector3 center = cornerVerts.Aggregate(Vector3.Zero,
                (s, v) => s + v.Position) / cornerVerts.Count;

            // At zero amount, all split vertices are at the same position.
            // Skip corner face creation since it would be degenerate.
            float maxSpread = 0;
            foreach (var cv in cornerVerts)
                maxSpread = MathF.Max(maxSpread, (cv.Position - center).LengthSquared());
            if (maxSpread < 1e-10f) continue;

            // Compute a reference plane from the first two distinct offsets
            var toFirst = cornerVerts[0].Position - center;
            if (toFirst.LengthSquared() > 1e-12f)
                toFirst = Vector3.Normalize(toFirst);
            else
                toFirst = Vector3.UnitX;

            Vector3 toSecond = Vector3.UnitY;
            for (int i = 1; i < cornerVerts.Count; i++)
            {
                var candidate = cornerVerts[i].Position - center;
                if (candidate.LengthSquared() > 1e-12f)
                {
                    candidate = Vector3.Normalize(candidate);
                    var cross = Vector3.Cross(toFirst, candidate);
                    if (cross.LengthSquared() > 1e-12f)
                    {
                        toSecond = candidate;
                        break;
                    }
                }
            }

            var normal = Vector3.Cross(toFirst, toSecond);
            if (normal.LengthSquared() < 1e-12f)
                normal = Vector3.UnitZ;
            else
                normal = Vector3.Normalize(normal);
            var tangent = toFirst;
            var bitangent = Vector3.Cross(normal, tangent);

            cornerVerts.Sort((a, b) =>
            {
                var da = a.Position - center;
                var db = b.Position - center;
                float angleA = MathF.Atan2(Vector3.Dot(da, bitangent), Vector3.Dot(da, tangent));
                float angleB = MathF.Atan2(Vector3.Dot(db, bitangent), Vector3.Dot(db, tangent));
                return angleA.CompareTo(angleB);
            });

            var cornerFace = mesh.AddFace(cornerVerts.ToArray());
            bevelFaces.Add(cornerFace);
        }

        // Clean up any orphaned original vertices that were fully split
        var referencedVerts = new HashSet<int>();
        foreach (var he in mesh.HalfEdges)
            referencedVerts.Add(he.Origin.Id);
        mesh.Vertices.RemoveAll(v => !referencedVerts.Contains(v.Id));

        mesh.RecalculateNormals();
        return bevelFaces;
    }
}
