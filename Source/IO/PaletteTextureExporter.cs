using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.IO;

/// <summary>
/// Saves the 16×16 palette texture to a PNG file for use in OBJ/glTF exports.
/// </summary>
public static class PaletteTextureExporter
{
    /// <summary>
    /// Save an existing Texture2D palette to a PNG file.
    /// </summary>
    public static void SavePng(string pngPath, Texture2D texture)
    {
        var dir = Path.GetDirectoryName(pngPath) ?? ".";
        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
            using (var stream = File.Create(tempPath))
            {
                texture.SaveAsPng(stream, texture.Width, texture.Height);
                stream.Flush();
            }
            File.Move(tempPath, pngPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    /// <summary>
    /// Save the palette as PNG from raw color data (no GraphicsDevice required).
    /// Writes a minimal uncompressed PNG.
    /// </summary>
    public static void SavePng(string pngPath, Color[] colors, int width, int height)
    {
        var dir = Path.GetDirectoryName(pngPath) ?? ".";
        var tempPath = Path.Combine(dir, Path.GetRandomFileName());
        try
        {
            using (var stream = File.Create(tempPath))
            {
                WritePng(stream, colors, width, height);
            }
            File.Move(tempPath, pngPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    /// <summary>
    /// Get palette as PNG bytes from raw color data.
    /// </summary>
    public static byte[] ToPngBytes(Color[] colors, int width, int height)
    {
        using var ms = new MemoryStream();
        WritePng(ms, colors, width, height);
        return ms.ToArray();
    }

    private static void WritePng(Stream stream, Color[] colors, int width, int height)
    {
        using var writer = new BinaryWriter(stream);

        // PNG signature
        writer.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        // IHDR
        WriteChunk(writer, "IHDR", w =>
        {
            WriteBigEndian(w, width);
            WriteBigEndian(w, height);
            w.Write((byte)8);  // bit depth
            w.Write((byte)6);  // color type: RGBA
            w.Write((byte)0);  // compression
            w.Write((byte)0);  // filter
            w.Write((byte)0);  // interlace
        });

        // IDAT — raw RGBA rows with filter byte 0 per row, using zlib deflate (store)
        var rawData = new MemoryStream();
        for (int y = 0; y < height; y++)
        {
            rawData.WriteByte(0); // filter: None
            for (int x = 0; x < width; x++)
            {
                var c = colors[y * width + x];
                rawData.WriteByte(c.R);
                rawData.WriteByte(c.G);
                rawData.WriteByte(c.B);
                rawData.WriteByte(c.A);
            }
        }
        var raw = rawData.ToArray();

        // Wrap in zlib (deflate store)
        var zlibData = DeflateStore(raw);

        WriteChunk(writer, "IDAT", w => w.Write(zlibData));

        // IEND
        WriteChunk(writer, "IEND", _ => { });
    }

    private static byte[] DeflateStore(byte[] data)
    {
        // zlib header: CMF=0x78, FLG=0x01 (no dict, level 0)
        using var ms = new MemoryStream();
        ms.WriteByte(0x78);
        ms.WriteByte(0x01);

        // Deflate stored blocks
        int offset = 0;
        while (offset < data.Length)
        {
            int remaining = data.Length - offset;
            int blockSize = Math.Min(remaining, 65535);
            bool last = (offset + blockSize >= data.Length);

            ms.WriteByte((byte)(last ? 0x01 : 0x00)); // BFINAL + BTYPE=00 (stored)
            ms.WriteByte((byte)(blockSize & 0xFF));
            ms.WriteByte((byte)((blockSize >> 8) & 0xFF));
            ms.WriteByte((byte)(~blockSize & 0xFF));
            ms.WriteByte((byte)((~blockSize >> 8) & 0xFF));
            ms.Write(data, offset, blockSize);
            offset += blockSize;
        }

        // Adler-32 checksum
        uint adler = Adler32(data);
        ms.WriteByte((byte)((adler >> 24) & 0xFF));
        ms.WriteByte((byte)((adler >> 16) & 0xFF));
        ms.WriteByte((byte)((adler >> 8) & 0xFF));
        ms.WriteByte((byte)(adler & 0xFF));

        return ms.ToArray();
    }

    private static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (byte d in data)
        {
            a = (a + d) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    private static void WriteChunk(BinaryWriter writer, string type, Action<BinaryWriter> writeData)
    {
        using var ms = new MemoryStream();
        using var chunkWriter = new BinaryWriter(ms);
        writeData(chunkWriter);
        chunkWriter.Flush();
        var data = ms.ToArray();

        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);

        WriteBigEndian(writer, data.Length);
        writer.Write(typeBytes);
        writer.Write(data);

        // CRC32 over type + data
        var crcData = new byte[4 + data.Length];
        Array.Copy(typeBytes, 0, crcData, 0, 4);
        Array.Copy(data, 0, crcData, 4, data.Length);
        WriteBigEndian(writer, (int)Crc32(crcData));
    }

    private static void WriteBigEndian(BinaryWriter writer, int value)
    {
        writer.Write((byte)((value >> 24) & 0xFF));
        writer.Write((byte)((value >> 16) & 0xFF));
        writer.Write((byte)((value >> 8) & 0xFF));
        writer.Write((byte)(value & 0xFF));
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc >> 1) ^ (0xEDB88320 * (crc & 1));
        }
        return ~crc;
    }
}
