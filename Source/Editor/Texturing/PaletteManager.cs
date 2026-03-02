using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Manages a 16×16 (256 color) palette texture for face coloring.
/// Generates a default palette at runtime or loads a custom PNG.
/// </summary>
public class PaletteManager : IDisposable
{
    public const int PaletteWidth = 16;
    public const int PaletteHeight = 16;

    /// <summary>Default UV pointing to medium gray cell (7,0) for unpainted faces.</summary>
    public static readonly Vector2 DefaultPaletteUV = new((7 + 0.5f) / PaletteWidth, (0 + 0.5f) / PaletteHeight);

    public Texture2D PaletteTexture { get; private set; }

    private readonly Color[] _colors = new Color[PaletteWidth * PaletteHeight];

    public PaletteManager(GraphicsDevice graphicsDevice)
    {
        GenerateDefaultPalette();
        BuildTexture(graphicsDevice);
    }

    /// <summary>Get color at a palette cell.</summary>
    public Color GetColor(int x, int y)
    {
        x = Math.Clamp(x, 0, PaletteWidth - 1);
        y = Math.Clamp(y, 0, PaletteHeight - 1);
        return _colors[y * PaletteWidth + x];
    }

    /// <summary>Get UV coordinates pointing to center of the palette cell.</summary>
    public Vector2 GetUV(int x, int y)
    {
        float u = (x + 0.5f) / PaletteWidth;
        float v = (y + 0.5f) / PaletteHeight;
        return new Vector2(u, v);
    }

    /// <summary>Load a custom palette PNG, replacing the default.</summary>
    public void LoadCustomPalette(string path, GraphicsDevice graphicsDevice)
    {
        using var stream = File.OpenRead(path);
        var tex = Texture2D.FromStream(graphicsDevice, stream);

        // Read colors from the loaded texture
        var pixelData = new Color[tex.Width * tex.Height];
        tex.GetData(pixelData);

        // Copy into our 16x16 grid (clamped)
        for (int y = 0; y < PaletteHeight; y++)
        {
            for (int x = 0; x < PaletteWidth; x++)
            {
                int srcX = Math.Min(x, tex.Width - 1);
                int srcY = Math.Min(y, tex.Height - 1);
                _colors[y * PaletteWidth + x] = pixelData[srcY * tex.Width + srcX];
            }
        }

        tex.Dispose();
        BuildTexture(graphicsDevice);
    }

    private void GenerateDefaultPalette()
    {
        // Row 0: grayscale (black to white)
        for (int x = 0; x < PaletteWidth; x++)
        {
            float t = x / (float)(PaletteWidth - 1);
            byte v = (byte)(t * 255);
            _colors[x] = new Color(v, v, v);
        }

        // Rows 1-2: skin tones, browns, tans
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
            _colors[PaletteWidth + i] = skinTones[i];

        // Rows 3-14: rainbow hues at varying saturations/values (HSV sweep)
        for (int row = 3; row <= 14; row++)
        {
            float saturation = row <= 8 ? 1.0f : 0.5f + 0.5f * ((14 - row) / 6.0f);
            float value = row <= 8 ? 0.5f + 0.5f * ((row - 3) / 5.0f) : 0.6f + 0.4f * ((14 - row) / 6.0f);

            for (int x = 0; x < PaletteWidth; x++)
            {
                float hue = x / (float)PaletteWidth * 360f;
                _colors[row * PaletteWidth + x] = HsvToColor(hue, saturation, value);
            }
        }

        // Row 15: metallic colors (golds, silvers, coppers)
        Color[] metallics =
        {
            new(192, 192, 192), new(168, 168, 168), new(212, 212, 212), new(230, 230, 230),
            new(255, 215, 0),   new(218, 165, 32),  new(238, 201, 0),   new(255, 236, 139),
            new(184, 115, 51),  new(205, 127, 50),  new(166, 100, 38),  new(218, 145, 70),
            new(170, 169, 173), new(138, 141, 143), new(196, 202, 206), new(224, 224, 224),
        };
        for (int x = 0; x < PaletteWidth; x++)
            _colors[15 * PaletteWidth + x] = metallics[x];
    }

    private void BuildTexture(GraphicsDevice graphicsDevice)
    {
        PaletteTexture?.Dispose();
        PaletteTexture = new Texture2D(graphicsDevice, PaletteWidth, PaletteHeight);
        PaletteTexture.SetData(_colors);
    }

    private static Color HsvToColor(float hue, float saturation, float value)
    {
        float c = value * saturation;
        float x = c * (1f - MathF.Abs((hue / 60f) % 2f - 1f));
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

    public void Dispose()
    {
        PaletteTexture?.Dispose();
    }
}
