using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.Rendering;

public class GridRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Effect _effect;
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    private readonly DepthStencilState _gridDepthState;

    public GridRenderer(GraphicsDevice graphicsDevice, ContentManager content)
    {
        _graphicsDevice = graphicsDevice;
        _effect = content.Load<Effect>("Effects/Grid");

        var vertices = new VertexPosition[]
        {
            new(new Vector3(-500f, 0f, -500f)),
            new(new Vector3( 500f, 0f, -500f)),
            new(new Vector3( 500f, 0f,  500f)),
            new(new Vector3(-500f, 0f,  500f)),
        };

        var indices = new short[] { 0, 1, 2, 0, 2, 3 };

        _vertexBuffer = new VertexBuffer(graphicsDevice, VertexPosition.VertexDeclaration, 4, BufferUsage.WriteOnly);
        _vertexBuffer.SetData(vertices);

        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly);
        _indexBuffer.SetData(indices);

        _gridDepthState = new DepthStencilState
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = false,
        };
    }

    public void Draw(Camera camera)
    {
        var previousBlendState = _graphicsDevice.BlendState;
        var previousDepthStencilState = _graphicsDevice.DepthStencilState;
        var previousRasterizerState = _graphicsDevice.RasterizerState;

        _graphicsDevice.BlendState = BlendState.AlphaBlend;
        _graphicsDevice.DepthStencilState = _gridDepthState;

        _effect.Parameters["ViewProjection"].SetValue(camera.View * camera.Projection);
        _effect.Parameters["CameraPosition"].SetValue(camera.Position);

        _graphicsDevice.SetVertexBuffer(_vertexBuffer);
        _graphicsDevice.Indices = _indexBuffer;

        // Adaptive LOD: pick grid size based on camera distance
        // Each LOD is 10x the previous. Cross-fade between two levels.
        float dist = camera.Distance;
        float logDist = MathF.Log10(MathF.Max(dist, 0.5f));
        int lod = (int)MathF.Floor(logDist);
        float blend = logDist - lod; // 0..1 fractional blend between levels

        float fineSize = MathF.Pow(10f, lod);
        float coarseSize = fineSize * 10f;
        float fadeDist = MathF.Max(100f, dist * 12f);

        // Draw fine grid (fades out as we transition to coarser level)
        DrawGridPass(fineSize, fadeDist, 1.0f - blend * 0.7f);
        // Draw coarse grid (fades in)
        DrawGridPass(coarseSize, fadeDist, 0.3f + blend * 0.7f);

        _graphicsDevice.BlendState = previousBlendState;
        _graphicsDevice.DepthStencilState = previousDepthStencilState;
        _graphicsDevice.RasterizerState = previousRasterizerState;
    }

    private void DrawGridPass(float gridSize, float fadeDistance, float gridAlpha)
    {
        _effect.Parameters["GridSize"].SetValue(gridSize);
        _effect.Parameters["FadeDistance"].SetValue(fadeDistance);
        _effect.Parameters["GridAlpha"].SetValue(gridAlpha);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
        }
    }

    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
        _gridDepthState.Dispose();
    }
}
