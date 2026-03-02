using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Debug;
using TinyMesh.Editor;
using TinyMesh.UI;
using ImGuiNET;

namespace TinyMesh;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;
    private EditorState _editorState;
    private IUIBackend _uiBackend;
    private DebugServer _debugServer;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = 1280;
        _graphics.PreferredBackBufferHeight = 720;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "TinyMesh";
    }

    protected override void Initialize()
    {
        _editorState = new EditorState();
        _editorState.Initialize(this);

        _uiBackend = new ImGuiBackend();
        _uiBackend.Initialize(this);

        Theme.Apply();

        _debugServer = new DebugServer(GraphicsDevice);
        _debugServer.Start();

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        if (Keyboard.GetState().IsKeyDown(Keys.Escape))
            Exit();

        _editorState.Update(gameTime);
        _debugServer.ProcessCommands(_editorState);

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        _debugServer.BeginCapture();

        var bg = Theme.ViewportBg;
        GraphicsDevice.Clear(new Color(bg.X, bg.Y, bg.Z, bg.W));

        _editorState.Draw(gameTime);

        _uiBackend.BeginFrame(gameTime);
        DrawUI();
        _uiBackend.EndFrame();

        _debugServer.EndCapture(_spriteBatch);

        base.Draw(gameTime);
    }

    private void DrawUI()
    {
        var imGuiBackend = _uiBackend as ImGuiBackend;
        var renderer = imGuiBackend?.Renderer;

        DockLayout.Render(_editorState, renderer);

        if (renderer != null)
            _editorState.ViewportPanel.RenderImGui(renderer);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _debugServer?.Dispose();
            _editorState?.Dispose();
            (_uiBackend as IDisposable)?.Dispose();
        }

        base.Dispose(disposing);
    }
}
