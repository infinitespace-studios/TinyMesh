using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class PaintCommandTests
{
    [Fact]
    public void Execute_SetsFaceColor()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        var color = Color.Red;
        var uv = new Vector2(0.5f, 0.5f);

        var cmd = new PaintCommand(mesh, new List<Face> { face }, color, uv);
        cmd.Execute();

        Assert.Equal(color, mesh.GetFaceColor(face));
    }

    [Fact]
    public void Execute_SetsFacePaletteUV()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        var uv = new Vector2(0.25f, 0.75f);

        var cmd = new PaintCommand(mesh, new List<Face> { face }, Color.Blue, uv);
        cmd.Execute();

        Assert.Equal(uv, mesh.FacePaletteUVs[face.Id]);
    }

    [Fact]
    public void Undo_RestoresOriginalColor()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        var originalColor = mesh.GetFaceColor(face);

        var cmd = new PaintCommand(mesh, new List<Face> { face }, Color.Green, new Vector2(0.1f, 0.1f));
        cmd.Execute();
        cmd.Undo();

        Assert.Equal(originalColor, mesh.GetFaceColor(face));
    }

    [Fact]
    public void Undo_RestoresOriginalPaletteUV()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        // Set an initial UV
        mesh.SetFacePaletteUV(face, new Vector2(0.1f, 0.2f));

        var cmd = new PaintCommand(mesh, new List<Face> { face }, Color.Yellow, new Vector2(0.9f, 0.9f));
        cmd.Execute();
        cmd.Undo();

        Assert.Equal(new Vector2(0.1f, 0.2f), mesh.FacePaletteUVs[face.Id]);
    }

    [Fact]
    public void Undo_RemovesPaletteUV_WhenNoneExistedBefore()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        // Ensure no UV exists
        mesh.FacePaletteUVs.Remove(face.Id);

        var cmd = new PaintCommand(mesh, new List<Face> { face }, Color.White, new Vector2(0.5f, 0.5f));
        cmd.Execute();
        Assert.True(mesh.FacePaletteUVs.ContainsKey(face.Id));

        cmd.Undo();
        Assert.False(mesh.FacePaletteUVs.ContainsKey(face.Id));
    }

    [Fact]
    public void Execute_PaintsMultipleFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.Take(3).ToList();
        var color = Color.Magenta;
        var uv = new Vector2(0.3f, 0.6f);

        var cmd = new PaintCommand(mesh, faces, color, uv);
        cmd.Execute();

        foreach (var face in faces)
        {
            Assert.Equal(color, mesh.GetFaceColor(face));
            Assert.Equal(uv, mesh.FacePaletteUVs[face.Id]);
        }
    }

    [Fact]
    public void CommandStack_UndoRedo_PaintCommand()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var face = mesh.Faces.First();
        var originalColor = mesh.GetFaceColor(face);
        var stack = new CommandStack();

        var cmd = new PaintCommand(mesh, new List<Face> { face }, Color.Red, new Vector2(0.5f, 0.5f));
        stack.Execute(cmd);
        Assert.Equal(Color.Red, mesh.GetFaceColor(face));

        stack.Undo();
        Assert.Equal(originalColor, mesh.GetFaceColor(face));

        stack.Redo();
        Assert.Equal(Color.Red, mesh.GetFaceColor(face));
    }

    [Fact]
    public void Description_SingleFace()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var cmd = new PaintCommand(mesh, new List<Face> { mesh.Faces.First() }, Color.Red, Vector2.Zero);
        Assert.Equal("Paint Face", cmd.Description);
    }

    [Fact]
    public void Description_MultipleFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var faces = mesh.Faces.Take(3).ToList();
        var cmd = new PaintCommand(mesh, faces, Color.Red, Vector2.Zero);
        Assert.Equal("Paint 3 Faces", cmd.Description);
    }
}
