using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class UVIOTests
{
    private static HalfEdgeMesh CreateCubeWithCornerUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        // Assign distinct per-corner UVs to each face corner
        foreach (var face in mesh.Faces)
        {
            var edges = face.GetEdges().ToList();
            for (int i = 0; i < edges.Count; i++)
            {
                float u = (face.Id * 4 + i) / (float)(mesh.Faces.Count * 4);
                float v = (i + 1) / (float)(edges.Count + 1);
                mesh.SetCornerUV(edges[i], new Vector2(u, v));
            }
        }
        return mesh;
    }

    [Fact]
    public void TmeshFormat_RoundTrip_PreservesCornerUVs()
    {
        var scene = new Scene();
        var mesh = CreateCubeWithCornerUVs();
        scene.AddObject("UVCube", mesh);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedMesh = loaded.Objects[0].Mesh;
            Assert.True(loadedMesh.HasPerVertexUVs);
            Assert.Equal(mesh.HalfEdgeUVs.Count, loadedMesh.HalfEdgeUVs.Count);

            // Verify each face's corner UVs match
            for (int fi = 0; fi < mesh.Faces.Count; fi++)
            {
                var origEdges = mesh.Faces[fi].GetEdges().ToList();
                var loadedEdges = loadedMesh.Faces[fi].GetEdges().ToList();
                Assert.Equal(origEdges.Count, loadedEdges.Count);

                for (int ci = 0; ci < origEdges.Count; ci++)
                {
                    var origUV = mesh.GetCornerUV(origEdges[ci]);
                    var loadedUV = loadedMesh.GetCornerUV(loadedEdges[ci]);
                    Assert.Equal(origUV.X, loadedUV.X, 5);
                    Assert.Equal(origUV.Y, loadedUV.Y, 5);
                }
            }
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void TmeshFormat_V4File_LoadsWithoutUVs()
    {
        // Save a scene without per-corner UVs (simulates v4 behavior)
        var scene = new Scene();
        var mesh = PrimitiveFactory.CreateCube();
        // No SetCornerUV calls — palette mode only
        scene.AddObject("PlainCube", mesh);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            // Save as current format (v5), but with no HalfEdgeUVs
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedMesh = loaded.Objects[0].Mesh;
            Assert.False(loadedMesh.HasPerVertexUVs);
            Assert.Empty(loadedMesh.HalfEdgeUVs);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void TmeshFormat_RoundTrip_MixedUVAndNonUVObjects()
    {
        var scene = new Scene();
        var meshWithUVs = CreateCubeWithCornerUVs();
        var meshWithout = PrimitiveFactory.CreateCube();
        scene.AddObject("WithUVs", meshWithUVs);
        scene.AddObject("WithoutUVs", meshWithout);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(2, loaded.Objects.Count);
            Assert.True(loaded.Objects[0].Mesh.HasPerVertexUVs);
            Assert.False(loaded.Objects[1].Mesh.HasPerVertexUVs);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void GltfExport_RoundTrip_PreservesPerCornerUVs()
    {
        var mesh = CreateCubeWithCornerUVs();
        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "uvcube");
            var imported = GltfImporter.Import(path);

            // glTF triangulates quads, so face count differs but UVs should survive
            Assert.True(imported.HasPerVertexUVs);

            // Verify at least some UVs are non-zero
            var nonZeroUVs = imported.HalfEdgeUVs.Values
                .Where(uv => uv.X != 0 || uv.Y != 0).ToList();
            Assert.True(nonZeroUVs.Count > 0, "Expected some non-zero UVs after glTF round-trip");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void GltfExport_PaletteUVs_StillWork()
    {
        var mesh = PrimitiveFactory.CreateCube();
        mesh.SetFacePaletteUV(mesh.Faces[0], new Vector2(0.3f, 0.7f));

        var path = Path.GetTempFileName() + ".glb";
        try
        {
            GltfExporter.Export(path, mesh, "palettecube");
            var imported = GltfImporter.Import(path);

            // Should import successfully with UVs
            Assert.NotNull(imported);
            Assert.True(imported.Faces.Count > 0);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ObjExport_RoundTrip_PreservesPerCornerUVs()
    {
        var mesh = CreateCubeWithCornerUVs();
        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "uvcube");
            var result = ObjImporter.ImportWithMaterial(path);
            var imported = result.Mesh;

            Assert.True(imported.HasPerVertexUVs);

            // Verify face count matches
            Assert.Equal(mesh.Faces.Count, imported.Faces.Count);

            // Verify per-corner UVs match
            for (int fi = 0; fi < mesh.Faces.Count; fi++)
            {
                var origEdges = mesh.Faces[fi].GetEdges().ToList();
                var importedEdges = imported.Faces[fi].GetEdges().ToList();
                Assert.Equal(origEdges.Count, importedEdges.Count);

                for (int ci = 0; ci < origEdges.Count; ci++)
                {
                    var origUV = mesh.GetCornerUV(origEdges[ci]);
                    var importedUV = imported.GetCornerUV(importedEdges[ci]);
                    Assert.Equal(origUV.X, importedUV.X, 4);
                    Assert.Equal(origUV.Y, importedUV.Y, 4);
                }
            }
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void ObjExport_PaletteUVs_RoundTrip()
    {
        var mesh = PrimitiveFactory.CreateCube();
        mesh.SetFacePaletteUV(mesh.Faces[0], new Vector2(0.2f, 0.3f));
        mesh.SetFacePaletteUV(mesh.Faces[1], new Vector2(0.5f, 0.8f));

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.Export(path, mesh, "cube");
            var result = ObjImporter.ImportWithMaterial(path);
            var imported = result.Mesh;

            // Palette UVs: all corners of a face share the same UV, imported as palette
            var origUV0 = mesh.GetFacePaletteUV(mesh.Faces[0]);
            var importedUV0 = imported.GetFacePaletteUV(imported.Faces[0]);
            Assert.Equal(origUV0.X, importedUV0.X, 4);
            Assert.Equal(origUV0.Y, importedUV0.Y, 4);

            var origUV1 = mesh.GetFacePaletteUV(mesh.Faces[1]);
            var importedUV1 = imported.GetFacePaletteUV(imported.Faces[1]);
            Assert.Equal(origUV1.X, importedUV1.X, 4);
            Assert.Equal(origUV1.Y, importedUV1.Y, 4);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    [Fact]
    public void ObjExport_SceneWithCornerUVs_RoundTrip()
    {
        var scene = new Scene();
        var mesh = CreateCubeWithCornerUVs();
        scene.AddObject("UVCube", mesh);

        var path = Path.GetTempFileName() + ".obj";
        try
        {
            ObjExporter.ExportScene(path, scene);
            var result = ObjImporter.ImportWithMaterial(path);

            Assert.True(result.Objects.Count > 0);
            var imported = result.Objects[0].Mesh;
            Assert.True(imported.HasPerVertexUVs);
        }
        finally
        {
            CleanupObjFiles(path);
        }
    }

    private static void CleanupObjFiles(string objPath)
    {
        if (File.Exists(objPath)) File.Delete(objPath);
        var baseName = Path.GetFileNameWithoutExtension(objPath);
        var dir = Path.GetDirectoryName(objPath) ?? ".";
        var mtlPath = Path.Combine(dir, baseName + ".mtl");
        var pngPath = Path.Combine(dir, baseName + "_palette.png");
        if (File.Exists(mtlPath)) File.Delete(mtlPath);
        if (File.Exists(pngPath)) File.Delete(pngPath);
    }
}
