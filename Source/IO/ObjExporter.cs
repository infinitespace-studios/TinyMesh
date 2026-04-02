using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.IO;

public static class ObjExporter
{
    private static string SanitizeName(string name) =>
        string.Concat(name.Select(c => char.IsControl(c) ? '_' : c));

    public static void Export(string path, HalfEdgeMesh mesh, string objectName = "mesh",
        Texture2D paletteTexture = null)
    {
        var baseName = Path.GetFileNameWithoutExtension(path);
        var dir = Path.GetDirectoryName(path) ?? ".";

        // Save palette texture and MTL
        var textureName = baseName + "_palette.png";
        SavePaletteTexture(Path.Combine(dir, textureName), paletteTexture);
        WriteMtlFile(Path.Combine(dir, baseName + ".mtl"), textureName);

        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
        using var writer = new StreamWriter(tempPath);

        writer.WriteLine("# TinyMesh OBJ Export");
        writer.WriteLine($"mtllib {baseName}.mtl");
        writer.WriteLine($"o {SanitizeName(objectName)}");

        // Build vertex index map (OBJ uses 1-based indices)
        var vertexIndexMap = new Dictionary<int, int>();
        int index = 1;
        foreach (var v in mesh.Vertices)
        {
            vertexIndexMap[v.Id] = index++;
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "v {0:G9} {1:G9} {2:G9}", v.Position.X, v.Position.Y, v.Position.Z));
        }

        // Texture coordinates
        int vtIndex = 1;
        var cornerVtIndices = new Dictionary<int, int>(); // halfEdge.Id → vt index
        if (mesh.HasPerVertexUVs)
        {
            // Per-corner UVs: one vt per face corner (half-edge)
            foreach (var face in mesh.Faces)
            {
                foreach (var he in face.GetEdges())
                {
                    var uv = mesh.GetCornerUV(he);
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "vt {0:G9} {1:G9}", uv.X, uv.Y));
                    cornerVtIndices[he.Id] = vtIndex++;
                }
            }
        }
        else
        {
            // Palette UVs: one vt per face, all verts of a face share the same UV
            foreach (var face in mesh.Faces)
            {
                var uv = mesh.GetFacePaletteUV(face);
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "vt {0:G9} {1:G9}", uv.X, uv.Y));
                foreach (var he in face.GetEdges())
                    cornerVtIndices[he.Id] = vtIndex;
                vtIndex++;
            }
        }

        // Normals
        foreach (var face in mesh.Faces)
        {
            var n = face.Normal;
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "vn {0:G9} {1:G9} {2:G9}", n.X, n.Y, n.Z));
        }

        // Faces (vertex/texcoord/normal format)
        writer.WriteLine("usemtl palette");
        int normalIndex = 1;
        foreach (var face in mesh.Faces)
        {
            var edges = face.GetEdges().ToList();
            var parts = edges.Select(he =>
                $"{vertexIndexMap[he.Origin.Id]}/{cornerVtIndices[he.Id]}/{normalIndex}");
            writer.WriteLine($"f {string.Join(' ', parts)}");
            normalIndex++;
        }

        writer.Flush();
        writer.Dispose();
        File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    public static void ExportScene(string path, Scene scene, Texture2D paletteTexture = null)
    {
        var baseName = Path.GetFileNameWithoutExtension(path);
        var dir = Path.GetDirectoryName(path) ?? ".";

        // Save palette texture and MTL
        var textureName = baseName + "_palette.png";
        SavePaletteTexture(Path.Combine(dir, textureName), paletteTexture);
        WriteMtlFile(Path.Combine(dir, baseName + ".mtl"), textureName);

        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
        using var writer = new StreamWriter(tempPath);

        writer.WriteLine("# TinyMesh OBJ Export");
        writer.WriteLine($"mtllib {baseName}.mtl");

        int vertexOffset = 0;
        int normalOffset = 0;
        int vtOffset = 0;

        foreach (var obj in scene.Objects)
        {
            var mesh = obj.Mesh;
            writer.WriteLine($"o {SanitizeName(obj.Name)}");

            var vertexIndexMap = new Dictionary<int, int>();
            int index = vertexOffset + 1;
            foreach (var v in mesh.Vertices)
            {
                vertexIndexMap[v.Id] = index++;
                // Bake object transform into vertex positions (OBJ has no transform concept)
                // Transform includes pivot offset, scale, rotation, and translation
                var worldPos = Vector3.Transform(v.Position, obj.WorldTransform);
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "v {0:G9} {1:G9} {2:G9}", worldPos.X, worldPos.Y, worldPos.Z));
            }

            // Texture coordinates
            int vtIndex = vtOffset + 1;
            var cornerVtIndices = new Dictionary<int, int>();
            if (mesh.HasPerVertexUVs)
            {
                foreach (var face in mesh.Faces)
                {
                    foreach (var he in face.GetEdges())
                    {
                        var uv = mesh.GetCornerUV(he);
                        writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                            "vt {0:G9} {1:G9}", uv.X, uv.Y));
                        cornerVtIndices[he.Id] = vtIndex++;
                    }
                }
            }
            else
            {
                foreach (var face in mesh.Faces)
                {
                    var uv = mesh.GetFacePaletteUV(face);
                    writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "vt {0:G9} {1:G9}", uv.X, uv.Y));
                    foreach (var he in face.GetEdges())
                        cornerVtIndices[he.Id] = vtIndex;
                    vtIndex++;
                }
            }

            foreach (var face in mesh.Faces)
            {
                var n = face.Normal;
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "vn {0:G9} {1:G9} {2:G9}", n.X, n.Y, n.Z));
            }

            writer.WriteLine("usemtl palette");
            int normalIndex = normalOffset + 1;
            foreach (var face in mesh.Faces)
            {
                var edges = face.GetEdges().ToList();
                var parts = edges.Select(he =>
                    $"{vertexIndexMap[he.Origin.Id]}/{cornerVtIndices[he.Id]}/{normalIndex}");
                writer.WriteLine($"f {string.Join(' ', parts)}");
                normalIndex++;
            }

            vertexOffset += mesh.Vertices.Count;
            normalOffset += mesh.Faces.Count;
            vtOffset = vtIndex - 1;
        }

        writer.Flush();
        writer.Dispose();
        File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private static void WriteMtlFile(string mtlPath, string textureName)
    {
        var dir = Path.GetDirectoryName(mtlPath) ?? ".";
        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
            using (var writer = new StreamWriter(tempPath))
            {
                writer.WriteLine("# TinyMesh MTL Export");
                writer.WriteLine("newmtl palette");
                writer.WriteLine("Ka 1.0 1.0 1.0");
                writer.WriteLine("Kd 1.0 1.0 1.0");
                writer.WriteLine($"map_Kd {textureName}");
            }
            File.Move(tempPath, mtlPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private static void SavePaletteTexture(string pngPath, Texture2D paletteTexture)
    {
        if (paletteTexture != null)
        {
            PaletteTextureExporter.SavePng(pngPath, paletteTexture);
        }
        else
        {
            // Generate default palette colors for headless export
            var colors = GenerateDefaultPaletteColors();
            PaletteTextureExporter.SavePng(pngPath, colors, 16, 16);
        }
    }

    internal static Color[] GenerateDefaultPaletteColors()
    {
        var colors = new Color[256];

        // Row 0: grayscale
        for (int x = 0; x < 16; x++)
        {
            float t = x / 15f;
            byte v = (byte)(t * 255);
            colors[x] = new Color(v, v, v);
        }

        // Rows 1-2: skin tones
        Color[] skinTones =
        {
            new(255, 224, 196), new(255, 213, 170), new(243, 192, 148),
            new(227, 168, 124), new(214, 154, 110), new(198, 134, 92),
            new(180, 112, 70),  new(160, 92, 52),   new(139, 74, 38),
            new(115, 58, 28),   new(92, 44, 18),    new(72, 32, 12),
            new(204, 170, 136), new(186, 146, 108), new(168, 124, 84),
            new(148, 104, 66),
            new(240, 200, 160), new(220, 180, 140), new(200, 160, 120),
            new(180, 140, 100), new(160, 120, 80),  new(140, 100, 64),
            new(120, 82, 48),   new(100, 66, 36),   new(82, 52, 26),
            new(64, 40, 18),    new(190, 150, 110), new(170, 130, 90),
            new(150, 110, 74),  new(130, 92, 58),   new(110, 76, 44),
            new(92, 60, 32),
        };
        for (int i = 0; i < 32 && i < skinTones.Length; i++)
            colors[16 + i] = skinTones[i];

        // Rows 3-14: HSV sweep
        for (int row = 3; row <= 14; row++)
        {
            float saturation = row <= 8 ? 1.0f : 0.5f + 0.5f * ((14 - row) / 6.0f);
            float value = row <= 8 ? 0.5f + 0.5f * ((row - 3) / 5.0f) : 0.6f + 0.4f * ((14 - row) / 6.0f);
            for (int x = 0; x < 16; x++)
            {
                float hue = x / 16f * 360f;
                colors[row * 16 + x] = HsvToColor(hue, saturation, value);
            }
        }

        // Row 15: metallics
        Color[] metallics =
        {
            new(192, 192, 192), new(168, 168, 168), new(212, 212, 212), new(230, 230, 230),
            new(255, 215, 0),   new(218, 165, 32),  new(238, 201, 0),   new(255, 236, 139),
            new(184, 115, 51),  new(205, 127, 50),  new(166, 100, 38),  new(218, 145, 70),
            new(170, 169, 173), new(138, 141, 143), new(196, 202, 206), new(224, 224, 224),
        };
        for (int x = 0; x < 16; x++)
            colors[15 * 16 + x] = metallics[x];

        return colors;
    }

    private static Color HsvToColor(float hue, float saturation, float value)
    {
        float c = value * saturation;
        float x = c * (1f - System.MathF.Abs((hue / 60f) % 2f - 1f));
        float m = value - c;
        float r, g, b;
        if (hue < 60)       { r = c; g = x; b = 0; }
        else if (hue < 120) { r = x; g = c; b = 0; }
        else if (hue < 180) { r = 0; g = c; b = x; }
        else if (hue < 240) { r = 0; g = x; b = c; }
        else if (hue < 300) { r = x; g = 0; b = c; }
        else                { r = c; g = 0; b = x; }
        return new Color(r + m, g + m, b + m);
    }
}
