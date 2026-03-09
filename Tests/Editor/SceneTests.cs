using System.Linq;
using Xunit;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.Tests.Editor
{
    public class SceneTests
    {
        private HalfEdgeMesh CreateTestMesh()
        {
            return new HalfEdgeMesh();
        }

        #region SceneObject Tests

        [Fact]
        public void SceneObject_Constructor_SetsNameAndMesh()
        {
            // Arrange
            var mesh = CreateTestMesh();
            var name = "TestObject";

            // Act
            var sceneObject = new SceneObject(name, mesh);

            // Assert
            Assert.Equal(name, sceneObject.Name);
            Assert.Equal(mesh, sceneObject.Mesh);
        }

        [Fact]
        public void SceneObject_Constructor_SetsDefaultValues()
        {
            // Arrange
            var mesh = CreateTestMesh();

            // Act
            var sceneObject = new SceneObject("TestObject", mesh);

            // Assert
            Assert.False(sceneObject.IsSelected);
            Assert.True(sceneObject.IsVisible);
            Assert.Equal(Vector3.Zero, sceneObject.Position);
            Assert.Equal(Vector3.Zero, sceneObject.Rotation);
            Assert.Equal(Vector3.One, sceneObject.Scale);
            Assert.Equal(Matrix.Identity, sceneObject.Transform);
        }

        [Fact]
        public void SceneObject_UpdateTransformFromComponents_WithPositionOnly()
        {
            // Arrange
            var mesh = CreateTestMesh();
            var sceneObject = new SceneObject("TestObject", mesh);
            var position = new Vector3(1f, 2f, 3f);
            sceneObject.Position = position;

            // Act
            sceneObject.UpdateTransformFromComponents();

            // Assert
            var expected = Matrix.CreateScale(Vector3.One) * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.CreateTranslation(position);
            Assert.Equal(expected, sceneObject.Transform);
        }

        [Fact]
        public void SceneObject_UpdateTransformFromComponents_WithScaleOnly()
        {
            // Arrange
            var mesh = CreateTestMesh();
            var sceneObject = new SceneObject("TestObject", mesh);
            var scale = new Vector3(2f, 3f, 4f);
            sceneObject.Scale = scale;

            // Act
            sceneObject.UpdateTransformFromComponents();

            // Assert
            var expected = Matrix.CreateScale(scale) * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.CreateTranslation(Vector3.Zero);
            Assert.Equal(expected, sceneObject.Transform);
        }

        [Fact]
        public void SceneObject_UpdateTransformFromComponents_WithPositionAndScale()
        {
            // Arrange
            var mesh = CreateTestMesh();
            var sceneObject = new SceneObject("TestObject", mesh);
            var position = new Vector3(1f, 2f, 3f);
            var scale = new Vector3(2f, 3f, 4f);
            sceneObject.Position = position;
            sceneObject.Scale = scale;

            // Act
            sceneObject.UpdateTransformFromComponents();

            // Assert
            var expected = Matrix.CreateScale(scale) * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.Identity * 
                          Matrix.CreateTranslation(position);
            Assert.Equal(expected, sceneObject.Transform);
        }

        #endregion

        #region Scene Tests

        [Fact]
        public void Scene_StartsEmpty()
        {
            // Act
            var scene = new Scene();

            // Assert
            Assert.Equal(0, scene.ObjectCount);
            Assert.Empty(scene.Objects);
            Assert.Null(scene.ActiveObject);
        }

        [Fact]
        public void Scene_AddObject_IncreasesCountAndReturnsObject()
        {
            // Arrange
            var scene = new Scene();
            var mesh = CreateTestMesh();
            var objectName = "TestObject";

            // Act
            var addedObject = scene.AddObject(objectName, mesh);

            // Assert
            Assert.Equal(1, scene.ObjectCount);
            Assert.NotNull(addedObject);
            Assert.Equal(objectName, addedObject.Name);
            Assert.Equal(mesh, addedObject.Mesh);
        }

        [Fact]
        public void Scene_AddObject_MultipleObjects()
        {
            // Arrange
            var scene = new Scene();
            var mesh1 = CreateTestMesh();
            var mesh2 = CreateTestMesh();
            var mesh3 = CreateTestMesh();

            // Act
            var obj1 = scene.AddObject("Object1", mesh1);
            var obj2 = scene.AddObject("Object2", mesh2);
            var obj3 = scene.AddObject("Object3", mesh3);

            // Assert
            Assert.Equal(3, scene.ObjectCount);
            Assert.Contains(obj1, scene.Objects);
            Assert.Contains(obj2, scene.Objects);
            Assert.Contains(obj3, scene.Objects);
        }

        [Fact]
        public void Scene_RemoveObject_DecreasesCount()
        {
            // Arrange
            var scene = new Scene();
            var mesh = CreateTestMesh();
            var addedObject = scene.AddObject("TestObject", mesh);

            // Act
            scene.RemoveObject(addedObject);

            // Assert
            Assert.Equal(0, scene.ObjectCount);
            Assert.DoesNotContain(addedObject, scene.Objects);
        }

        [Fact]
        public void Scene_RemoveObject_ClearsActiveObjectIfRemoved()
        {
            // Arrange
            var scene = new Scene();
            var mesh = CreateTestMesh();
            var obj = scene.AddObject("TestObject", mesh);
            scene.SelectObject(obj);

            // Act
            scene.RemoveObject(obj);

            // Assert
            Assert.Null(scene.ActiveObject);
        }

        [Fact]
        public void Scene_RemoveObject_DoesNotClearActiveObjectIfDifferentRemoved()
        {
            // Arrange
            var scene = new Scene();
            var mesh1 = CreateTestMesh();
            var mesh2 = CreateTestMesh();
            var obj1 = scene.AddObject("Object1", mesh1);
            var obj2 = scene.AddObject("Object2", mesh2);
            scene.SelectObject(obj1);

            // Act
            scene.RemoveObject(obj2);

            // Assert
            Assert.Equal(obj1, scene.ActiveObject);
            Assert.True(obj1.IsSelected);
        }

        [Fact]
        public void Scene_SelectObject_SetsIsSelectedAndActiveObject()
        {
            // Arrange
            var scene = new Scene();
            var mesh = CreateTestMesh();
            var obj = scene.AddObject("TestObject", mesh);

            // Act
            scene.SelectObject(obj);

            // Assert
            Assert.True(obj.IsSelected);
            Assert.Equal(obj, scene.ActiveObject);
        }

        [Fact]
        public void Scene_SelectObject_DeselectsPreviewusSelection()
        {
            // Arrange
            var scene = new Scene();
            var mesh1 = CreateTestMesh();
            var mesh2 = CreateTestMesh();
            var obj1 = scene.AddObject("Object1", mesh1);
            var obj2 = scene.AddObject("Object2", mesh2);
            scene.SelectObject(obj1);

            // Act
            scene.SelectObject(obj2);

            // Assert
            Assert.False(obj1.IsSelected);
            Assert.True(obj2.IsSelected);
            Assert.Equal(obj2, scene.ActiveObject);
        }

        [Fact]
        public void Scene_DeselectAll_ClearsAllSelectionsAndActiveObject()
        {
            // Arrange
            var scene = new Scene();
            var mesh1 = CreateTestMesh();
            var mesh2 = CreateTestMesh();
            var obj1 = scene.AddObject("Object1", mesh1);
            var obj2 = scene.AddObject("Object2", mesh2);
            scene.SelectObject(obj1);
            scene.SelectObject(obj2);

            // Act
            scene.DeselectAll();

            // Assert
            Assert.False(obj1.IsSelected);
            Assert.False(obj2.IsSelected);
            Assert.Null(scene.ActiveObject);
        }

        [Fact]
        public void Scene_GetVisibleObjects_FiltersCorrectly()
        {
            // Arrange
            var scene = new Scene();
            var mesh1 = CreateTestMesh();
            var mesh2 = CreateTestMesh();
            var mesh3 = CreateTestMesh();
            var obj1 = scene.AddObject("Object1", mesh1);
            var obj2 = scene.AddObject("Object2", mesh2);
            var obj3 = scene.AddObject("Object3", mesh3);

            obj1.IsVisible = true;
            obj2.IsVisible = false;
            obj3.IsVisible = true;

            // Act
            var visibleObjects = scene.GetVisibleObjects();

            // Assert
            Assert.Equal(2, visibleObjects.Count());
            Assert.Contains(obj1, visibleObjects);
            Assert.DoesNotContain(obj2, visibleObjects);
            Assert.Contains(obj3, visibleObjects);
        }

        #endregion

        #region Hierarchy Tests

        [Fact]
        public void SceneObject_HasNoParentByDefault()
        {
            var obj = new SceneObject("Test", CreateTestMesh());
            Assert.Null(obj.Parent);
            Assert.Empty(obj.Children);
        }

        [Fact]
        public void Scene_SetParent_EstablishesRelationship()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());

            scene.SetParent(child, parent);

            Assert.Equal(parent, child.Parent);
            Assert.Contains(child, parent.Children);
        }

        [Fact]
        public void Scene_SetParent_NullUnparents()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());
            scene.SetParent(child, parent);

            scene.SetParent(child, null);

            Assert.Null(child.Parent);
            Assert.DoesNotContain(child, parent.Children);
        }

        [Fact]
        public void Scene_SetParent_RemovesFromOldParent()
        {
            var scene = new Scene();
            var oldParent = scene.AddObject("OldParent", CreateTestMesh());
            var newParent = scene.AddObject("NewParent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());
            scene.SetParent(child, oldParent);

            scene.SetParent(child, newParent);

            Assert.Equal(newParent, child.Parent);
            Assert.DoesNotContain(child, oldParent.Children);
            Assert.Contains(child, newParent.Children);
        }

        [Fact]
        public void Scene_SetParent_DetectsCycle_SelfParent()
        {
            var scene = new Scene();
            var obj = scene.AddObject("Obj", CreateTestMesh());

            Assert.False(scene.SetParent(obj, obj));
            Assert.Null(obj.Parent);
        }

        [Fact]
        public void Scene_SetParent_DetectsCycle_Indirect()
        {
            var scene = new Scene();
            var a = scene.AddObject("A", CreateTestMesh());
            var b = scene.AddObject("B", CreateTestMesh());
            var c = scene.AddObject("C", CreateTestMesh());
            scene.SetParent(b, a);
            scene.SetParent(c, b);

            // Trying to parent A under C would create A→B→C→A cycle
            Assert.False(scene.SetParent(a, c));
            Assert.Null(a.Parent);
        }

        [Fact]
        public void Scene_Unparent_DetachesChild()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());
            scene.SetParent(child, parent);

            scene.Unparent(child);

            Assert.Null(child.Parent);
            Assert.DoesNotContain(child, parent.Children);
        }

        [Fact]
        public void Scene_RootObjects_ReturnsOnlyRoots()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());
            var standalone = scene.AddObject("Standalone", CreateTestMesh());
            scene.SetParent(child, parent);

            var roots = scene.GetRootObjects().ToList();

            Assert.Equal(2, roots.Count);
            Assert.Contains(parent, roots);
            Assert.Contains(standalone, roots);
            Assert.DoesNotContain(child, roots);
        }

        [Fact]
        public void Scene_RemoveObject_ReparentsChildrenToRoot()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var child = scene.AddObject("Child", CreateTestMesh());
            scene.SetParent(child, parent);

            scene.RemoveObject(parent);

            Assert.Null(child.Parent);
            Assert.Contains(child, scene.Objects);
        }

        [Fact]
        public void SceneObject_WorldTransform_EqualsLocalWhenNoParent()
        {
            var obj = new SceneObject("Test", CreateTestMesh());
            obj.Position = new Vector3(1, 2, 3);
            obj.UpdateTransformFromComponents();

            Assert.Equal(obj.Transform, obj.WorldTransform);
        }

        [Fact]
        public void SceneObject_WorldTransform_IncludesParentTransform()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            parent.Position = new Vector3(10, 0, 0);
            parent.UpdateTransformFromComponents();

            var child = scene.AddObject("Child", CreateTestMesh());
            child.Position = new Vector3(0, 5, 0);
            child.UpdateTransformFromComponents();
            scene.SetParent(child, parent);

            var worldTransform = child.WorldTransform;
            var worldPos = worldTransform.Translation;

            // Child at (0,5,0) local + parent at (10,0,0) = world (10,5,0)
            Assert.Equal(10f, worldPos.X, 4);
            Assert.Equal(5f, worldPos.Y, 4);
            Assert.Equal(0f, worldPos.Z, 4);
        }

        [Fact]
        public void SceneObject_WorldTransform_ThreeLevelHierarchy()
        {
            var scene = new Scene();
            var grandparent = scene.AddObject("GP", CreateTestMesh());
            grandparent.Position = new Vector3(1, 0, 0);
            grandparent.UpdateTransformFromComponents();

            var parent = scene.AddObject("P", CreateTestMesh());
            parent.Position = new Vector3(0, 2, 0);
            parent.UpdateTransformFromComponents();

            var child = scene.AddObject("C", CreateTestMesh());
            child.Position = new Vector3(0, 0, 3);
            child.UpdateTransformFromComponents();

            scene.SetParent(parent, grandparent);
            scene.SetParent(child, parent);

            var worldPos = child.WorldTransform.Translation;
            Assert.Equal(1f, worldPos.X, 4);
            Assert.Equal(2f, worldPos.Y, 4);
            Assert.Equal(3f, worldPos.Z, 4);
        }

        [Fact]
        public void Scene_MoveInHierarchy_ReordersSiblings()
        {
            var scene = new Scene();
            var parent = scene.AddObject("Parent", CreateTestMesh());
            var c1 = scene.AddObject("C1", CreateTestMesh());
            var c2 = scene.AddObject("C2", CreateTestMesh());
            var c3 = scene.AddObject("C3", CreateTestMesh());
            scene.SetParent(c1, parent);
            scene.SetParent(c2, parent);
            scene.SetParent(c3, parent);

            // Move c3 to index 0
            scene.MoveInHierarchy(c3, 0);

            Assert.Equal(c3, parent.Children[0]);
            Assert.Equal(c1, parent.Children[1]);
            Assert.Equal(c2, parent.Children[2]);
        }

        [Fact]
        public void Scene_MoveInHierarchy_RootObjects()
        {
            var scene = new Scene();
            var obj1 = scene.AddObject("Obj1", CreateTestMesh());
            var obj2 = scene.AddObject("Obj2", CreateTestMesh());
            var obj3 = scene.AddObject("Obj3", CreateTestMesh());

            // Move obj3 to index 0 in the root objects list
            scene.MoveInHierarchy(obj3, 0);

            Assert.Equal(obj3, scene.Objects[0]);
            Assert.Equal(obj1, scene.Objects[1]);
            Assert.Equal(obj2, scene.Objects[2]);
        }

        #endregion
    }
}
