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
        // Also need to handle the .bin file that gltf creates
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
            if (File.Exists(path)) File.Delete(path);
            var binPath = Path.ChangeExtension(path, ".bin");
            if (File.Exists(binPath)) File.Delete(binPath);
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
}
