using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Texturing;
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

    // TODO: Selection state
    // TODO: Tool system reference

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

        Scene.AddObject("Cube", PrimitiveFactory.CreateCube());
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

        // TODO: Update active tool
        // TODO: Update scene state
    }

    public void Draw(GameTime gameTime)
    {
        var gd = _game.GraphicsDevice;

        ViewportPanel.Begin(gd);
        GridRenderer.Draw(Camera);
        MeshRenderer.DrawScene(Scene, Camera);
        // TODO: Draw gizmos
        ViewportPanel.End(gd);
    }

    public void Dispose()
    {
        MeshRenderer?.Dispose();
        PaletteManager?.Dispose();
        GridRenderer?.Dispose();
        ViewportPanel?.Dispose();
    }
}
