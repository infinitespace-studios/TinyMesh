using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Texturing;

public enum ProjectionAxis { X, Y, Z }

public static class UVUnwrapper
{
    /// <summary>Project UVs along a single axis onto a plane.</summary>
    public static void PlanarProject(HalfEdgeMesh mesh, IEnumerable<Face> faces, ProjectionAxis axis = ProjectionAxis.Y)
    {
        var faceList = faces.ToList();
        if (faceList.Count == 0) return;

        var positions = new List<(HalfEdge he, Vector3 pos)>();
        foreach (var face in faceList)
            foreach (var he in face.GetEdges())
                positions.Add((he, he.Origin.Position));

        // Axis X: project onto YZ, Axis Y: project onto XZ, Axis Z: project onto XY
        Func<Vector3, Vector2> project = axis switch
        {
            ProjectionAxis.X => p => new Vector2(p.Z, p.Y),
            ProjectionAxis.Y => p => new Vector2(p.X, p.Z),
            ProjectionAxis.Z => p => new Vector2(p.X, p.Y),
            _ => p => new Vector2(p.X, p.Y)
        };

        float minU = float.MaxValue, maxU = float.MinValue;
        float minV = float.MaxValue, maxV = float.MinValue;
        foreach (var (_, pos) in positions)
        {
            var projected = project(pos);
            minU = MathF.Min(minU, projected.X);
            maxU = MathF.Max(maxU, projected.X);
            minV = MathF.Min(minV, projected.Y);
            maxV = MathF.Max(maxV, projected.Y);
        }

        float rangeU = maxU - minU;
        float rangeV = maxV - minV;
        if (rangeU < 0.0001f) rangeU = 1f;
        if (rangeV < 0.0001f) rangeV = 1f;

        foreach (var (he, pos) in positions)
        {
            var projected = project(pos);
            var uv = new Vector2(
                (projected.X - minU) / rangeU,
                (projected.Y - minV) / rangeV);
            mesh.SetCornerUV(he, uv);
        }
    }

    /// <summary>Project UVs using 6-axis box mapping — best axis per face based on normal.</summary>
    public static void BoxProject(HalfEdgeMesh mesh, IEnumerable<Face> faces)
    {
        var facesByAxis = new Dictionary<ProjectionAxis, List<Face>>
        {
            [ProjectionAxis.X] = new(),
            [ProjectionAxis.Y] = new(),
            [ProjectionAxis.Z] = new()
        };

        foreach (var face in faces)
        {
            var normal = face.ComputeNormal();
            float absX = MathF.Abs(normal.X);
            float absY = MathF.Abs(normal.Y);
            float absZ = MathF.Abs(normal.Z);

            if (absX >= absY && absX >= absZ)
                facesByAxis[ProjectionAxis.X].Add(face);
            else if (absY >= absX && absY >= absZ)
                facesByAxis[ProjectionAxis.Y].Add(face);
            else
                facesByAxis[ProjectionAxis.Z].Add(face);
        }

        foreach (var (axis, group) in facesByAxis)
        {
            if (group.Count > 0)
                PlanarProject(mesh, group, axis);
        }
    }

    /// <summary>Cylindrical projection around the Y axis.</summary>
    public static void CylindricalProject(HalfEdgeMesh mesh, IEnumerable<Face> faces)
    {
        var faceList = faces.ToList();
        if (faceList.Count == 0) return;

        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var face in faceList)
            foreach (var v in face.GetVertices())
            {
                minY = MathF.Min(minY, v.Position.Y);
                maxY = MathF.Max(maxY, v.Position.Y);
            }
        float rangeY = maxY - minY;
        if (rangeY < 0.0001f) rangeY = 1f;

        foreach (var face in faceList)
            foreach (var he in face.GetEdges())
            {
                var pos = he.Origin.Position;
                float angle = MathF.Atan2(pos.Z, pos.X);
                float u = (angle + MathF.PI) / (2f * MathF.PI);
                float v = (pos.Y - minY) / rangeY;
                mesh.SetCornerUV(he, new Vector2(u, v));
            }
    }

    /// <summary>Spherical projection (longitude/latitude).</summary>
    public static void SphericalProject(HalfEdgeMesh mesh, IEnumerable<Face> faces)
    {
        var faceList = faces.ToList();
        if (faceList.Count == 0) return;

        var center = Vector3.Zero;
        int count = 0;
        foreach (var face in faceList)
            foreach (var v in face.GetVertices())
            {
                center += v.Position;
                count++;
            }
        if (count > 0) center /= count;

        foreach (var face in faceList)
            foreach (var he in face.GetEdges())
            {
                var dir = he.Origin.Position - center;
                if (dir.LengthSquared() < 0.000001f)
                    dir = Vector3.Up;
                else
                    dir = Vector3.Normalize(dir);

                float u = 0.5f + MathF.Atan2(dir.Z, dir.X) / (2f * MathF.PI);
                float v = 0.5f - MathF.Asin(MathHelper.Clamp(dir.Y, -1f, 1f)) / MathF.PI;
                mesh.SetCornerUV(he, new Vector2(u, v));
            }
    }

    /// <summary>Reset each face to its own UV island within 0-1 space.</summary>
    public static void PerFaceReset(HalfEdgeMesh mesh, IEnumerable<Face> faces)
    {
        var faceList = faces.ToList();
        if (faceList.Count == 0) return;

        int cols = (int)MathF.Ceiling(MathF.Sqrt(faceList.Count));
        int rows = (int)MathF.Ceiling((float)faceList.Count / cols);

        float cellW = 1f / cols;
        float cellH = 1f / rows;
        float margin = 0.05f;

        for (int i = 0; i < faceList.Count; i++)
        {
            int col = i % cols;
            int row = i / cols;

            float baseU = col * cellW + cellW * margin;
            float baseV = row * cellH + cellH * margin;
            float innerW = cellW * (1f - 2f * margin);
            float innerH = cellH * (1f - 2f * margin);

            var verts = faceList[i].GetVertices().ToList();
            var edges = faceList[i].GetEdges().ToList();

            if (verts.Count >= 3)
            {
                var normal = faceList[i].ComputeNormal();
                var tangent = Vector3.Normalize(verts[1].Position - verts[0].Position);
                var bitangent = Vector3.Cross(normal, tangent);

                float minU2 = float.MaxValue, maxU2 = float.MinValue;
                float minV2 = float.MaxValue, maxV2 = float.MinValue;
                var localUVs = new List<Vector2>();

                foreach (var v in verts)
                {
                    var offset = v.Position - verts[0].Position;
                    float lu = Vector3.Dot(offset, tangent);
                    float lv = Vector3.Dot(offset, bitangent);
                    localUVs.Add(new Vector2(lu, lv));
                    minU2 = MathF.Min(minU2, lu);
                    maxU2 = MathF.Max(maxU2, lu);
                    minV2 = MathF.Min(minV2, lv);
                    maxV2 = MathF.Max(maxV2, lv);
                }

                float rU = maxU2 - minU2;
                float rV = maxV2 - minV2;
                if (rU < 0.0001f) rU = 1f;
                if (rV < 0.0001f) rV = 1f;

                for (int j = 0; j < edges.Count; j++)
                {
                    float u = baseU + ((localUVs[j].X - minU2) / rU) * innerW;
                    float v = baseV + ((localUVs[j].Y - minV2) / rV) * innerH;
                    mesh.SetCornerUV(edges[j], new Vector2(u, v));
                }
            }
        }
    }
}
