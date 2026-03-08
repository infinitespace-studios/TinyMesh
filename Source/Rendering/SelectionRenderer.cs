using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.UI;

namespace TinyMesh.Rendering;

public class SelectionRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private BasicEffect _effect;

    private readonly List<VertexPositionColor> _vertices = new();
    private readonly List<short> _indices = new();
    private readonly HashSet<(int, int)> _visited = new();
    private VertexPositionColor[] _vertexArray = Array.Empty<VertexPositionColor>();
    private short[] _indexArray = Array.Empty<short>();

    // Pre-allocated arrays for box select overlay (avoids per-frame GC pressure)
    private readonly VertexPositionColor[] _boxFillVerts = new VertexPositionColor[4];
    private readonly short[] _boxFillIdx = { 0, 1, 2, 0, 2, 3 };
    private readonly VertexPositionColor[] _boxLineVerts = new VertexPositionColor[4];
    private readonly short[] _boxLineIdx = { 0, 1, 1, 2, 2, 3, 3, 0 };

    // Pre-allocated arrays for circle select overlay
    private const int CircleSegments = 48;
    private readonly VertexPositionColor[] _circleLineVerts = new VertexPositionColor[CircleSegments];
    private readonly short[] _circleLineIdx = InitCircleIndices(CircleSegments);

    private static short[] InitCircleIndices(int segments)
    {
        var idx = new short[segments * 2];
        for (int i = 0; i < segments; i++)
        {
            idx[i * 2] = (short)i;
            idx[i * 2 + 1] = (short)((i + 1) % segments);
        }
        return idx;
    }

    private static readonly RasterizerState NoCullRasterizer = new()
    {
        CullMode = CullMode.None,
        FillMode = FillMode.Solid,
        DepthBias = -0.0001f,
        SlopeScaleDepthBias = -0.5f
    };

    private static readonly RasterizerState WireRasterizer = new()
    {
        CullMode = CullMode.None,
        FillMode = FillMode.Solid,
        DepthBias = -0.0002f
    };

    public SelectionRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        _effect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
            TextureEnabled = false
        };
    }

    public void Draw(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, Matrix worldTransform)
    {
        if (mesh == null) return;

        _effect.World = worldTransform;
        _effect.View = camera.View;
        _effect.Projection = camera.Projection;

        // Always draw mode indicators for the active mesh in edit mode
        DrawModeIndicators(gd, camera, selection, mesh);

        // Draw hover preview before selection so selection draws on top
        DrawHoverPreview(gd, camera, selection, mesh);

        if (!selection.HasSelection) return;

        // Draw selected faces as translucent overlay
        DrawSelectedFaces(gd, selection, mesh);

        // Draw selected edges as highlighted lines
        DrawSelectedEdges(gd, selection, mesh);

        // Draw selected vertices as white dots
        DrawSelectedVertices(gd, camera, selection, mesh);
    }

    /// <summary>
    /// Draws a subtle highlight on the element under the mouse cursor.
    /// Uses Theme.HoverHighlight (yellow, low alpha) to distinguish from selection.
    /// </summary>
    private void DrawHoverPreview(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (!selection.HoveredElementId.HasValue) return;
        int id = selection.HoveredElementId.Value;

        // Don't draw hover on already-selected elements
        if (selection.IsSelected(id)) return;

        switch (selection.CurrentMode)
        {
            case SelectionMode.Vertex:
                DrawHoveredVertex(gd, camera, mesh, id);
                break;
            case SelectionMode.Edge:
                DrawHoveredEdge(gd, mesh, id);
                break;
            case SelectionMode.Face:
                DrawHoveredFace(gd, mesh, id);
                break;
        }
    }

    private void DrawHoveredVertex(GraphicsDevice gd, Camera camera, HalfEdgeMesh mesh, int vertexId)
    {
        var vertex = mesh.Vertices.FirstOrDefault(v => v.Id == vertexId);
        if (vertex == null) return;

        _vertices.Clear();
        var color = new Color(Theme.HoverHighlight.X, Theme.HoverHighlight.Y, Theme.HoverHighlight.Z, 0.9f);

        float dotSize = 0.04f * MathHelper.Clamp(camera.Distance * 0.1f, 0.5f, 3.0f);
        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        Vector3 up = Vector3.Cross(right, forward);

        var p = vertex.Position;
        var r = right * dotSize;
        var u = up * dotSize;

        _vertices.Add(new VertexPositionColor(p - r - u, color));
        _vertices.Add(new VertexPositionColor(p + r - u, color));
        _vertices.Add(new VertexPositionColor(p + r + u, color));
        _vertices.Add(new VertexPositionColor(p - r - u, color));
        _vertices.Add(new VertexPositionColor(p + r + u, color));
        _vertices.Add(new VertexPositionColor(p - r + u, color));

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleList, _vertexArray, 0, _vertices.Count / 3);
        }

        gd.BlendState = BlendState.Opaque;
    }

    private void DrawHoveredEdge(GraphicsDevice gd, HalfEdgeMesh mesh, int edgeId)
    {
        var he = mesh.HalfEdges.FirstOrDefault(e => e.Id == edgeId);
        if (he?.Destination == null) return;

        _vertices.Clear();
        var color = new Color(Theme.HoverHighlight.X, Theme.HoverHighlight.Y, Theme.HoverHighlight.Z, 0.9f);

        _vertices.Add(new VertexPositionColor(he.Origin.Position, color));
        _vertices.Add(new VertexPositionColor(he.Destination.Position, color));

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, 1);
        }

        gd.BlendState = BlendState.Opaque;
    }

    private void DrawHoveredFace(GraphicsDevice gd, HalfEdgeMesh mesh, int faceId)
    {
        var face = mesh.Faces.FirstOrDefault(f => f.Id == faceId);
        if (face == null) return;

        _vertices.Clear();
        _indices.Clear();
        var color = new Color(Theme.HoverHighlight.X, Theme.HoverHighlight.Y, Theme.HoverHighlight.Z, Theme.HoverHighlight.W);

        int count = face.VertexCount;
        if (count < 3) return;

        foreach (var v in face.GetVertices())
            _vertices.Add(new VertexPositionColor(v.Position, color));

        for (int i = 1; i < count - 1; i++)
        {
            _indices.Add(0);
            _indices.Add((short)i);
            _indices.Add((short)(i + 1));
        }

        gd.DepthStencilState = DepthStencilState.DepthRead;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);
        EnsureArraySize(ref _indexArray, _indices.Count);
        _indices.CopyTo(_indexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
                _vertexArray, 0, _vertices.Count,
                _indexArray, 0, _indices.Count / 3);
        }

        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
    }

    /// <summary>
    /// Draws subtle visual indicators showing the current edit sub-mode on the mesh.
    /// Vertex mode: dots at all vertices. Edge mode: all edges highlighted.
    /// </summary>
    private void DrawModeIndicators(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        switch (selection.CurrentMode)
        {
            case SelectionMode.Vertex:
                DrawAllVertexDots(gd, camera, selection, mesh);
                break;
            case SelectionMode.Edge:
                DrawAllEdgeHighlights(gd, selection, mesh);
                break;
            case SelectionMode.Face:
                DrawAllFaceOverlay(gd, selection, mesh);
                break;
        }
    }

    private void DrawAllVertexDots(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        _vertices.Clear();
        var unselectedColor = new Color(0.6f, 0.65f, 0.8f, 0.85f);
        var selectedColor = new Color(Theme.SelectVertex.X, Theme.SelectVertex.Y, Theme.SelectVertex.Z, Theme.SelectVertex.W);

        float dotSize = 0.025f * MathHelper.Clamp(camera.Distance * 0.1f, 0.5f, 3.0f);

        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        Vector3 up = Vector3.Cross(right, forward);

        foreach (var v in mesh.Vertices)
        {
            var p = v.Position;
            var color = selection.SelectedVertexIds.Contains(v.Id) ? selectedColor : unselectedColor;
            var r = right * dotSize;
            var u = up * dotSize;

            _vertices.Add(new VertexPositionColor(p - r - u, color));
            _vertices.Add(new VertexPositionColor(p + r - u, color));
            _vertices.Add(new VertexPositionColor(p + r + u, color));

            _vertices.Add(new VertexPositionColor(p - r - u, color));
            _vertices.Add(new VertexPositionColor(p + r + u, color));
            _vertices.Add(new VertexPositionColor(p - r + u, color));
        }

        if (_vertices.Count < 3) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleList, _vertexArray, 0, _vertices.Count / 3);
        }

        gd.BlendState = BlendState.Opaque;
    }

    private void DrawAllEdgeHighlights(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        _vertices.Clear();
        _visited.Clear();
        var unselectedColor = new Color(0.55f, 0.6f, 0.8f, 0.85f);
        var selectedColor = new Color(Theme.SelectEdge.X, Theme.SelectEdge.Y, Theme.SelectEdge.Z, Theme.SelectEdge.W);

        foreach (var he in mesh.HalfEdges)
        {
            var dest = he.Destination;
            if (dest == null) continue;

            int a = System.Math.Min(he.Origin.Id, dest.Id);
            int b = System.Math.Max(he.Origin.Id, dest.Id);
            if (!_visited.Add((a, b))) continue;

            var color = selection.SelectedEdgeIds.Contains(he.Id) ? selectedColor : unselectedColor;
            _vertices.Add(new VertexPositionColor(he.Origin.Position, color));
            _vertices.Add(new VertexPositionColor(dest.Position, color));
        }

        if (_vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, _vertices.Count / 2);
        }

        gd.BlendState = BlendState.Opaque;
    }

    private void DrawAllFaceOverlay(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        // Draw wireframe edges colored by face selection — no full-face tint
        _vertices.Clear();
        _visited.Clear();
        var unselColor = new Color(0.45f, 0.5f, 0.7f, 0.5f);
        var selColor = new Color(Theme.SelectFace.X, Theme.SelectFace.Y, Theme.SelectFace.Z, 0.9f);

        foreach (var he in mesh.HalfEdges)
        {
            var dest = he.Destination;
            if (dest == null) continue;

            int a = System.Math.Min(he.Origin.Id, dest.Id);
            int b = System.Math.Max(he.Origin.Id, dest.Id);
            if (!_visited.Add((a, b))) continue;

            bool adjSelected = (he.Face != null && selection.SelectedFaceIds.Contains(he.Face.Id))
                || (he.Twin?.Face != null && selection.SelectedFaceIds.Contains(he.Twin.Face.Id));
            var color = adjSelected ? selColor : unselColor;

            _vertices.Add(new VertexPositionColor(he.Origin.Position, color));
            _vertices.Add(new VertexPositionColor(dest.Position, color));
        }

        if (_vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, _vertices.Count / 2);
        }

        gd.BlendState = BlendState.Opaque;
    }

    private void DrawSelectedFaces(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedFaceIds.Count == 0) return;

        _vertices.Clear();
        _indices.Clear();
        var selColor = new Color(Theme.SelectFace.X, Theme.SelectFace.Y, Theme.SelectFace.Z, Theme.SelectFace.W);

        foreach (var face in selection.GetSelectedFaces(mesh))
        {
            int count = face.VertexCount;
            if (count < 3) continue;

            int offset = _vertices.Count;
            foreach (var v in face.GetVertices())
                _vertices.Add(new VertexPositionColor(v.Position, selColor));

            for (int i = 1; i < count - 1; i++)
            {
                _indices.Add((short)offset);
                _indices.Add((short)(offset + i));
                _indices.Add((short)(offset + i + 1));
            }
        }

        if (_vertices.Count < 3 || _indices.Count == 0) return;

        gd.DepthStencilState = DepthStencilState.DepthRead;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);
        EnsureArraySize(ref _indexArray, _indices.Count);
        _indices.CopyTo(_indexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
                _vertexArray, 0, _vertices.Count,
                _indexArray, 0, _indices.Count / 3);
        }

        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
    }

    private void DrawSelectedEdges(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedEdgeIds.Count == 0) return;

        _vertices.Clear();
        var edgeColor = new Color(Theme.SelectEdge.X, Theme.SelectEdge.Y, Theme.SelectEdge.Z, Theme.SelectEdge.W);

        foreach (var he in selection.GetSelectedEdges(mesh))
        {
            var dest = he.Destination;
            if (dest == null) continue;

            _vertices.Add(new VertexPositionColor(he.Origin.Position, edgeColor));
            _vertices.Add(new VertexPositionColor(dest.Position, edgeColor));
        }

        if (_vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.Opaque;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, _vertices.Count / 2);
        }
    }

    private void DrawSelectedVertices(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedVertexIds.Count == 0) return;

        _vertices.Clear();
        var vertColor = new Color(Theme.SelectVertex.X, Theme.SelectVertex.Y, Theme.SelectVertex.Z, Theme.SelectVertex.W);

        float dotSize = 0.03f * MathHelper.Clamp(camera.Distance * 0.1f, 0.5f, 3.0f);

        // Compute camera-facing billboard axes
        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        Vector3 up = Vector3.Cross(right, forward);

        foreach (var v in selection.GetSelectedVertices(mesh))
        {
            var p = v.Position;
            // Create a small quad (2 triangles) billboard at each vertex
            var r = right * dotSize;
            var u = up * dotSize;

            _vertices.Add(new VertexPositionColor(p - r - u, vertColor));
            _vertices.Add(new VertexPositionColor(p + r - u, vertColor));
            _vertices.Add(new VertexPositionColor(p + r + u, vertColor));

            _vertices.Add(new VertexPositionColor(p - r - u, vertColor));
            _vertices.Add(new VertexPositionColor(p + r + u, vertColor));
            _vertices.Add(new VertexPositionColor(p - r + u, vertColor));
        }

        if (_vertices.Count < 3) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.Opaque;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleList, _vertexArray, 0, _vertices.Count / 3);
        }
    }

    /// <summary>
    /// Draws a bright preview line through the midpoints of the loop cut path.
    /// </summary>
    public void DrawLoopCutPreview(GraphicsDevice gd, Camera camera, List<Vector3> loopPoints, Matrix worldTransform)
    {
        if (loopPoints == null || loopPoints.Count < 2) return;

        _effect.World = worldTransform;
        _effect.View = camera.View;
        _effect.Projection = camera.Projection;

        _vertices.Clear();
        var color = new Color(1.0f, 0.9f, 0.1f, 1.0f); // bright yellow

        for (int i = 0; i < loopPoints.Count - 1; i++)
        {
            _vertices.Add(new VertexPositionColor(loopPoints[i], color));
            _vertices.Add(new VertexPositionColor(loopPoints[i + 1], color));
        }

        // Close the loop if it has enough points
        if (loopPoints.Count > 2)
        {
            _vertices.Add(new VertexPositionColor(loopPoints[^1], color));
            _vertices.Add(new VertexPositionColor(loopPoints[0], color));
        }

        if (_vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.Opaque;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, _vertices.Count / 2);
        }
    }

    /// <summary>
    /// Draws a circle on the mesh surface showing the weight brush radius.
    /// </summary>
    public void DrawBrushPreview(GraphicsDevice gd, Camera camera, Vector3 center, Vector3 normal, float radius, Matrix worldTransform)
    {
        _effect.World = worldTransform;
        _effect.View = camera.View;
        _effect.Projection = camera.Projection;

        _vertices.Clear();
        var color = new Color(Theme.HoverHighlight.X, Theme.HoverHighlight.Y, Theme.HoverHighlight.Z, 0.9f);

        // Build circle perpendicular to surface normal
        var up = MathF.Abs(Vector3.Dot(normal, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        var tangent = Vector3.Normalize(Vector3.Cross(up, normal));
        var bitangent = Vector3.Cross(normal, tangent);

        const int segments = 32;
        for (int i = 0; i < segments; i++)
        {
            float angle0 = MathHelper.TwoPi * i / segments;
            float angle1 = MathHelper.TwoPi * (i + 1) / segments;

            var p0 = center + (tangent * MathF.Cos(angle0) + bitangent * MathF.Sin(angle0)) * radius;
            var p1 = center + (tangent * MathF.Cos(angle1) + bitangent * MathF.Sin(angle1)) * radius;

            _vertices.Add(new VertexPositionColor(p0, color));
            _vertices.Add(new VertexPositionColor(p1, color));
        }

        gd.DepthStencilState = DepthStencilState.DepthRead;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        EnsureArraySize(ref _vertexArray, _vertices.Count);
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.LineList, _vertexArray, 0, _vertices.Count / 2);
        }

        gd.BlendState = BlendState.Opaque;
        gd.DepthStencilState = DepthStencilState.Default;
    }

    private void EnsureArraySize<T>(ref T[] array, int needed)
    {
        if (array.Length < needed) array = new T[needed];
    }

    public void Dispose()
    {
        _effect?.Dispose();
    }

    /// <summary>
    /// Draws a 2D rectangle overlay for box selection.
    /// </summary>
    public void DrawBoxSelectRect(GraphicsDevice gd, Vector2 start, Vector2 end)
    {
        var vp = gd.Viewport;
        var ortho = Matrix.CreateOrthographicOffCenter(0, vp.Width, vp.Height, 0, 0, 1);

        _effect.World = Matrix.Identity;
        _effect.View = Matrix.Identity;
        _effect.Projection = ortho;

        var borderColor = new Color(1f, 1f, 1f, 0.9f);
        var fillColor = new Color(0.3f, 0.5f, 0.8f, 0.15f);

        float x0 = MathF.Min(start.X, end.X);
        float x1 = MathF.Max(start.X, end.X);
        float y0 = MathF.Min(start.Y, end.Y);
        float y1 = MathF.Max(start.Y, end.Y);

        // Fill quad (reuse pre-allocated arrays)
        _boxFillVerts[0] = new VertexPositionColor(new Vector3(x0, y0, 0), fillColor);
        _boxFillVerts[1] = new VertexPositionColor(new Vector3(x1, y0, 0), fillColor);
        _boxFillVerts[2] = new VertexPositionColor(new Vector3(x1, y1, 0), fillColor);
        _boxFillVerts[3] = new VertexPositionColor(new Vector3(x0, y1, 0), fillColor);

        gd.BlendState = BlendState.AlphaBlend;
        gd.DepthStencilState = DepthStencilState.None;
        gd.RasterizerState = RasterizerState.CullNone;

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _boxFillVerts, 0, 4, _boxFillIdx, 0, 2);
        }

        // Border lines (reuse pre-allocated arrays)
        _boxLineVerts[0] = new VertexPositionColor(new Vector3(x0, y0, 0), borderColor);
        _boxLineVerts[1] = new VertexPositionColor(new Vector3(x1, y0, 0), borderColor);
        _boxLineVerts[2] = new VertexPositionColor(new Vector3(x1, y1, 0), borderColor);
        _boxLineVerts[3] = new VertexPositionColor(new Vector3(x0, y1, 0), borderColor);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.LineList, _boxLineVerts, 0, 4, _boxLineIdx, 0, 4);
        }

        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
    }

    /// <summary>
    /// Draws a 2D circle overlay for circle selection.
    /// </summary>
    public void DrawCircleSelectPreview(GraphicsDevice gd, Vector2 center, float radius)
    {
        var vp = gd.Viewport;
        var ortho = Matrix.CreateOrthographicOffCenter(0, vp.Width, vp.Height, 0, 0, 1);

        _effect.World = Matrix.Identity;
        _effect.View = Matrix.Identity;
        _effect.Projection = ortho;

        const int segments = CircleSegments;
        var borderColor = new Color(1f, 1f, 1f, 0.85f);

        for (int i = 0; i < segments; i++)
        {
            float angle = MathHelper.TwoPi * i / segments;
            float x = center.X + MathF.Cos(angle) * radius;
            float y = center.Y + MathF.Sin(angle) * radius;
            _circleLineVerts[i] = new VertexPositionColor(new Vector3(x, y, 0), borderColor);
        }

        gd.BlendState = BlendState.AlphaBlend;
        gd.DepthStencilState = DepthStencilState.None;
        gd.RasterizerState = RasterizerState.CullNone;

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserIndexedPrimitives(PrimitiveType.LineList, _circleLineVerts, 0, segments, _circleLineIdx, 0, segments);
        }

        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
    }
}
