using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor
{
    public class SceneObject
    {
        public string Name { get; set; }
        public HalfEdgeMesh Mesh { get; set; }
        public Matrix Transform { get; set; }
        public bool IsSelected { get; set; }
        public bool IsVisible { get; set; } = true;

        public SceneObject(string name, HalfEdgeMesh mesh)
        {
            Name = name;
            Mesh = mesh;
            Transform = Matrix.Identity;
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
    }
}
