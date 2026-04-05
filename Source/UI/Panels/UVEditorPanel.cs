using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Texturing;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Displays the UV layout of the active mesh in a 2D editor view.
/// Supports pan (MMB drag), zoom (scroll), selection, and transforms (move/scale/rotate).
/// </summary>
public class UVEditorPanel
{
    private enum TransformMode { None, Move, Scale, Rotate }

    private Vector2 _panOffset = Vector2.Zero;
    private float _zoom = 1.0f;
    private bool _isPanning;
    private Vector2 _lastMousePos;

    private readonly UVSelection _uvSelection = new();

    // Box selection state
    private bool _isBoxSelecting;
    private Vector2 _boxSelectStart;

    // Transform state
    private TransformMode _transformMode = TransformMode.None;
    private Dictionary<int, Microsoft.Xna.Framework.Vector2> _beforeUVs;
    private Vector2 _transformStartMouseUV;
    private Vector2 _selectionCenter;
    private float _initialScaleDistance;
    private float _initialRotateAngle;

    private const float PickRadius = 8f;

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

        HandleInput(mesh, state.CommandStack, windowPos, windowSize, origin, size);

        DrawCheckerboard(drawList, origin, size);

        // UV space border (0–1 box)
        var tl = UVToScreen(Vector2.Zero, origin, size);
        var br = UVToScreen(Vector2.One, origin, size);
        drawList.AddRect(tl, br, ImGui.GetColorU32(new Vector4(0.5f, 0.5f, 0.5f, 1f)), 0, ImDrawFlags.None, 2f);

        DrawUVWireframe(drawList, mesh, state.SelectionManager, origin, size);
        DrawVertexDots(drawList, mesh, state.SelectionManager, origin, size);
        DrawBoxSelectRect(drawList);

