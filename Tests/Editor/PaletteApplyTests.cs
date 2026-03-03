using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using Xunit;

namespace TinyMeshTests.Editor;

public class PaletteApplyTests
{
    [Fact]
    public void PaintCommand_SetsUVForAllFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.GetRange(0, 3); // pick first 3 faces
        var testUV = new Vector2(0.15625f, 0.09375f); // cell (2,1)
        var testColor = Color.Red;

        var cmd = new PaintCommand(mesh, faces, testColor, testUV);
        cmd.Execute();

        // Verify all 3 faces got the UV
        foreach (var f in faces)
        {
            var uv = mesh.GetFacePaletteUV(f);
            Assert.Equal(testUV.X, uv.X, 5);
            Assert.Equal(testUV.Y, uv.Y, 5);
        }

        // Verify other faces still have default
        var defaultUV = new Vector2(0.46875f, 0.03125f);
        for (int i = 3; i < mesh.Faces.Count; i++)
        {
            var uv = mesh.GetFacePaletteUV(mesh.Faces[i]);
            Assert.Equal(defaultUV.X, uv.X, 5);
            Assert.Equal(defaultUV.Y, uv.Y, 5);
        }
    }

    [Fact]
    public void PaintCommand_UndoRestoresAllFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.GetRange(0, 3);
        var testUV = new Vector2(0.15625f, 0.09375f);
        var testColor = Color.Red;
        var defaultUV = new Vector2(0.46875f, 0.03125f);

        var cmd = new PaintCommand(mesh, faces, testColor, testUV);
        cmd.Execute();
        cmd.Undo();

        // All faces should be back to default
        foreach (var f in mesh.Faces)
        {
            var uv = mesh.GetFacePaletteUV(f);
            Assert.Equal(defaultUV.X, uv.X, 5);
            Assert.Equal(defaultUV.Y, uv.Y, 5);
        }
    }

    [Fact]
    public void BuildBuffers_VerticesGetCorrectUVsPerFace()
    {
        // Simulate what BuildBuffers does: iterate faces, read UV per face
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.GetRange(0, 3);
        var testUV = new Vector2(0.15625f, 0.09375f);
        var defaultUV = new Vector2(0.46875f, 0.03125f);

        foreach (var f in faces)
            mesh.SetFacePaletteUV(f, testUV);

        // Simulate BuildBuffers vertex construction
        var paintedFaceVertexCount = 0;
        var defaultFaceVertexCount = 0;
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            var faceUV = mesh.GetFacePaletteUV(face);
            foreach (var v in verts)
            {
                if (faceUV == testUV)
                    paintedFaceVertexCount++;
                else if (faceUV == defaultUV)
                    defaultFaceVertexCount++;
            }
        }

        // 3 painted faces × 4 verts each = 12 painted vertices
        Assert.True(paintedFaceVertexCount >= 12, $"Expected >= 12 painted vertices, got {paintedFaceVertexCount}");
        // Remaining faces × 4 verts
        Assert.True(defaultFaceVertexCount >= 12, $"Expected >= 12 default vertices, got {defaultFaceVertexCount}");
    }
}

