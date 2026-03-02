using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public class LoopCutTool : ITool
{
    public string Name => "Loop Cut";
    public bool IsActive { get; private set; }
    public bool IsPreview { get; private set; }

    private CommandStack _commandStack;
    private HalfEdge _hoveredEdge;
    private int _numCuts = 1;
    private Viewport _viewport;

    public Action OnMeshModified { get; set; }

    public LoopCutTool(CommandStack commandStack)
    {
        _commandStack = commandStack;
    }

    public void SetViewport(Viewport viewport) => _viewport = viewport;

    public void OnActivate()
    {
        IsActive = true;
        IsPreview = true;
        _hoveredEdge = null;
        _numCuts = 1;
    }

    public void OnDeactivate()
    {
        IsActive = false;
        IsPreview = false;
        _hoveredEdge = null;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null || !IsPreview) return;

        // Cancel
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            IsPreview = false;
            return;
        }

        // Find nearest edge under cursor via raycasting
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);
        var hit = RayCaster.CastAgainstMesh(ray, mesh, Matrix.Identity, SelectionMode.Edge);

        if (hit.HasValue && hit.Value.EdgeIndex >= 0)
        {
            _hoveredEdge = mesh.HalfEdges.FirstOrDefault(e => e.Id == hit.Value.EdgeIndex);
        }
        else
        {
            _hoveredEdge = null;
        }

        // Mouse wheel adjusts cut count
        int scroll = input.ScrollDelta;
        if (scroll > 0) _numCuts = Math.Min(_numCuts + 1, 10);
        else if (scroll < 0) _numCuts = Math.Max(_numCuts - 1, 1);

        // Left click confirms the loop cut
        if (input.IsMouseButtonPressed(MouseButton.Left) && _hoveredEdge != null)
        {
            var cmd = new LoopCutCommand(mesh, _hoveredEdge, _numCuts);
            _commandStack.Execute(cmd);
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            IsPreview = false;
        }
    }

    public void Draw() { }
}
