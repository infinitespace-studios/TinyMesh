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
    private const int FormatVersion = 5;

    public static void Save(string path, Scene scene)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
        using var stream = File.Create(tempPath);
        using var writer = new BinaryWriter(stream, Encoding.UTF8);

        // Header
        writer.Write(MagicBytes);
        writer.Write(FormatVersion);
        // Build depth-first ordered list so parents always precede children
        var orderedObjects = GetDepthFirstOrder(scene);
        writer.Write(orderedObjects.Count);

        // Map each object to its index in the ordered list
        var objectIndex = new Dictionary<SceneObject, int>();
        for (int i = 0; i < orderedObjects.Count; i++)
            objectIndex[orderedObjects[i]] = i;

        foreach (var obj in orderedObjects)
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

            // Per-corner UVs (v5): count of entries, then (faceIndex, cornerIndex, u, v) tuples
            {
                var uvEntries = new List<(int faceIndex, int cornerIndex, float u, float v)>();
                for (int fi = 0; fi < faces.Count; fi++)
                {
                    var edges = faces[fi].GetEdges().ToList();
                    for (int ci = 0; ci < edges.Count; ci++)
                    {
                        if (mesh.HalfEdgeUVs.TryGetValue(edges[ci].Id, out var uv))
                            uvEntries.Add((fi, ci, uv.X, uv.Y));
                    }
                }
                writer.Write(uvEntries.Count);
                foreach (var (fi, ci, u, v) in uvEntries)
                {
                    writer.Write(fi);
                    writer.Write(ci);
                    writer.Write(u);
                    writer.Write(v);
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

            // Mirror & Pivot (v3+)
            writer.Write(obj.MirrorEnabled);
            writer.Write((int)obj.MirrorAxis);
            writer.Write(obj.PivotOffset.X);
            writer.Write(obj.PivotOffset.Y);
            writer.Write(obj.PivotOffset.Z);

            // Parent index (v4+): -1 for root objects, otherwise the parent's index
            int parentIndex = obj.Parent != null && objectIndex.TryGetValue(obj.Parent, out var idx) ? idx : -1;
            writer.Write(parentIndex);
        }

        // Animation clips (v2+) - global section after all objects
        writer.Write(0); // clip count placeholder

        writer.Flush();
        stream.Flush();
        writer.Dispose();
        stream.Dispose();
        File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    public static Scene Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.UTF8);

        try
        {
        // Verify magic bytes
        var magic = reader.ReadBytes(4);
        if (!magic.SequenceEqual(MagicBytes))
            throw new InvalidDataException("Not a valid .tmesh file: invalid magic bytes.");

        int version = reader.ReadInt32();
        if (version > FormatVersion)
            throw new InvalidDataException($"Unsupported .tmesh version: {version}");

        int objectCount = reader.ReadInt32();
        ValidateCount(objectCount, 10_000, "object count");
        var scene = new Scene();
        var loadedObjects = new List<SceneObject>();
        var parentIndices = new List<int>();

        for (int o = 0; o < objectCount; o++)
        {
            string name = reader.ReadString();
            var transform = ReadMatrix(reader);

            int vertexCount = reader.ReadInt32();
            ValidateCount(vertexCount, 1_000_000, "vertex count");
            int faceCount = reader.ReadInt32();
            ValidateCount(faceCount, 1_000_000, "face count");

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
                ValidateCount(vertCount, 1_000, "vertices per face");
                var faceVerts = new Vertex[vertCount];
                for (int j = 0; j < vertCount; j++)
                {
                    int vid = reader.ReadInt32();
                    if (!vertexMap.TryGetValue(vid, out var vertex))
                        throw new InvalidDataException($"Unknown vertex ID: {vid}");
                    faceVerts[j] = vertex;
                }
                mesh.AddFace(faceVerts);
            }

            // Read UV data
            if (version <= 4)
            {
                // v1-v4: skip placeholder UV data (per-face UV count then pairs of zeros)
                for (int i = 0; i < faceCount; i++)
                {
                    int uvCount = reader.ReadInt32();
                    ValidateCount(uvCount, 1_000, "UV count per face");
                    for (int j = 0; j < uvCount; j++)
                    {
                        reader.ReadSingle(); // u
                        reader.ReadSingle(); // v
                    }
                }
            }
            else
            {
                // v5+: per-corner UVs stored as (faceIndex, cornerIndex, u, v) tuples
                int uvEntryCount = reader.ReadInt32();
                ValidateCount(uvEntryCount, 10_000_000, "per-corner UV entry count");
                var pendingUVs = new List<(int faceIndex, int cornerIndex, float u, float v)>(uvEntryCount);
                for (int i = 0; i < uvEntryCount; i++)
                {
                    int fi = reader.ReadInt32();
                    int ci = reader.ReadInt32();
                    float u = reader.ReadSingle();
                    float v = reader.ReadSingle();
                    pendingUVs.Add((fi, ci, u, v));
                }
                // Apply UVs to the newly created half-edges
                foreach (var (fi, ci, u, v) in pendingUVs)
                {
                    if (fi >= 0 && fi < mesh.Faces.Count)
                    {
                        var edges = mesh.Faces[fi].GetEdges().ToList();
                        if (ci >= 0 && ci < edges.Count)
                            mesh.SetCornerUV(edges[ci], new Vector2(u, v));
                    }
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
                    ValidateCount(boneCount, 10_000, "bone count");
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
                ValidateCount(weightCount, 1_000_000, "weight count");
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

            // Mirror & Pivot (v3+)
            if (version >= 3)
            {
                obj.MirrorEnabled = reader.ReadBoolean();
                obj.MirrorAxis = (MirrorAxis)reader.ReadInt32();
                float px = reader.ReadSingle(), py = reader.ReadSingle(), pz = reader.ReadSingle();
                obj.PivotOffset = new Vector3(px, py, pz);
            }

            // Parent index (v4+)
            int parentIdx = -1;
            if (version >= 4)
            {
                parentIdx = reader.ReadInt32();
            }
            loadedObjects.Add(obj);
            parentIndices.Add(parentIdx);
        }

        // Second pass: establish parent-child relationships
        for (int i = 0; i < loadedObjects.Count; i++)
        {
            int parentIdx = parentIndices[i];
            if (parentIdx >= 0 && parentIdx < loadedObjects.Count)
                scene.SetParent(loadedObjects[i], loadedObjects[parentIdx]);
        }

        // Animation clips (v2+) - global section after all objects
        if (version >= 2)
        {
            int clipCount = reader.ReadInt32();
            ValidateCount(clipCount, 10_000, "clip count");
            for (int c = 0; c < clipCount; c++)
            {
                string clipName = reader.ReadString();
                float duration = reader.ReadSingle();
                float frameRate = reader.ReadSingle();
                var clip = new AnimationClip(clipName, duration) { FrameRate = frameRate };

                int trackCount = reader.ReadInt32();
                ValidateCount(trackCount, 10_000, "track count");
                for (int t = 0; t < trackCount; t++)
                {
                    int boneId = reader.ReadInt32();
                    string boneName = reader.ReadString();
                    var track = clip.GetOrCreateTrack(boneId, boneName);

                    int keyframeCount = reader.ReadInt32();
                    ValidateCount(keyframeCount, 1_000_000, "keyframe count");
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
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is EndOfStreamException or IOException or FormatException or OverflowException or KeyNotFoundException or ArgumentOutOfRangeException)
        {
            throw new InvalidDataException("Failed to load .tmesh file", ex);
        }
    }

    private static void ValidateCount(int count, int max, string name)
    {
        if (count < 0 || count > max)
            throw new InvalidDataException($"Invalid {name}: {count} (max {max})");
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

    /// <summary>
    /// Returns all scene objects in depth-first order so parents always precede children.
    /// </summary>
    private static List<SceneObject> GetDepthFirstOrder(Scene scene)
    {
        var result = new List<SceneObject>();
        foreach (var root in scene.GetRootObjects())
            AddDepthFirst(root, result);
        return result;
    }

    private static void AddDepthFirst(SceneObject obj, List<SceneObject> result)
    {
        result.Add(obj);
        foreach (var child in obj.Children)
            AddDepthFirst(child, result);
    }
}
