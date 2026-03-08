using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public class BoxSelectTool : ITool
{
    public string Name => "Box Select";
    public bool IsActive { get; private set; }
    public bool IsDragging { get; private set; }

    public Vector2 BoxStart { get; private set; }
    public Vector2 BoxEnd { get; private set; }

    private Viewport _viewport;
    private bool _additive;

    public Matrix WorldTransform { get; set; } = Matrix.Identity;

    public void SetViewport(Viewport viewport) => _viewport = viewport;

    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        IsDragging = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        if (!IsDragging)
        {
            // Start drag on left click
            if (input.IsMouseButtonPressed(MouseButton.Left))
            {
                BoxStart = input.MousePosition;
                BoxEnd = input.MousePosition;
                _additive = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
                IsDragging = true;
            }

            // Cancel on Escape or right-click
            if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
            {
                IsActive = false;
                IsDragging = false;
            }
            return;
        }

        // Update box end while dragging
        BoxEnd = input.MousePosition;

        // Cancel drag
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            IsDragging = false;
            return;
        }

        // Complete selection on mouse release
        if (!input.IsMouseButtonDown(MouseButton.Left))
        {
            PerformSelection(camera, selection, mesh);
            IsDragging = false;
            IsActive = false;
        }
    }

    private void PerformSelection(Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        float minX = MathF.Min(BoxStart.X, BoxEnd.X);
        float maxX = MathF.Max(BoxStart.X, BoxEnd.X);
        float minY = MathF.Min(BoxStart.Y, BoxEnd.Y);
        float maxY = MathF.Max(BoxStart.Y, BoxEnd.Y);

        // Ignore tiny drags (treat as click)
        if (maxX - minX < 3 && maxY - minY < 3) return;

        if (!_additive)
            selection.DeselectAll();

        switch (selection.CurrentMode)
        {
            case SelectionMode.Vertex:
                foreach (var v in mesh.Vertices)
                {
                    var sp = ProjectToScreen(v.Position, camera);
                    if (sp.HasValue && sp.Value.X >= minX && sp.Value.X <= maxX &&
                        sp.Value.Y >= minY && sp.Value.Y <= maxY)
                        selection.Select(v.Id);
                }
                break;

            case SelectionMode.Face:
                foreach (var f in mesh.Faces)
                {
                    var sp = ProjectToScreen(f.ComputeCentroid(), camera);
                    if (sp.HasValue && sp.Value.X >= minX && sp.Value.X <= maxX &&
                        sp.Value.Y >= minY && sp.Value.Y <= maxY)
                        selection.Select(f.Id);
                }
                break;

            case SelectionMode.Edge:
                var visited = new HashSet<(int, int)>();
                foreach (var he in mesh.HalfEdges)
                {
                    var dest = he.Destination;
                    if (dest == null) continue;
                    int a = Math.Min(he.Origin.Id, dest.Id);
                    int b = Math.Max(he.Origin.Id, dest.Id);
                    if (!visited.Add((a, b))) continue;

                    var mid = (he.Origin.Position + dest.Position) * 0.5f;
                    var sp = ProjectToScreen(mid, camera);
                    if (sp.HasValue && sp.Value.X >= minX && sp.Value.X <= maxX &&
                        sp.Value.Y >= minY && sp.Value.Y <= maxY)
                        selection.Select(he.Id);
                }
                break;
        }
    }

    private Vector2? ProjectToScreen(Vector3 localPos, Camera camera)
    {
        var worldPos = Vector3.Transform(localPos, WorldTransform);
        var screenPos = _viewport.Project(worldPos, camera.Projection, camera.View, Matrix.Identity);
        // Behind camera check
        if (screenPos.Z < 0 || screenPos.Z > 1) return null;
        return new Vector2(screenPos.X, screenPos.Y);
    }

    public void Draw() { }
}
