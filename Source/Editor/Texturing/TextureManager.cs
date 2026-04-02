using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Manages loading and unloading of custom textures for scene objects.
/// </summary>
public class TextureManager : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Dictionary<string, Texture2D> _cache = new();

    public TextureManager(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
    }

    /// <summary>Load a texture from file path. Caches by path to avoid duplicates.</summary>
    public Texture2D LoadTexture(string path)
    {
        if (_cache.TryGetValue(path, out var cached))
            return cached;

        using var stream = File.OpenRead(path);
        var texture = Texture2D.FromStream(_graphicsDevice, stream);
        _cache[path] = texture;
        return texture;
    }

    /// <summary>Assign a texture to an object, loading from path.</summary>
    public void AssignTexture(SceneObject obj, string path)
    {
        obj.Texture = LoadTexture(path);
    }

    /// <summary>Remove custom texture from an object, reverting to palette mode.</summary>
    public void UnassignTexture(SceneObject obj)
    {
        obj.Texture = null;
    }

    public void Dispose()
    {
        foreach (var tex in _cache.Values)
            tex?.Dispose();
        _cache.Clear();
    }
}
