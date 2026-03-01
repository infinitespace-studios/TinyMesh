using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.IO;

public static class ObjExporter
{
    public static void Export(string path, HalfEdgeMesh mesh, string objectName = "mesh")
    {
        using var writer = new StreamWriter(path);

        writer.WriteLine("# TinyMesh OBJ Export");
        writer.WriteLine($"o {objectName}");

        // Build vertex index map (OBJ uses 1-based indices)
        var vertexIndexMap = new Dictionary<int, int>();
        int index = 1;
        foreach (var v in mesh.Vertices)
        {
            vertexIndexMap[v.Id] = index++;
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "v {0:G9} {1:G9} {2:G9}", v.Position.X, v.Position.Y, v.Position.Z));
        }

        // Normals
        var faceNormals = new List<Vector3>();
        foreach (var face in mesh.Faces)
        {
            var n = face.Normal;
            faceNormals.Add(n);
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "vn {0:G9} {1:G9} {2:G9}", n.X, n.Y, n.Z));
        }

        // Faces (vertex//normal format)
        int normalIndex = 1;
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            var parts = verts.Select(v => $"{vertexIndexMap[v.Id]}//{normalIndex}");
            writer.WriteLine($"f {string.Join(' ', parts)}");
            normalIndex++;
        }
    }

    public static void ExportScene(string path, Scene scene)
    {
        using var writer = new StreamWriter(path);

        writer.WriteLine("# TinyMesh OBJ Export");

        int vertexOffset = 0;
        int normalOffset = 0;

        foreach (var obj in scene.Objects)
        {
            var mesh = obj.Mesh;
            writer.WriteLine($"o {obj.Name}");

            var vertexIndexMap = new Dictionary<int, int>();
            int index = vertexOffset + 1;
            foreach (var v in mesh.Vertices)
            {
                vertexIndexMap[v.Id] = index++;
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "v {0:G9} {1:G9} {2:G9}", v.Position.X, v.Position.Y, v.Position.Z));
            }

            foreach (var face in mesh.Faces)
            {
                var n = face.Normal;
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "vn {0:G9} {1:G9} {2:G9}", n.X, n.Y, n.Z));
            }

            int normalIndex = normalOffset + 1;
            foreach (var face in mesh.Faces)
            {
                var verts = face.GetVertices().ToList();
                var parts = verts.Select(v => $"{vertexIndexMap[v.Id]}//{normalIndex}");
                writer.WriteLine($"f {string.Join(' ', parts)}");
                normalIndex++;
            }

            vertexOffset += mesh.Vertices.Count;
            normalOffset += mesh.Faces.Count;
        }
    }
}
