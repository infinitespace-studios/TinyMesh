using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class GltfImportExportTests
{
    [Fact]
    public void RoundTrip_CubeGlb_PreservesVertexCount()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "cube");
            var imported = GltfImporter.Import(path);

            // Vertices should match (merged by position)
            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
            // Faces will be triangulated: cube has 6 quads → 12 triangles
            Assert.True(imported.Faces.Count >= mesh.Faces.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_CubeGltf_PreservesVertexCount()
    {
        var path = Path.GetTempFileName() + ".gltf";
        try
        {
            var mesh = PrimitiveFactory.CreateCube();
            GltfExporter.Export(path, mesh, "cube");
            var imported = GltfImporter.Import(path);

            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
            Assert.True(imported.Faces.Count >= mesh.Faces.Count);
        }
        finally
        {
            CleanupGltfFiles(path);
        }
    }

    [Fact]
    public void Export_Glb_CreatesFile()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh);
            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_Glb_PreservesPaletteUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        mesh.SetFacePaletteUV(mesh.Faces[0], new Vector2(0.2f, 0.3f));
        mesh.SetFacePaletteUV(mesh.Faces[1], new Vector2(0.8f, 0.1f));

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "cube");
            var result = GltfImporter.ImportWithMaterial(path);

            // GLB triangulates quads, so we need to check by matching UVs
            // Face 0 (quad) becomes triangles 0 and 1, face 1 becomes triangles 2 and 3
            // glTF import now stores per-corner UVs; read the first corner of each face
            var uv0 = result.Mesh.GetCornerUV(result.Mesh.Faces[0].Edge);
            var uv2 = result.Mesh.GetCornerUV(result.Mesh.Faces[2].Edge);

            Assert.Equal(0.2f, uv0.X, 3);
            Assert.Equal(0.3f, uv0.Y, 3);
            Assert.Equal(0.8f, uv2.X, 3);
            Assert.Equal(0.1f, uv2.Y, 3);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_Glb_ContainsTextureData()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.NotNull(result.TextureData);
            Assert.True(result.TextureData.Length > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_Gltf_ContainsTextureData()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".gltf";
        try
        {
            GltfExporter.Export(path, mesh);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.NotNull(result.TextureData);
            Assert.True(result.TextureData.Length > 0);
        }
        finally
        {
            CleanupGltfFiles(path);
        }
    }

    [Fact]
    public void ExportScene_MultipleObjects_Glb_RoundTrip()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube1 = PrimitiveFactory.CreateCube();
        var cube2 = PrimitiveFactory.CreateCube();
        var obj1 = scene.AddObject("CubeA", cube1);
        var obj2 = scene.AddObject("CubeB", cube2);
        obj1.Position = new Vector3(0, 0, 0);
        obj1.UpdateTransformFromComponents();
        obj2.Position = new Vector3(5, 0, 0);
        obj2.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.Equal(2, result.Objects.Count);

            // Both should have correct mesh data
            Assert.True(result.Objects[0].Mesh.Vertices.Count > 0);
            Assert.True(result.Objects[1].Mesh.Vertices.Count > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportScene_PreservesTransforms_Glb()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube = PrimitiveFactory.CreateCube();
        var obj = scene.AddObject("Cube", cube);
        obj.Position = new Vector3(10, 20, 30);
        obj.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.Single(result.Objects);
            var imported = result.Objects[0];

            // glTF preserves transforms in the node — check the translation component
            var t = imported.Transform;
            Assert.Equal(10f, t.Translation.X, 1);
            Assert.Equal(20f, t.Translation.Y, 1);
            Assert.Equal(30f, t.Translation.Z, 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportScene_MultipleObjects_PreservesDistinctPositions_Glb()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube1 = PrimitiveFactory.CreateCube();
        var cube2 = PrimitiveFactory.CreateCube();
        var obj1 = scene.AddObject("CubeA", cube1);
        var obj2 = scene.AddObject("CubeB", cube2);
        obj1.Position = new Vector3(0, 0, 0);
        obj1.UpdateTransformFromComponents();
        obj2.Position = new Vector3(5, 0, 0);
        obj2.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.Equal(2, result.Objects.Count);

            // Object A at origin
            Assert.Equal(0f, result.Objects[0].Transform.Translation.X, 1);
            // Object B at x=5
            Assert.Equal(5f, result.Objects[1].Transform.Translation.X, 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_CubeGlb_FaceCountMatchesTriangulated()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "cube");
            var imported = GltfImporter.Import(path);

            // Cube has 6 quad faces → 12 triangles after glTF round-trip
            Assert.Equal(12, imported.Faces.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_SphereGlb_PreservesVertexCount()
    {
        var mesh = PrimitiveFactory.CreateUVSphere();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "sphere");
            var imported = GltfImporter.Import(path);

            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_CylinderGlb_PreservesVertexCount()
    {
        var mesh = PrimitiveFactory.CreateCylinder();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "cylinder");
            var imported = GltfImporter.Import(path);

            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportScene_WithArmatureAndWeights_Glb_RoundTrip()
    {
        var scene = new TinyMesh.Editor.Scene();
        var mesh = PrimitiveFactory.CreateCube();
        var obj = scene.AddObject("Cube", mesh);

        var armature = new Armature("TestArm");
        var root = armature.AddBone("Root", new Vector3(0, 0, 0), new Vector3(0, 1, 0));
        armature.AddBone("Child", new Vector3(0, 1, 0), new Vector3(0, 2, 0), root);
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        mesh.VertexWeights[mesh.Vertices[0].Id] = new BoneWeight(0, 1.0f);

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.True(File.Exists(path));
            Assert.Single(result.Objects);
            Assert.NotNull(result.Objects[0].Armature);
            Assert.Equal(2, result.Objects[0].Armature.Bones.Count);
            Assert.True(result.Objects[0].Mesh.Vertices.Count > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportScene_WithRotationAndScale_Glb()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube = PrimitiveFactory.CreateCube();
        var obj = scene.AddObject("Cube", cube);
        obj.Position = new Vector3(1, 2, 3);
        obj.Rotation = new Vector3(0, 45, 0);
        obj.Scale = new Vector3(2, 2, 2);
        obj.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.Single(result.Objects);
            var t = result.Objects[0].Transform;
            Assert.NotEqual(Matrix.Identity, t);
            Assert.Equal(1f, t.Translation.X, 1);
            Assert.Equal(2f, t.Translation.Y, 1);
            Assert.Equal(3f, t.Translation.Z, 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Import_SingleObjectResult_ReturnsMeshDirectly()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "cube");
            var imported = GltfImporter.Import(path);

            Assert.NotNull(imported);
            Assert.True(imported.Vertices.Count > 0);
            Assert.True(imported.Faces.Count > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Import_MultipleObjects_MergesMeshes()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cubeA = PrimitiveFactory.CreateCube();
        var cubeB = PrimitiveFactory.CreateCube();
        var objA = scene.AddObject("CubeA", cubeA);
        var objB = scene.AddObject("CubeB", cubeB);
        objA.Position = new Vector3(0, 0, 0);
        objA.UpdateTransformFromComponents();
        objB.Position = new Vector3(10, 0, 0);
        objB.UpdateTransformFromComponents();

        var singleCubeVertexCount = cubeA.Vertices.Count;
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var merged = GltfImporter.Import(path);

            Assert.True(merged.Vertices.Count >= singleCubeVertexCount);
            Assert.True(merged.Faces.Count > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ExportScene_WithHierarchy_PreservesParentChild_Glb()
    {
        var scene = new TinyMesh.Editor.Scene();
        var parentObj = scene.AddObject("Parent", PrimitiveFactory.CreateCube());
        var childObj = scene.AddObject("Child", PrimitiveFactory.CreateCube());
        parentObj.Position = new Vector3(5, 0, 0);
        parentObj.UpdateTransformFromComponents();
        childObj.Position = new Vector3(0, 3, 0);
        childObj.UpdateTransformFromComponents();
        scene.SetParent(childObj, parentObj);

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.ExportScene(path, scene);
            var result = GltfImporter.ImportWithMaterial(path);

            Assert.Equal(2, result.Objects.Count);
            var importedParent = result.Objects.First(o => o.Name == "Parent");
            var importedChild = result.Objects.First(o => o.Name == "Child");

            // Child should reference parent
            Assert.Null(importedParent.ParentName);
            Assert.Equal("Parent", importedChild.ParentName);

            // Local transforms should be preserved
            Assert.Equal(5f, importedParent.Transform.Translation.X, 1);
            Assert.Equal(3f, importedChild.Transform.Translation.Y, 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void CleanupGltfFiles(string gltfPath)
    {
        if (File.Exists(gltfPath)) File.Delete(gltfPath);
        var binPath = Path.ChangeExtension(gltfPath, ".bin");
        if (File.Exists(binPath)) File.Delete(binPath);
        // SharpGLTF may write texture files alongside .gltf
        var dir = Path.GetDirectoryName(gltfPath)!;
        foreach (var png in Directory.GetFiles(dir, "*.png"))
        {
            var name = Path.GetFileName(png);
            if (name.Contains("palette") || name.StartsWith(Path.GetFileNameWithoutExtension(gltfPath)))
                File.Delete(png);
        }
    }
}
