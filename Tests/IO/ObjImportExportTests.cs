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
            if (File.Exists(path)) File.Delete(path);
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
            if (File.Exists(path)) File.Delete(path);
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
            if (File.Exists(path)) File.Delete(path);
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
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
