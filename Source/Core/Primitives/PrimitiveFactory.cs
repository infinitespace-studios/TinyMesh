using System;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Primitives;

public static class PrimitiveFactory
{
    public static HalfEdgeMesh CreateCube(float width = 1, float height = 1, float depth = 1)
    {
        var mesh = new HalfEdgeMesh();
        float w = width / 2, h = height / 2, d = depth / 2;

        var v0 = mesh.AddVertex(new Vector3(-w, -h, -d));
        var v1 = mesh.AddVertex(new Vector3( w, -h, -d));
        var v2 = mesh.AddVertex(new Vector3( w,  h, -d));
        var v3 = mesh.AddVertex(new Vector3(-w,  h, -d));
        var v4 = mesh.AddVertex(new Vector3(-w, -h,  d));
        var v5 = mesh.AddVertex(new Vector3( w, -h,  d));
        var v6 = mesh.AddVertex(new Vector3( w,  h,  d));
        var v7 = mesh.AddVertex(new Vector3(-w,  h,  d));

        mesh.AddFace(v7, v6, v5, v4); // front  (+Z)
        mesh.AddFace(v2, v3, v0, v1); // back   (-Z)
        mesh.AddFace(v6, v2, v1, v5); // right  (+X)
        mesh.AddFace(v3, v7, v4, v0); // left   (-X)
        mesh.AddFace(v2, v6, v7, v3); // top    (+Y)
        mesh.AddFace(v4, v5, v1, v0); // bottom (-Y)

        mesh.RecalculateNormals();
        return mesh;
    }

    public static HalfEdgeMesh CreatePlane(float width = 1, float height = 1,
        int subdivisionsX = 1, int subdivisionsY = 1)
    {
        var mesh = new HalfEdgeMesh();
        int cols = subdivisionsX + 1;
        int rows = subdivisionsY + 1;
        var verts = new Vertex[cols * rows];

        for (int j = 0; j < rows; j++)
        {
            for (int i = 0; i < cols; i++)
            {
                float x = -width / 2 + i * (width / subdivisionsX);
                float z = -height / 2 + j * (height / subdivisionsY);
                verts[j * cols + i] = mesh.AddVertex(new Vector3(x, 0, z));
            }
        }

        for (int j = 0; j < subdivisionsY; j++)
        {
            for (int i = 0; i < subdivisionsX; i++)
            {
                var bl = verts[j * cols + i];
                var br = verts[j * cols + i + 1];
                var tr = verts[(j + 1) * cols + i + 1];
                var tl = verts[(j + 1) * cols + i];
                // CW when viewed from +Y: bl → br → tr → tl
                mesh.AddFace(bl, br, tr, tl);
            }
        }

        mesh.RecalculateNormals();
        return mesh;
    }

    public static HalfEdgeMesh CreateUVSphere(float radius = 0.5f, int rings = 8, int segments = 16)
    {
        if (rings < 2) throw new ArgumentException("rings must be >= 2", nameof(rings));
        if (segments < 3) throw new ArgumentException("segments must be >= 3", nameof(segments));

        var mesh = new HalfEdgeMesh();
        var topPole = mesh.AddVertex(new Vector3(0, radius, 0));
        var bottomPole = mesh.AddVertex(new Vector3(0, -radius, 0));

        // Ring vertices: ringVerts[ring][segment], ring 0 = first ring below top pole
        var ringVerts = new Vertex[rings - 1][];
        for (int i = 0; i < rings - 1; i++)
        {
            ringVerts[i] = new Vertex[segments];
            float phi = MathHelper.Pi * (i + 1) / rings;
            float sinPhi = MathF.Sin(phi);
            float cosPhi = MathF.Cos(phi);
            for (int j = 0; j < segments; j++)
            {
                float theta = MathHelper.TwoPi * j / segments;
                float x = radius * sinPhi * MathF.Cos(theta);
                float y = radius * cosPhi;
                float z = radius * sinPhi * MathF.Sin(theta);
                ringVerts[i][j] = mesh.AddVertex(new Vector3(x, y, z));
            }
        }

        // Top cap triangles
        for (int j = 0; j < segments; j++)
        {
            int next = (j + 1) % segments;
            mesh.AddFace(topPole, ringVerts[0][j], ringVerts[0][next]);
        }

        // Middle band quads
        for (int i = 0; i < rings - 2; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int next = (j + 1) % segments;
                mesh.AddFace(ringVerts[i][j], ringVerts[i + 1][j],
                             ringVerts[i + 1][next], ringVerts[i][next]);
            }
        }

