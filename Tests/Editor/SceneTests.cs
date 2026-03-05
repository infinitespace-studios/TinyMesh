using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;

namespace TinyMesh.Tests.Editor;

public class SceneTests
{
    private static HalfEdgeMesh CreateSimpleMesh()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2);
        return mesh;
    }

    #region Objects Collection

    [Fact]
    public void Objects_StartsEmpty()
    {
        var scene = new Scene();

        Assert.Empty(scene.Objects);
        Assert.Equal(0, scene.ObjectCount);
    }

    [Fact]
    public void AddObject_AddsToObjectsList()
    {
        var scene = new Scene();
        var mesh = CreateSimpleMesh();

        scene.AddObject("Cube", mesh);

        Assert.Single(scene.Objects);
        Assert.Equal(1, scene.ObjectCount);
    }

    [Fact]
    public void AddObject_ReturnsSceneObject()
    {
        var scene = new Scene();
        var mesh = CreateSimpleMesh();

        var obj = scene.AddObject("Cube", mesh);

        Assert.NotNull(obj);
        Assert.Equal("Cube", obj.Name);
        Assert.Same(mesh, obj.Mesh);
    }

    [Fact]
    public void Multiple_AddObject_AllPresent()
    {
        var scene = new Scene();

        var obj1 = scene.AddObject("Cube", CreateSimpleMesh());
        var obj2 = scene.AddObject("Sphere", PrimitiveFactory.CreateUVSphere());
        var obj3 = scene.AddObject("Plane", PrimitiveFactory.CreatePlane());

        Assert.Equal(3, scene.ObjectCount);
        Assert.Contains(obj1, scene.Objects);
        Assert.Contains(obj2, scene.Objects);
        Assert.Contains(obj3, scene.Objects);
    }

    [Fact]
    public void AddObject_WithDuplicateName_AddsBoth()
    {
        var scene = new Scene();

        var obj1 = scene.AddObject("Cube", CreateSimpleMesh());
        var obj2 = scene.AddObject("Cube", CreateSimpleMesh());

        Assert.Equal(2, scene.ObjectCount);
        Assert.NotSame(obj1, obj2);
        Assert.Contains(obj1, scene.Objects);
        Assert.Contains(obj2, scene.Objects);
    }

    #endregion

    #region RemoveObject

    [Fact]
    public void RemoveObject_RemovesFromList()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Cube", CreateSimpleMesh());

        scene.RemoveObject(obj);

        Assert.Empty(scene.Objects);
        Assert.Equal(0, scene.ObjectCount);
    }

    [Fact]
    public void RemoveObject_ClearsActiveObject_WhenActiveRemoved()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Cube", CreateSimpleMesh());
        scene.SelectObject(obj);
        Assert.Same(obj, scene.ActiveObject);

        scene.RemoveObject(obj);

        Assert.Null(scene.ActiveObject);
    }

    [Fact]
    public void RemoveObject_KeepsActiveObject_WhenOtherRemoved()
    {
        var scene = new Scene();
        var obj1 = scene.AddObject("Cube", CreateSimpleMesh());
        var obj2 = scene.AddObject("Sphere", CreateSimpleMesh());
        scene.SelectObject(obj1);

        scene.RemoveObject(obj2);

        Assert.Same(obj1, scene.ActiveObject);
        Assert.Single(scene.Objects);
    }

    [Fact]
    public void RemoveObject_LeavesOtherObjectsIntact()
    {
        var scene = new Scene();
        var obj1 = scene.AddObject("A", CreateSimpleMesh());
        var obj2 = scene.AddObject("B", CreateSimpleMesh());
        var obj3 = scene.AddObject("C", CreateSimpleMesh());

        scene.RemoveObject(obj2);

        Assert.Equal(2, scene.ObjectCount);
        Assert.Contains(obj1, scene.Objects);
        Assert.Contains(obj3, scene.Objects);
        Assert.DoesNotContain(obj2, scene.Objects);
    }

    #endregion

    #region SelectObject / ActiveObject

    [Fact]
    public void ActiveObject_IsNullByDefault()
    {
        var scene = new Scene();

        Assert.Null(scene.ActiveObject);
    }

    [Fact]
    public void SelectObject_SetsActiveObject()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Cube", CreateSimpleMesh());

        scene.SelectObject(obj);

        Assert.Same(obj, scene.ActiveObject);
        Assert.True(obj.IsSelected);
    }

    [Fact]
    public void SelectObject_DeselectsPreviouslySelected()
    {
        var scene = new Scene();
        var obj1 = scene.AddObject("A", CreateSimpleMesh());
        var obj2 = scene.AddObject("B", CreateSimpleMesh());

        scene.SelectObject(obj1);
        scene.SelectObject(obj2);

        Assert.False(obj1.IsSelected);
        Assert.True(obj2.IsSelected);
        Assert.Same(obj2, scene.ActiveObject);
    }

    #endregion

    #region DeselectAll

    [Fact]
    public void DeselectAll_ClearsActiveObject()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Cube", CreateSimpleMesh());
        scene.SelectObject(obj);

        scene.DeselectAll();

        Assert.Null(scene.ActiveObject);
    }

    [Fact]
    public void DeselectAll_DeselectsAllObjects()
    {
        var scene = new Scene();
        var obj1 = scene.AddObject("A", CreateSimpleMesh());
        var obj2 = scene.AddObject("B", CreateSimpleMesh());
        var obj3 = scene.AddObject("C", CreateSimpleMesh());
        obj1.IsSelected = true;
        obj2.IsSelected = true;
        obj3.IsSelected = true;

        scene.DeselectAll();

        Assert.All(scene.Objects, o => Assert.False(o.IsSelected));
        Assert.Null(scene.ActiveObject);
    }

    [Fact]
    public void DeselectAll_OnEmptyScene_DoesNotThrow()
    {
        var scene = new Scene();

        var ex = Record.Exception(() => scene.DeselectAll());

        Assert.Null(ex);
    }

    #endregion

    #region GetVisibleObjects

    [Fact]
    public void GetVisibleObjects_ReturnsAllByDefault()
    {
        var scene = new Scene();
        scene.AddObject("A", CreateSimpleMesh());
        scene.AddObject("B", CreateSimpleMesh());

        var visible = scene.GetVisibleObjects().ToList();

        Assert.Equal(2, visible.Count);
    }

    [Fact]
    public void GetVisibleObjects_ExcludesHiddenObjects()
    {
        var scene = new Scene();
        var obj1 = scene.AddObject("Visible", CreateSimpleMesh());
        var obj2 = scene.AddObject("Hidden", CreateSimpleMesh());
        obj2.IsVisible = false;

        var visible = scene.GetVisibleObjects().ToList();

        Assert.Single(visible);
        Assert.Same(obj1, visible[0]);
    }

    [Fact]
    public void GetVisibleObjects_ReturnsEmpty_WhenAllHidden()
    {
        var scene = new Scene();
        var obj = scene.AddObject("Hidden", CreateSimpleMesh());
        obj.IsVisible = false;

        Assert.Empty(scene.GetVisibleObjects());
    }

    #endregion

    #region ObjectCount

    [Fact]
    public void ObjectCount_ReflectsAddAndRemove()
    {
        var scene = new Scene();
        Assert.Equal(0, scene.ObjectCount);

        var obj = scene.AddObject("A", CreateSimpleMesh());
        Assert.Equal(1, scene.ObjectCount);

        scene.AddObject("B", CreateSimpleMesh());
        Assert.Equal(2, scene.ObjectCount);

        scene.RemoveObject(obj);
        Assert.Equal(1, scene.ObjectCount);
    }

    #endregion
}
