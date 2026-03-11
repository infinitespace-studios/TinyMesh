using System;
using System.Collections.Generic;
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

    /// <summary>UV coordinates of selected faces to highlight on the palette image.</summary>
    public List<Vector2> HighlightedUVs { get; set; }

    private IntPtr _paletteTextureId;
    private bool _textureBound;
    private int _selectedX;
    private int _selectedY;

    private float _zoom = 1f;
    private Vector2 _scrollOffset = Vector2.Zero;
    private const float MinZoom = 0.5f;
    private const float MaxZoom = 10f;
    private const float BaseDisplayWidth = 512f;

    public void Render(PaletteManager palette, ImGuiRenderer imGuiRenderer)
    {
        ImGui.Begin("Palette");
        RenderContent(palette, imGuiRenderer);
        ImGui.End();
    }

    public void RenderInline(PaletteManager palette, ImGuiRenderer imGuiRenderer)
    {
        if (ImGui.CollapsingHeader("Palette"))
        {
            RenderContent(palette, imGuiRenderer);
        }
    }

    private void RenderContent(PaletteManager palette, ImGuiRenderer imGuiRenderer)
    {
        if (palette?.PaletteTexture == null)
        {
            ImGui.Text("No palette loaded.");
            return;
        }

        // Bind the palette texture for ImGui if not yet done
        if (!_textureBound)
        {
            _paletteTextureId = imGuiRenderer.BindTexture(palette.PaletteTexture);
            _textureBound = true;
        }

        // Base scale fits texture to BaseDisplayWidth, then zoom multiplies
        float baseScale = BaseDisplayWidth / palette.PaletteWidth;
        float scale = baseScale * _zoom;
        var imageSize = new Vector2(palette.PaletteWidth * scale, palette.PaletteHeight * scale);

        // Scrollable child region for pan/zoom
        var availableSize = ImGui.GetContentRegionAvail();
        float childHeight = MathF.Max(availableSize.Y - 120f, 100f);
        ImGui.BeginChild("##paletteScroll", new Vector2(availableSize.X, childHeight), true,
            ImGuiWindowFlags.HorizontalScrollbar);

        // Handle scroll-wheel zoom centered on mouse cursor
        if (ImGui.IsWindowHovered())
        {
            var io = ImGui.GetIO();
            if (io.MouseWheel != 0)
            {
                var mousePos = ImGui.GetMousePos();
                var windowPos = ImGui.GetCursorScreenPos();
                var scroll = new Vector2(ImGui.GetScrollX(), ImGui.GetScrollY());

                // Mouse position relative to content (accounting for current scroll)
                float contentMouseX = mousePos.X - windowPos.X + scroll.X;
                float contentMouseY = mousePos.Y - windowPos.Y + scroll.Y;

                // Position in normalized texture space before zoom
                float texU = contentMouseX / imageSize.X;
                float texV = contentMouseY / imageSize.Y;

                float oldZoom = _zoom;
                _zoom = MathF.Round(Math.Clamp(_zoom + io.MouseWheel * 0.2f * _zoom, MinZoom, MaxZoom) * 100f) / 100f;

                // Recompute image size after zoom
                scale = baseScale * _zoom;
                var newImageSize = new Vector2(palette.PaletteWidth * scale, palette.PaletteHeight * scale);

                // Adjust scroll so the texel under the mouse stays in place
                float newContentMouseX = texU * newImageSize.X;
                float newContentMouseY = texV * newImageSize.Y;
                ImGui.SetScrollX(scroll.X + (newContentMouseX - contentMouseX));
                ImGui.SetScrollY(scroll.Y + (newContentMouseY - contentMouseY));

                imageSize = newImageSize;
            }
        }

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

        // Draw UV markers for selected faces
        if (HighlightedUVs != null && HighlightedUVs.Count > 0)
        {
            var drawList = ImGui.GetWindowDrawList();
            const float halfSize = 3f;
            uint outlineColor = ImGui.GetColorU32(new Vector4(0, 0, 0, 1));
            uint fillColor = ImGui.GetColorU32(new Vector4(1, 1, 1, 1));

            foreach (var uv in HighlightedUVs)
            {
                var center = new Vector2(
                    cursorPos.X + uv.X * imageSize.X,
                    cursorPos.Y + uv.Y * imageSize.Y);
                var min = new Vector2(center.X - halfSize, center.Y - halfSize);
                var max = new Vector2(center.X + halfSize, center.Y + halfSize);

                drawList.AddRectFilled(min, max, fillColor);
                drawList.AddRect(min, max, outlineColor, 0f, ImDrawFlags.None, 2f);
            }
        }

        ImGui.EndChild();

        // Zoom indicator
        ImGui.Text($"Zoom: {_zoom:F1}x  (scroll to zoom)");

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
    }

    /// <summary>Reset texture binding (call when palette texture changes).</summary>
    public void InvalidateTexture()
    {
        _textureBound = false;
    }
}
