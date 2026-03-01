using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Assigns palette colors and UVs to mesh faces.
/// </summary>
public static class UVMapper
{
    /// <summary>
    /// Assign a palette color to a face, storing both the color and the palette UV.
    /// </summary>
    public static void AssignFaceColor(HalfEdgeMesh mesh, Face face, Color color, Vector2 paletteUV)
    {
        mesh.SetFaceColor(face, color);
        mesh.SetFacePaletteUV(face, paletteUV);
    }
}
