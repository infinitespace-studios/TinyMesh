using System.Linq;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class MeshOperationTests : IntegrationTestBase
{
    public MeshOperationTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void Subdivide_AllFaces_IncreasesCount()
    {
        SetupCubeInFaceMode();
        AssertFaceCount("Cube", 6);

        AssertSuccess(Execute("subdivide"));
        AssertFaceCount("Cube", 24);
    }

    [Fact]
    public void Extrude_IncreasesVertexAndFaceCount()
    {
        // Select a single face so extrude creates side walls
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_edit"));
        AssertSuccess(Execute("mode_face"));

        // Select just one face by selecting all then deselecting and re-selecting
        var mesh = State.Scene.ActiveObject.Mesh;
        var face = mesh.Faces.First();
        State.SelectionManager.SelectedFaceIds.Add(face.Id);

        int facesBefore = mesh.Faces.Count;
        int vertsBefore = mesh.Vertices.Count;

        AssertSuccess(Execute("extrude"));

        // Extrude one face adds 4 side-wall faces + keeps top = more faces
        Assert.True(State.Scene.ActiveObject.Mesh.Faces.Count > facesBefore);
        Assert.True(State.Scene.ActiveObject.Mesh.Vertices.Count > vertsBefore);
    }

    [Fact]
    public void DeleteFaces_RemovesFaces()
    {
        SetupCubeInFaceMode();
        AssertFaceCount("Cube", 6);

        AssertSuccess(Execute("delete_faces"));
        AssertFaceCount("Cube", 0);
    }

    [Fact]
    public void FlipNormals_ChangesDirection()
    {
        SetupCubeInFaceMode();

        // Get normals before
        using var beforeStatus = GetFullStatus("Cube");
        var facesBefore = beforeStatus.RootElement
            .GetProperty("scene").GetProperty("objects")[0]
            .GetProperty("mesh").GetProperty("faces");

        string normalBefore = facesBefore[0].GetProperty("normal").GetString();

        AssertSuccess(Execute("flip_normals"));

        // Get normals after
        // Re-select all since flip may change face IDs
        AssertSuccess(Execute("select_all"));
        using var afterStatus = GetFullStatus("Cube");
        var facesAfter = afterStatus.RootElement
            .GetProperty("scene").GetProperty("objects")[0]
            .GetProperty("mesh").GetProperty("faces");

        string normalAfter = facesAfter[0].GetProperty("normal").GetString();

        // Normals should be different (flipped)
        Assert.NotEqual(normalBefore, normalAfter);
    }

    [Fact]
    public void Duplicate_IncreasesCount()
    {
        SetupCubeInFaceMode();
        int facesBefore = State.Scene.ActiveObject.Mesh.Faces.Count;

        AssertSuccess(Execute("duplicate"));

        Assert.True(State.Scene.ActiveObject.Mesh.Faces.Count > facesBefore);
    }

    [Fact]
    public void Extrude_NoSelection_Fails()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_edit"));
        AssertSuccess(Execute("mode_face"));
        // Don't select anything

        var result = Execute("extrude");
        AssertFailed(result);
    }

    [Fact]
    public void Subdivide_NoActiveMesh_Fails()
    {
        ResetScene();
        var result = Execute("subdivide");
        AssertFailed(result);
    }

    [Fact]
    public void MergeVertices_NeedsTwoOrMore()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_vertex"));
        // Select only 1 vertex — shouldn't be enough to merge
        // (SelectAll selects all 8, so try with no selection)
        var result = Execute("merge_vertices");
        AssertFailed(result);
    }

    [Fact]
    public void MeshOperation_StatusShowsUpdatedCounts()
    {
        SetupCubeInFaceMode();
        AssertSuccess(Execute("subdivide"));

        using var status = GetFullStatus("Cube");
        var mesh = status.RootElement
            .GetProperty("scene").GetProperty("objects")[0]
            .GetProperty("mesh");
        Assert.Equal(24, mesh.GetProperty("faceCount").GetInt32());
    }
}
