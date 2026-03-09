using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class SceneManagementTests : IntegrationTestBase
{
    public SceneManagementTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void AddCube_CreatesObjectWith8Verts6Faces()
    {
        ResetScene();
        var result = Execute("add_cube");
        AssertSuccess(result);
        AssertObjectCount(1);
        AssertObjectExists("Cube");
        AssertVertexCount("Cube", 8);
        AssertFaceCount("Cube", 6);
    }

    [Fact]
    public void AddMultiplePrimitives_AllListed()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("add_cylinder"));
        AssertObjectCount(3);
        AssertObjectExists("Cube");
        AssertObjectExists("Sphere");
        AssertObjectExists("Cylinder");
    }

    [Fact]
    public void DeleteObject_RemovesFromScene()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertObjectCount(2);

        AssertSuccess(Execute("delete_object", ("name", "Cube")));
        AssertObjectCount(1);
        Assert.DoesNotContain(State.Scene.Objects, o => o.Name == "Cube");
    }

    [Fact]
    public void SceneClear_RemovesAllObjects()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("add_cylinder"));
        AssertObjectCount(3);

        AssertSuccess(Execute("scene_clear"));
        AssertObjectCount(0);
    }

    [Fact]
    public void SelectObject_SetsActiveAndSelected()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));

        AssertSuccess(Execute("select_object", ("name", "Cube")));
        AssertActiveObject("Cube");
        Assert.True(State.Scene.Objects.First(o => o.Name == "Cube").IsSelected);
        Assert.False(State.Scene.Objects.First(o => o.Name == "Sphere").IsSelected);
    }

    [Fact]
    public void SelectObject_NonExistent_Fails()
    {
        ResetScene();
        var result = Execute("select_object", ("name", "NonExistent"));
        AssertFailed(result);
    }

    [Fact]
    public void AddCube_StatusReflectsObject()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));

        using var status = GetFullStatus();
        var scene = status.RootElement.GetProperty("scene");
        Assert.Equal(1, scene.GetProperty("objectCount").GetInt32());
        var obj = scene.GetProperty("objects")[0];
        Assert.Equal("Cube", obj.GetProperty("name").GetString());
        Assert.Equal(8, obj.GetProperty("mesh").GetProperty("vertexCount").GetInt32());
        Assert.Equal(6, obj.GetProperty("mesh").GetProperty("faceCount").GetInt32());
    }

    [Fact]
    public void ToggleWireframe_TogglesState()
    {
        ResetScene();
        bool before = State.MeshRenderer.EnableWireframe;
        AssertSuccess(Execute("toggle_wireframe"));
        Assert.NotEqual(before, State.MeshRenderer.EnableWireframe);
    }
}
