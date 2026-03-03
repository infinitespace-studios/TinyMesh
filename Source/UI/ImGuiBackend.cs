using System;
using System.IO;
using Microsoft.Xna.Framework;
using MonoGame.ImGuiNet;
using ImGuiNET;

namespace TinyMesh.UI;

/// <summary>
/// ImGui backend implementation using MonoGame.ImGuiNet.
/// Manages the ImGui renderer lifecycle and input capture state.
/// </summary>
public class ImGuiBackend : IUIBackend, IDisposable
{
    private ImGuiRenderer _imGuiRenderer;
    private Game _game;

    /// <summary>Exposes the underlying ImGuiRenderer for texture binding.</summary>
    public ImGuiRenderer Renderer => _imGuiRenderer;

    /// <inheritdoc />
    public bool WantsCaptureKeyboard => ImGui.GetIO().WantCaptureKeyboard;

    /// <inheritdoc />
    public bool WantsCaptureMouse => ImGui.GetIO().WantCaptureMouse;

    /// <inheritdoc />
    public void Initialize(Game game)
    {
        _game = game;
        _imGuiRenderer = new ImGuiRenderer(game);

        // Enable docking support
        var io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;

        // Load a proper TTF font for readability and accessibility
        var fontPath = Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "DejaVuSans.ttf");
        if (File.Exists(fontPath))
        {
            io.Fonts.Clear();
            io.Fonts.AddFontFromFileTTF(fontPath, 16.0f);
        }

        _imGuiRenderer.RebuildFontAtlas();
    }

    /// <inheritdoc />
    public void BeginFrame(GameTime gameTime)
    {
        _imGuiRenderer.BeforeLayout(gameTime);
    }

    /// <inheritdoc />
    public void EndFrame()
    {
        _imGuiRenderer.AfterLayout();
    }

    /// <summary>
    /// Disposes the ImGui renderer and releases associated resources.
    /// </summary>
    public void Dispose()
    {
        _imGuiRenderer = null;
        _game = null;
    }
}
