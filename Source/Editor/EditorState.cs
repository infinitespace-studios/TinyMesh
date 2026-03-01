using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Texturing;
using TinyMesh.Editor.Tools;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.UI.Panels;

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
        ViewportPanel.HandleCameraInput(Camera, InputManager);

        // Update camera aspect ratio if viewport size changed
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

        // Undo/Redo keybinds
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

        // In edit mode: selection mode switching and tool updates
        if (CurrentMode == EditorMode.Edit)
        {
            var activeMesh = GetActiveMesh();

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

            // Update viewport for select tool
            if (_selectTool != null && ViewportPanel.RenderTarget != null)
            {
                _selectTool.SetViewport(new Viewport(0, 0,
                    ViewportPanel.RenderTarget.Width,
                    ViewportPanel.RenderTarget.Height));
            }

            // Update active tool
            ActiveTool?.Update(InputManager, Camera, SelectionManager, activeMesh, gameTime);
        }
    }

    private Core.Mesh.HalfEdgeMesh GetActiveMesh()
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
