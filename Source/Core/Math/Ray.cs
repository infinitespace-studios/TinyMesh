using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Math;

public struct Ray
{
    public Vector3 Origin;
    public Vector3 Direction;

    public Ray(Vector3 origin, Vector3 direction)
    {
        Origin = origin;
        Direction = Vector3.Normalize(direction);
    }

    public Vector3 GetPoint(float distance) => Origin + Direction * distance;

    /// <summary>Slab-based ray vs axis-aligned bounding box intersection test.</summary>
    public bool IntersectsAABB(Vector3 min, Vector3 max)
    {
        float tmin = float.NegativeInfinity;
        float tmax = float.PositiveInfinity;

        if (System.Math.Abs(Direction.X) < 1e-8f)
        {
            if (Origin.X < min.X || Origin.X > max.X) return false;
        }
        else
        {
            float invD = 1f / Direction.X;
            float t1 = (min.X - Origin.X) * invD;
            float t2 = (max.X - Origin.X) * invD;
            if (t1 > t2) { (t1, t2) = (t2, t1); }
            if (t1 > tmin) tmin = t1;
            if (t2 < tmax) tmax = t2;
            if (tmin > tmax) return false;
        }

        if (System.Math.Abs(Direction.Y) < 1e-8f)
        {
            if (Origin.Y < min.Y || Origin.Y > max.Y) return false;
        }
        else
        {
            float invD = 1f / Direction.Y;
            float t1 = (min.Y - Origin.Y) * invD;
            float t2 = (max.Y - Origin.Y) * invD;
            if (t1 > t2) { (t1, t2) = (t2, t1); }
            if (t1 > tmin) tmin = t1;
            if (t2 < tmax) tmax = t2;
            if (tmin > tmax) return false;
        }

        if (System.Math.Abs(Direction.Z) < 1e-8f)
        {
            if (Origin.Z < min.Z || Origin.Z > max.Z) return false;
        }
        else
        {
            float invD = 1f / Direction.Z;
            float t1 = (min.Z - Origin.Z) * invD;
            float t2 = (max.Z - Origin.Z) * invD;
            if (t1 > t2) { (t1, t2) = (t2, t1); }
            if (t1 > tmin) tmin = t1;
            if (t2 < tmax) tmax = t2;
            if (tmin > tmax) return false;
        }

        return tmax >= 0f;
    }
}

public struct RaycastHit
{
    public float Distance;
    public Vector3 Point;
    public Vector3 Normal;
    public int FaceIndex;
    public int VertexIndex;
    public int EdgeIndex;

    public RaycastHit(float distance, Vector3 point, Vector3 normal)
    {
        Distance = distance;
        Point = point;
        Normal = normal;
        FaceIndex = -1;
        VertexIndex = -1;
        EdgeIndex = -1;
    }
}
