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

    // Store edge vertex ID pairs instead of HalfEdge references — survives Restore
    private List<(int originId, int destId)> _selectedEdgeIds = new();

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
            selection.DeselectAll();
            OnMeshModified?.Invoke();
            IsTransforming = false;
            _selectedEdgeIds.Clear();
            return;
        }

        // Cancel with Escape or right click
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (_commandPushed)
                _commandStack.Undo();
            IsTransforming = false;
            _selectedEdgeIds.Clear();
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

            if (MathF.Abs(newAmount - BevelAmount) > 1e-7f)
            {
                BevelAmount = newAmount;

                // Restore original mesh then re-apply bevel at new amount
                _beforeSnapshot.Restore(mesh);

                // Rebuild edge references from stored IDs (Restore creates new objects)
                var edges = ResolveEdges(mesh);
                if (edges.Count > 0)
                    MeshOperations.BevelEdges(mesh, edges, BevelAmount);

                mesh.RecalculateNormals();
                OnMeshModified?.Invoke();
            }
        }
    }

    /// <summary>Look up current HalfEdge objects from stored vertex ID pairs.</summary>
    private List<HalfEdge> ResolveEdges(HalfEdgeMesh mesh)
    {
        var vertexById = new Dictionary<int, Vertex>();
        foreach (var v in mesh.Vertices)
            vertexById[v.Id] = v;

        var result = new List<HalfEdge>();
        foreach (var (origId, destId) in _selectedEdgeIds)
        {
            if (vertexById.TryGetValue(origId, out var from) &&
                vertexById.TryGetValue(destId, out var to))
            {
                var he = mesh.FindEdge(from, to);
                if (he != null)
                    result.Add(he);
            }
        }
        return result;
    }

    private void BeginBevel(SelectionManager selection, HalfEdgeMesh mesh)
    {
        // Snapshot edge selection as vertex ID pairs (survives mesh Restore)
        var selectedEdges = selection.GetSelectedEdges(mesh)
            .Where(he => he.Face != null && he.Twin != null && he.Twin.Face != null)
            .ToList();
        if (selectedEdges.Count == 0) return;

        _selectedEdgeIds = selectedEdges
            .Select(he => (he.Origin.Id, he.Destination.Id))
            .ToList();

        // Capture full mesh state for interactive restore
        _beforeSnapshot = MeshSnapshot.Capture(mesh);

        // Apply initial bevel at amount=0 (creates topology with degenerate faces)
        BevelAmount = 0f;
        var cmd = new BevelCommand(mesh, selectedEdges, BevelAmount);
        _commandStack.Execute(cmd);
        _commandPushed = true;

        IsTransforming = true;
        OnMeshModified?.Invoke();
    }

    public void Draw() { }
}
