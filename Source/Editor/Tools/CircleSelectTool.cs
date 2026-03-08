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

public class CircleSelectTool : ITool
{
    public string Name => "Circle Select";
    public bool IsActive { get; private set; }
    public bool IsPainting { get; private set; }

    public Vector2 CircleCenter { get; private set; }
    public float CircleRadius { get; set; } = 40f;

    private Viewport _viewport;

    public Matrix WorldTransform { get; set; } = Matrix.Identity;

    public void SetViewport(Viewport viewport) => _viewport = viewport;

    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        IsPainting = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        CircleCenter = input.MousePosition;

        // Scroll wheel adjusts radius (normalize raw delta which is typically ±120 per notch)
        if (input.ScrollDelta != 0)
        {
            float normalizedScroll = input.ScrollDelta / 120f;
            CircleRadius = MathHelper.Clamp(CircleRadius + normalizedScroll * 5f, 10f, 300f);
        }

        // Right click or Escape exits circle select mode
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            IsActive = false;
            IsPainting = false;
            return;
        }

        // Left mouse held: paint selection
        if (input.IsMouseButtonDown(MouseButton.Left))
        {
            IsPainting = true;
            PaintSelection(camera, selection, mesh);
        }
        else
        {
            IsPainting = false;
        }
    }

    private void PaintSelection(Camera camera, SelectionManager selection, HalfEdgeMesh mesh)
    {
        float radiusSq = CircleRadius * CircleRadius;

        switch (selection.CurrentMode)
        {
            case SelectionMode.Vertex:
                foreach (var v in mesh.Vertices)
                {
                    var sp = ProjectToScreen(v.Position, camera);
                    if (sp.HasValue && Vector2.DistanceSquared(sp.Value, CircleCenter) <= radiusSq)
                        selection.Select(v.Id);
                }
                break;

            case SelectionMode.Face:
                foreach (var f in mesh.Faces)
                {
                    var sp = ProjectToScreen(f.ComputeCentroid(), camera);
                    if (sp.HasValue && Vector2.DistanceSquared(sp.Value, CircleCenter) <= radiusSq)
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
                    if (sp.HasValue && Vector2.DistanceSquared(sp.Value, CircleCenter) <= radiusSq)
                        selection.Select(he.Id);
                }
                break;
        }
    }

    private Vector2? ProjectToScreen(Vector3 localPos, Camera camera)
    {
        var worldPos = Vector3.Transform(localPos, WorldTransform);
        var screenPos = _viewport.Project(worldPos, camera.Projection, camera.View, Matrix.Identity);
        if (screenPos.Z < 0 || screenPos.Z > 1) return null;
        return new Vector2(screenPos.X, screenPos.Y);
    }

    public void Draw() { }
}
