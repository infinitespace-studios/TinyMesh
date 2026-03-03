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

        if (!selection.HasSelection) return;

        // Draw selected faces as translucent overlay
        DrawSelectedFaces(gd, selection, mesh);

        // Draw selected edges as highlighted lines
        DrawSelectedEdges(gd, selection, mesh);

        // Draw selected vertices as white dots
        DrawSelectedVertices(gd, camera, selection, mesh);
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
        var vertices = new List<VertexPositionColor>();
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

            vertices.Add(new VertexPositionColor(p - r - u, color));
            vertices.Add(new VertexPositionColor(p + r - u, color));
            vertices.Add(new VertexPositionColor(p + r + u, color));

            vertices.Add(new VertexPositionColor(p - r - u, color));
            vertices.Add(new VertexPositionColor(p + r + u, color));
            vertices.Add(new VertexPositionColor(p - r + u, color));
        }

        if (vertices.Count < 3) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.TriangleList, 0, vertices.Count / 3);
        }

        vb.Dispose();
        gd.BlendState = BlendState.Opaque;
    }

    private void DrawAllEdgeHighlights(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        var vertices = new List<VertexPositionColor>();
        var unselectedColor = new Color(0.55f, 0.6f, 0.8f, 0.85f);
        var selectedColor = new Color(Theme.SelectEdge.X, Theme.SelectEdge.Y, Theme.SelectEdge.Z, Theme.SelectEdge.W);
        var visited = new HashSet<(int, int)>();

        foreach (var he in mesh.HalfEdges)
        {
            var dest = he.Destination;
            if (dest == null) continue;

            int a = System.Math.Min(he.Origin.Id, dest.Id);
            int b = System.Math.Max(he.Origin.Id, dest.Id);
            if (!visited.Add((a, b))) continue;

            var color = selection.SelectedEdgeIds.Contains(he.Id) ? selectedColor : unselectedColor;
            vertices.Add(new VertexPositionColor(he.Origin.Position, color));
            vertices.Add(new VertexPositionColor(dest.Position, color));
        }

        if (vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.LineList, 0, vertices.Count / 2);
        }

        vb.Dispose();
        gd.BlendState = BlendState.Opaque;
    }

    private void DrawAllFaceOverlay(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        // Draw wireframe edges colored by face selection — no full-face tint
        var vertices = new List<VertexPositionColor>();
        var unselColor = new Color(0.45f, 0.5f, 0.7f, 0.5f);
        var selColor = new Color(Theme.SelectFace.X, Theme.SelectFace.Y, Theme.SelectFace.Z, 0.9f);
        var visited = new HashSet<(int, int)>();

        foreach (var he in mesh.HalfEdges)
        {
            var dest = he.Destination;
            if (dest == null) continue;

            int a = System.Math.Min(he.Origin.Id, dest.Id);
            int b = System.Math.Max(he.Origin.Id, dest.Id);
            if (!visited.Add((a, b))) continue;

            bool adjSelected = (he.Face != null && selection.SelectedFaceIds.Contains(he.Face.Id))
                || (he.Twin?.Face != null && selection.SelectedFaceIds.Contains(he.Twin.Face.Id));
            var color = adjSelected ? selColor : unselColor;

            vertices.Add(new VertexPositionColor(he.Origin.Position, color));
            vertices.Add(new VertexPositionColor(dest.Position, color));
        }

        if (vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.LineList, 0, vertices.Count / 2);
        }

        vb.Dispose();
        gd.BlendState = BlendState.Opaque;
    }

    private void DrawSelectedFaces(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedFaceIds.Count == 0) return;

        var vertices = new List<VertexPositionColor>();
        var selColor = new Color(Theme.SelectFace.X, Theme.SelectFace.Y, Theme.SelectFace.Z, Theme.SelectFace.W);

        foreach (var face in selection.GetSelectedFaces(mesh))
        {
            var verts = face.GetVertices().ToList();
            if (verts.Count < 3) continue;

            int baseIdx = vertices.Count;
            foreach (var v in verts)
                vertices.Add(new VertexPositionColor(v.Position, selColor));
        }

        if (vertices.Count < 3) return;

        // Build triangle indices via fan triangulation
        var indices = new List<short>();
        int offset = 0;
        foreach (var face in selection.GetSelectedFaces(mesh))
        {
            int count = face.VertexCount;
            if (count < 3) continue;
            for (int i = 1; i < count - 1; i++)
            {
                indices.Add((short)offset);
                indices.Add((short)(offset + i));
                indices.Add((short)(offset + i + 1));
            }
            offset += count;
        }

        if (indices.Count == 0) return;

        gd.DepthStencilState = DepthStencilState.DepthRead;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.AlphaBlend;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        var ib = new IndexBuffer(gd, typeof(short), indices.Count, BufferUsage.WriteOnly);
        ib.SetData(indices.ToArray());

        gd.SetVertexBuffer(vb);
        gd.Indices = ib;

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, indices.Count / 3);
        }

        vb.Dispose();
        ib.Dispose();

        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
    }

    private void DrawSelectedEdges(GraphicsDevice gd, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedEdgeIds.Count == 0) return;

        var vertices = new List<VertexPositionColor>();
        var edgeColor = new Color(Theme.SelectEdge.X, Theme.SelectEdge.Y, Theme.SelectEdge.Z, Theme.SelectEdge.W);

        foreach (var he in selection.GetSelectedEdges(mesh))
        {
            var dest = he.Destination;
            if (dest == null) continue;

            vertices.Add(new VertexPositionColor(he.Origin.Position, edgeColor));
            vertices.Add(new VertexPositionColor(dest.Position, edgeColor));
        }

        if (vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.Opaque;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.LineList, 0, vertices.Count / 2);
        }

        vb.Dispose();
    }

    private void DrawSelectedVertices(GraphicsDevice gd, Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        if (selection.SelectedVertexIds.Count == 0) return;

        var vertices = new List<VertexPositionColor>();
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

            vertices.Add(new VertexPositionColor(p - r - u, vertColor));
            vertices.Add(new VertexPositionColor(p + r - u, vertColor));
            vertices.Add(new VertexPositionColor(p + r + u, vertColor));

            vertices.Add(new VertexPositionColor(p - r - u, vertColor));
            vertices.Add(new VertexPositionColor(p + r + u, vertColor));
            vertices.Add(new VertexPositionColor(p - r + u, vertColor));
        }

        if (vertices.Count < 3) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = NoCullRasterizer;
        gd.BlendState = BlendState.Opaque;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.TriangleList, 0, vertices.Count / 3);
        }

        vb.Dispose();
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

        var color = new Color(1.0f, 0.9f, 0.1f, 1.0f); // bright yellow
        var vertices = new List<VertexPositionColor>();

        for (int i = 0; i < loopPoints.Count - 1; i++)
        {
            vertices.Add(new VertexPositionColor(loopPoints[i], color));
            vertices.Add(new VertexPositionColor(loopPoints[i + 1], color));
        }

        // Close the loop if it has enough points
        if (loopPoints.Count > 2)
        {
            vertices.Add(new VertexPositionColor(loopPoints[^1], color));
            vertices.Add(new VertexPositionColor(loopPoints[0], color));
        }

        if (vertices.Count < 2) return;

        gd.DepthStencilState = DepthStencilState.Default;
        gd.RasterizerState = WireRasterizer;
        gd.BlendState = BlendState.Opaque;

        var vb = new VertexBuffer(gd, typeof(VertexPositionColor), vertices.Count, BufferUsage.WriteOnly);
        vb.SetData(vertices.ToArray());
        gd.SetVertexBuffer(vb);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawPrimitives(PrimitiveType.LineList, 0, vertices.Count / 2);
        }

        vb.Dispose();
    }

    public void Dispose()
    {
        _effect?.Dispose();
    }
}
