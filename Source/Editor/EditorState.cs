using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ImGuiNET;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Texturing;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.UI.Panels;

using Ray = TinyMesh.Core.Math.Ray;

namespace TinyMesh.Editor;

public enum EditorMode
{
    Object,
    Edit
}

public enum EditMode
{
    Vertex,
    Edge,
    Face
}

public class EditorState : IDisposable
{
    public EditorMode CurrentMode { get; set; } = EditorMode.Object;
    public EditMode CurrentEditMode { get; set; } = EditMode.Vertex;

    public Camera Camera { get; private set; }
    public InputManager InputManager { get; private set; }
    public GridRenderer GridRenderer { get; private set; }
    public ViewportPanel ViewportPanel { get; private set; }
    public Scene Scene { get; private set; }
    public MeshRenderer MeshRenderer { get; private set; }
    public PaletteManager PaletteManager { get; private set; }
    public PalettePanel PalettePanel { get; private set; }
    public FaceColorPicker FaceColorPicker { get; private set; }
    public SelectionManager SelectionManager { get; private set; }
    public SelectionRenderer SelectionRenderer { get; private set; }
    public CommandStack CommandStack { get; private set; }

    // Tool system
    public List<ITool> Tools { get; private set; } = new();
    public ITool ActiveTool { get; private set; }
    private SelectTool _selectTool;
    private MoveTool _moveTool;
    private RotateTool _rotateTool;
    private ScaleTool _scaleTool;

    // Object mode transform state
    private enum ObjectTransformMode { None, Move, Rotate, Scale }
    private ObjectTransformMode _objectTransformMode;
    private Vector3 _objectMoveStart;
    private Vector3 _objectRotateStart;
    private Vector3 _objectScaleStart;
    private Vector2 _objectTransformMouseStart;

    private Game _game;

    public void Initialize(Game game)
    {
        _game = game;

        var gd = game.GraphicsDevice;
        float aspect = gd.Viewport.Width / (float)gd.Viewport.Height;

        InputManager = new InputManager();
        Camera = new Camera(aspect);
        GridRenderer = new GridRenderer(gd, game.Content);
        ViewportPanel = new ViewportPanel(gd);
        Scene = new Scene();
        MeshRenderer = new MeshRenderer(gd, game.Content);
        PaletteManager = new PaletteManager(gd);
        PalettePanel = new PalettePanel();
        FaceColorPicker = new FaceColorPicker();
        SelectionManager = new SelectionManager();
        SelectionRenderer = new SelectionRenderer(gd);
        CommandStack = new CommandStack();

        // Initialize tools
        _selectTool = new SelectTool();
        _moveTool = new MoveTool();
        _rotateTool = new RotateTool();
        _scaleTool = new ScaleTool();

        // Wire mesh-modified callbacks
        Action markDirty = () =>
        {
            if (Scene.ActiveObject != null)
                MeshRenderer.MarkDirty(Scene.ActiveObject);
        };
        _moveTool.OnMeshModified = markDirty;
        _rotateTool.OnMeshModified = markDirty;
        _scaleTool.OnMeshModified = markDirty;

        Tools.AddRange(new ITool[] { _selectTool, _moveTool, _rotateTool, _scaleTool });
        ActivateTool(_selectTool);

        Scene.AddObject("Cube", PrimitiveFactory.CreateCube());
    }

    public void ActivateTool(ITool tool)
    {
        ActiveTool?.OnDeactivate();
        ActiveTool = tool;
        ActiveTool?.OnActivate();
    }

