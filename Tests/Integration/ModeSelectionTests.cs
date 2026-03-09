using TinyMesh.Editor;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class ModeSelectionTests : IntegrationTestBase
{
    public ModeSelectionTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void SwitchToEditMode_SetsMode()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_edit"));
        AssertMode(EditorMode.Edit);
    }

    [Fact]
    public void SwitchToFaceMode_SetsEditMode()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_face"));
        AssertMode(EditorMode.Edit);
        AssertEditMode(EditMode.Face);
    }

    [Fact]
    public void SwitchToVertexMode_SetsEditMode()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_vertex"));
        AssertEditMode(EditMode.Vertex);
    }

    [Fact]
    public void SwitchToEdgeMode_SetsEditMode()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_edge"));
        AssertEditMode(EditMode.Edge);
    }

    [Fact]
    public void FaceMode_SelectAll_Selects6Faces()
    {
        SetupCubeInFaceMode();
        AssertSelectionCount(faces: 6);
    }

    [Fact]
    public void VertexMode_SelectAll_Selects8Vertices()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_vertex"));
        AssertSuccess(Execute("select_all"));
        AssertSelectionCount(vertices: 8);
    }

    [Fact]
    public void DeselectAll_ClearsSelection()
    {
        SetupCubeInFaceMode();
        AssertSelectionCount(faces: 6);

        AssertSuccess(Execute("deselect_all"));
        AssertSelectionCount(faces: 0);
    }

    [Fact]
    public void SwitchToObjectMode_ClearsEditSelection()
    {
        SetupCubeInFaceMode();
        AssertSuccess(Execute("mode_object"));
        AssertMode(EditorMode.Object);
        AssertSelectionCount(vertices: 0, edges: 0, faces: 0);
    }

    [Fact]
    public void SelectAll_InObjectMode_SelectsAllObjects()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("add_sphere"));
        AssertSuccess(Execute("mode_object"));
        AssertSuccess(Execute("select_all"));

        Assert.True(State.Scene.Objects[0].IsSelected);
        Assert.True(State.Scene.Objects[1].IsSelected);
    }

    [Fact]
    public void StatusReflectsModeAndSelection()
    {
        SetupCubeInFaceMode();

        using var status = GetFullStatus();
        var root = status.RootElement;
        Assert.Equal("Edit", root.GetProperty("mode").GetString());
        Assert.Equal("Face", root.GetProperty("editMode").GetString());

        var sel = root.GetProperty("selection");
        Assert.Equal(6, sel.GetProperty("selectedFaceIds").GetArrayLength());
    }
}
