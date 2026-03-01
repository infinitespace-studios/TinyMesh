using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

namespace TinyMesh.Editor.Tools;

public interface ITool
{
    string Name { get; }
    void OnActivate();
    void OnDeactivate();
    void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime);
    void Draw();
    bool IsActive { get; }
}
