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

public class BevelTool : ITool
{
    public string Name => "Bevel";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    /// <summary>Current interactive bevel offset amount.</summary>
    public float BevelAmount { get; private set; }

    private readonly CommandStack _commandStack;
    private bool _commandPushed;
    private MeshSnapshot _beforeSnapshot;
    private List<HalfEdge> _selectedEdges = new();

    // Track new vertices created by bevel so we can update them interactively
    private List<int> _originalVertexIds = new();

    public Action OnMeshModified { get; set; }

    public BevelTool(CommandStack commandStack)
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
            if (input.IsKeyPressed(Keys.B) && selection.HasSelection
                && selection.CurrentMode == SelectionMode.Edge)
            {
                BeginBevel(selection, mesh);
            }
            return;
        }

        // Confirm with left click or Enter
        if (input.IsMouseButtonPressed(MouseButton.Left) || input.IsKeyPressed(Keys.Enter))
        {
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            IsTransforming = false;
            _selectedEdges.Clear();
            return;
        }

        // Cancel with Escape or right click
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (_commandPushed)
                _commandStack.Undo();
            IsTransforming = false;
            _selectedEdges.Clear();
            BevelAmount = 0f;
            OnMeshModified?.Invoke();
            return;
        }

        // Mouse X movement controls bevel amount
        var mouseDelta = input.MouseDelta;
        if (MathF.Abs(mouseDelta.X) > 0f)
        {
            float sensitivity = 0.003f * camera.Distance;
            float delta = mouseDelta.X * sensitivity;
            float newAmount = MathF.Max(0f, BevelAmount + delta);

            // Re-apply bevel at new amount by restoring snapshot and re-executing
            if (MathF.Abs(newAmount - BevelAmount) > 1e-7f)
            {
                BevelAmount = newAmount;
                _beforeSnapshot.Restore(mesh);
                MeshOperations.BevelEdges(mesh, _selectedEdges, BevelAmount);
                mesh.RecalculateNormals();
                OnMeshModified?.Invoke();
            }
        }
    }

    private void BeginBevel(SelectionManager selection, HalfEdgeMesh mesh)
    {
        // Snapshot edge selection (half-edges) before any topology change
        _selectedEdges = selection.GetSelectedEdges(mesh).ToList();
        if (_selectedEdges.Count == 0) return;

        // Filter to only non-boundary edges
        _selectedEdges = _selectedEdges.Where(he =>
            he.Face != null && he.Twin != null && he.Twin.Face != null).ToList();
        if (_selectedEdges.Count == 0) return;

        // Capture full mesh state for interactive restore
        _beforeSnapshot = MeshSnapshot.Capture(mesh);

        // Apply initial bevel at amount=0 (creates topology with degenerate faces)
        BevelAmount = 0f;
        var cmd = new BevelCommand(mesh, _selectedEdges, BevelAmount);
        _commandStack.Execute(cmd);
        _commandPushed = true;

        IsTransforming = true;
        OnMeshModified?.Invoke();
    }

    public void Draw() { }
}
