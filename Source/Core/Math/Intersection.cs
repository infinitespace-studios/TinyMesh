using System;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Math;

public static class Intersection
{
    private const float Epsilon = 1e-6f;

    /// <summary>
    /// Möller–Trumbore ray-triangle intersection.
    /// Returns distance along ray, or null if no hit.
    /// </summary>
    public static float? RayTriangle(Ray ray, Vector3 v0, Vector3 v1, Vector3 v2, out Vector3 normal)
    {
        var edge1 = v1 - v0;
        var edge2 = v2 - v0;
        var h = Vector3.Cross(ray.Direction, edge2);
        float a = Vector3.Dot(edge1, h);

        normal = Vector3.Cross(edge1, edge2);
        if (normal.LengthSquared() > 0f)
            normal = Vector3.Normalize(normal);

        if (a > -Epsilon && a < Epsilon)
            return null; // Parallel

        float f = 1.0f / a;
        var s = ray.Origin - v0;
        float u = f * Vector3.Dot(s, h);

        if (u < 0.0f || u > 1.0f)
            return null;

        var q = Vector3.Cross(s, edge1);
        float v = f * Vector3.Dot(ray.Direction, q);

        if (v < 0.0f || u + v > 1.0f)
            return null;

        float t = f * Vector3.Dot(edge2, q);

        if (t > Epsilon)
            return t;

        return null;
    }

    /// <summary>
    /// Ray-sphere intersection. Returns distance to nearest hit, or null.
    /// </summary>
    public static float? RaySphere(Ray ray, Vector3 center, float radius)
    {
        var oc = ray.Origin - center;
        float b = Vector3.Dot(oc, ray.Direction);
        float c = Vector3.Dot(oc, oc) - radius * radius;
        float discriminant = b * b - c;

        if (discriminant < 0f)
            return null;

        float sqrtD = MathF.Sqrt(discriminant);
        float t0 = -b - sqrtD;
        float t1 = -b + sqrtD;

        if (t0 > Epsilon) return t0;
        if (t1 > Epsilon) return t1;
        return null;
    }

    /// <summary>
    /// Closest point between a ray and a line segment.
    /// Returns the parameter t on the ray and the closest point on the segment.
    /// </summary>
    public static float RayLineSegmentDistance(Ray ray, Vector3 segA, Vector3 segB, out float rayT, out Vector3 closestOnSegment)
    {
        var d1 = ray.Direction;
        var d2 = segB - segA;
        var r = ray.Origin - segA;

        float a = Vector3.Dot(d1, d1); // always 1 if normalized
        float e = Vector3.Dot(d2, d2);
        float f = Vector3.Dot(d2, r);

        float b = Vector3.Dot(d1, d2);
        float c_ = Vector3.Dot(d1, r);
        float denom = a * e - b * b;

        float s, t;
        if (denom < Epsilon)
        {
            // Nearly parallel
            s = 0f;
            t = f / e;
        }
        else
        {
            s = (b * f - c_ * e) / denom;
            t = (a * f - b * c_) / denom;
        }

        // Clamp to valid ranges
        s = MathF.Max(s, 0f);
        t = MathHelper.Clamp(t, 0f, 1f);

        rayT = s;
        closestOnSegment = segA + d2 * t;
        var closestOnRay = ray.GetPoint(s);

        return Vector3.Distance(closestOnRay, closestOnSegment);
    }
}
