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

        foreach (var obj in editorScene.Objects)
        {
            var gltfMesh = BuildGltfMesh(obj.Mesh, material, obj.Name);
            var xnaTransform = obj.Transform;
            var transform = new Matrix4x4(
                xnaTransform.M11, xnaTransform.M12, xnaTransform.M13, xnaTransform.M14,
                xnaTransform.M21, xnaTransform.M22, xnaTransform.M23, xnaTransform.M24,
                xnaTransform.M31, xnaTransform.M32, xnaTransform.M33, xnaTransform.M34,
                xnaTransform.M41, xnaTransform.M42, xnaTransform.M43, xnaTransform.M44);
            scene.AddRigidMesh(gltfMesh, transform);
        }

        SaveModel(scene, path);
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
            var paletteUV = mesh.GetFacePaletteUV(face);
            var uv = new Vector2(paletteUV.X, paletteUV.Y);

            for (int i = 1; i < verts.Count - 1; i++)
            {
                var p0 = vertexPositions[verts[0].Id];
                var p1 = vertexPositions[verts[i].Id];
                var p2 = vertexPositions[verts[i + 1].Id];

                var v0 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p0),
                    new GLTF.VertexTypes.VertexTexture1(uv),
                    new GLTF.VertexTypes.VertexEmpty());
                var v1 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p1),
                    new GLTF.VertexTypes.VertexTexture1(uv),
                    new GLTF.VertexTypes.VertexEmpty());
                var v2 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p2),
                    new GLTF.VertexTypes.VertexTexture1(uv),
                    new GLTF.VertexTypes.VertexEmpty());

                primitive.AddTriangle(v0, v1, v2);
            }
        }

        return gltfMesh;
    }

    private static void SaveModel(SCENE.SceneBuilder scene, string path)
    {
        var model = scene.ToGltf2();

        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".glb")
            model.SaveGLB(path);
        else
            model.SaveGLTF(path);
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
