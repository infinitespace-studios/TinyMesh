using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public class ScaleTool : ITool
{
    public string Name => "Scale";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    private Dictionary<int, Vector3> _originalPositions = new();
    private Vector3 _pivot;
    private Vector3? _axisConstraint;

    public Action OnMeshModified { get; set; }

    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        if (IsTransforming)
            CancelTransform(null);
        IsActive = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        if (!IsTransforming)
        {
            if (input.IsKeyPressed(Keys.S) && selection.HasSelection && selection.CurrentMode == SelectionMode.Vertex)
            {
                BeginTransform(selection, mesh);
            }
            return;
        }

        // Axis constraints: X/Y/Z for single axis, Shift+X/Y/Z for plane (exclude axis)
        bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
        if (input.IsKeyPressed(Keys.X))
            _axisConstraint = shift ? new Vector3(0, 1, 1) : Vector3.UnitX;
        else if (input.IsKeyPressed(Keys.Y))
            _axisConstraint = shift ? new Vector3(1, 0, 1) : Vector3.UnitY;
        else if (input.IsKeyPressed(Keys.Z))
            _axisConstraint = shift ? new Vector3(1, 1, 0) : Vector3.UnitZ;

        // Confirm
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            IsTransforming = false;
            _originalPositions.Clear();
            _axisConstraint = null;
            return;
        }

        // Cancel
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            CancelTransform(mesh);
            return;
        }

        // Apply scale from mouse X movement
        float deltaScale = input.MouseDelta.X * 0.005f;
        if (MathF.Abs(deltaScale) > 0f)
        {
            Vector3 scaleFactor;
            if (_axisConstraint.HasValue)
            {
                var c = _axisConstraint.Value;
                // Scale only the axes where constraint is 1; others stay at 1
                scaleFactor = new Vector3(
                    1f + deltaScale * c.X,
                    1f + deltaScale * c.Y,
                    1f + deltaScale * c.Z);
            }
            else
            {
                scaleFactor = Vector3.One * (1f + deltaScale);
            }

            foreach (var vertex in selection.GetSelectedVertices(mesh))
            {
                var offset = vertex.Position - _pivot;
                vertex.Position = _pivot + new Vector3(
                    offset.X * scaleFactor.X,
                    offset.Y * scaleFactor.Y,
                    offset.Z * scaleFactor.Z);
            }

            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
        }
    }

    private void BeginTransform(SelectionManager selection, HalfEdgeMesh mesh)
    {
        IsTransforming = true;
        _axisConstraint = null;
        _originalPositions.Clear();

        var selectedVerts = selection.GetSelectedVertices(mesh).ToList();
        _pivot = Vector3.Zero;
        foreach (var v in selectedVerts)
        {
            _originalPositions[v.Id] = v.Position;
            _pivot += v.Position;
        }
        if (selectedVerts.Count > 0)
            _pivot /= selectedVerts.Count;
    }

    private void CancelTransform(HalfEdgeMesh mesh)
    {
        if (mesh != null)
        {
            foreach (var v in mesh.Vertices)
            {
                if (_originalPositions.TryGetValue(v.Id, out var origPos))
                    v.Position = origPos;
            }
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
        }

        IsTransforming = false;
        _originalPositions.Clear();
        _axisConstraint = null;
    }

    public void Draw() { }
}
