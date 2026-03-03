using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Rendering;

public class BoneRenderer : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly BasicEffect _effect;

    private static readonly Color BoneColor = new Color(200, 200, 200);
    private static readonly Color SelectedBoneColor = new Color(100, 200, 255);
    private static readonly Color JointColor = new Color(255, 180, 50);

    public BoneRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        _effect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false
        };
    }

    public void Draw(Camera camera, Armature armature, Matrix worldTransform, int selectedBoneId = -1)
    {
        if (armature == null || armature.Bones.Count == 0) return;

        var previousDepthState = _graphicsDevice.DepthStencilState;
        var previousRasterState = _graphicsDevice.RasterizerState;

        // Draw on top of everything for visibility
        _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;

        _effect.View = camera.View;
        _effect.Projection = camera.Projection;
        _effect.World = worldTransform;

        var vertices = new List<VertexPositionColor>();

        foreach (var bone in armature.Bones)
        {
            var color = bone.Id == selectedBoneId ? SelectedBoneColor : BoneColor;
            BuildOctahedralBone(vertices, bone.HeadPosition, bone.TailPosition, color);

            // Draw joint sphere indicator (small cross at head)
            var jointCol = bone.Id == selectedBoneId ? SelectedBoneColor : JointColor;
            float jointSize = bone.Length * 0.1f;
            if (jointSize < 0.02f) jointSize = 0.02f;
            var head = bone.HeadPosition;
            vertices.Add(new VertexPositionColor(head - Vector3.UnitX * jointSize, jointCol));
            vertices.Add(new VertexPositionColor(head + Vector3.UnitX * jointSize, jointCol));
            vertices.Add(new VertexPositionColor(head - Vector3.UnitY * jointSize, jointCol));
            vertices.Add(new VertexPositionColor(head + Vector3.UnitY * jointSize, jointCol));
            vertices.Add(new VertexPositionColor(head - Vector3.UnitZ * jointSize, jointCol));
            vertices.Add(new VertexPositionColor(head + Vector3.UnitZ * jointSize, jointCol));
        }

        if (vertices.Count < 2) return;

        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            _graphicsDevice.DrawUserPrimitives(
                PrimitiveType.LineList,
                vertices.ToArray(),
                0,
                vertices.Count / 2);
        }

        _graphicsDevice.DepthStencilState = previousDepthState;
        _graphicsDevice.RasterizerState = previousRasterState;
    }

    /// Build an octahedral bone shape (diamond) between head and tail.
    private static void BuildOctahedralBone(List<VertexPositionColor> vertices, Vector3 head, Vector3 tail, Color color)
    {
        var dir = tail - head;
        float length = dir.Length();
        if (length < 1e-6f) return;
        dir /= length;

        // Build a perpendicular basis
        var up = MathF.Abs(Vector3.Dot(dir, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        var right = Vector3.Normalize(Vector3.Cross(up, dir));
        up = Vector3.Cross(dir, right);

        // Octahedron: midpoint at 15% from head, 4 side vertices
        float midDist = length * 0.15f;
        float width = length * 0.08f;
        var mid = head + dir * midDist;

        var p0 = mid + right * width;
        var p1 = mid + up * width;
        var p2 = mid - right * width;
        var p3 = mid - up * width;

        // Lines from head to mid-ring
        vertices.Add(new VertexPositionColor(head, color));
        vertices.Add(new VertexPositionColor(p0, color));
        vertices.Add(new VertexPositionColor(head, color));
        vertices.Add(new VertexPositionColor(p1, color));
        vertices.Add(new VertexPositionColor(head, color));
        vertices.Add(new VertexPositionColor(p2, color));
        vertices.Add(new VertexPositionColor(head, color));
        vertices.Add(new VertexPositionColor(p3, color));

        // Mid-ring edges
        vertices.Add(new VertexPositionColor(p0, color));
        vertices.Add(new VertexPositionColor(p1, color));
        vertices.Add(new VertexPositionColor(p1, color));
        vertices.Add(new VertexPositionColor(p2, color));
        vertices.Add(new VertexPositionColor(p2, color));
        vertices.Add(new VertexPositionColor(p3, color));
        vertices.Add(new VertexPositionColor(p3, color));
        vertices.Add(new VertexPositionColor(p0, color));

        // Lines from mid-ring to tail
        vertices.Add(new VertexPositionColor(p0, color));
        vertices.Add(new VertexPositionColor(tail, color));
        vertices.Add(new VertexPositionColor(p1, color));
        vertices.Add(new VertexPositionColor(tail, color));
        vertices.Add(new VertexPositionColor(p2, color));
        vertices.Add(new VertexPositionColor(tail, color));
        vertices.Add(new VertexPositionColor(p3, color));
        vertices.Add(new VertexPositionColor(tail, color));
    }

    public void Dispose()
    {
        _effect?.Dispose();
    }
}
