using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;

namespace TinyMesh.Tests.Core;

public class PivotTests
{
    private static SceneObject CreateTestObject()
    {
        return new SceneObject("test", new HalfEdgeMesh());
    }

    [Fact]
    public void PivotOffset_DefaultIsZero()
    {
        var obj = CreateTestObject();

        Assert.Equal(Vector3.Zero, obj.PivotOffset);
    }

    [Fact]
    public void UpdateTransform_WithPivot_TranslatesVertices()
    {
        var obj = CreateTestObject();
        obj.PivotOffset = new Vector3(1, 0, 0);
        obj.Position = Vector3.Zero;
        obj.UpdateTransformFromComponents();

        // A point sitting at the pivot (1,0,0) should map to the object's Position (origin)
        var point = new Vector3(1, 0, 0);
        var transformed = Vector3.Transform(point, obj.Transform);

        Assert.True(Math.Abs(transformed.X) < 0.001f,
            $"Expected X≈0 but got {transformed.X}");
        Assert.True(Math.Abs(transformed.Y) < 0.001f,
            $"Expected Y≈0 but got {transformed.Y}");
        Assert.True(Math.Abs(transformed.Z) < 0.001f,
            $"Expected Z≈0 but got {transformed.Z}");
    }

    [Fact]
    public void UpdateTransform_NoPivot_MatchesOriginalBehavior()
    {
        var obj = CreateTestObject();
        obj.PivotOffset = Vector3.Zero;
        obj.Position = new Vector3(3, 4, 5);
        obj.Rotation = new Vector3(15, 30, 45);
        obj.Scale = new Vector3(2, 2, 2);
        obj.UpdateTransformFromComponents();

        // Manually compute the expected transform without pivot (pivot=Zero means
        // translate(-Zero) is identity, so it collapses to Scale * Rot * Translate)
        var rot = obj.Rotation;
        var expected = Matrix.CreateScale(obj.Scale)
                     * Matrix.CreateRotationX(MathHelper.ToRadians(rot.X))
                     * Matrix.CreateRotationY(MathHelper.ToRadians(rot.Y))
                     * Matrix.CreateRotationZ(MathHelper.ToRadians(rot.Z))
                     * Matrix.CreateTranslation(obj.Position);

        // Compare each element of the 4×4 matrix
        for (int i = 0; i < 16; i++)
        {
            float actual = IndexMatrix(obj.Transform, i);
            float expect = IndexMatrix(expected, i);
            Assert.True(Math.Abs(actual - expect) < 0.0001f,
                $"Matrix element [{i}] differs: expected {expect}, got {actual}");
        }
    }

    [Fact]
    public void UpdateTransform_PivotWithRotation()
    {
        var obj = CreateTestObject();
        obj.PivotOffset = new Vector3(1, 0, 0);
        obj.Position = new Vector3(5, 0, 0);
        obj.Rotation = new Vector3(0, 90, 0);
        obj.Scale = Vector3.One;
        obj.UpdateTransformFromComponents();

        // A point at the pivot (1,0,0) should end up at Position (5,0,0)
        // because the pivot translation centers it, rotation rotates around origin,
        // and then position translation places it.
        var pivotPoint = new Vector3(1, 0, 0);
        var transformed = Vector3.Transform(pivotPoint, obj.Transform);

        Assert.True(Math.Abs(transformed.X - 5f) < 0.01f,
            $"Expected X≈5 but got {transformed.X}");
        Assert.True(Math.Abs(transformed.Y) < 0.01f,
            $"Expected Y≈0 but got {transformed.Y}");
        Assert.True(Math.Abs(transformed.Z) < 0.01f,
            $"Expected Z≈0 but got {transformed.Z}");
    }

    [Fact]
    public void PivotOffset_CanBeSetAndRetrieved()
    {
        var obj = CreateTestObject();
        var pivotValue = new Vector3(1.5f, -2.3f, 4.7f);

        obj.PivotOffset = pivotValue;

        Assert.Equal(pivotValue, obj.PivotOffset);
    }

    /// <summary>
    /// Helper to index into a Matrix by flat index (0-15), row-major order.
    /// </summary>
    private static float IndexMatrix(Matrix m, int index)
    {
        return index switch
        {
            0 => m.M11, 1 => m.M12, 2 => m.M13, 3 => m.M14,
            4 => m.M21, 5 => m.M22, 6 => m.M23, 7 => m.M24,
            8 => m.M31, 9 => m.M32, 10 => m.M33, 11 => m.M34,
            12 => m.M41, 13 => m.M42, 14 => m.M43, 15 => m.M44,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}
