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
    }
}
