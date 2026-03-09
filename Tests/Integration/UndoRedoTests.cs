using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class UndoRedoTests : IntegrationTestBase
{
    public UndoRedoTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void Undo_RestoresPreviousState()
    {
        SetupCubeInFaceMode();
        AssertFaceCount("Cube", 6);

        AssertSuccess(Execute("subdivide"));
        AssertFaceCount("Cube", 24);

        AssertSuccess(Execute("undo"));
        AssertFaceCount("Cube", 6);
    }

    [Fact]
    public void Redo_RestoresUndoneState()
    {
        SetupCubeInFaceMode();
        AssertSuccess(Execute("subdivide"));
        AssertFaceCount("Cube", 24);

        AssertSuccess(Execute("undo"));
        AssertFaceCount("Cube", 6);

        AssertSuccess(Execute("redo"));
        AssertFaceCount("Cube", 24);
    }

    [Fact]
    public void MultipleUndos_EachStepRestored()
    {
        SetupCubeInFaceMode();
        int initialFaces = 6;
        AssertFaceCount("Cube", initialFaces);

        // Subdivide twice
        AssertSuccess(Execute("subdivide"));
        int afterFirst = State.Scene.ActiveObject.Mesh.Faces.Count;
        Assert.True(afterFirst > initialFaces);

        AssertSuccess(Execute("select_all"));
        AssertSuccess(Execute("subdivide"));
        int afterSecond = State.Scene.ActiveObject.Mesh.Faces.Count;
        Assert.True(afterSecond > afterFirst);

        // Undo second subdivide
        AssertSuccess(Execute("undo"));
        AssertFaceCount("Cube", afterFirst);

        // Undo first subdivide
        AssertSuccess(Execute("undo"));
        AssertFaceCount("Cube", initialFaces);
    }

    [Fact]
    public void Undo_NothingToUndo_Fails()
    {
        ResetScene();
        var result = Execute("undo");
        AssertFailed(result);
    }

    [Fact]
    public void Redo_NothingToRedo_Fails()
    {
        ResetScene();
        var result = Execute("redo");
        AssertFailed(result);
    }

    [Fact]
    public void UndoStack_ShowsInFullStatus()
    {
        SetupCubeInFaceMode();
        AssertSuccess(Execute("subdivide"));

        using var status = GetFullStatus();
        var undo = status.RootElement.GetProperty("undo");
        Assert.True(undo.GetProperty("count").GetInt32() > 0);
        var descriptions = undo.GetProperty("descriptions");
        Assert.True(descriptions.GetArrayLength() > 0);
    }
}
