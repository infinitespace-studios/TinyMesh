using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Rendering;

/// <summary>
/// Renders a mesh with heat-map vertex colors showing bone weight influence.
/// </summary>
public class WeightOverlayRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly BasicEffect _effect;
    private readonly List<VertexPositionColor> _vertices = new();
    private readonly List<Vertex> _faceVerts = new();
    private VertexPositionColor[] _vertexArray = Array.Empty<VertexPositionColor>();

    public WeightOverlayRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        _effect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false
        };
    }

    /// <summary>
    /// Draw the mesh with weight visualization for the specified bone.
    /// </summary>
    public void Draw(Camera camera, HalfEdgeMesh mesh, Matrix worldTransform, int boneId)
    {
        if (mesh == null || mesh.Faces.Count == 0) return;

        _vertices.Clear();

        foreach (var face in mesh.Faces)
        {
            _faceVerts.Clear();
            foreach (var v in face.GetVertices())
                _faceVerts.Add(v);
            if (_faceVerts.Count < 3) continue;

            // Fan triangulation
            for (int i = 1; i < _faceVerts.Count - 1; i++)
            {
                _vertices.Add(MakeWeightVertex(mesh, _faceVerts[0], boneId));
                _vertices.Add(MakeWeightVertex(mesh, _faceVerts[i], boneId));
                _vertices.Add(MakeWeightVertex(mesh, _faceVerts[i + 1], boneId));
            }
        }

        if (_vertices.Count < 3) return;

        var previousBlendState = _graphicsDevice.BlendState;
        var previousDepthState = _graphicsDevice.DepthStencilState;

        _graphicsDevice.BlendState = BlendState.AlphaBlend;
        _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;

        _effect.World = worldTransform;
        _effect.View = camera.View;
        _effect.Projection = camera.Projection;
        _effect.Alpha = 0.6f;

        if (_vertexArray.Length < _vertices.Count)
            _vertexArray = new VertexPositionColor[_vertices.Count];
        _vertices.CopyTo(_vertexArray);

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawUserPrimitives(
                PrimitiveType.TriangleList,
                _vertexArray,
                0,
                _vertices.Count / 3);
        }

        _effect.Alpha = 1f;
        _graphicsDevice.BlendState = previousBlendState;
        _graphicsDevice.DepthStencilState = previousDepthState;
    }

    private static VertexPositionColor MakeWeightVertex(HalfEdgeMesh mesh, Vertex vertex, int boneId)
    {
        float weight = 0f;
        if (mesh.VertexWeights.TryGetValue(vertex.Id, out var bw))
            weight = bw.GetWeight(boneId);

        var color = WeightToColor(weight);
        return new VertexPositionColor(vertex.Position, color);
    }

    /// <summary>
    /// Convert a weight (0..1) to a heat-map color: Blue → Green → Red.
    /// </summary>
    public static Color WeightToColor(float weight)
    {
        weight = MathHelper.Clamp(weight, 0f, 1f);

        float r, g, b;
        if (weight < 0.5f)
        {
            float t = weight * 2f;
            r = 0f;
            g = t;
            b = 1f - t;
        }
        else
        {
            float t = (weight - 0.5f) * 2f;
            r = t;
            g = 1f - t;
            b = 0f;
        }

        return new Color(r, g, b, 1f);
    }

    public void Dispose()
    {
        _effect?.Dispose();
    }
}
