using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.IO;

public static class TinyMeshFormat
{
    private static readonly byte[] MagicBytes = "TMSH"u8.ToArray();
    private const int FormatVersion = 1;

    public static void Save(string path, Scene scene)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8);

        // Header
        writer.Write(MagicBytes);
        writer.Write(FormatVersion);
        writer.Write(scene.Objects.Count);

        foreach (var obj in scene.Objects)
        {
            // Object name (length-prefixed)
            writer.Write(obj.Name);

            // Transform (16 floats, row-major)
            WriteMatrix(writer, obj.Transform);

            var mesh = obj.Mesh;
            var vertices = mesh.Vertices;
            var faces = mesh.Faces;

            writer.Write(vertices.Count);
            writer.Write(faces.Count);

            // Vertices: id, x, y, z
            foreach (var v in vertices)
            {
                writer.Write(v.Id);
                writer.Write(v.Position.X);
                writer.Write(v.Position.Y);
                writer.Write(v.Position.Z);
            }

            // Faces: vertex count, then vertex ids
            foreach (var face in faces)
            {
                var faceVerts = face.GetVertices().ToList();
                writer.Write(faceVerts.Count);
                foreach (var v in faceVerts)
                    writer.Write(v.Id);
            }

            // UV data placeholder: per-face UV count then pairs
            foreach (var face in faces)
            {
                var faceVerts = face.GetVertices().ToList();
                writer.Write(faceVerts.Count);
                foreach (var _ in faceVerts)
                {
                    writer.Write(0f); // u
                    writer.Write(0f); // v
                }
            }
        }
    }

    public static Scene Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8);

        // Verify magic bytes
        var magic = reader.ReadBytes(4);
        if (!magic.SequenceEqual(MagicBytes))
            throw new InvalidDataException("Not a valid .tmesh file: invalid magic bytes.");

        int version = reader.ReadInt32();
        if (version > FormatVersion)
            throw new InvalidDataException($"Unsupported .tmesh version: {version}");

        int objectCount = reader.ReadInt32();
        var scene = new Scene();

        for (int o = 0; o < objectCount; o++)
        {
            string name = reader.ReadString();
            var transform = ReadMatrix(reader);

            int vertexCount = reader.ReadInt32();
            int faceCount = reader.ReadInt32();

            var mesh = new HalfEdgeMesh();
            var vertexMap = new Dictionary<int, Vertex>();

            // Read vertices
            for (int i = 0; i < vertexCount; i++)
            {
                int id = reader.ReadInt32();
                float x = reader.ReadSingle();
                float y = reader.ReadSingle();
                float z = reader.ReadSingle();
                var v = mesh.AddVertex(new Vector3(x, y, z));
                vertexMap[id] = v;
            }

            // Read faces
            for (int i = 0; i < faceCount; i++)
            {
                int vertCount = reader.ReadInt32();
                var faceVerts = new Vertex[vertCount];
                for (int j = 0; j < vertCount; j++)
                {
                    int vid = reader.ReadInt32();
                    faceVerts[j] = vertexMap[vid];
                }
                mesh.AddFace(faceVerts);
            }

            // Read UV data (skip for now)
            for (int i = 0; i < faceCount; i++)
            {
                int uvCount = reader.ReadInt32();
                for (int j = 0; j < uvCount; j++)
                {
                    reader.ReadSingle(); // u
                    reader.ReadSingle(); // v
                }
            }

            mesh.RecalculateNormals();

            var obj = scene.AddObject(name, mesh);
            obj.Transform = transform;
        }

        return scene;
    }

    private static void WriteMatrix(BinaryWriter writer, Matrix m)
    {
        writer.Write(m.M11); writer.Write(m.M12); writer.Write(m.M13); writer.Write(m.M14);
        writer.Write(m.M21); writer.Write(m.M22); writer.Write(m.M23); writer.Write(m.M24);
        writer.Write(m.M31); writer.Write(m.M32); writer.Write(m.M33); writer.Write(m.M34);
        writer.Write(m.M41); writer.Write(m.M42); writer.Write(m.M43); writer.Write(m.M44);
    }

    private static Matrix ReadMatrix(BinaryReader reader)
    {
        return new Matrix(
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()
        );
    }
}
