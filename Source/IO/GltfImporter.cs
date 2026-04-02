using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using SharpGLTF.Schema2;
using TinyMesh.Core.Mesh;

namespace TinyMesh.IO;

/// <summary>A single named object from a glTF import.</summary>
public class GltfImportObject
{
    public string Name { get; set; }
    public HalfEdgeMesh Mesh { get; set; }
    public Matrix Transform { get; set; } = Matrix.Identity;
    public Armature Armature { get; set; }
    /// <summary>Name of the parent object, or null if this is a root object.</summary>
    public string ParentName { get; set; }
}

/// <summary>Result of a glTF/GLB import containing one or more objects and optional texture data.</summary>
public class GltfImportResult
{
    public List<GltfImportObject> Objects { get; set; } = new();
    /// <summary>Raw PNG/JPEG bytes of the base color texture, or null if none.</summary>
    public byte[] TextureData { get; set; }

    /// <summary>Convenience: returns the first object's mesh, or null.</summary>
    public HalfEdgeMesh Mesh => Objects.Count > 0 ? Objects[0].Mesh : null;
}

public static class GltfImporter
{
    private const int MaxVertices = 1_000_000;
    private const int MaxTriangles = 1_000_000;

    public static HalfEdgeMesh Import(string path)
    {
        try
        {
        var result = ImportWithMaterial(path);
        if (result.Objects.Count == 1)
            return result.Objects[0].Mesh;

        // Build a name-to-object map for resolving parent references
        var nameToObj = new Dictionary<string, GltfImportObject>();
        foreach (var obj in result.Objects)
            nameToObj[obj.Name] = obj;

        // Compute world transforms by walking parent chains
        var worldTransforms = new Dictionary<string, Matrix>();
        Matrix GetWorldTransform(GltfImportObject obj)
        {
            if (worldTransforms.TryGetValue(obj.Name, out var cached))
                return cached;
            var world = obj.Transform;
            if (obj.ParentName != null && nameToObj.TryGetValue(obj.ParentName, out var parent))
                world = obj.Transform * GetWorldTransform(parent);
            worldTransforms[obj.Name] = world;
            return world;
        }

        // Merge all objects into a single mesh for backward compat
        var merged = new HalfEdgeMesh();
        foreach (var obj in result.Objects)
        {
            var worldTransform = GetWorldTransform(obj);
            var vertexMap = new Dictionary<int, Vertex>();
            foreach (var v in obj.Mesh.Vertices)
            {
                // Apply world transform to bake positions into merged mesh
                var worldPos = Vector3.Transform(v.Position, worldTransform);
                vertexMap[v.Id] = merged.AddVertex(worldPos);
            }
            foreach (var face in obj.Mesh.Faces)
            {
                var verts = new List<Vertex>();
                foreach (var v in face.GetVertices())
                    verts.Add(vertexMap[v.Id]);
                if (verts[0] == verts[1] || verts[1] == verts[2] || verts[0] == verts[2])
                    continue;
                var newFace = merged.AddFace(verts.ToArray());
                if (obj.Mesh.HasPerVertexUVs)
                {
                    var srcEdges = face.GetEdges().ToList();
                    var dstEdges = newFace.GetEdges().ToList();
                    for (int ei = 0; ei < srcEdges.Count && ei < dstEdges.Count; ei++)
                    {
                        if (obj.Mesh.HalfEdgeUVs.TryGetValue(srcEdges[ei].Id, out var cuv))
                            merged.SetCornerUV(dstEdges[ei], cuv);
                    }
                }
                else
                {
                    var uv = obj.Mesh.GetFacePaletteUV(face);
                    merged.SetFacePaletteUV(newFace, uv);
                }
            }
        }
        merged.RecalculateNormals();
        return merged;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentOutOfRangeException or IOException or FormatException)
        {
            throw new InvalidDataException("Failed to load glTF file", ex);
        }
    }

