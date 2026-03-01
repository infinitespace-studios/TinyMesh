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
    }

    public void Draw(Camera camera)
    {
        var previousBlendState = _graphicsDevice.BlendState;
        var previousDepthStencilState = _graphicsDevice.DepthStencilState;
        var previousRasterizerState = _graphicsDevice.RasterizerState;

        _graphicsDevice.BlendState = BlendState.AlphaBlend;
        _graphicsDevice.DepthStencilState = new DepthStencilState
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = false,
        };

        _effect.Parameters["ViewProjection"].SetValue(camera.View * camera.Projection);
        _effect.Parameters["CameraPosition"].SetValue(camera.Position);

        _graphicsDevice.SetVertexBuffer(_vertexBuffer);
        _graphicsDevice.Indices = _indexBuffer;

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
        }

        _graphicsDevice.BlendState = previousBlendState;
        _graphicsDevice.DepthStencilState = previousDepthStencilState;
        _graphicsDevice.RasterizerState = previousRasterizerState;
    }

    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
