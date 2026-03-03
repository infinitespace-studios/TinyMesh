using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Animation;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.IO;

public static class TinyMeshFormat
{
    private static readonly byte[] MagicBytes = "TMSH"u8.ToArray();
    private const int FormatVersion = 2;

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

            // Armature (v2+)
            bool hasArmature = obj.Armature != null;
            writer.Write(hasArmature);
            if (hasArmature)
            {
                var arm = obj.Armature;
                writer.Write(arm.Name);
                writer.Write(arm.Bones.Count);
                foreach (var bone in arm.Bones)
                {
                    writer.Write(bone.Id);
                    writer.Write(bone.Name);
                    writer.Write(bone.HeadPosition.X);
                    writer.Write(bone.HeadPosition.Y);
                    writer.Write(bone.HeadPosition.Z);
                    writer.Write(bone.TailPosition.X);
                    writer.Write(bone.TailPosition.Y);
                    writer.Write(bone.TailPosition.Z);
                    writer.Write(bone.Parent?.Id ?? -1);
                }
            }

            // Vertex weights (v2+)
            writer.Write(mesh.VertexWeights.Count);
            foreach (var kvp in mesh.VertexWeights)
            {
                writer.Write(kvp.Key);
                writer.Write(kvp.Value.BoneIndex0);
                writer.Write(kvp.Value.BoneIndex1);
                writer.Write(kvp.Value.BoneIndex2);
                writer.Write(kvp.Value.BoneIndex3);
                writer.Write(kvp.Value.Weight0);
                writer.Write(kvp.Value.Weight1);
                writer.Write(kvp.Value.Weight2);
                writer.Write(kvp.Value.Weight3);
            }
        }

        // Animation clips (v2+) - global section after all objects
        writer.Write(0); // clip count placeholder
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

            // Armature (v2+)
            if (version >= 2)
            {
                bool hasArmature = reader.ReadBoolean();
                if (hasArmature)
                {
                    string armName = reader.ReadString();
                    int boneCount = reader.ReadInt32();
                    var armature = new Armature(armName);
                    var boneMap = new Dictionary<int, Bone>();
                    var parentIds = new Dictionary<int, int>();

                    for (int i = 0; i < boneCount; i++)
                    {
                        int boneId = reader.ReadInt32();
                        string boneName = reader.ReadString();
                        float hx = reader.ReadSingle(), hy = reader.ReadSingle(), hz = reader.ReadSingle();
                        float tx = reader.ReadSingle(), ty = reader.ReadSingle(), tz = reader.ReadSingle();
                        int parentId = reader.ReadInt32();
                        parentIds[boneId] = parentId;

                        var bone = armature.AddBone(boneName, new Vector3(hx, hy, hz), new Vector3(tx, ty, tz));
                        boneMap[boneId] = bone;
                    }

                    // Link parents (two-pass for out-of-order bones)
                    foreach (var kvp in parentIds)
                    {
                        if (kvp.Value >= 0 && boneMap.TryGetValue(kvp.Value, out var parent))
                        {
                            var bone = boneMap[kvp.Key];
                            bone.Parent = parent;
                            if (!parent.Children.Contains(bone))
                                parent.Children.Add(bone);
                        }
                    }

                    armature.ComputeBindMatrices();
                    obj.Armature = armature;
                }

                // Vertex weights
                int weightCount = reader.ReadInt32();
                for (int i = 0; i < weightCount; i++)
                {
                    int vertId = reader.ReadInt32();
                    var bw = new BoneWeight
                    {
                        BoneIndex0 = reader.ReadInt32(),
                        BoneIndex1 = reader.ReadInt32(),
                        BoneIndex2 = reader.ReadInt32(),
                        BoneIndex3 = reader.ReadInt32(),
                        Weight0 = reader.ReadSingle(),
                        Weight1 = reader.ReadSingle(),
                        Weight2 = reader.ReadSingle(),
                        Weight3 = reader.ReadSingle()
                    };
                    if (vertexMap.TryGetValue(vertId, out var mappedVert))
                        mesh.VertexWeights[mappedVert.Id] = bw;
                }
            }
        }

        // Animation clips (v2+) - global section after all objects
        if (version >= 2)
        {
            int clipCount = reader.ReadInt32();
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = reader.ReadString();
                float duration = reader.ReadSingle();
                float frameRate = reader.ReadSingle();
                var clip = new AnimationClip(clipName, duration) { FrameRate = frameRate };

                int trackCount = reader.ReadInt32();
                for (int t = 0; t < trackCount; t++)
                {
                    int boneId = reader.ReadInt32();
                    string boneName = reader.ReadString();
                    var track = clip.GetOrCreateTrack(boneId, boneName);

                    int keyframeCount = reader.ReadInt32();
                    for (int k = 0; k < keyframeCount; k++)
                    {
                        float time = reader.ReadSingle();
                        float rx = reader.ReadSingle(), ry = reader.ReadSingle();
                        float rz = reader.ReadSingle(), rw = reader.ReadSingle();
                        float tx = reader.ReadSingle(), ty = reader.ReadSingle(), tz = reader.ReadSingle();
                        float sx = reader.ReadSingle(), sy = reader.ReadSingle(), sz = reader.ReadSingle();
                        track.InsertKeyframe(new BoneKeyframe(time,
                            new Quaternion(rx, ry, rz, rw),
                            new Vector3(tx, ty, tz),
                            new Vector3(sx, sy, sz)));
                    }
                }
            }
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