    public static GltfImportResult ImportWithMaterial(string path)
    {
        try
        {
        var model = ModelRoot.Load(path);
        var result = new GltfImportResult();

        // S13: URI safety check
        foreach (var image in model.LogicalImages)
        {
            var uri = image.Content.SourcePath ?? "";
            if (uri.Contains(".."))
                throw new InvalidDataException($"Unsafe URI in glTF: {uri}");
        }

        // Process each node that references a mesh
        foreach (var scene in model.LogicalScenes)
        {
            foreach (var node in FlattenNodes(scene.VisualChildren))
            {
                if (node.Mesh == null) continue;

                var mesh = new HalfEdgeMesh();
                var positionToVertex = new Dictionary<(float, float, float), Vertex>();
                var indexToVertex = new Dictionary<int, Vertex>();
                // Track per-corner UVs for each face: list of (uv0, uv1, uv2) per triangle
                var faceCornerUVs = new List<(System.Numerics.Vector2?, System.Numerics.Vector2?, System.Numerics.Vector2?)>();

                foreach (var primitive in node.Mesh.Primitives)
                {
                    var positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
                    if (positions == null) continue;

                    if (positions.Count > MaxVertices)
                        throw new InvalidDataException($"Mesh exceeds max vertex count ({positions.Count} > {MaxVertices})");

                    var texCoords = primitive.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array();
                    var indices = primitive.GetIndexAccessor()?.AsIndicesArray();

                    if (indices != null && indices.Count / 3 > MaxTriangles)
                        throw new InvalidDataException($"Mesh exceeds max triangle count ({indices.Count / 3} > {MaxTriangles})");

                    indexToVertex.Clear();
                    for (int i = 0; i < positions.Count; i++)
                    {
                        var p = positions[i];
                        var key = (p.X, p.Y, p.Z);
                        if (!positionToVertex.TryGetValue(key, out var vertex))
                        {
                            vertex = mesh.AddVertex(new Vector3(p.X, p.Y, p.Z));
                            positionToVertex[key] = vertex;
                        }
                        indexToVertex[i] = vertex;
                    }

                    if (indices != null)
                    {
                        for (int i = 0; i + 2 < indices.Count; i += 3)
                        {
                            int idx0 = (int)indices[i];
                            if (idx0 < 0 || idx0 >= positions.Count)
                                throw new InvalidDataException($"glTF index {idx0} out of range [0, {positions.Count})");
                            int idx1 = (int)indices[i + 1];
                            if (idx1 < 0 || idx1 >= positions.Count)
                                throw new InvalidDataException($"glTF index {idx1} out of range [0, {positions.Count})");
                            int idx2 = (int)indices[i + 2];
                            if (idx2 < 0 || idx2 >= positions.Count)
                                throw new InvalidDataException($"glTF index {idx2} out of range [0, {positions.Count})");

                            var v0 = indexToVertex[idx0];
                            var v1 = indexToVertex[idx1];
                            var v2 = indexToVertex[idx2];

                            if (v0 == v1 || v1 == v2 || v0 == v2)
                                continue;

                            mesh.AddFace(v0, v1, v2);

                            if (texCoords != null)
                            {
                                var uv0 = idx0 < texCoords.Count ? texCoords[idx0] : (System.Numerics.Vector2?)null;
                                var uv1 = idx1 < texCoords.Count ? texCoords[idx1] : (System.Numerics.Vector2?)null;
                                var uv2 = idx2 < texCoords.Count ? texCoords[idx2] : (System.Numerics.Vector2?)null;
                                faceCornerUVs.Add((uv0, uv1, uv2));
                            }
                            else
                                faceCornerUVs.Add((null, null, null));
                        }
                    }
                    else
                    {
                        for (int i = 0; i + 2 < positions.Count; i += 3)
                        {
                            var v0 = indexToVertex[i];
                            var v1 = indexToVertex[i + 1];
                            var v2 = indexToVertex[i + 2];

                            if (v0 == v1 || v1 == v2 || v0 == v2)
                                continue;

                            mesh.AddFace(v0, v1, v2);

                            if (texCoords != null)
                            {
                                var uv0 = i < texCoords.Count ? texCoords[i] : (System.Numerics.Vector2?)null;
                                var uv1 = i + 1 < texCoords.Count ? texCoords[i + 1] : (System.Numerics.Vector2?)null;
                                var uv2 = i + 2 < texCoords.Count ? texCoords[i + 2] : (System.Numerics.Vector2?)null;
                                faceCornerUVs.Add((uv0, uv1, uv2));
                            }
                            else
                                faceCornerUVs.Add((null, null, null));
                        }
                    }
                }

                // Assign per-corner UVs to half-edges
                for (int i = 0; i < mesh.Faces.Count && i < faceCornerUVs.Count; i++)
                {
                    var (uv0, uv1, uv2) = faceCornerUVs[i];
                    var edges = mesh.Faces[i].GetEdges().ToList();
                    if (uv0 is { } u0 && edges.Count > 0)
                        mesh.SetCornerUV(edges[0], new Vector2(u0.X, u0.Y));
                    if (uv1 is { } u1 && edges.Count > 1)
                        mesh.SetCornerUV(edges[1], new Vector2(u1.X, u1.Y));
                    if (uv2 is { } u2 && edges.Count > 2)
                        mesh.SetCornerUV(edges[2], new Vector2(u2.X, u2.Y));
                }

                mesh.RecalculateNormals();

                // Import skin/armature data if present
                Armature armature = null;
                if (node.Skin != null)
                {
                    armature = ImportSkin(node, mesh, positionToVertex);
                }

                // Convert node local transform to XNA Matrix
                var m = node.LocalMatrix;
                var xnaTransform = new Matrix(
                    m.M11, m.M12, m.M13, m.M14,
                    m.M21, m.M22, m.M23, m.M24,
                    m.M31, m.M32, m.M33, m.M34,
                    m.M41, m.M42, m.M43, m.M44);

                // Determine parent name if the visual parent also has a mesh
                string parentName = null;
                if (node.VisualParent != null && node.VisualParent.Mesh != null)
                    parentName = node.VisualParent.Name ?? node.VisualParent.Mesh.Name ?? "object";

                result.Objects.Add(new GltfImportObject
                {
                    Name = node.Name ?? node.Mesh.Name ?? "object",
                    Mesh = mesh,
                    Transform = xnaTransform,
                    Armature = armature,
                    ParentName = parentName
                });
            }
        }

        // Extract base color texture from first material
        foreach (var mat in model.LogicalMaterials)
        {
            var channel = mat.FindChannel("BaseColor");
            if (channel == null) continue;
            var tex = channel.Value.Texture;
            if (tex?.PrimaryImage?.Content.Content.IsEmpty == false)
            {
                const int MaxTextureBytes = 50 * 1024 * 1024;
                var texData = tex.PrimaryImage.Content.Content.ToArray();
                if (texData.Length > MaxTextureBytes)
                    texData = null; // skip oversized textures
                result.TextureData = texData;
                break;
            }
        }

        return result;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentOutOfRangeException or IOException or FormatException)
        {
            throw new InvalidDataException("Failed to load glTF file", ex);
        }
    }