        // Bottom cap triangles
        int last = rings - 2;
        for (int j = 0; j < segments; j++)
        {
            int next = (j + 1) % segments;
            mesh.AddFace(bottomPole, ringVerts[last][next], ringVerts[last][j]);
        }

        mesh.RecalculateNormals();
        return mesh;
    }

    public static HalfEdgeMesh CreateCylinder(float radius = 0.5f, float height = 1,
        int segments = 16, bool capped = true)
    {
        var mesh = new HalfEdgeMesh();
        float halfH = height / 2;
        var top = new Vertex[segments];
        var bottom = new Vertex[segments];

        for (int j = 0; j < segments; j++)
        {
            float theta = MathHelper.TwoPi * j / segments;
            float x = radius * MathF.Cos(theta);
            float z = radius * MathF.Sin(theta);
            top[j] = mesh.AddVertex(new Vector3(x, halfH, z));
            bottom[j] = mesh.AddVertex(new Vector3(x, -halfH, z));
        }

        // Side quads
        for (int j = 0; j < segments; j++)
        {
            int next = (j + 1) % segments;
            mesh.AddFace(bottom[j], bottom[next], top[next], top[j]);
        }

        if (capped)
        {
            // Top cap: natural order for +Y normal (CW from above)
            mesh.AddFace(top);

            // Bottom cap: reversed order for -Y normal (CW from below)
            var bottomCap = new Vertex[segments];
            for (int j = 0; j < segments; j++)
                bottomCap[j] = bottom[segments - 1 - j];
            mesh.AddFace(bottomCap);
        }

        mesh.RecalculateNormals();
        return mesh;
    }

    public static HalfEdgeMesh CreateCone(float radius = 0.5f, float height = 1,
        int segments = 16, bool capped = true)
    {
        var mesh = new HalfEdgeMesh();
        float halfH = height / 2;
        var apex = mesh.AddVertex(new Vector3(0, halfH, 0));
        var bottom = new Vertex[segments];

        for (int j = 0; j < segments; j++)
        {
            float theta = MathHelper.TwoPi * j / segments;
            float x = radius * MathF.Cos(theta);
            float z = radius * MathF.Sin(theta);
            bottom[j] = mesh.AddVertex(new Vector3(x, -halfH, z));
        }

        // Side triangles
        for (int j = 0; j < segments; j++)
        {
            int next = (j + 1) % segments;
            mesh.AddFace(apex, bottom[j], bottom[next]);
        }

        if (capped)
        {
            // Bottom cap: reversed order for -Y normal (CW from below)
            var bottomCap = new Vertex[segments];
            for (int j = 0; j < segments; j++)
                bottomCap[j] = bottom[segments - 1 - j];
            mesh.AddFace(bottomCap);
        }

        mesh.RecalculateNormals();
        return mesh;
    }

    public static HalfEdgeMesh CreateTorus(float majorRadius = 0.5f, float minorRadius = 0.2f,
        int majorSegments = 16, int minorSegments = 8)
    {
        var mesh = new HalfEdgeMesh();
        var verts = new Vertex[majorSegments][];

        for (int i = 0; i < majorSegments; i++)
        {
            verts[i] = new Vertex[minorSegments];
            float theta = MathHelper.TwoPi * i / majorSegments;
            float cosTheta = MathF.Cos(theta);
            float sinTheta = MathF.Sin(theta);

            for (int j = 0; j < minorSegments; j++)
            {
                float phi = MathHelper.TwoPi * j / minorSegments;
                float r = majorRadius + minorRadius * MathF.Cos(phi);
                float x = r * cosTheta;
                float y = minorRadius * MathF.Sin(phi);
                float z = r * sinTheta;
                verts[i][j] = mesh.AddVertex(new Vector3(x, y, z));
            }
        }

        for (int i = 0; i < majorSegments; i++)
        {
            int nextI = (i + 1) % majorSegments;
            for (int j = 0; j < minorSegments; j++)
            {
                int nextJ = (j + 1) % minorSegments;
                mesh.AddFace(verts[nextI][j], verts[nextI][nextJ],
                             verts[i][nextJ], verts[i][j]);
            }
        }

        mesh.RecalculateNormals();
        return mesh;
    }
}
