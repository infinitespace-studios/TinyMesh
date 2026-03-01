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
