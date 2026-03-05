using System.Linq;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class LoopCutCommandTests
{
    private static (int vertexCount, int faceCount) GetMeshCounts(HalfEdgeMesh mesh)
        => (mesh.Vertices.Count, mesh.Faces.Count);

    private static HalfEdge FindInteriorEdge(HalfEdgeMesh mesh)
    {
        // Find an edge with a twin (non-boundary) so loop cut can traverse faces.
        return mesh.HalfEdges.First(he => he.Twin != null);
    }

    [Fact]
    public void Execute_InsertsNewEdgeLoop()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var edge = FindInteriorEdge(mesh);

        var cmd = new LoopCutCommand(mesh, edge);
        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts, "Loop cut should add new vertices.");
        Assert.True(mesh.Faces.Count > origFaces, "Loop cut should add new faces.");
    }

    [Fact]
    public void Undo_RestoresOriginalMesh()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var edge = FindInteriorEdge(mesh);

        var cmd = new LoopCutCommand(mesh, edge);
        cmd.Execute();
        Assert.NotEqual(origVerts, mesh.Vertices.Count);

        cmd.Undo();

        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);
    }

    [Fact]
    public void Redo_ReappliesLoopCut()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var edge = FindInteriorEdge(mesh);

        var cmd = new LoopCutCommand(mesh, edge);
        cmd.Execute();
        var (postVerts, postFaces) = GetMeshCounts(mesh);

        cmd.Undo();
        cmd.Execute(); // redo path — restores cached _after snapshot

        Assert.Equal(postVerts, mesh.Vertices.Count);
        Assert.Equal(postFaces, mesh.Faces.Count);
    }

    [Fact]
    public void Execute_OnCylinder_InsertsLoop()
    {
        var mesh = PrimitiveFactory.CreateCylinder();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var edge = FindInteriorEdge(mesh);

        var cmd = new LoopCutCommand(mesh, edge);
        cmd.Execute();

        Assert.True(mesh.Vertices.Count > origVerts, "Loop cut on cylinder should add vertices.");
        Assert.True(mesh.Faces.Count > origFaces, "Loop cut on cylinder should add faces.");
    }

    [Fact]
    public void Execute_RecordsMeshState()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var (origVerts, origFaces) = GetMeshCounts(mesh);
        var edge = FindInteriorEdge(mesh);

        var cmd = new LoopCutCommand(mesh, edge);
        cmd.Execute();
        var (postVerts, postFaces) = GetMeshCounts(mesh);

        // Undo should restore the snapshot captured before execution.
        cmd.Undo();
        Assert.Equal(origVerts, mesh.Vertices.Count);
        Assert.Equal(origFaces, mesh.Faces.Count);

        // Re-execute should restore the snapshot captured after execution.
        cmd.Execute();
        Assert.Equal(postVerts, mesh.Vertices.Count);
        Assert.Equal(postFaces, mesh.Faces.Count);
    }
}
