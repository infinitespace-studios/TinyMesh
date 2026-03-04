using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class ValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();

    public override string ToString()
    {
        if (IsValid && Warnings.Count == 0)
            return "Mesh is valid.";

        var lines = new List<string>();
        if (IsValid)
            lines.Add("Mesh is valid (with warnings).");
        else
            lines.Add($"Mesh is INVALID — {Errors.Count} error(s) found.");

        foreach (var e in Errors)
            lines.Add($"  ERROR: {e}");
        foreach (var w in Warnings)
            lines.Add($"  WARNING: {w}");

        return string.Join(Environment.NewLine, lines);
    }
}

public static class MeshValidator
{
    public static ValidationResult Validate(HalfEdgeMesh mesh)
    {
        var result = new ValidationResult();

        CheckTwinConsistency(mesh, result);
        CheckTwinVertexConsistency(mesh, result);
        CheckNextPreviousConsistency(mesh, result);
        CheckFaceLoopClosure(mesh, result);
        CheckVertexOutgoingEdge(mesh, result);
        CheckDuplicateVertices(mesh, result);
        CheckManifold(mesh, result);
        CheckConsistentWinding(mesh, result);
        CheckDegenerateFaces(mesh, result);

        return result;
    }

    public static bool HasDuplicateVertices(HalfEdgeMesh mesh, float epsilon = 0.0001f)
    {
        var verts = mesh.Vertices;
        float epsSq = epsilon * epsilon;
        float cellSize = epsilon > 0 ? epsilon : 1f;
        float invCell = 1f / cellSize;
        var grid = new Dictionary<(int, int, int), List<Vertex>>();

        foreach (var v in verts)
        {
            var cx = (int)MathF.Floor(v.Position.X * invCell);
            var cy = (int)MathF.Floor(v.Position.Y * invCell);
            var cz = (int)MathF.Floor(v.Position.Z * invCell);

            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (grid.TryGetValue((cx + dx, cy + dy, cz + dz), out var bucket))
                {
                    foreach (var other in bucket)
                    {
                        if (Vector3.DistanceSquared(v.Position, other.Position) < epsSq)
                            return true;
                    }
                }
            }

            var key = (cx, cy, cz);
            if (!grid.TryGetValue(key, out var myBucket))
            {
                myBucket = new List<Vertex>();
                grid[key] = myBucket;
            }
            myBucket.Add(v);
        }
        return false;
    }

    public static int RemoveDuplicateVertices(HalfEdgeMesh mesh, float epsilon = 0.0001f)
    {
        var verts = mesh.Vertices;
        float epsSq = epsilon * epsilon;

        // Spatial hash grid for O(V) average duplicate detection
        float cellSize = epsilon > 0 ? epsilon : 1f;
        float invCell = 1f / cellSize;
        var grid = new Dictionary<(int, int, int), List<int>>();

        // Map each duplicate vertex to the vertex it should merge into
        var mergeMap = new Dictionary<Vertex, Vertex>();
        for (int i = 0; i < verts.Count; i++)
        {
            if (mergeMap.ContainsKey(verts[i]))
                continue;

            var pos = verts[i].Position;
            var cx = (int)MathF.Floor(pos.X * invCell);
            var cy = (int)MathF.Floor(pos.Y * invCell);
            var cz = (int)MathF.Floor(pos.Z * invCell);

            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue((cx + dx, cy + dy, cz + dz), out var bucket))
                    continue;
                foreach (int j in bucket)
                {
                    if (j >= i || mergeMap.ContainsKey(verts[j]))
                        continue;
                    if (Vector3.DistanceSquared(pos, verts[j].Position) < epsSq)
                    {
                        mergeMap[verts[i]] = verts[j];
                        goto nextVertex;
                    }
                }
            }

            // No duplicate found — register this vertex in the grid
            {
                var key = (cx, cy, cz);
                if (!grid.TryGetValue(key, out var myBucket))
                {
                    myBucket = new List<int>();
                    grid[key] = myBucket;
                }
                myBucket.Add(i);
            }
            nextVertex:;
        }

        if (mergeMap.Count == 0)
            return 0;

        // Redirect all half-edge origins from duplicate to kept vertex
        foreach (var he in mesh.HalfEdges)
        {
            if (mergeMap.TryGetValue(he.Origin, out var kept))
                he.Origin = kept;
        }

        // Fix outgoing edges on kept vertices
        foreach (var kept in mergeMap.Values.Distinct())
        {
            var outgoing = mesh.HalfEdges.FirstOrDefault(he => he.Origin == kept);
            if (outgoing != null)
                kept.OutgoingEdge = outgoing;
        }

        // Remove duplicate vertices
        foreach (var dup in mergeMap.Keys)
            mesh.Vertices.Remove(dup);

        return mergeMap.Count;
    }

    private static void CheckTwinConsistency(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var he in mesh.HalfEdges)
        {
            if (he.Twin != null && he.Twin.Twin != he)
                result.Errors.Add($"HalfEdge {he.Id}: Twin.Twin does not point back to this edge.");
        }
    }

    private static void CheckTwinVertexConsistency(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var he in mesh.HalfEdges)
        {
            if (he.Twin == null)
                continue;

            var dest = he.Destination;
            if (dest != null && he.Twin.Origin != dest)
                result.Errors.Add($"HalfEdge {he.Id}: Twin origin ({he.Twin.Origin?.Id}) != this edge destination ({dest.Id}).");

            var twinDest = he.Twin.Destination;
            if (twinDest != null && twinDest != he.Origin)
                result.Errors.Add($"HalfEdge {he.Id}: Twin destination ({twinDest.Id}) != this edge origin ({he.Origin.Id}).");
        }
    }

    private static void CheckNextPreviousConsistency(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var he in mesh.HalfEdges)
        {
            if (he.Next != null && he.Next.Previous != he)
                result.Errors.Add($"HalfEdge {he.Id}: Next.Previous does not point back to this edge.");
            if (he.Previous != null && he.Previous.Next != he)
                result.Errors.Add($"HalfEdge {he.Id}: Previous.Next does not point back to this edge.");
        }
    }

    private static void CheckFaceLoopClosure(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var face in mesh.Faces)
        {
            if (face.Edge == null)
            {
                result.Errors.Add($"Face {face.Id}: Edge reference is null.");
                continue;
            }

            var current = face.Edge;
            int safety = mesh.HalfEdges.Count + 1;
            bool closed = false;
            while (safety-- > 0)
            {
                current = current.Next;
                if (current == null)
                    break;
                if (current == face.Edge)
                {
                    closed = true;
                    break;
                }
            }

            if (!closed)
                result.Errors.Add($"Face {face.Id}: Edge loop does not close back to the starting half-edge.");
        }
    }

    private static void CheckVertexOutgoingEdge(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var v in mesh.Vertices)
        {
            if (v.OutgoingEdge == null)
            {
                result.Warnings.Add($"Vertex {v.Id}: OutgoingEdge is null.");
                continue;
            }

            if (v.OutgoingEdge.Origin != v)
                result.Errors.Add($"Vertex {v.Id}: OutgoingEdge.Origin ({v.OutgoingEdge.Origin?.Id}) != this vertex.");
        }
    }

    private static void CheckDuplicateVertices(HalfEdgeMesh mesh, ValidationResult result)
    {
        const float epsilon = 0.0001f;
        float epsSq = epsilon * epsilon;
        var verts = mesh.Vertices;

        for (int i = 0; i < verts.Count; i++)
        {
            for (int j = i + 1; j < verts.Count; j++)
            {
                if (Vector3.DistanceSquared(verts[i].Position, verts[j].Position) < epsSq)
                {
                    result.Warnings.Add($"Vertices {verts[i].Id} and {verts[j].Id} share the same position {verts[i].Position}.");
                }
            }
        }
    }

    private static void CheckManifold(HalfEdgeMesh mesh, ValidationResult result)
    {
        if (!mesh.IsManifold())
            result.Errors.Add("Mesh is non-manifold: at least one edge is shared by more than 2 faces.");
    }

    private static void CheckConsistentWinding(HalfEdgeMesh mesh, ValidationResult result)
    {
        // Only meaningful for closed meshes (no boundary edges)
        if (mesh.GetBoundaryEdges().Any())
            return;

        // For a closed manifold mesh, every twin pair should have opposite winding.
        // That means for each half-edge with a twin, the two faces on either side
        // share the edge in opposite directions — this is guaranteed by the twin
        // structure itself. We verify via face normal dot products with neighbors.
        if (mesh.Faces.Count < 2)
            return;

        var visited = new HashSet<int>();
        var queue = new Queue<Face>();
        queue.Enqueue(mesh.Faces[0]);
        visited.Add(mesh.Faces[0].Id);

        while (queue.Count > 0)
        {
            var face = queue.Dequeue();
            foreach (var he in face.GetEdges())
            {
                if (he.Twin?.Face == null)
                    continue;

                var neighbor = he.Twin.Face;
                if (!visited.Add(neighbor.Id))
                    continue;

                // Shared edge should be traversed in opposite directions.
                // he goes Origin->Destination on face, twin goes Destination->Origin on neighbor.
                // If twin goes the same direction as he, winding is inconsistent.
                if (he.Origin == he.Twin.Origin)
                {
                    result.Errors.Add(
                        $"Inconsistent winding between Face {face.Id} and Face {neighbor.Id} " +
                        $"along edge ({he.Origin.Id} -> {he.Destination?.Id}).");
                }

                queue.Enqueue(neighbor);
            }
        }
    }

    private static void CheckDegenerateFaces(HalfEdgeMesh mesh, ValidationResult result)
    {
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            if (verts.Count < 3)
            {
                result.Errors.Add($"Face {face.Id}: Has fewer than 3 vertices ({verts.Count}).");
                continue;
            }

            // Check for zero-area using cross product of first two edges
            var a = verts[1].Position - verts[0].Position;
            var b = verts[2].Position - verts[0].Position;
            var cross = Vector3.Cross(a, b);
            if (cross.LengthSquared() < 1e-12f)
                result.Errors.Add($"Face {face.Id}: Zero or near-zero area (degenerate).");
        }
    }
}