public class PaletteDebugTests
{
    [Fact]
    public void MultiFaceSelect_AllFaceIdsAreUnique()
    {
        var mesh = TinyMesh.Core.Primitives.PrimitiveFactory.CreateCube();
        // Verify all face IDs are unique
        var ids = mesh.Faces.Select(f => f.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void SelectMultipleFaces_SelectedFaceIdsMatchFaces()
    {
        var mesh = TinyMesh.Core.Primitives.PrimitiveFactory.CreateCube();
        var selection = new TinyMesh.Editor.Selection.SelectionManager();
        selection.CurrentMode = TinyMesh.Editor.Selection.SelectionMode.Face;

        // Simulate shift-click selecting 3 faces
        var facesToSelect = mesh.Faces.Take(3).ToList();
        foreach (var f in facesToSelect)
            selection.ToggleSelect(f.Id);

        Assert.Equal(3, selection.SelectedFaceIds.Count);

        var selectedFaces = selection.GetSelectedFaces(mesh).ToList();
        Assert.Equal(3, selectedFaces.Count);

        // Verify the selected face objects match
        foreach (var f in facesToSelect)
            Assert.Contains(f, selectedFaces);
    }

    [Fact]
    public void PaintMultipleFaces_AllUVsSetInDictionary()
    {
        var mesh = TinyMesh.Core.Primitives.PrimitiveFactory.CreateCube();
        var selection = new TinyMesh.Editor.Selection.SelectionManager();
        selection.CurrentMode = TinyMesh.Editor.Selection.SelectionMode.Face;

        // Select 3 faces
        var facesToSelect = mesh.Faces.Take(3).ToList();
        foreach (var f in facesToSelect)
            selection.ToggleSelect(f.Id);

        var selectedFaces = selection.GetSelectedFaces(mesh).ToList();
        var testUV = new Microsoft.Xna.Framework.Vector2(0.15625f, 0.09375f);
        var testColor = Microsoft.Xna.Framework.Color.Red;

        // Execute paint command
        var cmd = new TinyMesh.Core.Commands.PaintCommand(mesh, selectedFaces, testColor, testUV);
        cmd.Execute();

        // Verify dictionary has entries for all 3 faces
        Assert.Equal(3, mesh.FacePaletteUVs.Count);
        foreach (var f in facesToSelect)
        {
            Assert.True(mesh.FacePaletteUVs.ContainsKey(f.Id), $"Face {f.Id} missing from FacePaletteUVs");
            Assert.Equal(testUV, mesh.FacePaletteUVs[f.Id]);
        }
    }
}

public class BufferBuildSimulationTests
{
    [Fact]
    public void SimulateBuildBuffers_AfterPaintMultipleFaces_AllVerticesHaveCorrectUV()
    {
        var mesh = TinyMesh.Core.Primitives.PrimitiveFactory.CreateCube();
        mesh.RecalculateNormals();
        
        // Paint faces 0, 1, 2 with a distinct UV
        var paintedFaces = new HashSet<int>();
        var testUV = new Microsoft.Xna.Framework.Vector2(0.15625f, 0.09375f);
        var defaultUV = new Microsoft.Xna.Framework.Vector2(0.46875f, 0.03125f);
        
        for (int i = 0; i < 3; i++)
        {
            var face = mesh.Faces[i];
            mesh.SetFacePaletteUV(face, testUV);
            paintedFaces.Add(face.Id);
        }

        // Now simulate BuildBuffers exactly as MeshRenderer does
        var solidVertices = new List<Microsoft.Xna.Framework.Graphics.VertexPositionNormalTexture>();
        
        foreach (var face in mesh.Faces)
        {
            var verts = face.GetVertices().ToList();
            if (verts.Count < 3) continue;

            var normal = face.Normal;
            var faceUV = mesh.GetFacePaletteUV(face);
            
            foreach (var v in verts)
                solidVertices.Add(new Microsoft.Xna.Framework.Graphics.VertexPositionNormalTexture(
                    v.Position, normal, faceUV));
        }

        // Count vertices with painted UV vs default UV
        int paintedCount = 0;
        int defaultCount = 0;
        int otherCount = 0;
        
        foreach (var sv in solidVertices)
        {
            if (sv.TextureCoordinate == testUV)
                paintedCount++;
            else if (sv.TextureCoordinate == defaultUV)
                defaultCount++;
            else
                otherCount++;
        }

        // Cube: 6 faces × 4 verts = 24 total vertices
        // 3 painted faces × 4 verts = 12 painted
        // 3 default faces × 4 verts = 12 default
        Assert.Equal(24, solidVertices.Count);
        Assert.Equal(12, paintedCount);
        Assert.Equal(12, defaultCount);
        Assert.Equal(0, otherCount);
    }
}
