using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;
using TinyMesh.Editor.Selection;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Displays the UV layout of the active mesh in a 2D editor view.
/// Supports pan (MMB drag), zoom (scroll), and highlights selected geometry.
/// </summary>
public class UVEditorPanel
{
    private Vector2 _panOffset = Vector2.Zero;
    private float _zoom = 1.0f;
    private bool _isPanning;
    private Vector2 _lastMousePos;

    /// <summary>
    /// Convert UV coordinates (0–1 range) to screen-space pixel coordinates.
    /// UV Y is flipped so that (0,0) is bottom-left as in standard UV space.
    /// </summary>
    private Vector2 UVToScreen(Vector2 uv, Vector2 origin, float size)
    {
        return origin + new Vector2(uv.X * size * _zoom, (1f - uv.Y) * size * _zoom) + _panOffset;
    }

    /// <summary>
    /// Convert screen-space pixel coordinates back to UV coordinates.
    /// </summary>
    private Vector2 ScreenToUV(Vector2 screen, Vector2 origin, float size)
    {
        var rel = (screen - origin - _panOffset) / (size * _zoom);
        return new Vector2(rel.X, 1f - rel.Y);
    }

    public void Render(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null)
        {
            ImGui.Text("No active object");
            return;
        }

        var windowPos = ImGui.GetCursorScreenPos();
        var windowSize = ImGui.GetContentRegionAvail();
        float size = MathF.Min(windowSize.X, windowSize.Y) * 0.9f;
        var origin = windowPos + (windowSize - new Vector2(size * _zoom, size * _zoom)) * 0.5f;

        var drawList = ImGui.GetWindowDrawList();

        HandleInput(windowPos, windowSize);

        DrawCheckerboard(drawList, origin, size);

        // UV space border (0–1 box)
        var tl = UVToScreen(Vector2.Zero, origin, size);
        var br = UVToScreen(Vector2.One, origin, size);
        drawList.AddRect(tl, br, ImGui.GetColorU32(new Vector4(0.5f, 0.5f, 0.5f, 1f)), 0, ImDrawFlags.None, 2f);

        DrawUVWireframe(drawList, mesh, state.SelectionManager, origin, size);
        DrawVertexDots(drawList, mesh, state.SelectionManager, origin, size);

        // Status bar showing cursor UV position and zoom level
        var mouseUV = ScreenToUV(ImGui.GetMousePos(), origin, size);
        ImGui.SetCursorScreenPos(windowPos + new Vector2(5, windowSize.Y - 20));
        ImGui.Text($"UV: ({mouseUV.X:F3}, {mouseUV.Y:F3})  Zoom: {_zoom:F1}x");
    }

    private void HandleInput(Vector2 windowPos, Vector2 windowSize)
    {
        var io = ImGui.GetIO();
        var mousePos = io.MousePos;

        bool inArea = mousePos.X >= windowPos.X && mousePos.X <= windowPos.X + windowSize.X
                   && mousePos.Y >= windowPos.Y && mousePos.Y <= windowPos.Y + windowSize.Y;
        if (!inArea) return;

        // Scroll to zoom
        if (io.MouseWheel != 0)
        {
            float zoomDelta = io.MouseWheel > 0 ? 1.1f : 0.9f;
            _zoom = Math.Clamp(_zoom * zoomDelta, 0.1f, 20f);
        }

        // MMB drag to pan
        if (ImGui.IsMouseDown(ImGuiMouseButton.Middle))
        {
            if (_isPanning)
            {
                var delta = mousePos - _lastMousePos;
                _panOffset += delta;
            }
            _isPanning = true;
            _lastMousePos = mousePos;
        }
        else
        {
            _isPanning = false;
        }
    }

    private void DrawCheckerboard(ImDrawListPtr drawList, Vector2 origin, float size)
    {
        int squares = 8;
        float squareSize = size * _zoom / squares;
        var tl = UVToScreen(Vector2.Zero, origin, size);

        uint colorA = ImGui.GetColorU32(new Vector4(0.2f, 0.2f, 0.2f, 1f));
        uint colorB = ImGui.GetColorU32(new Vector4(0.3f, 0.3f, 0.3f, 1f));

        for (int y = 0; y < squares; y++)
        {
            for (int x = 0; x < squares; x++)
            {
                uint color = ((x + y) % 2 == 0) ? colorA : colorB;
                var sqTL = tl + new Vector2(x * squareSize, y * squareSize);
                var sqBR = sqTL + new Vector2(squareSize, squareSize);
                drawList.AddRectFilled(sqTL, sqBR, color);
            }
        }
    }

    private void DrawUVWireframe(ImDrawListPtr drawList, HalfEdgeMesh mesh,
        SelectionManager selection, Vector2 origin, float size)
    {
        uint lineColor = ImGui.GetColorU32(new Vector4(0.7f, 0.7f, 0.7f, 0.8f));
        uint selectedColor = ImGui.GetColorU32(new Vector4(1f, 0.6f, 0.1f, 1f));

        foreach (var face in mesh.Faces)
        {
            bool isSelected = selection.SelectedFaceIds.Contains(face.Id);
            uint color = isSelected ? selectedColor : lineColor;
            float thickness = isSelected ? 2f : 1f;

            var uvs = mesh.GetFaceCornerUVs(face);
            if (uvs.Count < 2) continue;

            for (int i = 0; i < uvs.Count; i++)
            {
                int next = (i + 1) % uvs.Count;
                var a = UVToScreen(ToNumerics(uvs[i]), origin, size);
                var b = UVToScreen(ToNumerics(uvs[next]), origin, size);
                drawList.AddLine(a, b, color, thickness);
            }
        }
    }

    private void DrawVertexDots(ImDrawListPtr drawList, HalfEdgeMesh mesh,
        SelectionManager selection, Vector2 origin, float size)
    {
        uint dotColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f));
        uint selectedDot = ImGui.GetColorU32(new Vector4(1f, 0.8f, 0.2f, 1f));

        var drawnPositions = new HashSet<(int, int)>();

        foreach (var face in mesh.Faces)
        {
            var edges = face.GetEdges().ToList();
            for (int i = 0; i < edges.Count; i++)
            {
                var uv = mesh.GetCornerUV(edges[i]);
                var screenPos = UVToScreen(ToNumerics(uv), origin, size);

                // Deduplicate dots at the same screen pixel
                int sx = (int)(screenPos.X * 10);
                int sy = (int)(screenPos.Y * 10);
                if (!drawnPositions.Add((sx, sy))) continue;

                bool vertSelected = selection.SelectedVertexIds.Contains(edges[i].Origin.Id);
                uint color = vertSelected ? selectedDot : dotColor;
                float radius = vertSelected ? 4f : 2.5f;
                drawList.AddCircleFilled(screenPos, radius, color);
            }
        }
    }

    private static Vector2 ToNumerics(Microsoft.Xna.Framework.Vector2 v) => new(v.X, v.Y);
}
