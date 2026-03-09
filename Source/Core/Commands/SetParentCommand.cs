using Microsoft.Xna.Framework;
using TinyMesh.Editor;

namespace TinyMesh.Core.Commands;

public class SetParentCommand : ICommand
{
    private readonly Scene _scene;
    private readonly SceneObject _child;
    private readonly SceneObject _newParent;
    private SceneObject _oldParent;
    private int _oldSiblingIndex;
    private Vector3 _oldLocalPosition;
    private Vector3 _oldLocalRotation;
    private Vector3 _oldLocalScale;

    public string Description => _newParent != null
        ? $"Set Parent: {_child.Name} → {_newParent.Name}"
        : $"Unparent: {_child.Name}";

    public SetParentCommand(Scene scene, SceneObject child, SceneObject newParent)
    {
        _scene = scene;
        _child = child;
        _newParent = newParent;
    }

    public void Execute()
    {
        _oldParent = _child.Parent;
        _oldSiblingIndex = _oldParent != null
            ? _oldParent.Children.IndexOf(_child)
            : _scene.Objects.IndexOf(_child);
        _oldLocalPosition = _child.Position;
        _oldLocalRotation = _child.Rotation;
        _oldLocalScale = _child.Scale;

        // Capture current world transform before reparenting
        var worldTransform = _child.WorldTransform;

        _scene.SetParent(_child, _newParent);

        // Adjust local transform to preserve world position
        if (_newParent != null)
        {
            var parentWorldInverse = Matrix.Invert(_newParent.WorldTransform);
            var newLocal = worldTransform * parentWorldInverse;
            _child.Position = newLocal.Translation;
        }
        else
        {
            _child.Position = worldTransform.Translation;
        }
        _child.UpdateTransformFromComponents();
    }

    public void Undo()
    {
        _scene.SetParent(_child, _oldParent);

        // Restore original local transform
        _child.Position = _oldLocalPosition;
        _child.Rotation = _oldLocalRotation;
        _child.Scale = _oldLocalScale;
        _child.UpdateTransformFromComponents();

        // Restore sibling order
        if (_oldParent != null)
        {
            _oldParent.Children.Remove(_child);
            var idx = System.Math.Clamp(_oldSiblingIndex, 0, _oldParent.Children.Count);
            _oldParent.Children.Insert(idx, _child);
        }
        else
        {
            _scene.Objects.Remove(_child);
            var idx = System.Math.Clamp(_oldSiblingIndex, 0, _scene.Objects.Count);
            _scene.Objects.Insert(idx, _child);
        }
    }
}
