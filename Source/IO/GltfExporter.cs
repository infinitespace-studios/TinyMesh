using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;
using GLTF = SharpGLTF.Geometry;
using MATERIAL = SharpGLTF.Materials;
using SCENE = SharpGLTF.Scenes;

namespace TinyMesh.IO;

using VertexGeometry = GLTF.VertexBuilder<
    GLTF.VertexTypes.VertexPosition,
    GLTF.VertexTypes.VertexTexture1,
    GLTF.VertexTypes.VertexEmpty>;

using SkinnedVertexGeometry = GLTF.VertexBuilder<
    GLTF.VertexTypes.VertexPosition,
    GLTF.VertexTypes.VertexTexture1,
    GLTF.VertexTypes.VertexJoints4>;

public static class GltfExporter
{
    public static void Export(string path, HalfEdgeMesh mesh, string name = "mesh",
        Texture2D paletteTexture = null)
    {
        var material = BuildPaletteMaterial(paletteTexture);
        var gltfMesh = BuildGltfMesh(mesh, material, name);

        var scene = new SCENE.SceneBuilder();
        scene.AddRigidMesh(gltfMesh, Matrix4x4.Identity);

        SaveModel(scene, path);
    }

    public static void ExportScene(string path, Scene editorScene, Texture2D paletteTexture = null)
    {
        var material = BuildPaletteMaterial(paletteTexture);
        var scene = new SCENE.SceneBuilder();

        // Build node hierarchy: map each SceneObject to a NodeBuilder
        var objectToNode = new Dictionary<SceneObject, SCENE.NodeBuilder>();

        // Process objects depth-first so parents are created before children
        foreach (var root in editorScene.GetRootObjects())
            BuildNodeHierarchy(root, null, objectToNode);

        foreach (var obj in editorScene.Objects)
        {
            var node = objectToNode[obj];

            // Use local transform since glTF supports hierarchy natively
            var xnaTransform = obj.Transform;
            var transform = new Matrix4x4(
                xnaTransform.M11, xnaTransform.M12, xnaTransform.M13, xnaTransform.M14,
                xnaTransform.M21, xnaTransform.M22, xnaTransform.M23, xnaTransform.M24,
                xnaTransform.M31, xnaTransform.M32, xnaTransform.M33, xnaTransform.M34,
                xnaTransform.M41, xnaTransform.M42, xnaTransform.M43, xnaTransform.M44);
            Matrix4x4.Decompose(transform, out var scale, out var rotation, out var translation);
            node.WithLocalTranslation(translation);
            node.WithLocalRotation(rotation);
            node.WithLocalScale(scale);

            if (obj.Armature != null && obj.Armature.Bones.Count > 0)
            {
                // Skinned meshes need a world transform matrix; compute from local * parent chain
                var xnaWorld = obj.WorldTransform;
                var worldTransform = new Matrix4x4(
                    xnaWorld.M11, xnaWorld.M12, xnaWorld.M13, xnaWorld.M14,
                    xnaWorld.M21, xnaWorld.M22, xnaWorld.M23, xnaWorld.M24,
                    xnaWorld.M31, xnaWorld.M32, xnaWorld.M33, xnaWorld.M34,
                    xnaWorld.M41, xnaWorld.M42, xnaWorld.M43, xnaWorld.M44);
                var jointNodes = BuildJointNodes(obj.Armature);
                var skinnedMesh = BuildSkinnedGltfMesh(obj.Mesh, obj.Armature, material, obj.Name);
                scene.AddSkinnedMesh(skinnedMesh, worldTransform, jointNodes);
            }
            else
            {
                var gltfMesh = BuildGltfMesh(obj.Mesh, material, obj.Name);
                scene.AddRigidMesh(gltfMesh, node);
            }
        }

        SaveModel(scene, path);
    }

    private static void BuildNodeHierarchy(SceneObject obj, SCENE.NodeBuilder parentNode,
        Dictionary<SceneObject, SCENE.NodeBuilder> objectToNode)
    {
        SCENE.NodeBuilder node;
        if (parentNode == null)
            node = new SCENE.NodeBuilder(obj.Name);
        else
            node = parentNode.CreateNode(obj.Name);

        objectToNode[obj] = node;

        foreach (var child in obj.Children)
            BuildNodeHierarchy(child, node, objectToNode);
    }

    private static MATERIAL.MaterialBuilder BuildPaletteMaterial(Texture2D paletteTexture)
    {
        byte[] pngBytes = GetPalettePngBytes(paletteTexture);

        var imageBuilder = MATERIAL.ImageBuilder.From(
            new SharpGLTF.Memory.MemoryImage(pngBytes), "palette");

        var material = new MATERIAL.MaterialBuilder("palette")
            .WithDoubleSide(true)
            .WithMetallicRoughnessShader()
            .WithBaseColor(imageBuilder, new Vector4(1, 1, 1, 1));

        material.GetChannel(MATERIAL.KnownChannel.BaseColor)
            .Texture.MinFilter = SharpGLTF.Schema2.TextureMipMapFilter.NEAREST;
        material.GetChannel(MATERIAL.KnownChannel.BaseColor)
            .Texture.MagFilter = SharpGLTF.Schema2.TextureInterpolationFilter.NEAREST;

        return material;
    }

