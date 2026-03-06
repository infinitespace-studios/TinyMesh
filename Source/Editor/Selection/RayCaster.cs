using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;

using Ray = TinyMesh.Core.Math.Ray;
using RaycastHit = TinyMesh.Core.Math.RaycastHit;
using Intersection = TinyMesh.Core.Math.Intersection;

namespace TinyMesh.Editor.Selection;

public enum SelectionMode
{
    Vertex,
    Edge,
    Face
}

public static class RayCaster
{
    private const float VertexRadiusFactor = 0.025f;
    private const float EdgeScreenThreshold = 0.015f;

    public static Ray ScreenToWorldRay(Vector2 screenPos, Matrix view, Matrix projection, Viewport viewport)
    {
        var nearPoint = new Vector3(screenPos.X, screenPos.Y, 0f);
        var farPoint = new Vector3(screenPos.X, screenPos.Y, 1f);

        var nearWorld = viewport.Unproject(nearPoint, projection, view, Matrix.Identity);
        var farWorld = viewport.Unproject(farPoint, projection, view, Matrix.Identity);

        var direction = farWorld - nearWorld;
        if (direction.LengthSquared() > 0f)
            direction.Normalize();

        return new Ray(nearWorld, direction);
    }

    public static RaycastHit? CastAgainstMesh(Ray ray, HalfEdgeMesh mesh, Matrix worldTransform, SelectionMode mode)
    {
        if (mesh.Vertices.Count == 0) return null;

        Matrix inverseWorld = Matrix.Invert(worldTransform);
        var localOrigin = Vector3.Transform(ray.Origin, inverseWorld);
        var localDir = Vector3.TransformNormal(ray.Direction, inverseWorld);
        if (localDir.LengthSquared() > 0f)
            localDir.Normalize();
        var localRay = new Ray(localOrigin, localDir);

        // Bounding box pre-filter: skip per-element testing if ray misses mesh bounds
        var (bmin, bmax) = mesh.GetBoundingBox();
        if (!localRay.IntersectsAABB(bmin, bmax))
            return null;

        switch (mode)
        {
            case SelectionMode.Face:
                return CastFaces(localRay, mesh, worldTransform);
            case SelectionMode.Vertex:
                return CastVertices(localRay, mesh, worldTransform);
            case SelectionMode.Edge:
                return CastEdges(localRay, mesh, worldTransform);
            default:
                return null;
        }
    }

    private static RaycastHit? CastFaces(Ray localRay, HalfEdgeMesh mesh, Matrix worldTransform)
    {
        float closestDist = float.MaxValue;
        RaycastHit? closestHit = null;
        var verts = new List<Vertex>();

        foreach (var face in mesh.Faces)
        {
            verts.Clear();
            foreach (var v in face.GetVertices())
                verts.Add(v);
            if (verts.Count < 3) continue;

            // Fan triangulation
            for (int i = 1; i < verts.Count - 1; i++)
            {
                var t = Intersection.RayTriangle(localRay,
                    verts[0].Position, verts[i].Position, verts[i + 1].Position,
                    out var normal);

                if (t.HasValue && t.Value < closestDist)
                {
                    closestDist = t.Value;
                    var localPoint = localRay.GetPoint(t.Value);
                    var worldPoint = Vector3.Transform(localPoint, worldTransform);
                    var worldNormal = Vector3.TransformNormal(normal, worldTransform);
                    if (worldNormal.LengthSquared() > 0f)
                        worldNormal.Normalize();

                    closestHit = new RaycastHit(
                        Vector3.Distance(Vector3.Transform(localRay.Origin, worldTransform), worldPoint),
                        worldPoint, worldNormal)
                    {
                        FaceIndex = face.Id
                    };
                }
            }
        }

        return closestHit;
    }

    private static RaycastHit? CastVertices(Ray localRay, HalfEdgeMesh mesh, Matrix worldTransform)
    {
        float closestDist = float.MaxValue;
        RaycastHit? closestHit = null;

        // Use a fixed small radius for vertex picking
        float radius = VertexRadiusFactor * 10f; // ~0.15 world units

        foreach (var vertex in mesh.Vertices)
        {
            var t = Intersection.RaySphere(localRay, vertex.Position, radius);

            if (t.HasValue && t.Value < closestDist)
            {
                closestDist = t.Value;
                var localPoint = localRay.GetPoint(t.Value);
                var worldPoint = Vector3.Transform(localPoint, worldTransform);
                var normal = Vector3.Normalize(localPoint - vertex.Position);

                closestHit = new RaycastHit(t.Value, worldPoint, normal)
                {
                    VertexIndex = vertex.Id
                };
            }
        }

        return closestHit;
    }

    private static RaycastHit? CastEdges(Ray localRay, HalfEdgeMesh mesh, Matrix worldTransform)
    {
        float closestDist = float.MaxValue;
        RaycastHit? closestHit = null;
        var visited = new HashSet<(int, int)>();

        foreach (var he in mesh.HalfEdges)
        {
            var dest = he.Destination;
            if (dest == null) continue;

            int a = System.Math.Min(he.Origin.Id, dest.Id);
            int b = System.Math.Max(he.Origin.Id, dest.Id);
            if (!visited.Add((a, b))) continue;

            float dist = Intersection.RayLineSegmentDistance(
                localRay, he.Origin.Position, dest.Position,
                out float rayT, out var closestOnSeg);

            // Scale threshold by distance from camera so it acts as a
            // consistent screen-space tolerance regardless of zoom level.
            float depthThreshold = EdgeScreenThreshold * MathF.Max(rayT, 1f);

            if (dist < depthThreshold && rayT > 0f && rayT < closestDist)
            {
                closestDist = rayT;
                var worldPoint = Vector3.Transform(closestOnSeg, worldTransform);

                closestHit = new RaycastHit(rayT, worldPoint, Vector3.Up)
                {
                    EdgeIndex = he.Id
                };
            }
        }

        return closestHit;
    }
}
