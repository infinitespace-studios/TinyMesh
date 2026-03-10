using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public class ExtrudeTool : ITool
{
    public string Name => "Extrude";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    /// <summary>True when extruding along face normal (double-tap E).</summary>
    public bool IsNormalConstrained { get; private set; }

    private List<Vertex> _extrudedVertices = new();
    private Dictionary<int, Vector3> _extrudedOriginalPositions = new();
    private Vector3 _extrudeNormal;
    private float _extrudeDistance;
    private CommandStack _commandStack;
    private bool _commandPushed;
    private Vector3? _axisConstraint;
    private Vector3 _accumulatedMovement;

    public Action OnMeshModified { get; set; }
    public SnapSettings SnapSettings { get; set; }

    public ExtrudeTool(CommandStack commandStack)
    {
        _commandStack = commandStack;
    }

    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        IsTransforming = false;
        IsNormalConstrained = false;
        _axisConstraint = null;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        if (!IsTransforming)
        {
            if (input.IsKeyPressed(Keys.E) && selection.HasSelection &&
                selection.CurrentMode == SelectionMode.Face)
            {
                BeginExtrude(selection, mesh);
            }
            return;
        }

        // Double-tap E while transforming switches to normal-constrained mode
        if (input.IsKeyDoubleTapped(Keys.E))
        {
            IsNormalConstrained = true;
            _axisConstraint = null;
        }

        // Confirm
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            IsTransforming = false;
            IsNormalConstrained = false;
            _extrudedVertices.Clear();
            _axisConstraint = null;
            return;
        }

        // Cancel: undo the extrude
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (_commandPushed)
                _commandStack.Undo();
            IsTransforming = false;
            IsNormalConstrained = false;
            _extrudedVertices.Clear();
            _axisConstraint = null;
            OnMeshModified?.Invoke();
            return;
        }

        // Axis constraints (only in free mode, not normal-constrained)
        if (!IsNormalConstrained)
        {
            bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
            if (input.IsKeyPressed(Keys.X))
                _axisConstraint = shift ? new Vector3(0, 1, 1) : Vector3.UnitX;
            else if (input.IsKeyPressed(Keys.Y))
                _axisConstraint = shift ? new Vector3(1, 0, 1) : Vector3.UnitY;
            else if (input.IsKeyPressed(Keys.Z))
                _axisConstraint = shift ? new Vector3(1, 1, 0) : Vector3.UnitZ;
        }

        // Move extruded vertices
        var mouseDelta = input.MouseDelta;
        if (mouseDelta.LengthSquared() > 0f)
        {
            float sensitivity = 0.002f * camera.Distance;

            // Compute camera-relative movement (same for both modes)
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
            Vector3 up = Vector3.Cross(right, forward);
            Vector3 frameDelta = right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;
            _accumulatedMovement += frameDelta;

            Vector3 movement = _accumulatedMovement;
            if (IsNormalConstrained)
            {
                // Project accumulated movement onto face normal
                float dot = Vector3.Dot(movement, _extrudeNormal);
                movement = _extrudeNormal * dot;
            }
            else if (_axisConstraint.HasValue)
            {
                var c = _axisConstraint.Value;
                movement = new Vector3(movement.X * c.X, movement.Y * c.Y, movement.Z * c.Z);
            }

            foreach (var v in _extrudedVertices)
            {
                if (_extrudedOriginalPositions.TryGetValue(v.Id, out var origPos))
                {
                    var newPos = origPos + movement;
                    if (SnapSettings is { IsEnabled: true })
                        newPos = SnapSettings.SnapVector(newPos, SnapSettings.TranslationIncrement);
                    v.Position = newPos;
                }
            }

            var affectedFaces = new HashSet<Face>();
            foreach (var v in _extrudedVertices)
            {
                foreach (var face in mesh.GetVertexFaces(v))
                    affectedFaces.Add(face);
            }
            if (affectedFaces.Count > 0)
                mesh.RecalculateNormalsForFaces(affectedFaces);

            OnMeshModified?.Invoke();
        }
    }

    private void BeginExtrude(SelectionManager selection, HalfEdgeMesh mesh)
    {
        var selectedFaces = selection.GetSelectedFaces(mesh).ToList();
        if (selectedFaces.Count == 0) return;

        // Compute average normal of selected faces before extrude
        _extrudeNormal = Vector3.Zero;
        foreach (var face in selectedFaces)
            _extrudeNormal += face.ComputeNormal();
        if (_extrudeNormal.LengthSquared() > 0f)
            _extrudeNormal = Vector3.Normalize(_extrudeNormal);
        else
            _extrudeNormal = Vector3.Up;

        // Record existing vertex IDs so we can identify new ones after extrude
        var existingIds = new HashSet<int>(mesh.Vertices.Select(v => v.Id));

        // Execute extrude via command for undo support
        var cmd = new ExtrudeCommand(mesh, selectedFaces);
        _commandStack.Execute(cmd);
        _commandPushed = true;

        // Collect newly created vertex references directly (those not in the pre-extrude set)
        _extrudedVertices.Clear();
        _extrudedOriginalPositions.Clear();
        foreach (var v in mesh.Vertices)
        {
            if (!existingIds.Contains(v.Id))
            {
                _extrudedVertices.Add(v);
                _extrudedOriginalPositions[v.Id] = v.Position;
            }
        }

        _extrudeDistance = 0f;
        _axisConstraint = null;
        _accumulatedMovement = Vector3.Zero;
        IsTransforming = true;

        mesh.RecalculateNormals();
        OnMeshModified?.Invoke();
    }

    public void Draw() { }
}
