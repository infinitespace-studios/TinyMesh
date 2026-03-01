using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Face painting tool — when active, clicking a face assigns the selected palette color.
/// </summary>
public class FaceColorPicker
{
    /// <summary>Whether the face painting mode is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Paint a face with the given color and palette UV.
    /// </summary>
    public void PaintFace(HalfEdgeMesh mesh, Face face, Color color, Vector2 paletteUV)
    {
        UVMapper.AssignFaceColor(mesh, face, color, paletteUV);
    }
}
