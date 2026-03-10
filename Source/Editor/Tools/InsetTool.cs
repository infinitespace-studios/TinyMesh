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

public class InsetTool : ITool
{
    public string Name => "Inset";
    public bool IsActive { get; private set; }
    public bool IsTransforming { get; private set; }

    private readonly CommandStack _commandStack;
    private Dictionary<Vertex, InsetVertexInfo> _innerVertexInfo = new();
    private bool _commandPushed;
    private float _insetAmount;

    public Action OnMeshModified { get; set; }
    public SnapSettings SnapSettings { get; set; }

    public InsetTool(CommandStack commandStack)
    {
        _commandStack = commandStack;
    }

    public void OnActivate() => IsActive = true;

    public void OnDeactivate()
    {
        IsActive = false;
        IsTransforming = false;
        _innerVertexInfo.Clear();
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        if (!IsTransforming)
        {
            if (input.IsKeyPressed(Keys.I) && selection.HasSelection &&
                selection.CurrentMode == SelectionMode.Face)
            {
                BeginInset(selection, mesh);
            }
            return;
        }

        // Confirm
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            mesh.RecalculateNormals();
            OnMeshModified?.Invoke();
            IsTransforming = false;
            _innerVertexInfo.Clear();
            return;
        }

        // Cancel: undo the inset
        if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (_commandPushed)
                _commandStack.Undo();
            IsTransforming = false;
            _innerVertexInfo.Clear();
            OnMeshModified?.Invoke();
            return;
        }

        // Adjust inset amount with mouse Y movement
        var mouseDelta = input.MouseDelta;
        if (mouseDelta.LengthSquared() > 0f)
        {
            float sensitivity = 0.003f;
            _insetAmount += mouseDelta.Y * sensitivity;
            _insetAmount = MathHelper.Clamp(_insetAmount, 0f, 0.95f);

            float appliedAmount = _insetAmount;
            if (SnapSettings is { IsEnabled: true })
                appliedAmount = MathHelper.Clamp(
                    SnapSettings.Snap(_insetAmount, SnapSettings.ScaleIncrement), 0f, 0.95f);

            // Move inner vertices toward centroid based on inset amount
            foreach (var (vertex, info) in _innerVertexInfo)
            {
                vertex.Position = Vector3.Lerp(info.OriginalPosition, info.Centroid, appliedAmount);
            }

            var affectedFaces = new HashSet<Face>();
            foreach (var vertex in _innerVertexInfo.Keys)
            {
                foreach (var face in mesh.GetVertexFaces(vertex))
                    affectedFaces.Add(face);
            }
            if (affectedFaces.Count > 0)
                mesh.RecalculateNormalsForFaces(affectedFaces);

            OnMeshModified?.Invoke();
        }
    }

    private void BeginInset(SelectionManager selection, HalfEdgeMesh mesh)
    {
        var selectedFaces = selection.GetSelectedFaces(mesh).ToList();
        if (selectedFaces.Count == 0) return;

        // Execute inset via command for undo support
        var cmd = new InsetCommand(mesh, selectedFaces);
        _commandStack.Execute(cmd);
        _commandPushed = true;

        // Grab inner vertex info from the command result for interactive adjustment
        _innerVertexInfo = new Dictionary<Vertex, InsetVertexInfo>(cmd.Result.InnerVertexInfo);

        _insetAmount = 0f;
        IsTransforming = true;

        mesh.RecalculateNormals();
        OnMeshModified?.Invoke();
    }

    public void Draw() { }
}
