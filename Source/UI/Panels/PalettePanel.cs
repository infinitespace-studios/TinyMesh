using System;
using System.Numerics;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Editor.Texturing;
using XnaColor = Microsoft.Xna.Framework.Color;

namespace TinyMesh.UI.Panels;

/// <summary>
/// ImGui panel displaying the palette texture for color selection.
/// </summary>
public class PalettePanel
{
    public XnaColor SelectedColor { get; private set; } = new XnaColor(107, 114, 128); // default gray
    public bool HasSelection { get; private set; }
    public Microsoft.Xna.Framework.Vector2 SelectedPaletteUV { get; private set; }

    /// <summary>Callback invoked when the user clicks "Apply to Selection".</summary>
    public Action OnColorApplied { get; set; }

    /// <summary>Callback invoked when the user clicks "Load Palette".</summary>
    public Action OnLoadPaletteRequested { get; set; }

    /// <summary>Status message shown after apply attempts.</summary>
    public string StatusMessage { get; set; }

    private IntPtr _paletteTextureId;
    private bool _textureBound;
    private int _selectedX;
    private int _selectedY;

    public void Render(PaletteManager palette, ImGuiRenderer imGuiRenderer)
    {
        ImGui.Begin("Palette");

        if (palette?.PaletteTexture == null)
        {
            ImGui.Text("No palette loaded.");
            ImGui.End();
            return;
        }

        // Bind the palette texture for ImGui if not yet done
        if (!_textureBound)
        {
            _paletteTextureId = imGuiRenderer.BindTexture(palette.PaletteTexture);
            _textureBound = true;
        }

        // Display palette scaled to fit the panel (max ~256px wide)
        float maxDisplayWidth = 256f;
        float scale = MathF.Max(1f, maxDisplayWidth / palette.PaletteWidth);
        var imageSize = new Vector2(palette.PaletteWidth * scale, palette.PaletteHeight * scale);

        var cursorPos = ImGui.GetCursorScreenPos();
        ImGui.Image(_paletteTextureId, imageSize);

        // Handle click on palette image
        if (ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            var mousePos = ImGui.GetMousePos();
            float relX = mousePos.X - cursorPos.X;
            float relY = mousePos.Y - cursorPos.Y;

            int cellX = Math.Clamp((int)(relX / scale), 0, palette.PaletteWidth - 1);
            int cellY = Math.Clamp((int)(relY / scale), 0, palette.PaletteHeight - 1);

            _selectedX = cellX;
            _selectedY = cellY;
            SelectedColor = palette.GetColor(cellX, cellY);
            SelectedPaletteUV = palette.GetUV(cellX, cellY);
            HasSelection = true;
        }

        // Show selected color preview
        ImGui.Separator();
        if (HasSelection)
        {
            ImGui.Text($"Selected: ({_selectedX}, {_selectedY})");
            var colorVec = new Vector4(
                SelectedColor.R / 255f, SelectedColor.G / 255f,
                SelectedColor.B / 255f, SelectedColor.A / 255f);
            ImGui.ColorButton("##selected", colorVec, ImGuiColorEditFlags.None, new Vector2(32, 32));

            ImGui.Spacing();
            if (ImGui.Button("Apply to Selection"))
            {
                OnColorApplied?.Invoke();
            }
            if (!string.IsNullOrEmpty(StatusMessage))
            {
                ImGui.TextWrapped(StatusMessage);
            }
        }
        else
        {
            ImGui.Text("Click palette to select a color.");
        }

        ImGui.Separator();
        if (ImGui.Button("Load Palette"))
        {
            OnLoadPaletteRequested?.Invoke();
        }

        ImGui.End();
    }

    /// <summary>Reset texture binding (call when palette texture changes).</summary>
    public void InvalidateTexture()
    {
        _textureBound = false;
    }
}