        // Status bar
        var mouseUV = ScreenToUV(ImGui.GetMousePos(), origin, size);
        string modeText = _transformMode switch
        {
            TransformMode.Move => "  [Moving UVs]",
            TransformMode.Scale => "  [Scaling UVs]",
            TransformMode.Rotate => "  [Rotating UVs]",
            _ => ""
        };
        ImGui.SetCursorScreenPos(windowPos + new Vector2(5, windowSize.Y - 20));
        ImGui.Text($"UV: ({mouseUV.X:F3}, {mouseUV.Y:F3})  Zoom: {_zoom:F1}x  Sel: {_uvSelection.SelectedHalfEdgeIds.Count}{modeText}");
    }

    private void HandleInput(HalfEdgeMesh mesh, CommandStack commandStack,
        Vector2 windowPos, Vector2 windowSize, Vector2 origin, float size)
    {
        var io = ImGui.GetIO();
        var mousePos = io.MousePos;

        bool inArea = mousePos.X >= windowPos.X && mousePos.X <= windowPos.X + windowSize.X
                   && mousePos.Y >= windowPos.Y && mousePos.Y <= windowPos.Y + windowSize.Y;

        // Handle active transform even if cursor leaves the area
        if (_transformMode != TransformMode.None)
        {
            HandleActiveTransform(mesh, commandStack, origin, size);
            return;
        }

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
            return;
        }
        else
        {
            _isPanning = false;
        }

        // Key shortcuts (only when no transform is active)
        if (_uvSelection.HasSelection)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.G))
            {
                BeginTransform(TransformMode.Move, mesh, origin, size);
                return;
            }
            if (ImGui.IsKeyPressed(ImGuiKey.S))
            {
                BeginTransform(TransformMode.Scale, mesh, origin, size);
                return;
            }
            if (ImGui.IsKeyPressed(ImGuiKey.R))
            {
                BeginTransform(TransformMode.Rotate, mesh, origin, size);
                return;
            }
            if (ImGui.IsKeyPressed(ImGuiKey.P))
            {
                foreach (var id in _uvSelection.SelectedHalfEdgeIds)
                    _uvSelection.TogglePin(id);
                return;
            }
        }

        HandleSelection(mesh, origin, size);
    }

    private void HandleSelection(HalfEdgeMesh mesh, Vector2 origin, float size)
    {
        var io = ImGui.GetIO();
        var mousePos = io.MousePos;
        bool shift = io.KeyShift;

        // Box select: drag started on empty space
        if (_isBoxSelecting)
        {
            if (ImGui.IsMouseReleased(ImGuiMouseButton.Left))
            {
                FinishBoxSelect(mesh, origin, size, shift);
                _isBoxSelecting = false;
            }
            return;
        }

        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            int nearestId = FindNearestHalfEdge(mesh, mousePos, origin, size);

            if (nearestId >= 0)
            {
                // Clicked on a vertex
                if (shift)
                    _uvSelection.Toggle(nearestId);
                else
                {
                    _uvSelection.DeselectAll();
                    _uvSelection.Select(nearestId);
                }
            }
            else
            {
                // Clicked empty space — start box select
                if (!shift)
                    _uvSelection.DeselectAll();
                _isBoxSelecting = true;
                _boxSelectStart = mousePos;
            }
        }
    }

    private int FindNearestHalfEdge(HalfEdgeMesh mesh, Vector2 mouseScreen, Vector2 origin, float size)
    {
        int bestId = -1;
        float bestDist = PickRadius;

        foreach (var face in mesh.Faces)
        {
            foreach (var he in face.GetEdges())
            {
                var uv = mesh.GetCornerUV(he);
                var screenPos = UVToScreen(ToNumerics(uv), origin, size);
                float dist = Vector2.Distance(mouseScreen, screenPos);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestId = he.Id;
                }
            }
        }

        return bestId;
    }

    private void FinishBoxSelect(HalfEdgeMesh mesh, Vector2 origin, float size, bool additive)
    {
        var mousePos = ImGui.GetMousePos();
        float minX = MathF.Min(_boxSelectStart.X, mousePos.X);
        float maxX = MathF.Max(_boxSelectStart.X, mousePos.X);
        float minY = MathF.Min(_boxSelectStart.Y, mousePos.Y);
        float maxY = MathF.Max(_boxSelectStart.Y, mousePos.Y);

        if (!additive)
            _uvSelection.DeselectAll();

        foreach (var face in mesh.Faces)
        {
            foreach (var he in face.GetEdges())
            {
                var uv = mesh.GetCornerUV(he);
                var screenPos = UVToScreen(ToNumerics(uv), origin, size);
                if (screenPos.X >= minX && screenPos.X <= maxX &&
                    screenPos.Y >= minY && screenPos.Y <= maxY)
                {
                    _uvSelection.Select(he.Id);
                }
            }
        }
    }

    private void BeginTransform(TransformMode mode, HalfEdgeMesh mesh, Vector2 origin, float size)
    {
        _transformMode = mode;
        _transformStartMouseUV = ScreenToUV(ImGui.GetMousePos(), origin, size);

        // Snapshot UVs of selected half-edges
        _beforeUVs = new Dictionary<int, Microsoft.Xna.Framework.Vector2>();
        foreach (var id in _uvSelection.SelectedHalfEdgeIds)
        {
            if (mesh.HalfEdgeUVs.TryGetValue(id, out var uv))
                _beforeUVs[id] = uv;
        }

        // Compute selection center in UV space
        if (_beforeUVs.Count > 0)
        {
            var sum = Vector2.Zero;
            foreach (var uv in _beforeUVs.Values)
                sum += ToNumerics(uv);
            _selectionCenter = sum / _beforeUVs.Count;
        }

        if (mode == TransformMode.Scale)
        {
            _initialScaleDistance = Vector2.Distance(_transformStartMouseUV, _selectionCenter);
            if (_initialScaleDistance < 0.0001f)
                _initialScaleDistance = 0.01f;
        }

        if (mode == TransformMode.Rotate)
        {
            var diff = _transformStartMouseUV - _selectionCenter;
            _initialRotateAngle = MathF.Atan2(diff.Y, diff.X);
        }
    }

    private void HandleActiveTransform(HalfEdgeMesh mesh, CommandStack commandStack,
        Vector2 origin, float size)
    {
        var mouseUV = ScreenToUV(ImGui.GetMousePos(), origin, size);

        // Cancel on Escape or right-click
        if (ImGui.IsKeyPressed(ImGuiKey.Escape) || ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            CancelTransform(mesh);
            return;
        }

        // Confirm on left-click
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            ConfirmTransform(mesh, commandStack);
            return;
        }

        // Live preview
        ApplyTransformPreview(mesh, mouseUV);
    }

    private void ApplyTransformPreview(HalfEdgeMesh mesh, Vector2 mouseUV)
    {
        foreach (var (id, originalUV) in _beforeUVs)
        {
            if (_uvSelection.IsPinned(id)) continue;

            var origN = ToNumerics(originalUV);
            Vector2 newUV;

            switch (_transformMode)
            {
                case TransformMode.Move:
                    var delta = mouseUV - _transformStartMouseUV;
                    newUV = origN + delta;
                    break;

                case TransformMode.Scale:
                    float currentDist = Vector2.Distance(mouseUV, _selectionCenter);
                    float scaleFactor = currentDist / _initialScaleDistance;
                    newUV = _selectionCenter + (origN - _selectionCenter) * scaleFactor;
                    break;

                case TransformMode.Rotate:
                    var diffCurrent = mouseUV - _selectionCenter;
                    float currentAngle = MathF.Atan2(diffCurrent.Y, diffCurrent.X);
                    float angleDelta = currentAngle - _initialRotateAngle;
                    float cos = MathF.Cos(angleDelta);
                    float sin = MathF.Sin(angleDelta);
                    var offset = origN - _selectionCenter;
                    newUV = _selectionCenter + new Vector2(
                        offset.X * cos - offset.Y * sin,
                        offset.X * sin + offset.Y * cos);
                    break;

                default:
                    newUV = origN;
                    break;
            }

            mesh.HalfEdgeUVs[id] = ToXna(newUV);
        }
    }

    private void ConfirmTransform(HalfEdgeMesh mesh, CommandStack commandStack)
    {
        string desc = _transformMode switch
        {
            TransformMode.Move => "Move UVs",
            TransformMode.Scale => "Scale UVs",
            TransformMode.Rotate => "Rotate UVs",
            _ => "UV Transform"
        };

        var cmd = new UVTransformCommand(mesh, _beforeUVs, desc);
        commandStack.Execute(cmd);
        _transformMode = TransformMode.None;
        _beforeUVs = null;
    }

    private void CancelTransform(HalfEdgeMesh mesh)
    {
        // Restore original UVs
        foreach (var (id, uv) in _beforeUVs)
            mesh.HalfEdgeUVs[id] = uv;

        _transformMode = TransformMode.None;
        _beforeUVs = null;
    }

    private void DrawCheckerboard(ImDrawListPtr drawList, Vector2 origin, float size)
    {
        int squares = 8;
        float squareSize = size * _zoom / squares;
        // UV(0,1) is screen top-left because Y is flipped (UV Y=1 → screen top)
        var tl = UVToScreen(new Vector2(0, 1), origin, size);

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
        uint pinnedDot = ImGui.GetColorU32(new Vector4(0.2f, 0.6f, 1f, 1f));
        uint pinnedSelectedDot = ImGui.GetColorU32(new Vector4(0.4f, 0.8f, 1f, 1f));

        var drawnPositions = new HashSet<(int, int)>();

        foreach (var face in mesh.Faces)
        {
            var edges = face.GetEdges().ToList();
            for (int i = 0; i < edges.Count; i++)
            {
                var he = edges[i];
                var uv = mesh.GetCornerUV(he);
                var screenPos = UVToScreen(ToNumerics(uv), origin, size);

                // Deduplicate dots at the same screen pixel
                int sx = (int)(screenPos.X * 10);
                int sy = (int)(screenPos.Y * 10);
                if (!drawnPositions.Add((sx, sy))) continue;

                bool uvSelected = _uvSelection.SelectedHalfEdgeIds.Contains(he.Id);
                bool pinned = _uvSelection.IsPinned(he.Id);
                bool vertSelected = selection.SelectedVertexIds.Contains(he.Origin.Id);

                uint color;
                float radius;

                if (uvSelected && pinned)
                {
                    color = pinnedSelectedDot;
                    radius = 5f;
                }
                else if (uvSelected)
                {
                    color = selectedDot;
                    radius = 5f;
                }
                else if (pinned)
                {
                    color = pinnedDot;
                    radius = 3.5f;
                }
                else if (vertSelected)
                {
                    color = selectedDot;
                    radius = 4f;
                }
                else
                {
                    color = dotColor;
                    radius = 2.5f;
                }

                drawList.AddCircleFilled(screenPos, radius, color);
            }
        }
    }

    private void DrawBoxSelectRect(ImDrawListPtr drawList)
    {
        if (!_isBoxSelecting) return;

        var mousePos = ImGui.GetMousePos();
        uint borderColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.8f));
        uint fillColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.1f));
        drawList.AddRectFilled(_boxSelectStart, mousePos, fillColor);
        drawList.AddRect(_boxSelectStart, mousePos, borderColor);
    }

    private static Vector2 ToNumerics(Microsoft.Xna.Framework.Vector2 v) => new(v.X, v.Y);
    private static Microsoft.Xna.Framework.Vector2 ToXna(Vector2 v) => new(v.X, v.Y);
}
