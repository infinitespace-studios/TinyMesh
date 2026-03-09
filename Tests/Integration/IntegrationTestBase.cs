using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TinyMesh.Debug;
using TinyMesh.Editor;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

/// <summary>
/// Base class for integration tests that exercise the editor through
/// RemoteCommandHandler — the same API used by the debug server.
/// No HTTP server is needed; commands are called directly.
/// </summary>
[Collection("GraphicsTest")]
public abstract class IntegrationTestBase
{
    protected readonly GraphicsTestFixture _fixture;
    protected EditorState State { get; private set; }

    protected IntegrationTestBase(GraphicsTestFixture fixture)
    {
        _fixture = fixture;
        State = new EditorState();
        State.Initialize(_fixture.Game);
    }

    /// <summary>Execute a command and return the result.</summary>
    protected CommandResult Execute(string command, Dictionary<string, JsonElement> args = null)
    {
        return RemoteCommandHandler.Execute(State, command, args);
    }

    /// <summary>Execute a command with string args (convenience).</summary>
    protected CommandResult Execute(string command, params (string key, string value)[] args)
    {
        Dictionary<string, JsonElement> dict = null;
        if (args.Length > 0)
        {
            dict = new Dictionary<string, JsonElement>();
            foreach (var (key, value) in args)
            {
                var json = JsonDocument.Parse($"\"{value}\"");
                dict[key] = json.RootElement.Clone();
                json.Dispose();
            }
        }
        return Execute(command, dict);
    }

    /// <summary>Execute a command with numeric args (convenience).</summary>
    protected CommandResult ExecuteWithNumbers(string command, params (string key, float value)[] args)
    {
        var dict = new Dictionary<string, JsonElement>();
        foreach (var (key, value) in args)
        {
            var json = JsonDocument.Parse(value.ToString());
            dict[key] = json.RootElement.Clone();
            json.Dispose();
        }
        return Execute(command, dict);
    }

    /// <summary>Get basic status.</summary>
    protected dynamic GetStatus()
    {
        return RemoteCommandHandler.GetStatus(State);
    }

    /// <summary>Get full status as JSON string for detailed assertions.</summary>
    protected string GetFullStatusJson(string filterObject = null, bool selectionOnly = false)
    {
        var status = RemoteCommandHandler.GetFullStatus(State, filterObject, selectionOnly);
        return JsonSerializer.Serialize(status);
    }

    /// <summary>Get full status as parsed JsonDocument.</summary>
    protected JsonDocument GetFullStatus(string filterObject = null, bool selectionOnly = false)
    {
        var json = GetFullStatusJson(filterObject, selectionOnly);
        return JsonDocument.Parse(json);
    }

    // Assertion helpers

    protected void AssertSuccess(CommandResult result)
    {
        Assert.True(result.Success, $"Command '{result.Command}' failed: {result.Message}");
    }

    protected void AssertFailed(CommandResult result)
    {
        Assert.False(result.Success, $"Command '{result.Command}' should have failed but succeeded");
    }

    protected void AssertObjectCount(int expected)
    {
        Assert.Equal(expected, State.Scene.ObjectCount);
    }

    protected void AssertObjectExists(string name)
    {
        Assert.Contains(State.Scene.Objects, o =>
            o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    protected void AssertActiveObject(string name)
    {
        Assert.NotNull(State.Scene.ActiveObject);
        Assert.Equal(name, State.Scene.ActiveObject.Name);
    }

    protected void AssertMode(EditorMode expected)
    {
        Assert.Equal(expected, State.CurrentMode);
    }

    protected void AssertEditMode(EditMode expected)
    {
        Assert.Equal(expected, State.CurrentEditMode);
    }

    protected void AssertSelectionCount(int vertices = -1, int edges = -1, int faces = -1)
    {
        if (vertices >= 0)
            Assert.Equal(vertices, State.SelectionManager.SelectedVertexIds.Count);
        if (edges >= 0)
            Assert.Equal(edges, State.SelectionManager.SelectedEdgeIds.Count);
        if (faces >= 0)
            Assert.Equal(faces, State.SelectionManager.SelectedFaceIds.Count);
    }

    protected void AssertVertexCount(string objectName, int expected)
    {
        var obj = State.Scene.Objects.First(o => o.Name.Equals(objectName, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(expected, obj.Mesh.Vertices.Count);
    }

    protected void AssertFaceCount(string objectName, int expected)
    {
        var obj = State.Scene.Objects.First(o => o.Name.Equals(objectName, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(expected, obj.Mesh.Faces.Count);
    }

    /// <summary>Fresh scene: clear everything and start clean.</summary>
    protected void ResetScene()
    {
        Execute("scene_clear");
        State.CurrentMode = EditorMode.Object;
    }

    /// <summary>Add a cube and enter face edit mode with all faces selected.</summary>
    protected void SetupCubeInFaceMode()
    {
        ResetScene();
        AssertSuccess(Execute("add_cube"));
        AssertSuccess(Execute("mode_edit"));
        AssertSuccess(Execute("mode_face"));
        AssertSuccess(Execute("select_all"));
    }
}
