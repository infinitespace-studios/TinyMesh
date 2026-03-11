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
#if DEBUG
    private DebugServer _debugServer;
#endif

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = 1280;
        _graphics.PreferredBackBufferHeight = 720;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "TinyMesh";
        this.IsFixedTimeStep = true;
        this.TargetElapsedTime = TimeSpan.FromSeconds(1 / 30.0);    
        Window.AllowUserResizing = true;
    }

    protected override void Initialize()
    {
        _editorState = new EditorState();
        _editorState.Initialize(this);

        _uiBackend = new ImGuiBackend();
        _uiBackend.Initialize(this);

        Theme.Apply();

#if DEBUG
        _debugServer = new DebugServer(GraphicsDevice);
        _debugServer.Start();
#endif

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        _editorState.Update(gameTime);
#if DEBUG
        _debugServer.ProcessCommands(_editorState);
#endif

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
#if DEBUG
        _debugServer.BeginCapture();
#endif

        // Draw 3D scene directly to backbuffer (viewport fills entire window)
        _editorState.Draw(gameTime);

        // ImGui panels overlay on top of the 3D viewport
        _uiBackend.BeginFrame(gameTime);
        DrawUI();
        _uiBackend.EndFrame();

#if DEBUG
        _debugServer.EndCapture(_spriteBatch);
#endif

        base.Draw(gameTime);
    }

    private void DrawUI()
    {
        var renderer = (_uiBackend as ImGuiBackend)?.Renderer;
        DockLayout.Render(_editorState, renderer);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
#if DEBUG
            _debugServer?.Dispose();
#endif
            _editorState?.Dispose();
            (_uiBackend as IDisposable)?.Dispose();
        }

        base.Dispose(disposing);
    }
}
