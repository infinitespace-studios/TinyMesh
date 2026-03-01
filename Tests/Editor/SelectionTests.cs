using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;

namespace TinyMesh.Tests.Editor;

public class SelectionTests
{
    private static HalfEdgeMesh CreateTriangleMesh(out Vertex v0, out Vertex v1, out Vertex v2, out Face face)
    {
        var mesh = new HalfEdgeMesh();
        v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        face = mesh.AddFace(v0, v1, v2);
        return mesh;
    }

    #region Select / Deselect / Toggle

    [Fact]
    public void Select_AddsIdToActiveSet()
    {
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        sm.Select(0);
        Assert.True(sm.IsSelected(0));
        Assert.Contains(0, sm.SelectedVertexIds);
    }

    [Fact]
    public void Deselect_RemovesIdFromActiveSet()
    {
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        sm.Select(0);
        sm.Deselect(0);
        Assert.False(sm.IsSelected(0));
    }

    [Fact]
    public void ToggleSelect_AddsIfNotPresent()
    {
        var sm = new SelectionManager { CurrentMode = SelectionMode.Face };
        sm.ToggleSelect(5);
        Assert.True(sm.IsSelected(5));
        Assert.Contains(5, sm.SelectedFaceIds);
    }

    [Fact]
    public void ToggleSelect_RemovesIfPresent()
    {
        var sm = new SelectionManager { CurrentMode = SelectionMode.Edge };
        sm.Select(3);
        sm.ToggleSelect(3);
        Assert.False(sm.IsSelected(3));
    }

    [Fact]
    public void HasSelection_TrueWhenSelected()
    {
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        Assert.False(sm.HasSelection);
        sm.Select(1);
        Assert.True(sm.HasSelection);
    }

    #endregion

    #region SelectAll / DeselectAll

    [Fact]
    public void SelectAll_Vertices_SelectsAllVertices()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out _);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };

        sm.SelectAll(mesh);

        Assert.Equal(3, sm.SelectedVertexIds.Count);
    }

    [Fact]
    public void SelectAll_Faces_SelectsAllFaces()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out _);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Face };

        sm.SelectAll(mesh);

        Assert.Single(sm.SelectedFaceIds);
    }

    [Fact]
    public void DeselectAll_ClearsAllSets()
    {
        var sm = new SelectionManager();
        sm.SelectedVertexIds.Add(0);
        sm.SelectedEdgeIds.Add(1);
        sm.SelectedFaceIds.Add(2);

        sm.DeselectAll();

        Assert.Empty(sm.SelectedVertexIds);
        Assert.Empty(sm.SelectedEdgeIds);
        Assert.Empty(sm.SelectedFaceIds);
    }

    #endregion

    #region GetSelected* helpers

    [Fact]
    public void GetSelectedVertices_ReturnsCorrectVertices()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out _, out _);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        sm.Select(v0.Id);
        sm.Select(v1.Id);

        var selected = sm.GetSelectedVertices(mesh).ToList();

        Assert.Equal(2, selected.Count);
        Assert.Contains(v0, selected);
        Assert.Contains(v1, selected);
    }

    [Fact]
    public void GetSelectedFaces_ReturnsCorrectFaces()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out var face);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Face };
        sm.Select(face.Id);

        var selected = sm.GetSelectedFaces(mesh).ToList();

        Assert.Single(selected);
        Assert.Equal(face, selected[0]);
    }

    #endregion

    #region Mode Conversion

    [Fact]
    public void ConvertSelection_FaceToVertex_ConvertsCorrectly()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out var v2, out var face);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Face };
        sm.Select(face.Id);

        sm.ConvertSelection(SelectionMode.Vertex, mesh);

        Assert.Equal(SelectionMode.Vertex, sm.CurrentMode);
        Assert.Contains(v0.Id, sm.SelectedVertexIds);
        Assert.Contains(v1.Id, sm.SelectedVertexIds);
        Assert.Contains(v2.Id, sm.SelectedVertexIds);
        Assert.Empty(sm.SelectedFaceIds);
    }

    [Fact]
    public void ConvertSelection_VertexToFace_OnlySelectsFacesWithAllVertsSelected()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out var v2, out var face);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };

        // Select only 2 of 3 vertices — face should NOT be selected
        sm.Select(v0.Id);
        sm.Select(v1.Id);
        sm.ConvertSelection(SelectionMode.Face, mesh);

        Assert.Empty(sm.SelectedFaceIds);

        // Now select all 3 — face should be selected
        sm.CurrentMode = SelectionMode.Vertex;
        sm.Select(v0.Id);
        sm.Select(v1.Id);
        sm.Select(v2.Id);
        sm.ConvertSelection(SelectionMode.Face, mesh);

        Assert.Contains(face.Id, sm.SelectedFaceIds);
    }

    [Fact]
    public void ConvertSelection_SameMode_NoChange()
    {
        var mesh = CreateTriangleMesh(out _, out _, out _, out _);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Vertex };
        sm.Select(0);

        sm.ConvertSelection(SelectionMode.Vertex, mesh);

        Assert.True(sm.IsSelected(0));
    }

    [Fact]
    public void ConvertSelection_EdgeToVertex_ConvertsCorrectly()
    {
        var mesh = CreateTriangleMesh(out var v0, out var v1, out _, out _);
        var sm = new SelectionManager { CurrentMode = SelectionMode.Edge };

        // Find an edge from v0 to v1
        var he = mesh.FindEdge(v0, v1);
        Assert.NotNull(he);
        sm.Select(he.Id);

        sm.ConvertSelection(SelectionMode.Vertex, mesh);

        Assert.Equal(SelectionMode.Vertex, sm.CurrentMode);
        Assert.Contains(v0.Id, sm.SelectedVertexIds);
        Assert.Contains(v1.Id, sm.SelectedVertexIds);
        Assert.Empty(sm.SelectedEdgeIds);
    }

    #endregion
}