    public void Update(GameTime gameTime)
    {
        InputManager.Update();

        // Update viewport size from game window
        ViewportPanel.UpdateSize();
        var vpSize = ViewportPanel.ViewportSize;
        if (vpSize.X > 0 && vpSize.Y > 0)
        {
            float newAspect = vpSize.X / vpSize.Y;
            if (MathF.Abs(Camera.AspectRatio - newAspect) > 0.001f)
            {
                Camera.AspectRatio = newAspect;
                Camera.UpdateMatrices();
            }
        }

        // Camera input (handled by ViewportPanel, checks ImGui capture internally)
        ViewportPanel.HandleCameraInput(Camera, InputManager);

        var io = ImGui.GetIO();
        bool keyboardFree = !io.WantCaptureKeyboard;
        bool mouseFree = !io.WantCaptureMouse;

        // Undo/Redo keybinds
        if (keyboardFree)
        {
            bool ctrlHeld = InputManager.IsKeyDown(Keys.LeftControl) || InputManager.IsKeyDown(Keys.RightControl);
            bool shiftHeld = InputManager.IsKeyDown(Keys.LeftShift) || InputManager.IsKeyDown(Keys.RightShift);
            if (ctrlHeld && shiftHeld && InputManager.IsKeyPressed(Keys.Z))
                CommandStack.Redo();
            else if (ctrlHeld && InputManager.IsKeyPressed(Keys.Z))
                CommandStack.Undo();

            // Tab: toggle Object/Edit mode
            if (InputManager.IsKeyPressed(Keys.Tab))
            {
                CurrentMode = CurrentMode == EditorMode.Object ? EditorMode.Edit : EditorMode.Object;
                if (CurrentMode == EditorMode.Object)
                    SelectionManager.DeselectAll();
            }
        }

        if (CurrentMode == EditorMode.Object)
            UpdateObjectMode(gameTime, keyboardFree, mouseFree);
        else
            UpdateEditMode(gameTime, keyboardFree, mouseFree);
    }

    private void UpdateObjectMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        bool transforming = _objectTransformMode != ObjectTransformMode.None;

        // Left click: confirm transform or select object
        if (mouseFree && InputManager.IsMouseButtonPressed(Input.MouseButton.Left))
        {
            if (transforming)
            {
                _objectTransformMode = ObjectTransformMode.None;
            }
            else
            {
                SelectObjectByRay();
            }
        }

        // Right click or Escape: cancel transform
        if (transforming && (InputManager.IsMouseButtonPressed(Input.MouseButton.Right) ||
            (keyboardFree && InputManager.IsKeyPressed(Keys.Escape))))
        {
            if (active != null)
            {
                active.Position = _objectMoveStart;
                active.Rotation = _objectRotateStart;
                active.Scale = _objectScaleStart;
                active.UpdateTransformFromComponents();
                MeshRenderer.MarkDirty(active);
            }
            _objectTransformMode = ObjectTransformMode.None;
        }

        // Start transforms (G/R/S)
        if (keyboardFree && !transforming && active != null)
        {
            if (InputManager.IsKeyPressed(Keys.G))
            {
                _objectTransformMode = ObjectTransformMode.Move;
                _objectMoveStart = active.Position;
                _objectRotateStart = active.Rotation;
                _objectScaleStart = active.Scale;
                _objectTransformMouseStart = InputManager.MousePosition;
            }
            else if (InputManager.IsKeyPressed(Keys.R))
            {
                _objectTransformMode = ObjectTransformMode.Rotate;
                _objectMoveStart = active.Position;
                _objectRotateStart = active.Rotation;
                _objectScaleStart = active.Scale;
                _objectTransformMouseStart = InputManager.MousePosition;
            }
            else if (InputManager.IsKeyPressed(Keys.S))
            {
                _objectTransformMode = ObjectTransformMode.Scale;
                _objectMoveStart = active.Position;
                _objectRotateStart = active.Rotation;
                _objectScaleStart = active.Scale;
                _objectTransformMouseStart = InputManager.MousePosition;
            }
        }

