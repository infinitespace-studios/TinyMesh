using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Microsoft.Xna.Framework.Audio;

namespace TinyMesh;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;

    private Texture2D _texture, _logo;
    private Effect _effect;
    private Song _song;
    private SoundEffect _soundEffect;
    private Model _model;
    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        // TODO: Add your initialization logic here

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);

        // TODO: use this.Content to load your game content here
        int width = 100;
        int height = 100;
        int tileSize = 10;
        _texture = new Texture2D(GraphicsDevice, width, height);
        Color[] data = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool isLight = ((x / tileSize) + (y / tileSize)) % 2 == 0;
                data[y * width + x] = isLight ? Color.White : Color.Black;
            }
        }
        _texture.SetData(data);

        _logo = Content.Load<Texture2D>("Textures/logo");
        _effect = Content.Load<Effect>("Effects/Basic");
        _song = Content.Load<Song>("Sounds/Music");
        _soundEffect = Content.Load<SoundEffect>("Sounds/PlayerJump");
        _model = Content.Load<Model>("Models/cube");

        MediaPlayer.Play(_song);

        _soundEffect.Play();
    }

    protected override void Update(GameTime gameTime)
    {
        var gamepadstate = GamePad.GetState(PlayerIndex.One);
        if (gamepadstate.Buttons.A == ButtonState.Pressed || Keyboard.GetState().IsKeyDown(Keys.Escape))
            Exit();

        // TODO: Add your update logic here

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.CornflowerBlue);

        // TODO: Add your drawing code here
        _spriteBatch.Begin(effect: _effect);
        _spriteBatch.Draw(_texture, new Vector2(100, 100), Color.White);
        _spriteBatch.Draw(_logo, new Vector2(200, 200), Color.Red);
        _spriteBatch.End();

        base.Draw(gameTime);
    }
}
