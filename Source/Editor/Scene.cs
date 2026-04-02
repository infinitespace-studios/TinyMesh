using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor
{
    public enum MirrorAxis { X, Y, Z }

    public class SceneObject
    {
        public string Name { get; set; }
        public HalfEdgeMesh Mesh { get; set; }
        public Matrix Transform { get; set; }
        public bool IsSelected { get; set; }
        public bool IsVisible { get; set; } = true;
        public Armature Armature { get; set; }

        public Vector3 Position { get; set; } = Vector3.Zero;
        public Vector3 Rotation { get; set; } = Vector3.Zero; // Euler angles in degrees
        public Vector3 Scale { get; set; } = Vector3.One;

        public bool MirrorEnabled { get; set; }
        public MirrorAxis MirrorAxis { get; set; } = MirrorAxis.X;
        public Vector3 PivotOffset { get; set; } = Vector3.Zero;

        /// <summary>Custom texture for this object. Null means use palette texture.</summary>
        public Texture2D Texture { get; set; }

        /// <summary>True when using palette-based texturing (no custom texture assigned).</summary>
        // TODO: Also check Mesh.HasPerVertexUVs once per-vertex UV support is added
        public bool UsesPaletteMode => Texture == null;

        public SceneObject Parent { get; set; }
        public List<SceneObject> Children { get; private set; } = new List<SceneObject>();

        /// <summary>
        /// Computed world transform: local Transform * parent's WorldTransform.
        /// If no parent, equals Transform.
        /// </summary>
        public Matrix WorldTransform
        {
            get
            {
                if (Parent == null)
                    return Transform;
                return Transform * Parent.WorldTransform;
            }
        }

        public SceneObject(string name, HalfEdgeMesh mesh)
        {
            Name = name;
            Mesh = mesh;
            Transform = Matrix.Identity;
        }

        public void UpdateTransformFromComponents()
        {
            var rot = Rotation;
            Transform = Matrix.CreateTranslation(-PivotOffset)
                      * Matrix.CreateScale(Scale)
                      * Matrix.CreateRotationX(MathHelper.ToRadians(rot.X))
                      * Matrix.CreateRotationY(MathHelper.ToRadians(rot.Y))
                      * Matrix.CreateRotationZ(MathHelper.ToRadians(rot.Z))
                      * Matrix.CreateTranslation(Position);
        }
    }

    public class Scene
    {
        public List<SceneObject> Objects { get; private set; } = new List<SceneObject>();
        public SceneObject ActiveObject { get; private set; }
        public int ObjectCount => Objects.Count;

        public SceneObject AddObject(string name, HalfEdgeMesh mesh)
        {
            var obj = new SceneObject(name, mesh);
            Objects.Add(obj);
            return obj;
        }

        public void RemoveObject(SceneObject obj)
        {
            // Reparent children to root (detach from removed parent)
            foreach (var child in obj.Children.ToList())
            {
                child.Parent = null;
            }
            obj.Children.Clear();

            // Remove from own parent's children list
            if (obj.Parent != null)
            {
                obj.Parent.Children.Remove(obj);
                obj.Parent = null;
            }

            Objects.Remove(obj);
            if (ActiveObject == obj)
                ActiveObject = null;
        }

        public void SelectObject(SceneObject obj)
        {
            DeselectAll();
            obj.IsSelected = true;
            ActiveObject = obj;
        }

        public void DeselectAll()
        {
            foreach (var obj in Objects)
                obj.IsSelected = false;
            ActiveObject = null;
        }

        public IEnumerable<SceneObject> GetVisibleObjects()
        {
            return Objects.Where(o => o.IsVisible);
        }

        public IEnumerable<SceneObject> GetRootObjects()
        {
            return Objects.Where(o => o.Parent == null);
        }

        /// <summary>
        /// Set the parent of a child object. Pass null to unparent.
        /// Returns false if the operation would create a cycle.
        /// </summary>
        public bool SetParent(SceneObject child, SceneObject newParent)
        {
            if (child == newParent)
                return false;

            // Check for cycles: walk up from newParent to root, if we hit child it's a cycle
            if (newParent != null)
            {
                var current = newParent;
                while (current != null)
                {
                    if (current == child)
                        return false;
                    current = current.Parent;
                }
            }

            // Remove from old parent
            if (child.Parent != null)
                child.Parent.Children.Remove(child);

            child.Parent = newParent;

            if (newParent != null)
                newParent.Children.Add(child);

            return true;
        }

        public void Unparent(SceneObject child)
        {
            if (child.Parent == null)
                return;

            child.Parent.Children.Remove(child);
            child.Parent = null;
        }

        /// <summary>
        /// Move an object to a new index among its siblings.
        /// For root objects, reorders within the Objects list.
        /// For children, reorders within parent's Children list.
        /// </summary>
        public void MoveInHierarchy(SceneObject obj, int newIndex)
        {
            if (obj.Parent != null)
            {
                var siblings = obj.Parent.Children;
                siblings.Remove(obj);
                newIndex = System.Math.Clamp(newIndex, 0, siblings.Count);
                siblings.Insert(newIndex, obj);
            }
            else
            {
                Objects.Remove(obj);
                newIndex = System.Math.Clamp(newIndex, 0, Objects.Count);
                Objects.Insert(newIndex, obj);
            }
        }
    }
}
