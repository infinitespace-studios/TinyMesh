using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TinyMesh.Core.Mesh;
using GLTF = SharpGLTF.Geometry;
using MATERIAL = SharpGLTF.Materials;
using SCENE = SharpGLTF.Scenes;

namespace TinyMesh.IO;

using VertexBuilder = GLTF.VertexTypes.VertexPosition;
using VertexGeometry = GLTF.VertexBuilder<
    GLTF.VertexTypes.VertexPosition,
    GLTF.VertexTypes.VertexColor1,
    GLTF.VertexTypes.VertexEmpty>;

public static class GltfExporter
{
    public static void Export(string path, HalfEdgeMesh mesh, string name = "mesh")
    {
        var material = new MATERIAL.MaterialBuilder("default")
            .WithDoubleSide(true)
            .WithMetallicRoughnessShader()
            .WithBaseColor(new Vector4(0.8f, 0.8f, 0.8f, 1.0f));

        var gltfMesh = new GLTF.MeshBuilder<
            GLTF.VertexTypes.VertexPosition,
            GLTF.VertexTypes.VertexColor1,
            GLTF.VertexTypes.VertexEmpty>(name);

        var primitive = gltfMesh.UsePrimitive(material);

        // Build vertex position lookup
        var vertexPositions = new Dictionary<int, Vector3>();
        foreach (var v in mesh.Vertices)
            vertexPositions[v.Id] = new Vector3(v.Position.X, v.Position.Y, v.Position.Z);

        // Triangulate each face and add to glTF
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            var normal = new Vector3(face.Normal.X, face.Normal.Y, face.Normal.Z);

            // Fan triangulation from first vertex
            for (int i = 1; i < verts.Count - 1; i++)
            {
                var p0 = vertexPositions[verts[0].Id];
                var p1 = vertexPositions[verts[i].Id];
                var p2 = vertexPositions[verts[i + 1].Id];

                var color = new Vector4(0.8f, 0.8f, 0.8f, 1.0f);

                var v0 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p0),
                    new GLTF.VertexTypes.VertexColor1(color),
                    new GLTF.VertexTypes.VertexEmpty());
                var v1 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p1),
                    new GLTF.VertexTypes.VertexColor1(color),
                    new GLTF.VertexTypes.VertexEmpty());
                var v2 = new VertexGeometry(
                    new GLTF.VertexTypes.VertexPosition(p2),
                    new GLTF.VertexTypes.VertexColor1(color),
                    new GLTF.VertexTypes.VertexEmpty());

                primitive.AddTriangle(v0, v1, v2);
            }
        }

        var scene = new SCENE.SceneBuilder();
        scene.AddRigidMesh(gltfMesh, System.Numerics.Matrix4x4.Identity);

        var model = scene.ToGltf2();

        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".glb")
            model.SaveGLB(path);
        else
            model.SaveGLTF(path);
    }
}
