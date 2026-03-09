using Xunit;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.Tests.Core;

public class SetParentCommandTests
{
    private Scene CreateScene()
    {
        var scene = new Scene();
        return scene;
    }

    [Fact]
    public void Execute_SetsParent()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        var child = scene.AddObject("Child", new HalfEdgeMesh());

        var cmd = new SetParentCommand(scene, child, parent);
        cmd.Execute();

        Assert.Equal(parent, child.Parent);
        Assert.Contains(child, parent.Children);
    }

    [Fact]
    public void Undo_RestoresOriginalParent()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        var child = scene.AddObject("Child", new HalfEdgeMesh());

        var cmd = new SetParentCommand(scene, child, parent);
        cmd.Execute();
        cmd.Undo();

        Assert.Null(child.Parent);
        Assert.DoesNotContain(child, parent.Children);
    }

    [Fact]
    public void Execute_PreservesWorldPosition()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        parent.Position = new Vector3(10, 0, 0);
        parent.UpdateTransformFromComponents();

        var child = scene.AddObject("Child", new HalfEdgeMesh());
        child.Position = new Vector3(15, 0, 0);
        child.UpdateTransformFromComponents();

        var worldPosBefore = child.WorldTransform.Translation;
        var cmd = new SetParentCommand(scene, child, parent);
        cmd.Execute();
        var worldPosAfter = child.WorldTransform.Translation;

        Assert.Equal(worldPosBefore.X, worldPosAfter.X, 2);
        Assert.Equal(worldPosBefore.Y, worldPosAfter.Y, 2);
        Assert.Equal(worldPosBefore.Z, worldPosAfter.Z, 2);
    }

    [Fact]
    public void Undo_RestoresLocalTransform()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        parent.Position = new Vector3(10, 0, 0);
        parent.UpdateTransformFromComponents();

        var child = scene.AddObject("Child", new HalfEdgeMesh());
        child.Position = new Vector3(15, 0, 0);
        child.UpdateTransformFromComponents();

        var cmd = new SetParentCommand(scene, child, parent);
        cmd.Execute();
        cmd.Undo();

        Assert.Equal(15f, child.Position.X, 2);
        Assert.Equal(0f, child.Position.Y, 2);
    }

    [Fact]
    public void Unparent_SetsParentToNull()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        var child = scene.AddObject("Child", new HalfEdgeMesh());
        scene.SetParent(child, parent);

        var cmd = new SetParentCommand(scene, child, null);
        cmd.Execute();

        Assert.Null(child.Parent);
    }

    [Fact]
    public void Unparent_Undo_RestoresParent()
    {
        var scene = CreateScene();
        var parent = scene.AddObject("Parent", new HalfEdgeMesh());
        var child = scene.AddObject("Child", new HalfEdgeMesh());
        scene.SetParent(child, parent);

        var cmd = new SetParentCommand(scene, child, null);
        cmd.Execute();
        cmd.Undo();

        Assert.Equal(parent, child.Parent);
        Assert.Contains(child, parent.Children);
    }
}
