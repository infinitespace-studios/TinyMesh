using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class ObjImportExportTests
{
    [Fact]
    public void RoundTrip_Cube_PreservesVertexAndFaceCounts()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "cube");
            var imported = ObjImporter.Import(path);

            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
            Assert.Equal(mesh.Faces.Count, imported.Faces.Count);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void RoundTrip_Cube_PreservesVertexPositions()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);
            var imported = ObjImporter.Import(path);

            var origPositions = mesh.Vertices
                .Select(v => v.Position)
                .OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z)
                .ToList();
            var importedPositions = imported.Vertices
                .Select(v => v.Position)
                .OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z)
                .ToList();

            Assert.Equal(origPositions.Count, importedPositions.Count);
            for (int i = 0; i < origPositions.Count; i++)
            {
                Assert.Equal(origPositions[i].X, importedPositions[i].X, 4);
                Assert.Equal(origPositions[i].Y, importedPositions[i].Y, 4);
                Assert.Equal(origPositions[i].Z, importedPositions[i].Z, 4);
            }
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Export_Format_HasCommentAndVerticesAndFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);
            var lines = File.ReadAllLines(path);

            Assert.StartsWith("#", lines[0]);
            Assert.Contains(lines, l => l.StartsWith("v "));
            Assert.Contains(lines, l => l.StartsWith("f "));
            Assert.Contains(lines, l => l.StartsWith("vn "));
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void RoundTrip_Plane_PreservesCounts()
    {
        var mesh = PrimitiveFactory.CreatePlane(2, 2, 2, 2);
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);
            var imported = ObjImporter.Import(path);

            Assert.Equal(mesh.Vertices.Count, imported.Vertices.Count);
            Assert.Equal(mesh.Faces.Count, imported.Faces.Count);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Export_CreatesMtlAndPaletteTexture()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);

            var baseName = Path.GetFileNameWithoutExtension(path);
            var dir = Path.GetDirectoryName(path)!;
            var mtlPath = Path.Combine(dir, baseName + ".mtl");
            var pngPath = Path.Combine(dir, baseName + "_palette.png");

            Assert.True(File.Exists(mtlPath), "MTL file should be created");
            Assert.True(File.Exists(pngPath), "Palette PNG should be created");

            var mtlContent = File.ReadAllText(mtlPath);
            Assert.Contains("newmtl palette", mtlContent);
            Assert.Contains("map_Kd", mtlContent);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Export_ObjContainsMtllibAndVtAndUsemtl()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);
            var lines = File.ReadAllLines(path);

            Assert.Contains(lines, l => l.StartsWith("mtllib "));
            Assert.Contains(lines, l => l.StartsWith("vt "));
            Assert.Contains(lines, l => l.StartsWith("usemtl "));
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void RoundTrip_Cube_PreservesPaletteUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Assign distinct UVs to some faces
        mesh.SetFacePaletteUV(mesh.Faces[0], new Vector2(0.2f, 0.3f));
        mesh.SetFacePaletteUV(mesh.Faces[1], new Vector2(0.8f, 0.1f));

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh);
            var result = ObjImporter.ImportWithMaterial(path);

            // Verify UVs preserved
            var origUV0 = mesh.GetFacePaletteUV(mesh.Faces[0]);
            var origUV1 = mesh.GetFacePaletteUV(mesh.Faces[1]);
            var importedUV0 = result.Mesh.GetFacePaletteUV(result.Mesh.Faces[0]);
            var importedUV1 = result.Mesh.GetFacePaletteUV(result.Mesh.Faces[1]);

            Assert.Equal(origUV0.X, importedUV0.X, 4);
            Assert.Equal(origUV0.Y, importedUV0.Y, 4);
            Assert.Equal(origUV1.X, importedUV1.X, 4);
            Assert.Equal(origUV1.Y, importedUV1.Y, 4);

            // Verify texture path resolved
            Assert.NotNull(result.TexturePath);
            Assert.True(File.Exists(result.TexturePath));
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void ImportScene_MultipleObjects_CreatesSeparateMeshes()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube = PrimitiveFactory.CreateCube();
        var plane = PrimitiveFactory.CreatePlane(2, 2, 2, 2);
        scene.AddObject("MyCube", cube);
        scene.AddObject("MyPlane", plane);

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.ExportScene(path, scene);
            var result = ObjImporter.ImportWithMaterial(path);

            Assert.Equal(2, result.Objects.Count);
            Assert.Equal("MyCube", result.Objects[0].Name);
            Assert.Equal("MyPlane", result.Objects[1].Name);
            Assert.Equal(cube.Vertices.Count, result.Objects[0].Mesh.Vertices.Count);
            Assert.Equal(plane.Vertices.Count, result.Objects[1].Mesh.Vertices.Count);
            Assert.Equal(cube.Faces.Count, result.Objects[0].Mesh.Faces.Count);
            Assert.Equal(plane.Faces.Count, result.Objects[1].Mesh.Faces.Count);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void ExportScene_BakesTransformIntoVertexPositions()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cube = PrimitiveFactory.CreateCube();
        var obj = scene.AddObject("Cube", cube);
        obj.Position = new Vector3(10, 20, 30);
        obj.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.ExportScene(path, scene);
            var result = ObjImporter.ImportWithMaterial(path);

            Assert.Single(result.Objects);
            var imported = result.Objects[0].Mesh;

            // All vertex positions should be offset by (10, 20, 30)
            foreach (var v in imported.Vertices)
            {
                // Original cube verts are in [-0.5, 0.5] range, so shifted should be near [9.5, 10.5] etc.
                Assert.True(v.Position.X >= 9.4f && v.Position.X <= 10.6f,
                    $"X={v.Position.X} should be near 10");
                Assert.True(v.Position.Y >= 19.4f && v.Position.Y <= 20.6f,
                    $"Y={v.Position.Y} should be near 20");
                Assert.True(v.Position.Z >= 29.4f && v.Position.Z <= 30.6f,
                    $"Z={v.Position.Z} should be near 30");
            }
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void ImportScene_MultipleObjects_PreservesTransformedPositions()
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

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.ExportScene(path, scene);
            var result = ObjImporter.ImportWithMaterial(path);

            Assert.Equal(2, result.Objects.Count);

            // CubeA at origin: vertices near [-0.5, 0.5]
            var avgA = Vector3.Zero;
            foreach (var v in result.Objects[0].Mesh.Vertices) avgA += v.Position;
            avgA /= result.Objects[0].Mesh.Vertices.Count;
            Assert.Equal(0f, avgA.X, 2);

            // CubeB at x=5: vertices near [4.5, 5.5]
            var avgB = Vector3.Zero;
            foreach (var v in result.Objects[1].Mesh.Vertices) avgB += v.Position;
            avgB /= result.Objects[1].Mesh.Vertices.Count;
            Assert.Equal(5f, avgB.X, 2);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Import_WithMtlAndTexture_ResolvesTexturePath()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "cube");
            var result = ObjImporter.ImportWithMaterial(path);

            Assert.NotNull(result.TexturePath);
            Assert.True(File.Exists(result.TexturePath));
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Import_MissingMtlFile_TexturePathIsNull()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "cube");

            var dir = Path.GetDirectoryName(path)!;
            var baseName = Path.GetFileNameWithoutExtension(path);
            var mtlPath = Path.Combine(dir, baseName + ".mtl");
            File.Delete(mtlPath);

            var result = ObjImporter.ImportWithMaterial(path);

            Assert.Null(result.TexturePath);
            Assert.NotNull(result.Mesh);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Import_MtlWithMissingTexture_TexturePathIsNull()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "cube");

            var dir = Path.GetDirectoryName(path)!;
            var baseName = Path.GetFileNameWithoutExtension(path);
            var pngPath = Path.Combine(dir, baseName + "_palette.png");
            File.Delete(pngPath);

            var result = ObjImporter.ImportWithMaterial(path);

            Assert.Null(result.TexturePath);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Import_MalformedLine_IgnoresUnrecognizedLines()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "# comment\n" +
                "v 0 0 0\n" +
                "v 1 0 0\n" +
                "v 0 1 0\n" +
                "garbage_line with stuff\n" +
                "f 1 2 3\n");

            var mesh = ObjImporter.Import(path);

            Assert.Equal(3, mesh.Vertices.Count);
            Assert.Single(mesh.Faces);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Import_EmptyLinesAndComments_Skipped()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "# Header\n" +
                "\n" +
                "v 0 0 0\n" +
                "# another comment\n" +
                "v 1 0 0\n" +
                "\n" +
                "v 0 1 0\n" +
                "f 1 2 3\n");

            var mesh = ObjImporter.Import(path);

            Assert.Equal(3, mesh.Vertices.Count);
            Assert.Single(mesh.Faces);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void RoundTrip_MultipleObjects_MergesViaImport()
    {
        var scene = new TinyMesh.Editor.Scene();
        var cubeA = PrimitiveFactory.CreateCube();
        var cubeB = PrimitiveFactory.CreateCube();
        scene.AddObject("CubeA", cubeA);
        scene.AddObject("CubeB", cubeB);

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.ExportScene(path, scene);
            var merged = ObjImporter.Import(path);

            Assert.True(merged.Vertices.Count >= cubeA.Vertices.Count);
            Assert.Equal(cubeA.Faces.Count + cubeB.Faces.Count, merged.Faces.Count);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void Import_FaceWithTextureAndNormalIndices_Works()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "v 0 0 0\n" +
                "v 1 0 0\n" +
                "v 0 1 0\n" +
                "vt 0.5 0.5\n" +
                "f 1/1 2/1 3/1\n");

            var mesh = ObjImporter.Import(path);

            Assert.Equal(3, mesh.Vertices.Count);
            Assert.Single(mesh.Faces);

            var uv = mesh.GetFacePaletteUV(mesh.Faces[0]);
            Assert.Equal(0.5f, uv.X, 4);
            Assert.Equal(0.5f, uv.Y, 4);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Import_NegativeVertexIndex_Works()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "v 0 0 0\n" +
                "v 1 0 0\n" +
                "v 0 1 0\n" +
                "f -3 -2 -1\n");

            var mesh = ObjImporter.Import(path);

            Assert.Equal(3, mesh.Vertices.Count);
            Assert.Single(mesh.Faces);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Import_SafeResolvePath_RejectsAbsolutePath()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "mtllib /etc/passwd\n" +
                "v 0 0 0\n" +
                "v 1 0 0\n" +
                "v 0 1 0\n" +
                "f 1 2 3\n");

            Assert.Throws<InvalidDataException>(() => ObjImporter.ImportWithMaterial(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Import_SafeResolvePath_RejectsTraversal()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "test.obj");
        try
        {
            File.WriteAllText(path,
                "mtllib ../../etc/passwd\n" +
                "v 0 0 0\n" +
                "v 1 0 0\n" +
                "v 0 1 0\n" +
                "f 1 2 3\n");

            Assert.Throws<InvalidDataException>(() => ObjImporter.ImportWithMaterial(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void CleanupObjFiles(string objPath)
    {
        if (File.Exists(objPath)) File.Delete(objPath);
        var dir = Path.GetDirectoryName(objPath)!;
        var baseName = Path.GetFileNameWithoutExtension(objPath);
        var mtlPath = Path.Combine(dir, baseName + ".mtl");
        var pngPath = Path.Combine(dir, baseName + "_palette.png");
        if (File.Exists(mtlPath)) File.Delete(mtlPath);
        if (File.Exists(pngPath)) File.Delete(pngPath);
    }
}
