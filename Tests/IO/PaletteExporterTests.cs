using System.Text;
using Microsoft.Xna.Framework;
using TinyMesh.IO;

namespace TinyMesh.Tests.IO;

public class PaletteExporterTests
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static Color[] CreateSolidColorArray(int count, Color color)
    {
        var colors = new Color[count];
        Array.Fill(colors, color);
        return colors;
    }

    private static void AssertStartsWithPngSignature(byte[] data)
    {
        Assert.True(data.Length >= 8, "Data too short to contain PNG signature");
        for (int i = 0; i < PngSignature.Length; i++)
            Assert.Equal(PngSignature[i], data[i]);
    }

    [Fact]
    public void SavePng_WithColors_CreatesFile()
    {
        var colors = CreateSolidColorArray(16, Color.Red);
        var path = Path.GetTempFileName() + ".png";
        try
        {
            PaletteTextureExporter.SavePng(path, colors, 4, 4);

            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void SavePng_WithColors_FileStartsWithPngSignature()
    {
        var colors = CreateSolidColorArray(16, Color.Green);
        var path = Path.GetTempFileName() + ".png";
        try
        {
            PaletteTextureExporter.SavePng(path, colors, 4, 4);

            var header = new byte[8];
            using var fs = File.OpenRead(path);
            fs.ReadExactly(header, 0, 8);

            AssertStartsWithPngSignature(header);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void ToPngBytes_ReturnsValidPng()
    {
        var colors = new[]
        {
            Color.Red, Color.Green,
            Color.Blue, Color.White
        };

        var result = PaletteTextureExporter.ToPngBytes(colors, 2, 2);

        Assert.NotNull(result);
        Assert.True(result.Length > 0);
        AssertStartsWithPngSignature(result);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 8)]
    [InlineData(16, 16)]
    public void ToPngBytes_DifferentSizes_ProducesOutput(int width, int height)
    {
        var colors = CreateSolidColorArray(width * height, Color.CornflowerBlue);

        var result = PaletteTextureExporter.ToPngBytes(colors, width, height);

        Assert.NotNull(result);
        Assert.True(result.Length > 0);
    }

    [Fact]
    public void SavePng_OverwritesExistingFile()
    {
        var path = Path.GetTempFileName() + ".png";
        try
        {
            File.WriteAllText(path, "dummy data that is not a PNG");

            var colors = CreateSolidColorArray(16, Color.Yellow);
            PaletteTextureExporter.SavePng(path, colors, 4, 4);

            var header = new byte[8];
            using var fs = File.OpenRead(path);
            fs.ReadExactly(header, 0, 8);

            AssertStartsWithPngSignature(header);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void ToPngBytes_16x16_Palette_ProducesValidPng()
    {
        var colors = new Color[256];
        for (int i = 0; i < 256; i++)
        {
            int row = i / 16;
            int col = i % 16;
            colors[i] = new Color(col * 16, row * 16, 128, 255);
        }

        var result = PaletteTextureExporter.ToPngBytes(colors, 16, 16);

        AssertStartsWithPngSignature(result);
        Assert.True(result.Length > 100);
    }

    [Fact]
    public void SavePng_SinglePixel_Works()
    {
        var colors = new[] { Color.Blue };
        var path = Path.GetTempFileName() + ".png";
        try
        {
            PaletteTextureExporter.SavePng(path, colors, 1, 1);

            Assert.True(File.Exists(path));

            var header = new byte[8];
            using var fs = File.OpenRead(path);
            fs.ReadExactly(header, 0, 8);

            AssertStartsWithPngSignature(header);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void ToPngBytes_ContainsIHDRAndIENDChunks()
    {
        var colors = CreateSolidColorArray(16, Color.White);

        var result = PaletteTextureExporter.ToPngBytes(colors, 4, 4);

        var text = Encoding.ASCII.GetString(result);
        int ihdrIndex = text.IndexOf("IHDR", StringComparison.Ordinal);
        int iendIndex = text.IndexOf("IEND", StringComparison.Ordinal);

        Assert.True(ihdrIndex >= 0, "IHDR chunk not found");
        Assert.True(iendIndex >= 0, "IEND chunk not found");
        Assert.True(ihdrIndex < iendIndex, "IHDR should appear before IEND");
        Assert.True(ihdrIndex < 20, "IHDR should be near the beginning of the file");
    }

    [Fact]
    public void SavePng_LargeImage_Works()
    {
        // 256x256 = 65536 pixels; raw data per row = 1 + 256*4 = 1025 bytes
        // Total raw = 256 * 1025 = 262400 bytes, exceeding the 65535-byte deflate
        // store block limit and exercising the multi-block path.
        var colors = new Color[256 * 256];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = new Color(i % 256, (i / 256) % 256, 128, 255);

        var path = Path.GetTempFileName() + ".png";
        try
        {
            PaletteTextureExporter.SavePng(path, colors, 256, 256);

            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void ToPngBytes_AllTransparent_Works()
    {
        var colors = CreateSolidColorArray(16, Color.Transparent);

        var result = PaletteTextureExporter.ToPngBytes(colors, 4, 4);

        Assert.NotNull(result);
        Assert.True(result.Length > 0);
        AssertStartsWithPngSignature(result);
    }
}
