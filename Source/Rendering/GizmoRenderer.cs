using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.Rendering;

/// <summary>
/// Renders a 3-axis transform gizmo at a given world position.
/// X = red, Y = green, Z = blue. Drawn on top with no depth test.
/// </summary>
public class GizmoRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly Effect _gizmoEffect;
    private readonly VertexPosition[] _lineVertices = new VertexPosition[2];

    private static readonly DepthStencilState NoDepthState = new()
    {
        DepthBufferEnable = false,
        DepthBufferWriteEnable = false
    };

    // Axis colors matching PLAN.md visual style guide
    private static readonly Vector4 XAxisColor = new(1.0f, 0.42f, 0.42f, 1.0f);  // gizmo-x #FF6B6B
    private static readonly Vector4 YAxisColor = new(0.42f, 0.80f, 0.47f, 1.0f);  // gizmo-y #6BCB77
    private static readonly Vector4 ZAxisColor = new(0.42f, 0.64f, 1.0f, 1.0f);   // gizmo-z #6BA3FF
    private static readonly Vector4 CenterColor = new(1.0f, 1.0f, 1.0f, 1.0f);

    public GizmoRenderer(GraphicsDevice graphicsDevice, ContentManager content)
    {
        _graphicsDevice = graphicsDevice;
        _gizmoEffect = content.Load<Effect>("Effects/Gizmo");
    }

    /// <summary>
    /// Draw a 3-axis gizmo at the given world position.
    /// activeAxis: null = no highlight, Vector3.UnitX/Y/Z = brighten that axis.
    /// </summary>
    public void Draw(Camera camera, Vector3 position, Vector3? activeAxis = null)
    {
        // Constant screen size: scale gizmo based on camera distance
        float dist = Vector3.Distance(camera.Position, position);
        float gizmoLength = dist * 0.08f;

        var view = camera.View;
        var proj = camera.Projection;

        _graphicsDevice.DepthStencilState = NoDepthState;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;
        _graphicsDevice.BlendState = BlendState.AlphaBlend;

        // Draw center dot (small white lines crossing)
        DrawAxisLine(position, position + Vector3.UnitX * gizmoLength * 0.05f, CenterColor, 1.0f, view, proj);

        // X axis
        float xBright = (activeAxis == Vector3.UnitX) ? 1.5f : 1.0f;
        DrawAxisLine(position, position + Vector3.UnitX * gizmoLength, XAxisColor, xBright, view, proj);

        // Y axis
        float yBright = (activeAxis == Vector3.UnitY) ? 1.5f : 1.0f;
        DrawAxisLine(position, position + Vector3.UnitY * gizmoLength, YAxisColor, yBright, view, proj);

        // Z axis
        float zBright = (activeAxis == Vector3.UnitZ) ? 1.5f : 1.0f;
        DrawAxisLine(position, position + Vector3.UnitZ * gizmoLength, ZAxisColor, zBright, view, proj);

        // Restore state
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.BlendState = BlendState.Opaque;
    }

    private void DrawAxisLine(Vector3 start, Vector3 end, Vector4 color, float brightness, Matrix view, Matrix proj)
    {
        var wvp = view * proj;
        _gizmoEffect.Parameters["WorldViewProjection"].SetValue(wvp);
        _gizmoEffect.Parameters["Color"].SetValue(color);
        _gizmoEffect.Parameters["Brightness"].SetValue(brightness);
        _gizmoEffect.Parameters["Alpha"].SetValue(color.W);

        _lineVertices[0] = new VertexPosition(start);
        _lineVertices[1] = new VertexPosition(end);

        foreach (var pass in _gizmoEffect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawUserPrimitives(PrimitiveType.LineList, _lineVertices, 0, 1);
        }
    }

    public void Dispose()
    {
        // Effect is managed by ContentManager, no need to dispose
    }
}
