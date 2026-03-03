using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class ArmatureIOTests
{
    [Fact]
    public void SaveLoad_WithArmature_PreservesBoneHierarchy()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Test", PrimitiveFactory.CreateCube());

        var armature = new Armature("TestArm");
        var root = armature.AddBone("Root", new Vector3(0, 0, 0), new Vector3(0, 1, 0));
        var child = armature.AddBone("Child", new Vector3(0, 1, 0), new Vector3(0, 2, 0), root);
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Single(loaded.Objects);
            var loadedObj = loaded.Objects[0];
            Assert.NotNull(loadedObj.Armature);
            Assert.Equal("TestArm", loadedObj.Armature.Name);
            Assert.Equal(2, loadedObj.Armature.Bones.Count);

            var loadedRoot = loadedObj.Armature.FindBone("Root");
            var loadedChild = loadedObj.Armature.FindBone("Child");
            Assert.NotNull(loadedRoot);
            Assert.NotNull(loadedChild);
            Assert.Null(loadedRoot.Parent);
            Assert.Equal(loadedRoot, loadedChild.Parent);
            Assert.Single(loadedRoot.Children);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SaveLoad_WithArmature_PreservesBonePositions()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Test", PrimitiveFactory.CreateCube());

        var armature = new Armature("Arm");
        armature.AddBone("Spine", new Vector3(0, 0.5f, 0), new Vector3(0, 1.5f, 0));
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var bone = loaded.Objects[0].Armature!.FindBone("Spine");
            Assert.NotNull(bone);
            Assert.Equal(0.5f, bone.HeadPosition.Y, 3);
            Assert.Equal(1.5f, bone.TailPosition.Y, 3);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SaveLoad_WithVertexWeights_PreservesWeights()
    {
        var scene = new Scene();
        var mesh = PrimitiveFactory.CreatePlane();
        var obj = scene.AddObject("Test", mesh);

        var armature = new Armature("Arm");
        armature.AddBone("Bone0", Vector3.Zero, Vector3.UnitY);
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        var firstVert = mesh.Vertices[0];
        mesh.VertexWeights[firstVert.Id] = new BoneWeight(0, 1.0f);

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var loadedMesh = loaded.Objects[0].Mesh;
            Assert.True(loadedMesh.VertexWeights.Count > 0);
            bool foundWeight = false;
            foreach (var kvp in loadedMesh.VertexWeights)
            {
                if (kvp.Value.GetWeight(0) > 0.9f)
                {
                    foundWeight = true;
                    break;
                }
            }
            Assert.True(foundWeight, "Should find vertex weight for bone 0");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SaveLoad_WithoutArmature_StillWorks()
    {
        var scene = new Scene();
        scene.AddObject("Cube", PrimitiveFactory.CreateCube());

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            Assert.Single(loaded.Objects);
            Assert.Null(loaded.Objects[0].Armature);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SaveLoad_MultipleBonesDeepHierarchy()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Test", PrimitiveFactory.CreateCube());

        var armature = new Armature("DeepArm");
        var b1 = armature.AddBone("Hip", new Vector3(0, 0, 0), new Vector3(0, 0.5f, 0));
        var b2 = armature.AddBone("Spine", new Vector3(0, 0.5f, 0), new Vector3(0, 1, 0), b1);
        var b3 = armature.AddBone("Chest", new Vector3(0, 1, 0), new Vector3(0, 1.5f, 0), b2);
        var b4 = armature.AddBone("Head", new Vector3(0, 1.5f, 0), new Vector3(0, 2, 0), b3);
        armature.ComputeBindMatrices();
        obj.Armature = armature;

        var path = Path.GetTempFileName() + ".tmesh";
        try
        {
            TinyMeshFormat.Save(path, scene);
            var loaded = TinyMeshFormat.Load(path);

            var arm = loaded.Objects[0].Armature;
            Assert.NotNull(arm);
            Assert.Equal(4, arm.Bones.Count);

            var head = arm.FindBone("Head");
            Assert.NotNull(head);
            Assert.Equal("Chest", head.Parent?.Name);
            Assert.Equal("Spine", head.Parent?.Parent?.Name);
            Assert.Equal("Hip", head.Parent?.Parent?.Parent?.Name);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
