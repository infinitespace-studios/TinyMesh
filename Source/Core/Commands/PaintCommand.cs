using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Texturing;

namespace TinyMesh.Core.Commands;

/// <summary>
/// Undoable command for painting face colors via the palette.
/// Captures per-face color/UV state before and after painting.
/// </summary>
public class PaintCommand : ICommand
{
    private readonly HalfEdgeMesh _mesh;
    private readonly List<Face> _faces;
    private readonly Color _color;
    private readonly Vector2 _paletteUV;

    private Dictionary<int, Color> _oldColors;
    private Dictionary<int, Vector2> _oldUVs;

    public string Description { get; }

    public PaintCommand(HalfEdgeMesh mesh, List<Face> faces, Color color, Vector2 paletteUV)
    {
        _mesh = mesh;
        _faces = faces;
        _color = color;
        _paletteUV = paletteUV;
        Description = faces.Count == 1 ? "Paint Face" : $"Paint {faces.Count} Faces";
    }

    public void Execute()
    {
        // Capture previous state on first execute
        if (_oldColors == null)
        {
            _oldColors = new Dictionary<int, Color>();
            _oldUVs = new Dictionary<int, Vector2>();

            foreach (var face in _faces)
            {
                _oldColors[face.Id] = _mesh.GetFaceColor(face);
                if (_mesh.FacePaletteUVs.TryGetValue(face.Id, out var uv))
                    _oldUVs[face.Id] = uv;
            }
        }

        // Apply new color
        foreach (var face in _faces)
        {
            UVMapper.AssignFaceColor(_mesh, face, _color, _paletteUV);
        }
    }

    public void Undo()
    {
        foreach (var face in _faces)
        {
            if (_oldColors.TryGetValue(face.Id, out var color))
                _mesh.SetFaceColor(face, color);

            if (_oldUVs.TryGetValue(face.Id, out var uv))
                _mesh.SetFacePaletteUV(face, uv);
            else
                _mesh.FacePaletteUVs.Remove(face.Id);
        }
    }
}
