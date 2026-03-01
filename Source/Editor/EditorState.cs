using Microsoft.Xna.Framework;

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

public class EditorState
{
    public EditorMode CurrentMode { get; set; } = EditorMode.Object;
    public EditMode CurrentEditMode { get; set; } = EditMode.Vertex;

    // TODO: InputManager reference
    // TODO: Scene reference
    // TODO: Selection state
    // TODO: Tool system reference

    private Game _game;

    public void Initialize(Game game)
    {
        _game = game;

        // TODO: Initialize subsystems (InputManager, Scene, etc.)
    }

    public void Update(GameTime gameTime)
    {
        // TODO: Update input handling
        // TODO: Update active tool
        // TODO: Update scene state
    }

    public void Draw(GameTime gameTime)
    {
        // TODO: Draw scene via renderer
        // TODO: Draw gizmos and overlays
        // TODO: Draw ImGui UI
    }
}
