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

    private Dictionary<int, Vector3> _originalPositions = new();
    private Vector3 _extrudeNormal;
    private float _extrudeDistance;
    private CommandStack _commandStack;
    private bool _commandPushed;

    public Action OnMeshModified { get; set; }

    public ExtrudeTool(CommandStack commandStack)
    {
        _commandStack = commandStack;
    }

    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        IsTransforming = false;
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

        // Confirm
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            IsTransforming = false;
            _originalPositions.Clear();
            return;
        }

        // Cancel: undo the extrude
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (_commandPushed)
                _commandStack.Undo();
            IsTransforming = false;
            _originalPositions.Clear();
            OnMeshModified?.Invoke();
            return;
        }

        // Mouse Y moves extruded faces along their normal
        float delta = -input.MouseDelta.Y * 0.01f * camera.Distance;
        if (MathF.Abs(delta) > 0f)
        {
            _extrudeDistance += delta;
            Vector3 movement = _extrudeNormal * delta;

            foreach (var v in mesh.Vertices)
            {
                if (_originalPositions.ContainsKey(v.Id))
                    v.Position += movement;
            }

            // Update stored positions for next delta
            foreach (var id in _originalPositions.Keys.ToList())
            {
                var v = mesh.Vertices.FirstOrDefault(x => x.Id == id);
                if (v != null)
                    _originalPositions[id] = v.Position;
            }

            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
        }
    }

    private void BeginExtrude(SelectionManager selection, HalfEdgeMesh mesh)
    {
        var selectedFaces = selection.GetSelectedFaces(mesh).ToList();
        if (selectedFaces.Count == 0) return;

        // Compute average normal of selected faces
        _extrudeNormal = Vector3.Zero;
        foreach (var face in selectedFaces)
            _extrudeNormal += face.ComputeNormal();
        if (_extrudeNormal.LengthSquared() > 0f)
            _extrudeNormal = Vector3.Normalize(_extrudeNormal);
        else
            _extrudeNormal = Vector3.Up;

        // Execute extrude via command for undo support
        var cmd = new ExtrudeCommand(mesh, selectedFaces);
        _commandStack.Execute(cmd);
        _commandPushed = true;

        // After extrude, the new top faces' vertices need to be tracked
        // Capture positions of all vertices (ExtrudeFaces creates new geometry)
        _originalPositions.Clear();
        foreach (var v in mesh.Vertices)
            _originalPositions[v.Id] = v.Position;

        // Select the new top face vertices for movement
        // The newly created vertices are at the end of the list
        _extrudeDistance = 0f;
        IsTransforming = true;

        mesh.RecalculateNormals();
        OnMeshModified?.Invoke();
    }

    public void Draw() { }
}