        // Apply transform
        if (transforming && active != null)
        {
            var mouseDelta = InputManager.MousePosition - _objectTransformMouseStart;

            switch (_objectTransformMode)
            {
                case ObjectTransformMode.Move:
                {
                    float sensitivity = 0.002f * Camera.Distance;
                    Vector3 forward = Vector3.Normalize(Camera.Target - Camera.Position);
                    Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
                    Vector3 up = Vector3.Cross(right, forward);
                    active.Position = _objectMoveStart + right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;
                    break;
                }
                case ObjectTransformMode.Rotate:
                {
                    // Mouse X rotates around Y axis, mouse Y rotates around camera-right axis
                    float sensitivity = 0.3f;
                    active.Rotation = _objectRotateStart + new Vector3(
                        -mouseDelta.Y * sensitivity,
                        mouseDelta.X * sensitivity,
                        0f);
                    break;
                }
                case ObjectTransformMode.Scale:
                {
                    // Mouse X for uniform scale
                    float scaleDelta = mouseDelta.X * 0.005f;
                    float factor = MathF.Max(0.01f, 1f + scaleDelta);
                    active.Scale = _objectScaleStart * factor;
                    break;
                }
            }

            active.UpdateTransformFromComponents();
            MeshRenderer.MarkDirty(active);
        }
    }

    private void SelectObjectByRay()
    {
        var viewport = ViewportPanel.GetViewport();
        var ray = RayCaster.ScreenToWorldRay(InputManager.MousePosition, Camera.View, Camera.Projection, viewport);

        SceneObject closestObj = null;
        float closestDist = float.MaxValue;

        foreach (var obj in Scene.Objects)
        {
            var hit = RayCaster.CastAgainstMesh(ray, obj.Mesh, obj.Transform, SelectionMode.Face);
            if (hit.HasValue && hit.Value.Distance < closestDist)
            {
                closestDist = hit.Value.Distance;
                closestObj = obj;
            }
        }

        bool shift = InputManager.IsKeyDown(Keys.LeftShift) || InputManager.IsKeyDown(Keys.RightShift);
        if (closestObj != null)
        {
            if (shift)
                closestObj.IsSelected = !closestObj.IsSelected;
            else
                Scene.SelectObject(closestObj);
        }
        else if (!shift)
        {
            Scene.DeselectAll();
        }
    }

    private void UpdateEditMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var activeMesh = GetActiveMesh();

        if (keyboardFree)
        {
            // Selection mode switching
            if (InputManager.IsKeyPressed(Keys.D1))
            {
                if (activeMesh != null) SelectionManager.ConvertSelection(SelectionMode.Vertex, activeMesh);
                CurrentEditMode = EditMode.Vertex;
            }
            else if (InputManager.IsKeyPressed(Keys.D2))
            {
                if (activeMesh != null) SelectionManager.ConvertSelection(SelectionMode.Edge, activeMesh);
                CurrentEditMode = EditMode.Edge;
            }
            else if (InputManager.IsKeyPressed(Keys.D3))
            {
                if (activeMesh != null) SelectionManager.ConvertSelection(SelectionMode.Face, activeMesh);
                CurrentEditMode = EditMode.Face;
            }

            // Tool hotkeys (only when no tool is mid-transform)
            bool midTransform = (_moveTool.IsTransforming || _rotateTool.IsTransforming || _scaleTool.IsTransforming);
            if (!midTransform)
            {
                if (InputManager.IsKeyPressed(Keys.G))
                    ActivateTool(_moveTool);
                else if (InputManager.IsKeyPressed(Keys.R))
                    ActivateTool(_rotateTool);
                else if (InputManager.IsKeyPressed(Keys.S))
                    ActivateTool(_scaleTool);
            }
        }

        // Update viewport for select tool (use game window viewport)
        if (_selectTool != null)
        {
            _selectTool.SetViewport(ViewportPanel.GetViewport());
        }

        // Update active tool (tools check mouse internally)
        ActiveTool?.Update(InputManager, Camera, SelectionManager, activeMesh, gameTime);
    }

    private HalfEdgeMesh GetActiveMesh()
    {
        return Scene.ActiveObject?.Mesh;
    }

    public void Draw(GameTime gameTime)
    {
        var gd = _game.GraphicsDevice;

        ViewportPanel.Begin(gd);
        GridRenderer.Draw(Camera);
        MeshRenderer.DrawScene(Scene, Camera);

        // Draw selection highlights in edit mode
        if (CurrentMode == EditorMode.Edit && Scene.ActiveObject != null)
        {
            SelectionRenderer.Draw(gd, Camera, SelectionManager, Scene.ActiveObject.Mesh, Scene.ActiveObject.Transform);
        }

        ViewportPanel.End(gd);
    }

    public void Dispose()
    {
        SelectionRenderer?.Dispose();
        MeshRenderer?.Dispose();
        PaletteManager?.Dispose();
        GridRenderer?.Dispose();
        ViewportPanel?.Dispose();
    }
}
