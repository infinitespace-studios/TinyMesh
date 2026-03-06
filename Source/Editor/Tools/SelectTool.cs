using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

using Ray = TinyMesh.Core.Math.Ray;

namespace TinyMesh.Editor.Tools;

public class SelectTool : ITool
{
    public string Name => "Select";
    public bool IsActive { get; private set; }
    public Matrix WorldTransform { get; set; } = Matrix.Identity;

    private Viewport _viewport;

    public SelectTool() { }

    public void SetViewport(Viewport viewport) => _viewport = viewport;

    public void OnActivate() => IsActive = true;
    public void OnDeactivate() => IsActive = false;

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        if (mesh == null) return;

        // A key: select all
        if (input.IsKeyPressed(Keys.A))
        {
            if (input.IsKeyDown(Keys.LeftAlt) || input.IsKeyDown(Keys.RightAlt))
                selection.DeselectAll();
            else
                selection.SelectAll(mesh);
            return;
        }

        // Raycast every frame for hover preview
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);
        var hit = RayCaster.CastAgainstMesh(ray, mesh, WorldTransform, selection.CurrentMode);

        if (hit.HasValue)
        {
            int id = selection.CurrentMode switch
            {
                SelectionMode.Vertex => hit.Value.VertexIndex,
                SelectionMode.Edge => hit.Value.EdgeIndex,
                SelectionMode.Face => hit.Value.FaceIndex,
                _ => -1
            };
            selection.HoveredElementId = id >= 0 ? id : null;
        }
        else
        {
            selection.HoveredElementId = null;
        }

        // Left click: pick
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            if (hit.HasValue && selection.HoveredElementId.HasValue)
            {
                int id = selection.HoveredElementId.Value;
                bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
                if (shift)
                    selection.ToggleSelect(id);
                else
                {
                    selection.DeselectAll();
                    selection.Select(id);
                }
            }
            else
            {
                // Click empty space: deselect
                bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
                if (!shift)
                    selection.DeselectAll();
            }
        }
    }

    public void Draw() { }
}
