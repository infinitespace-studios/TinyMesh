using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

using Ray = TinyMesh.Core.Math.Ray;

namespace TinyMesh.Editor.Tools;

public enum WeightBrushMode
{
    Add,
    Subtract,
    Smooth
}

public class WeightBrushTool : ITool
{
    public string Name => "Weight Brush";
    public bool IsActive { get; private set; }

    public float Radius { get; set; } = 0.5f;
    public float Strength { get; set; } = 0.3f;
    public float Falloff { get; set; } = 1.0f; // 0=sharp edge, 1=smooth falloff
    public WeightBrushMode BrushMode { get; set; } = WeightBrushMode.Add;
    public int ActiveBoneId { get; set; } = -1;
    public bool SymmetryEnabled { get; set; }
    public MirrorAxis SymmetryAxis { get; set; } = MirrorAxis.X;

    private const float SymmetryTolerance = 0.001f;

    private readonly CommandStack _commandStack;
    private Viewport _viewport;
    private bool _isPainting;
    private WeightPaintCommand _activeCommand;

    /// <summary>Surface hit point for brush preview circle. Null if cursor not over mesh.</summary>
    public Vector3? BrushCursorPosition { get; private set; }
    /// <summary>Surface normal at brush cursor for orienting the preview circle.</summary>
    public Vector3? BrushCursorNormal { get; private set; }

    public WeightBrushTool(CommandStack commandStack)
    {
        _commandStack = commandStack;
    }

    public void SetViewport(Viewport viewport) => _viewport = viewport;
    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        FinalizeStroke();
        _isPainting = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null || ActiveBoneId < 0)
        {
            BrushCursorPosition = null;
            BrushCursorNormal = null;
            return;
        }

        // Raycast every frame for brush preview cursor
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);
        var hit = RayCaster.CastAgainstMesh(ray, mesh, Matrix.Identity, SelectionMode.Face);
        if (hit.HasValue)
        {
            BrushCursorPosition = hit.Value.Point;
            BrushCursorNormal = hit.Value.Normal;
        }
        else
        {
            BrushCursorPosition = null;
            BrushCursorNormal = null;
        }

        // Left mouse button for painting
        if (input.IsMouseButtonDown(MouseButton.Left))
        {
            if (!_isPainting)
            {
                // Start of stroke — capture before state
                _activeCommand = new WeightPaintCommand(mesh);
            }
            _isPainting = true;
            if (hit.HasValue)
                ApplyBrush(mesh, hit.Value.Point);
        }
        else
        {
            if (_isPainting)
                FinalizeStroke();
            _isPainting = false;
        }
    }

    /// <summary>
    /// Finalize the current paint stroke by capturing the after state
    /// and pushing the command onto the undo stack.
    /// </summary>
    private void FinalizeStroke()
    {
        if (_activeCommand == null) return;
        _activeCommand.CaptureAfterState();
        _commandStack.Execute(_activeCommand);
        _activeCommand = null;
    }

    /// Paint weights at mouse cursor position.
    public void PaintAtCursor(InputManager input, Camera camera, HalfEdgeMesh mesh)
    {
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);

        // Cast against mesh to find hit point
        var hit = RayCaster.CastAgainstMesh(ray, mesh, Matrix.Identity, SelectionMode.Face);
        if (!hit.HasValue) return;

        var hitPoint = hit.Value.Point;
        ApplyBrush(mesh, hitPoint);
    }

    /// Apply the brush centered at a world position. Affects all vertices within radius.
    /// When symmetry is enabled, the brush is also applied at the mirrored position.
    public void ApplyBrush(HalfEdgeMesh mesh, Vector3 center)
    {
        if (ActiveBoneId < 0) return;

        ApplyBrushAtPosition(mesh, center);

        if (SymmetryEnabled)
        {
            var mirroredCenter = MirrorPosition(center, SymmetryAxis);
            ApplyBrushAtPosition(mesh, mirroredCenter);
        }
    }

    private void ApplyBrushAtPosition(HalfEdgeMesh mesh, Vector3 center)
    {
        foreach (var vertex in mesh.Vertices)
        {
            float dist = Vector3.Distance(vertex.Position, center);
            if (dist > Radius) continue;

            // Compute falloff: 1.0 at center, 0.0 at edge
            float normalizedDist = dist / Radius;
            float falloffFactor = 1.0f - MathF.Pow(normalizedDist, 2f / MathF.Max(Falloff, 0.01f));
            float influence = Strength * MathHelper.Clamp(falloffFactor, 0f, 1f);

            if (!mesh.VertexWeights.TryGetValue(vertex.Id, out var bw))
                bw = new BoneWeight();

            float currentWeight = bw.GetWeight(ActiveBoneId);
            float newWeight;

            switch (BrushMode)
            {
                case WeightBrushMode.Add:
                    newWeight = MathHelper.Clamp(currentWeight + influence, 0f, 1f);
                    break;
                case WeightBrushMode.Subtract:
                    newWeight = MathHelper.Clamp(currentWeight - influence, 0f, 1f);
                    break;
                case WeightBrushMode.Smooth:
                    float avg = ComputeNeighborAverage(mesh, vertex, ActiveBoneId);
                    newWeight = MathHelper.Lerp(currentWeight, avg, influence);
                    break;
                default:
                    newWeight = currentWeight;
                    break;
            }

            bw.SetWeight(ActiveBoneId, newWeight);
            bw.Normalize();
            mesh.VertexWeights[vertex.Id] = bw;
        }
    }

    private static Vector3 MirrorPosition(Vector3 pos, MirrorAxis axis)
    {
        return axis switch
        {
            MirrorAxis.X => new Vector3(-pos.X, pos.Y, pos.Z),
            MirrorAxis.Y => new Vector3(pos.X, -pos.Y, pos.Z),
            MirrorAxis.Z => new Vector3(pos.X, pos.Y, -pos.Z),
            _ => pos
        };
    }

    /// Apply brush to all vertices of specified faces (face-based painting).
    public void ApplyBrushToFaces(HalfEdgeMesh mesh, IEnumerable<Face> faces)
    {
        if (ActiveBoneId < 0) return;

        foreach (var face in faces)
        {
            foreach (var vertex in face.GetVertices())
            {
                if (!mesh.VertexWeights.TryGetValue(vertex.Id, out var bw))
                    bw = new BoneWeight();

                float currentWeight = bw.GetWeight(ActiveBoneId);
                float newWeight;

                switch (BrushMode)
                {
                    case WeightBrushMode.Add:
                        newWeight = MathHelper.Clamp(currentWeight + Strength, 0f, 1f);
                        break;
                    case WeightBrushMode.Subtract:
                        newWeight = MathHelper.Clamp(currentWeight - Strength, 0f, 1f);
                        break;
                    default:
                        newWeight = currentWeight;
                        break;
                }

                bw.SetWeight(ActiveBoneId, newWeight);
                bw.Normalize();
                mesh.VertexWeights[vertex.Id] = bw;
            }
        }
    }

    private float ComputeNeighborAverage(HalfEdgeMesh mesh, Vertex vertex, int boneId)
    {
        float sum = 0f;
        int count = 0;

        var edge = vertex.OutgoingEdge;
        if (edge == null) return 0f;

        var current = edge;
        do
        {
            var dest = current.Destination;
            if (dest != null && mesh.VertexWeights.TryGetValue(dest.Id, out var neighborBw))
            {
                sum += neighborBw.GetWeight(boneId);
                count++;
            }

            current = current.Twin?.Next;
        } while (current != null && current != edge);

        return count > 0 ? sum / count : 0f;
    }

    public void Draw() { }
}