    private static GLTF.MeshBuilder<
        GLTF.VertexTypes.VertexPosition,
        GLTF.VertexTypes.VertexTexture1,
        GLTF.VertexTypes.VertexEmpty> BuildGltfMesh(
            HalfEdgeMesh mesh, MATERIAL.MaterialBuilder material, string name)
    {
        var gltfMesh = new GLTF.MeshBuilder<
            GLTF.VertexTypes.VertexPosition,
            GLTF.VertexTypes.VertexTexture1,
            GLTF.VertexTypes.VertexEmpty>(name);

        var primitive = gltfMesh.UsePrimitive(material);

        var vertexPositions = new Dictionary<int, Vector3>();
        foreach (var v in mesh.Vertices)
            vertexPositions[v.Id] = new Vector3(v.Position.X, v.Position.Y, v.Position.Z);

        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            var edges = face.GetEdges().ToList();

            for (int i = 1; i < verts.Count - 1; i++)
            {
                var p0 = vertexPositions[verts[0].Id];
                var p1 = vertexPositions[verts[i].Id];
                var p2 = vertexPositions[verts[i + 1].Id];

                Vector2 uv0, uv1, uv2;
                if (mesh.HasPerVertexUVs)
                {
                    var xuv0 = mesh.GetCornerUV(edges[0]);
                    var xuv1 = mesh.GetCornerUV(edges[i]);
                    var xuv2 = mesh.GetCornerUV(edges[i + 1]);
                    uv0 = new Vector2(xuv0.X, xuv0.Y);
                    uv1 = new Vector2(xuv1.X, xuv1.Y);
                    uv2 = new Vector2(xuv2.X, xuv2.Y);
                }
                else
                {
                    var paletteUV = mesh.GetFacePaletteUV(face);
                    uv0 = uv1 = uv2 = new Vector2(paletteUV.X, paletteUV.Y);
                }

                var v0 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p0),
                    new GLTF.VertexTypes.VertexTexture1(uv0),
                    new GLTF.VertexTypes.VertexEmpty());
                var v1 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p1),
                    new GLTF.VertexTypes.VertexTexture1(uv1),
                    new GLTF.VertexTypes.VertexEmpty());
                var v2 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p2),
                    new GLTF.VertexTypes.VertexTexture1(uv2),
                    new GLTF.VertexTypes.VertexEmpty());

                primitive.AddTriangle(v0, v1, v2);
            }
        }

        return gltfMesh;
    }

    /// <summary>
    /// Build a NodeBuilder hierarchy for the armature's bones.
    /// Returns an array of joint NodeBuilders ordered by bone ID for use with AddSkinnedMesh.
    /// </summary>
    private static SCENE.NodeBuilder[] BuildJointNodes(Armature armature)
    {
        var boneToNode = new Dictionary<int, SCENE.NodeBuilder>();

        // Create nodes for root bones first, then children recursively
        foreach (var bone in armature.Bones.Where(b => b.Parent == null))
            CreateJointNodeRecursive(bone, null, boneToNode);

        // Return joint nodes ordered by bone ID to match joint index expectations
        return armature.Bones
            .OrderBy(b => b.Id)
            .Select(b => boneToNode[b.Id])
            .ToArray();
    }

    private static void CreateJointNodeRecursive(Bone bone, SCENE.NodeBuilder parentNode,
        Dictionary<int, SCENE.NodeBuilder> boneToNode)
    {
        SCENE.NodeBuilder jointNode;
        if (parentNode == null)
        {
            jointNode = new SCENE.NodeBuilder(bone.Name);
        }
        else
        {
            jointNode = parentNode.CreateNode(bone.Name);
        }

        // Set the joint's local transform from the bone's head position and bind rotation
        var head = bone.HeadPosition;
        var xnaRot = bone.BindRotation;
        jointNode.WithLocalTranslation(new Vector3(head.X, head.Y, head.Z));
        jointNode.WithLocalRotation(new Quaternion(xnaRot.X, xnaRot.Y, xnaRot.Z, xnaRot.W));

        boneToNode[bone.Id] = jointNode;

        foreach (var child in bone.Children)
            CreateJointNodeRecursive(child, jointNode, boneToNode);
    }

    /// <summary>
    /// Build a skinned glTF mesh with JOINTS_0 and WEIGHTS_0 vertex attributes.
    /// </summary>
    private static GLTF.MeshBuilder<
        GLTF.VertexTypes.VertexPosition,
        GLTF.VertexTypes.VertexTexture1,
        GLTF.VertexTypes.VertexJoints4> BuildSkinnedGltfMesh(
            HalfEdgeMesh mesh, Armature armature, MATERIAL.MaterialBuilder material, string name)
    {
        var gltfMesh = new GLTF.MeshBuilder<
            GLTF.VertexTypes.VertexPosition,
            GLTF.VertexTypes.VertexTexture1,
            GLTF.VertexTypes.VertexJoints4>(name);

        var primitive = gltfMesh.UsePrimitive(material);

        // Build a mapping from bone ID to joint index (sorted by bone ID)
        var boneIdToJointIndex = new Dictionary<int, int>();
        var sortedBones = armature.Bones.OrderBy(b => b.Id).ToList();
        for (int i = 0; i < sortedBones.Count; i++)
            boneIdToJointIndex[sortedBones[i].Id] = i;

        var vertexPositions = new Dictionary<int, Vector3>();
        foreach (var v in mesh.Vertices)
            vertexPositions[v.Id] = new Vector3(v.Position.X, v.Position.Y, v.Position.Z);

        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            var edges = face.GetEdges().ToList();

            for (int i = 1; i < verts.Count - 1; i++)
            {
                var p0 = vertexPositions[verts[0].Id];
                var p1 = vertexPositions[verts[i].Id];
                var p2 = vertexPositions[verts[i + 1].Id];

                Vector2 uv0, uv1, uv2;
                if (mesh.HasPerVertexUVs)
                {
                    var xuv0 = mesh.GetCornerUV(edges[0]);
                    var xuv1 = mesh.GetCornerUV(edges[i]);
                    var xuv2 = mesh.GetCornerUV(edges[i + 1]);
                    uv0 = new Vector2(xuv0.X, xuv0.Y);
                    uv1 = new Vector2(xuv1.X, xuv1.Y);
                    uv2 = new Vector2(xuv2.X, xuv2.Y);
                }
                else
                {
                    var paletteUV = mesh.GetFacePaletteUV(face);
                    uv0 = uv1 = uv2 = new Vector2(paletteUV.X, paletteUV.Y);
                }

                var v0 = new SkinnedVertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p0),
                    new GLTF.VertexTypes.VertexTexture1(uv0),
                    GetVertexJoints(mesh, verts[0].Id, boneIdToJointIndex));
                var v1 = new SkinnedVertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p1),
                    new GLTF.VertexTypes.VertexTexture1(uv1),
                    GetVertexJoints(mesh, verts[i].Id, boneIdToJointIndex));
                var v2 = new SkinnedVertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p2),
                    new GLTF.VertexTypes.VertexTexture1(uv2),
                    GetVertexJoints(mesh, verts[i + 1].Id, boneIdToJointIndex));

                primitive.AddTriangle(v0, v1, v2);
            }
        }

        return gltfMesh;
    }

    /// <summary>
    /// Convert a vertex's BoneWeight into a glTF VertexJoints4 binding.
    /// Falls back to joint 0 with weight 1.0 if no weights are assigned.
    /// </summary>
    private static GLTF.VertexTypes.VertexJoints4 GetVertexJoints(
        HalfEdgeMesh mesh, int vertexId, Dictionary<int, int> boneIdToJointIndex)
    {
        if (mesh.VertexWeights.TryGetValue(vertexId, out var bw))
        {
            bw.GetIndicesAndWeights(out var boneIds, out var weights);
            var bindings = new List<(int, float)>();
            for (int i = 0; i < 4; i++)
            {
                if (weights[i] > 0f && boneIdToJointIndex.TryGetValue(boneIds[i], out var jointIdx))
                    bindings.Add((jointIdx, weights[i]));
            }
            if (bindings.Count > 0)
                return new GLTF.VertexTypes.VertexJoints4(bindings.ToArray());
        }

        // Default: bind entirely to first joint
        return new GLTF.VertexTypes.VertexJoints4(0);
    }

    private static void SaveModel(SCENE.SceneBuilder scene, string path)
    {
        var model = scene.ToGltf2();

        var dir = Path.GetDirectoryName(path) ?? ".";
        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".glb")
                model.SaveGLB(tempPath);
            else
                model.SaveGLTF(tempPath);

            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private static byte[] GetPalettePngBytes(Texture2D paletteTexture)
    {
        if (paletteTexture != null)
        {
            using var ms = new MemoryStream();
            paletteTexture.SaveAsPng(ms, paletteTexture.Width, paletteTexture.Height);
            return ms.ToArray();
        }

        var colors = ObjExporter.GenerateDefaultPaletteColors();
        return PaletteTextureExporter.ToPngBytes(colors, 16, 16);
    }
}
