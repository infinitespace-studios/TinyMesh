using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public class SlideTool : ITool
{
    public string Name => "Slide";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    private bool _isSliding;
    private float _slideFactor;
    private Vector3 _slideDirection;
    private Dictionary<int, Vector3> _originalPositions = new();

    public Action OnMeshModified { get; set; }

    public void OnActivate() => IsActive = true;

    public void OnDeactivate()
    {
        if (_isSliding)
            CancelSlide(null);
        IsActive = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        if (!_isSliding)
        {
            if (input.IsKeyDoubleTapped(Keys.G) && selection.HasSelection)
            {
                BeginSlide(selection, mesh, camera);
            }
            return;
        }

        // Confirm with left click
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            _isSliding = false;
            IsTransforming = false;
            _originalPositions.Clear();
            return;
        }

        // Cancel with Escape or right click
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            CancelSlide(mesh);
            return;
        }

        // Accumulate mouse delta X into slide factor
        float mouseDeltaX = input.MouseDelta.X;
        if (mouseDeltaX != 0f)
        {
            _slideFactor = MathHelper.Clamp(_slideFactor + mouseDeltaX * 0.01f, -1f, 1f);

            // Restore original positions before applying slide
            foreach (var v in mesh.Vertices)
            {
                if (_originalPositions.TryGetValue(v.Id, out var origPos))
                    v.Position = origPos;
            }

            var affectedVertices = SelectionHelper.GetAffectedVertices(selection, mesh);
            MeshOperations.EdgeSlide(mesh, affectedVertices, _slideFactor, _slideDirection);

            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
        }
    }

    private void BeginSlide(SelectionManager selection, HalfEdgeMesh mesh, Camera camera)
    {
        _isSliding = true;
        IsTransforming = true;
        _slideFactor = 0f;
        _originalPositions.Clear();

        foreach (var v in SelectionHelper.GetAffectedVertices(selection, mesh))
            _originalPositions[v.Id] = v.Position;

        // Compute slide direction from camera forward projected onto the horizontal plane
        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        _slideDirection = right;
    }

    private void CancelSlide(HalfEdgeMesh mesh)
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

        _isSliding = false;
        IsTransforming = false;
        _originalPositions.Clear();
    }

    public void Draw() { }
}
