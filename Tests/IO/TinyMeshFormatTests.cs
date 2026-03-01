using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class TinyMeshFormatTests
{
    [Fact]
    public void RoundTrip_SceneWithCube_PreservesVertexPositionsAndFaceCounts()
    {
        var scene = new Scene();
        var mesh = PrimitiveFactory.CreateCube();
        scene.AddObject("TestCube", mesh);
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(scene.Objects.Count, loaded.Objects.Count);
            Assert.Equal("TestCube", loaded.Objects[0].Name);

            var origMesh = scene.Objects[0].Mesh;
            var loadedMesh = loaded.Objects[0].Mesh;

            Assert.Equal(origMesh.Vertices.Count, loadedMesh.Vertices.Count);
            Assert.Equal(origMesh.Faces.Count, loadedMesh.Faces.Count);

            // Verify vertex positions match
            for (int i = 0; i < origMesh.Vertices.Count; i++)
            {
                var origPos = origMesh.Vertices[i].Position;
                var loadedPos = loadedMesh.Vertices[i].Position;
                Assert.Equal(origPos.X, loadedPos.X, 5);
                Assert.Equal(origPos.Y, loadedPos.Y, 5);
                Assert.Equal(origPos.Z, loadedPos.Z, 5);
            }
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_MultipleObjects_PreservesAll()
    {
        var scene = new Scene();
        scene.AddObject("Cube", PrimitiveFactory.CreateCube());
        scene.AddObject("Plane", PrimitiveFactory.CreatePlane());
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(2, loaded.Objects.Count);
            Assert.Equal("Cube", loaded.Objects[0].Name);
            Assert.Equal("Plane", loaded.Objects[1].Name);
            Assert.Equal(scene.Objects[0].Mesh.Vertices.Count, loaded.Objects[0].Mesh.Vertices.Count);
            Assert.Equal(scene.Objects[1].Mesh.Vertices.Count, loaded.Objects[1].Mesh.Vertices.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_PreservesTransform()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Moved", PrimitiveFactory.CreateCube());
        obj.Transform = Matrix.CreateTranslation(1, 2, 3);
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedTransform = loaded.Objects[0].Transform;
            Assert.Equal(1f, loadedTransform.M41, 5);
            Assert.Equal(2f, loadedTransform.M42, 5);
            Assert.Equal(3f, loadedTransform.M43, 5);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_InvalidFile_ThrowsException()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[] { 0, 0, 0, 0 });
            Assert.Throws<InvalidDataException>(() => TinyMeshFormat.Load(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
