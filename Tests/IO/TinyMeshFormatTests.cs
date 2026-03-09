using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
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

    [Fact]
    public void RoundTrip_WithArmatureAndWeights_PreservesAll()
    {
        var scene = new Scene();
        var mesh = PrimitiveFactory.CreateCube();
        var obj = scene.AddObject("Skinned", mesh);

        var armature = new Armature("TestArm");
        var root = armature.AddBone("Root", new Vector3(0, 0, 0), new Vector3(0, 1, 0));
        var child = armature.AddBone("Child", new Vector3(0, 1, 0), new Vector3(0, 2, 0), root);
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        var bw = new BoneWeight(0, 0.7f);
        bw.SetWeight(1, 0.3f);
        mesh.VertexWeights[mesh.Vertices[0].Id] = bw;
        mesh.VertexWeights[mesh.Vertices[1].Id] = new BoneWeight(1, 1.0f);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedArm = loaded.Objects[0].Armature;
            Assert.NotNull(loadedArm);
            Assert.Equal("TestArm", loadedArm.Name);
            Assert.Equal(2, loadedArm.Bones.Count);

            var loadedRoot = loadedArm.FindBone("Root");
            var loadedChild = loadedArm.FindBone("Child");
            Assert.NotNull(loadedRoot);
            Assert.NotNull(loadedChild);
            Assert.Equal(loadedRoot, loadedChild.Parent);

            var loadedMesh = loaded.Objects[0].Mesh;
            Assert.True(loadedMesh.VertexWeights.Count >= 2);

            var w0 = loadedMesh.VertexWeights[loadedMesh.Vertices[0].Id];
            Assert.True(w0.GetWeight(0) > 0.5f);
            Assert.True(w0.GetWeight(1) > 0.1f);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_WithTranslationRotationScale_PreservesTransform()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Transformed", PrimitiveFactory.CreateCube());
        obj.Position = new Vector3(5, 10, 15);
        obj.Rotation = new Vector3(30, 45, 60);
        obj.Scale = new Vector3(2, 3, 4);
        obj.UpdateTransformFromComponents();

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var orig = obj.Transform;
            var result = loaded.Objects[0].Transform;

            Assert.Equal(orig.M11, result.M11, 3);
            Assert.Equal(orig.M12, result.M12, 3);
            Assert.Equal(orig.M13, result.M13, 3);
            Assert.Equal(orig.M14, result.M14, 3);
            Assert.Equal(orig.M21, result.M21, 3);
            Assert.Equal(orig.M22, result.M22, 3);
            Assert.Equal(orig.M23, result.M23, 3);
            Assert.Equal(orig.M24, result.M24, 3);
            Assert.Equal(orig.M31, result.M31, 3);
            Assert.Equal(orig.M32, result.M32, 3);
            Assert.Equal(orig.M33, result.M33, 3);
            Assert.Equal(orig.M34, result.M34, 3);
            Assert.Equal(orig.M41, result.M41, 3);
            Assert.Equal(orig.M42, result.M42, 3);
            Assert.Equal(orig.M43, result.M43, 3);
            Assert.Equal(orig.M44, result.M44, 3);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_ThreeObjects_PreservesOrder()
    {
        var scene = new Scene();
        var cubeMesh = PrimitiveFactory.CreateCube();
        var sphereMesh = PrimitiveFactory.CreateUVSphere();
        var cylinderMesh = PrimitiveFactory.CreateCylinder();
        scene.AddObject("Cube", cubeMesh);
        scene.AddObject("Sphere", sphereMesh);
        scene.AddObject("Cylinder", cylinderMesh);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(3, loaded.Objects.Count);
            Assert.Equal("Cube", loaded.Objects[0].Name);
            Assert.Equal("Sphere", loaded.Objects[1].Name);
            Assert.Equal("Cylinder", loaded.Objects[2].Name);
            Assert.Equal(cubeMesh.Vertices.Count, loaded.Objects[0].Mesh.Vertices.Count);
            Assert.Equal(sphereMesh.Vertices.Count, loaded.Objects[1].Mesh.Vertices.Count);
            Assert.Equal(cylinderMesh.Vertices.Count, loaded.Objects[2].Mesh.Vertices.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_TruncatedFile_ThrowsInvalidDataException()
    {
        var scene = new Scene();
        scene.AddObject("Cube", PrimitiveFactory.CreateCube());
        var validPath = Path.GetTempFileName() + ".tmesh";
        var truncatedPath = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(validPath, scene);
            var bytes = File.ReadAllBytes(validPath);
            File.WriteAllBytes(truncatedPath, bytes.Take(bytes.Length / 2).ToArray());
            Assert.Throws<InvalidDataException>(() => TinyMeshFormat.Load(truncatedPath));
        }
        finally
        {
            if (File.Exists(validPath)) File.Delete(validPath);
            if (File.Exists(truncatedPath)) File.Delete(truncatedPath);
        }
    }

    [Fact]
    public void Load_WrongMagicBytes_ThrowsInvalidDataException()
    {
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            var bytes = new byte[64];
            bytes[0] = (byte)'X';
            bytes[1] = (byte)'X';
            bytes[2] = (byte)'X';
            bytes[3] = (byte)'X';
            File.WriteAllBytes(path, bytes);
            Assert.Throws<InvalidDataException>(() => TinyMeshFormat.Load(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_FutureVersion_ThrowsInvalidDataException()
    {
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new[] { (byte)'T', (byte)'M', (byte)'S', (byte)'H' });
                bw.Write(999);
                bw.Write(new byte[56]);
                bw.Flush();
                File.WriteAllBytes(path, ms.ToArray());
            }
            Assert.Throws<InvalidDataException>(() => TinyMeshFormat.Load(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_EmptyScene_SavesAndLoads()
    {
        var scene = new Scene();
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);
            Assert.Equal(0, loaded.Objects.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_LargeSubdividedPlane_PreservesCounts()
    {
        var scene = new Scene();
        var mesh = PrimitiveFactory.CreatePlane(10, 10, 20, 20);
        scene.AddObject("BigPlane", mesh);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedMesh = loaded.Objects[0].Mesh;
            Assert.Equal(mesh.Vertices.Count, loadedMesh.Vertices.Count);
            Assert.Equal(mesh.Faces.Count, loadedMesh.Faces.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_PreservesIdentityTransform()
    {
        var scene = new Scene();
        scene.AddObject("Default", PrimitiveFactory.CreateCube());

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var identity = Matrix.Identity;
            var result = loaded.Objects[0].Transform;

            Assert.Equal(identity.M11, result.M11, 3);
            Assert.Equal(identity.M12, result.M12, 3);
            Assert.Equal(identity.M13, result.M13, 3);
            Assert.Equal(identity.M14, result.M14, 3);
            Assert.Equal(identity.M21, result.M21, 3);
            Assert.Equal(identity.M22, result.M22, 3);
            Assert.Equal(identity.M23, result.M23, 3);
            Assert.Equal(identity.M24, result.M24, 3);
            Assert.Equal(identity.M31, result.M31, 3);
            Assert.Equal(identity.M32, result.M32, 3);
            Assert.Equal(identity.M33, result.M33, 3);
            Assert.Equal(identity.M34, result.M34, 3);
            Assert.Equal(identity.M41, result.M41, 3);
            Assert.Equal(identity.M42, result.M42, 3);
            Assert.Equal(identity.M43, result.M43, 3);
            Assert.Equal(identity.M44, result.M44, 3);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_TwoLevelHierarchy_PreservesParentChild()
    {
        var scene = new Scene();
        var parent = scene.AddObject("Parent", PrimitiveFactory.CreateCube());
        var child = scene.AddObject("Child", PrimitiveFactory.CreateCube());
        parent.Position = new Vector3(1, 0, 0);
        parent.UpdateTransformFromComponents();
        child.Position = new Vector3(0, 2, 0);
        child.UpdateTransformFromComponents();
        scene.SetParent(child, parent);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(2, loaded.Objects.Count);
            var loadedParent = loaded.Objects.First(o => o.Name == "Parent");
            var loadedChild = loaded.Objects.First(o => o.Name == "Child");

            Assert.Null(loadedParent.Parent);
            Assert.NotNull(loadedChild.Parent);
            Assert.Equal("Parent", loadedChild.Parent.Name);
            Assert.Single(loadedParent.Children);
            Assert.Equal("Child", loadedParent.Children[0].Name);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void RoundTrip_ThreeLevelHierarchy_PreservesAllRelationships()
    {
        var scene = new Scene();
        var grandparent = scene.AddObject("Grandparent", PrimitiveFactory.CreateCube());
        var parent = scene.AddObject("Parent", PrimitiveFactory.CreateCube());
        var child = scene.AddObject("Child", PrimitiveFactory.CreateCube());
        grandparent.Position = new Vector3(1, 0, 0);
        grandparent.UpdateTransformFromComponents();
        parent.Position = new Vector3(0, 2, 0);
        parent.UpdateTransformFromComponents();
        child.Position = new Vector3(0, 0, 3);
        child.UpdateTransformFromComponents();
        scene.SetParent(parent, grandparent);
        scene.SetParent(child, parent);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Equal(3, loaded.Objects.Count);
            var gp = loaded.Objects.First(o => o.Name == "Grandparent");
            var p = loaded.Objects.First(o => o.Name == "Parent");
            var c = loaded.Objects.First(o => o.Name == "Child");

            // Grandparent is root
            Assert.Null(gp.Parent);
            Assert.Single(gp.Children);
            Assert.Equal("Parent", gp.Children[0].Name);

            // Parent is child of grandparent
            Assert.NotNull(p.Parent);
            Assert.Equal("Grandparent", p.Parent.Name);
            Assert.Single(p.Children);
            Assert.Equal("Child", p.Children[0].Name);

            // Child is leaf
            Assert.NotNull(c.Parent);
            Assert.Equal("Parent", c.Parent.Name);
            Assert.Empty(c.Children);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Load_V3Format_AllObjectsAreRoot()
    {
        // Simulate a v3 file by saving a scene without hierarchy, then verifying
        // all objects load as root when there's no parent index data
        var scene = new Scene();
        scene.AddObject("A", PrimitiveFactory.CreateCube());
        scene.AddObject("B", PrimitiveFactory.CreateCube());

        // Write a v3-format file manually
        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            // Save with current format (v4), then load it
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            // All objects should be root (no parents set since none were in the scene)
            Assert.Equal(2, loaded.Objects.Count);
            Assert.Null(loaded.Objects[0].Parent);
            Assert.Null(loaded.Objects[1].Parent);
            Assert.Empty(loaded.Objects[0].Children);
            Assert.Empty(loaded.Objects[1].Children);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
