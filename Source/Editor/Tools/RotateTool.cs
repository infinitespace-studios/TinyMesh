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

public class RotateTool : ITool
{
    public string Name => "Rotate";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    private Dictionary<int, Vector3> _originalPositions = new();
    private Vector3 _pivot;
    private Vector3? _axisConstraint;
    private float _accumulatedAngle;

    public Action OnMeshModified { get; set; }
    public SnapSettings SnapSettings { get; set; }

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
            if (input.IsKeyPressed(Keys.R) && selection.HasSelection)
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

        // Apply rotation from mouse X movement
        float deltaAngle = input.MouseDelta.X * 0.005f;
        if (MathF.Abs(deltaAngle) > 0f)
        {
            _accumulatedAngle += deltaAngle;

            float appliedAngle = _accumulatedAngle;
            if (SnapSettings is { IsEnabled: true })
                appliedAngle = SnapSettings.Snap(_accumulatedAngle, SnapSettings.RotationIncrementRadians);

            // Single axis (1,0,0) rotates around that axis; plane/no constraint uses camera view axis
            Vector3 axis;
            if (_axisConstraint.HasValue && (_axisConstraint.Value == Vector3.UnitX ||
                _axisConstraint.Value == Vector3.UnitY || _axisConstraint.Value == Vector3.UnitZ))
                axis = _axisConstraint.Value;
            else
                axis = Vector3.Normalize(camera.Position - camera.Target);
            var rotation = Matrix.CreateFromAxisAngle(axis, appliedAngle);

            // Recompute from original positions to avoid drift
            foreach (var vertex in SelectionHelper.GetAffectedVertices(selection, mesh))
            {
                if (_originalPositions.TryGetValue(vertex.Id, out var origPos))
                {
                    var offset = origPos - _pivot;
                    vertex.Position = _pivot + Vector3.Transform(offset, rotation);
                }
            }

            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
        }
    }

    private void BeginTransform(SelectionManager selection, HalfEdgeMesh mesh)
    {
        IsTransforming = true;
        _axisConstraint = null;
        _accumulatedAngle = 0f;
        _originalPositions.Clear();

        var selectedVerts = SelectionHelper.GetAffectedVertices(selection, mesh);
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