    /// <summary>
    /// Import skin/armature data from a glTF node, building an Armature with bones
    /// and populating vertex weights on the mesh.
    /// </summary>
    private static Armature ImportSkin(Node node, HalfEdgeMesh mesh,
        Dictionary<(float, float, float), Vertex> positionToVertex)
    {
        var skin = node.Skin;
        var joints = skin.Joints;
        if (joints == null || joints.Count == 0) return null;

        var armature = new Armature(skin.Name ?? "Armature");

        // Build bone hierarchy from joint nodes
        // Map joint index → Bone for parenting and weight assignment
        var jointIndexToBone = new Dictionary<int, Bone>();

        // First pass: create all bones
        for (int i = 0; i < joints.Count; i++)
        {
            var jointNode = joints[i];
            var pos = jointNode.WorldMatrix.Translation;
            var head = new Vector3(pos.X, pos.Y, pos.Z);

            // Estimate tail from first child or offset along Y
            var tail = head + new Vector3(0, 0.1f, 0);
            if (jointNode.VisualChildren.Any())
            {
                var childPos = jointNode.VisualChildren.First().WorldMatrix.Translation;
                tail = new Vector3(childPos.X, childPos.Y, childPos.Z);
            }

            var bone = armature.AddBone(jointNode.Name ?? $"Bone_{i}", head, tail);
            jointIndexToBone[i] = bone;
        }

        // Second pass: set parent-child relationships
        for (int i = 0; i < joints.Count; i++)
        {
            var jointNode = joints[i];
            if (jointNode.VisualParent != null)
            {
                // Find parent joint index
                for (int j = 0; j < joints.Count; j++)
                {
                    if (j != i && joints[j] == jointNode.VisualParent)
                    {
                        var child = jointIndexToBone[i];
                        var parent = jointIndexToBone[j];
                        child.Parent = parent;
                        if (!parent.Children.Contains(child))
                            parent.Children.Add(child);
                        break;
                    }
                }
            }
        }

        // Apply inverse bind matrices if available
        var inverseBindMatrices = skin.InverseBindMatrices;
        if (inverseBindMatrices != null)
        {
            for (int i = 0; i < Math.Min(inverseBindMatrices.Count, joints.Count); i++)
            {
                var m = inverseBindMatrices[i];
                jointIndexToBone[i].InverseBindMatrix = new Matrix(
                    m.M11, m.M12, m.M13, m.M14,
                    m.M21, m.M22, m.M23, m.M24,
                    m.M31, m.M32, m.M33, m.M34,
                    m.M41, m.M42, m.M43, m.M44);

                System.Numerics.Matrix4x4.Invert(m, out var bind);
                jointIndexToBone[i].BindMatrix = new Matrix(
                    bind.M11, bind.M12, bind.M13, bind.M14,
                    bind.M21, bind.M22, bind.M23, bind.M24,
                    bind.M31, bind.M32, bind.M33, bind.M34,
                    bind.M41, bind.M42, bind.M43, bind.M44);
            }
        }

        // Import JOINTS_0 and WEIGHTS_0 vertex attributes
        foreach (var primitive in node.Mesh.Primitives)
        {
            var positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
            var jointsAccessor = primitive.GetVertexAccessor("JOINTS_0")?.AsVector4Array();
            var weightsAccessor = primitive.GetVertexAccessor("WEIGHTS_0")?.AsVector4Array();

            if (positions == null || jointsAccessor == null || weightsAccessor == null)
                continue;

            for (int i = 0; i < positions.Count; i++)
            {
                var p = positions[i];
                var key = (p.X, p.Y, p.Z);
                if (!positionToVertex.TryGetValue(key, out var vertex))
                    continue;

                var j = jointsAccessor[i];
                var w = weightsAccessor[i];

                var boneWeight = new BoneWeight();
                // Map glTF joint indices to bone IDs
                if (w.X > 0f && jointIndexToBone.TryGetValue((int)j.X, out var b0))
                    boneWeight.SetWeight(b0.Id, w.X);
                if (w.Y > 0f && jointIndexToBone.TryGetValue((int)j.Y, out var b1))
                    boneWeight.SetWeight(b1.Id, w.Y);
                if (w.Z > 0f && jointIndexToBone.TryGetValue((int)j.Z, out var b2))
                    boneWeight.SetWeight(b2.Id, w.Z);
                if (w.W > 0f && jointIndexToBone.TryGetValue((int)j.W, out var b3))
                    boneWeight.SetWeight(b3.Id, w.W);

                boneWeight.Normalize();
                mesh.VertexWeights[vertex.Id] = boneWeight;
            }
        }

        return armature;
    }

    private static IEnumerable<Node> FlattenNodes(IEnumerable<Node> roots)
    {
        var stack = new Stack<Node>(roots.Reverse());
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            foreach (var child in node.VisualChildren.Reverse())
                stack.Push(child);
        }
    }
}
