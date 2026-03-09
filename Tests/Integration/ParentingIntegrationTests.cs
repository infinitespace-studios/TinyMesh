using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class ParentingIntegrationTests : IntegrationTestBase
{
    public ParentingIntegrationTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void SetParent_EstablishesHierarchy()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));

        AssertSuccess(Execute("set_parent", ("child", "Sphere"), ("parent", "Cube")));

        var cube = State.Scene.Objects.First(o => o.Name == "Cube");
        var sphere = State.Scene.Objects.First(o => o.Name == "Sphere");
        Assert.Equal(cube, sphere.Parent);
        Assert.Contains(sphere, cube.Children);
    }

    [Fact]
    public void SetParent_StatusShowsHierarchy()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("set_parent", ("child", "Sphere"), ("parent", "Cube")));

        using var status = GetFullStatus();
        var objects = status.RootElement.GetProperty("scene").GetProperty("objects");

        // Find Cube — should have Sphere as child
        for (int i = 0; i < objects.GetArrayLength(); i++)
        {
            var obj = objects[i];
            if (obj.GetProperty("name").GetString() == "Cube")
            {
                var children = obj.GetProperty("children");
                Assert.Equal(1, children.GetArrayLength());
                Assert.Equal("Sphere", children[0].GetString());
            }
            if (obj.GetProperty("name").GetString() == "Sphere")
            {
                Assert.Equal("Cube", obj.GetProperty("parent").GetString());
            }
        }
    }

    [Fact]
    public void Unparent_DetachesChild()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("set_parent", ("child", "Sphere"), ("parent", "Cube")));

        AssertSuccess(Execute("unparent", ("name", "Sphere")));

        var sphere = State.Scene.Objects.First(o => o.Name == "Sphere");
        Assert.Null(sphere.Parent);
    }

    [Fact]
    public void SetParent_CycleDetection_Fails()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("set_parent", ("child", "Sphere"), ("parent", "Cube")));

        // Try to parent Cube under Sphere (would create cycle)
        // This should succeed at the command level but the cycle check in Scene.SetParent returns false
        var result = Execute("set_parent", ("child", "Cube"), ("parent", "Sphere"));
        // The command goes through but SetParent returns false internally
        // We verify the hierarchy wasn't corrupted
        var cube = State.Scene.Objects.First(o => o.Name == "Cube");
        Assert.Null(cube.Parent); // Should still be root
    }

    [Fact]
    public void SetParent_NonExistentChild_Fails()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        var result = Execute("set_parent", ("child", "NonExistent"), ("parent", "Cube"));
        AssertFailed(result);
    }

    [Fact]
    public void MoveInHierarchy_ReordersSiblings()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("add_cylinder"));

        // Move Cylinder to index 0 (first position) — needs mixed string + number args
        var args = new Dictionary<string, JsonElement>();
        using (var nameJson = JsonDocument.Parse("\"Cylinder\""))
            args["name"] = nameJson.RootElement.Clone();
        using (var indexJson = JsonDocument.Parse("0"))
            args["index"] = indexJson.RootElement.Clone();
        AssertSuccess(Execute("move_in_hierarchy", args));

        // Verify Cylinder is now first root object
        Assert.Equal("Cylinder", State.Scene.GetRootObjects().First().Name);
    }

    [Fact]
    public void SetParent_Undo_RestoresHierarchy()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));

        AssertSuccess(Execute("set_parent", ("child", "Sphere"), ("parent", "Cube")));
        var sphere = State.Scene.Objects.First(o => o.Name == "Sphere");
        Assert.NotNull(sphere.Parent);

        AssertSuccess(Execute("undo"));
        Assert.Null(sphere.Parent);
    }

    [Fact]
    public void Unparent_NoParent_Fails()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        var result = Execute("unparent", ("name", "Cube"));
        AssertFailed(result);
    }
}
