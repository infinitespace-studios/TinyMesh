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

public class MoveTool : ITool
{
    public string Name => "Move";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    private Dictionary<int, Vector3> _originalPositions = new();
    private Vector3? _axisConstraint;
    private Vector2 _startMousePos;
    private Vector3 _accumulatedMovement;

    // Callback to mark mesh dirty for re-rendering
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
            // G key starts grab
            if (input.IsKeyPressed(Keys.G) && selection.HasSelection)
            {
                BeginTransform(selection, mesh, input.MousePosition);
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

        // Confirm with left click
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            IsTransforming = false;
            _originalPositions.Clear();
            _axisConstraint = null;
            return;
        }

        // Cancel with Escape or right click
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            CancelTransform(mesh);
            return;
        }

        // Apply mouse movement
        var mouseDelta = input.MouseDelta;
        if (mouseDelta.LengthSquared() > 0f)
        {
            float sensitivity = 0.002f * camera.Distance;
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
            Vector3 up = Vector3.Cross(right, forward);

            Vector3 frameDelta = right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;
            _accumulatedMovement += frameDelta;

            Vector3 movement = _accumulatedMovement;
            if (_axisConstraint.HasValue)
            {
                var c = _axisConstraint.Value;
                movement = new Vector3(movement.X * c.X, movement.Y * c.Y, movement.Z * c.Z);
            }

            var affectedVertices = SelectionHelper.GetAffectedVertices(selection, mesh);
            foreach (var vertex in affectedVertices)
            {
                if (_originalPositions.TryGetValue(vertex.Id, out var origPos))
                {
                    var newPos = origPos + movement;
                    if (SnapSettings is { IsEnabled: true })
                        newPos = SnapSettings.SnapVector(newPos, SnapSettings.TranslationIncrement);
                    vertex.Position = newPos;
                }
            }

            var affectedFaces = new HashSet<Face>();
            foreach (var vertex in affectedVertices)
            {
                foreach (var face in mesh.GetVertexFaces(vertex))
                    affectedFaces.Add(face);
            }
            if (affectedFaces.Count > 0)
                mesh.RecalculateNormalsForFaces(affectedFaces);

            OnMeshModified?.Invoke();
        }
    }

    private void BeginTransform(SelectionManager selection, HalfEdgeMesh mesh, Vector2 mousePos)
    {
        IsTransforming = true;
        _startMousePos = mousePos;
        _axisConstraint = null;
        _accumulatedMovement = Vector3.Zero;
        _originalPositions.Clear();

        foreach (var v in SelectionHelper.GetAffectedVertices(selection, mesh))
            _originalPositions[v.Id] = v.Position;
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
