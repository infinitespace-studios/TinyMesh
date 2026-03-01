using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.IO;

public static class ObjImporter
{
    public static HalfEdgeMesh Import(string path)
    {
        var mesh = new HalfEdgeMesh();
        var vertices = new List<Vertex>();

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                continue;

            switch (parts[0])
            {
                case "v" when parts.Length >= 4:
                {
                    float x = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float y = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    float z = float.Parse(parts[3], CultureInfo.InvariantCulture);
                    vertices.Add(mesh.AddVertex(new Vector3(x, y, z)));
                    break;
                }
                case "f" when parts.Length >= 4:
                {
                    var faceVerts = new Vertex[parts.Length - 1];
                    for (int i = 1; i < parts.Length; i++)
                    {
                        // Handle formats: v, v/vt, v/vt/vn, v//vn
                        var component = parts[i].Split('/');
                        int vertIndex = int.Parse(component[0], CultureInfo.InvariantCulture);
                        // OBJ uses 1-based, and negative means relative
                        if (vertIndex < 0)
                            vertIndex = vertices.Count + vertIndex;
                        else
                            vertIndex -= 1;

                        faceVerts[i - 1] = vertices[vertIndex];
                    }
                    mesh.AddFace(faceVerts);
                    break;
                }
                // Skip vt, vn, mtllib, usemtl, s, g, o, etc.
            }
        }

        mesh.RecalculateNormals();
        return mesh;
    }
}
