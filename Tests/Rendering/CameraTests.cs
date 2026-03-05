using System;
using Microsoft.Xna.Framework;
using TinyMesh.Rendering;
using Xunit;

namespace TinyMesh.Tests.Rendering;

public class CameraTests
{
    private const float Tolerance = 0.0001f;
    private const float AspectRatio = 16f / 9f;

    #region Constructor Tests

    [Fact]
    public void Constructor_SetsDefaultProperties()
    {
        // Arrange & Act
        var camera = new Camera(AspectRatio);

        // Assert
        Assert.Equal(Vector3.Zero, camera.Target);
        Assert.Equal(10f, camera.Distance);
        Assert.Equal(MathHelper.PiOver4, camera.Yaw);
        Assert.Equal(MathHelper.PiOver4 * 0.5f, camera.Pitch);
        Assert.Equal(MathHelper.PiOver4, camera.FieldOfView);
        Assert.Equal(0.1f, camera.NearPlane);
        Assert.Equal(1000f, camera.FarPlane);
        Assert.Equal(AspectRatio, camera.AspectRatio);
        Assert.False(camera.IsOrthographic);
    }

    [Fact]
    public void Constructor_CallsUpdateMatrices()
    {
        // Arrange & Act
        var camera = new Camera(AspectRatio);

        // Assert - Check that matrices are not identity after construction
        Assert.NotEqual(Matrix.Identity, camera.View);
        Assert.NotEqual(Matrix.Identity, camera.Projection);
    }

    #endregion

    #region Position and Spherical Coordinates Tests

    [Fact]
    public void Position_ComputedFromSphericalCoordinatesAfterConstruction()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float distance = camera.Distance;
        float yaw = camera.Yaw;
        float pitch = camera.Pitch;

        // Act
        Vector3 position = camera.Position;

        // Assert
        float cosPitch = MathF.Cos(pitch);
        float expectedX = distance * cosPitch * MathF.Cos(yaw);
        float expectedY = distance * MathF.Sin(pitch);
        float expectedZ = distance * cosPitch * MathF.Sin(yaw);
        
        Assert.True(Math.Abs(position.X - expectedX) < Tolerance, $"X: {position.X} != {expectedX}");
        Assert.True(Math.Abs(position.Y - expectedY) < Tolerance, $"Y: {position.Y} != {expectedY}");
        Assert.True(Math.Abs(position.Z - expectedZ) < Tolerance, $"Z: {position.Z} != {expectedZ}");
    }

    [Fact]
    public void Position_OffsetFromTarget()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        var target = new Vector3(5, 10, 3);
        
        // Act
        camera.Target = target;
        camera.UpdateMatrices();
        Vector3 position = camera.Position;

        // Assert
        Assert.NotEqual(target, position);
        float distance = Vector3.Distance(position, target);
        Assert.True(Math.Abs(distance - camera.Distance) < Tolerance);
    }

    #endregion

    #region Orbit Tests

    [Fact]
    public void Orbit_PositiveYawRotatesCounterclockwise()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialYaw = camera.Yaw;
        float deltaYaw = MathHelper.PiOver4;

        // Act
        camera.Orbit(deltaYaw, 0);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - (initialYaw + deltaYaw)) < Tolerance);
    }

    [Fact]
    public void Orbit_NegativeYawRotatesClockwise()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialYaw = camera.Yaw;
        float deltaYaw = -MathHelper.PiOver4;

        // Act
        camera.Orbit(deltaYaw, 0);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - (initialYaw + deltaYaw)) < Tolerance);
    }

    [Fact]
    public void Orbit_PositivePitchRotatesUpward()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialPitch = camera.Pitch;
        float deltaPitch = 0.5f;

        // Act
        camera.Orbit(0, deltaPitch);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - (initialPitch + deltaPitch)) < Tolerance);
    }

    [Fact]
    public void Orbit_NegativePitchRotatesDownward()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialPitch = camera.Pitch;
        float deltaPitch = -0.5f;

        // Act
        camera.Orbit(0, deltaPitch);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - (initialPitch + deltaPitch)) < Tolerance);
    }

    [Fact]
    public void Orbit_PitchClampedAtMaxPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float maxPitch = MathHelper.PiOver2 - 0.0175f;
        
        // Set pitch to near max
        camera.Pitch = maxPitch - 0.1f;
        camera.UpdateMatrices();

        // Act - Try to orbit beyond max pitch
        camera.Orbit(0, 1.0f);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - maxPitch) < Tolerance);
    }

    [Fact]
    public void Orbit_PitchClampedAtMinPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float minPitch = -MathHelper.PiOver2 + 0.0175f;
        
        // Set pitch to near min
        camera.Pitch = minPitch + 0.1f;
        camera.UpdateMatrices();

        // Act - Try to orbit beyond min pitch
        camera.Orbit(0, -1.0f);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - minPitch) < Tolerance);
    }

    [Fact]
    public void Orbit_UpdatesMatrices()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.Orbit(0.1f, 0.1f);

        // Assert
        Assert.NotEqual(initialView, camera.View);
    }

    #endregion

    #region Pan Tests

    [Fact]
    public void Pan_MovesTargetAlongCameraRightVector()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 initialTarget = camera.Target;
        float panX = 1f;

        // Act
        camera.Pan(panX, 0);

        // Assert
        Vector3 newTarget = camera.Target;
        Assert.NotEqual(initialTarget, newTarget);
        // X should be non-zero (roughly moved along camera right)
        Assert.True(Math.Abs(newTarget.X - initialTarget.X) > Tolerance || 
                    Math.Abs(newTarget.Z - initialTarget.Z) > Tolerance);
    }

    [Fact]
    public void Pan_MovesTargetAlongCameraUpVector()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 initialTarget = camera.Target;
        float panY = 1f;

        // Act
        camera.Pan(0, panY);

        // Assert
        Vector3 newTarget = camera.Target;
        Assert.NotEqual(initialTarget, newTarget);
        // Y should change (moved up)
        Assert.True(Math.Abs(newTarget.Y - initialTarget.Y) > Tolerance);
    }

    [Fact]
    public void Pan_NegativePanMovesOppositeDirection()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 initialTarget = camera.Target;

        // Act
        camera.Pan(1f, 1f);
        Vector3 panPositiveTarget = camera.Target;

        // Reset
        camera.Target = initialTarget;
        camera.UpdateMatrices();

        // Pan negative
        camera.Pan(-1f, -1f);
        Vector3 panNegativeTarget = camera.Target;

        // Assert
        Assert.NotEqual(panPositiveTarget, panNegativeTarget);
    }

    [Fact]
    public void Pan_DoesNotChangeDistance()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialDistance = camera.Distance;

        // Act
        camera.Pan(5f, 5f);

        // Assert
        Assert.True(Math.Abs(camera.Distance - initialDistance) < Tolerance);
    }

    [Fact]
    public void Pan_DoesNotChangeYaw()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialYaw = camera.Yaw;

        // Act
        camera.Pan(5f, 5f);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - initialYaw) < Tolerance);
    }

    [Fact]
    public void Pan_DoesNotChangePitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialPitch = camera.Pitch;

        // Act
        camera.Pan(5f, 5f);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - initialPitch) < Tolerance);
    }

    [Fact]
    public void Pan_UpdatesMatrices()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.Pan(1f, 1f);

        // Assert
        Assert.NotEqual(initialView, camera.View);
    }

    #endregion

    #region Zoom Tests

    [Fact]
    public void Zoom_PositiveDeltaDecreasesDistance()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialDistance = camera.Distance;
        float delta = 2f;

        // Act
        camera.Zoom(delta);

        // Assert
        Assert.True(camera.Distance < initialDistance);
        Assert.True(Math.Abs(camera.Distance - (initialDistance - delta)) < Tolerance);
    }

    [Fact]
    public void Zoom_NegativeDeltaIncreasesDistance()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialDistance = camera.Distance;
        float delta = -2f;

        // Act
        camera.Zoom(delta);

        // Assert
        Assert.True(camera.Distance > initialDistance);
        Assert.True(Math.Abs(camera.Distance - (initialDistance - delta)) < Tolerance);
    }

    [Fact]
    public void Zoom_ClampedAtMinDistance()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float minDistance = 0.5f;

        // Act - Zoom with a large delta
        camera.Zoom(100f);

        // Assert
        Assert.True(Math.Abs(camera.Distance - minDistance) < Tolerance);
    }

    [Fact]
    public void Zoom_CanZoomToMinDistanceButNotBeyond()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float minDistance = 0.5f;
        camera.Distance = minDistance + 0.1f;
        camera.UpdateMatrices();

        // Act - Try to zoom beyond minimum
        camera.Zoom(1f);

        // Assert
        Assert.True(Math.Abs(camera.Distance - minDistance) < Tolerance);
        Assert.True(camera.Distance >= minDistance);
    }

    [Fact]
    public void Zoom_UpdatesMatrices()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.Zoom(1f);

        // Assert
        Assert.NotEqual(initialView, camera.View);
    }

    [Fact]
    public void Zoom_DoesNotChangeTarget()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 initialTarget = camera.Target;

        // Act
        camera.Zoom(2f);

        // Assert
        Assert.Equal(initialTarget, camera.Target);
    }

    [Fact]
    public void Zoom_DoesNotChangeYaw()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialYaw = camera.Yaw;

        // Act
        camera.Zoom(2f);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - initialYaw) < Tolerance);
    }

    [Fact]
    public void Zoom_DoesNotChangePitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialPitch = camera.Pitch;

        // Act
        camera.Zoom(2f);

        // Assert
        Assert.True(Math.Abs(camera.Pitch - initialPitch) < Tolerance);
    }

    #endregion

    #region SetAxisView Tests

    [Fact]
    public void SetAxisView_Front_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.SetAxisView(AxisView.Front);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - 0f) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - 0f) < Tolerance);
    }

    [Fact]
    public void SetAxisView_Back_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.SetAxisView(AxisView.Back);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - MathHelper.Pi) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - 0f) < Tolerance);
    }

    [Fact]
    public void SetAxisView_Left_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.SetAxisView(AxisView.Left);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - (-MathHelper.PiOver2)) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - 0f) < Tolerance);
    }

    [Fact]
    public void SetAxisView_Right_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.SetAxisView(AxisView.Right);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - MathHelper.PiOver2) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - 0f) < Tolerance);
    }

    [Fact]
    public void SetAxisView_Top_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float maxPitch = MathHelper.PiOver2 - 0.0175f;

        // Act
        camera.SetAxisView(AxisView.Top);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - 0f) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - maxPitch) < Tolerance);
    }

    [Fact]
    public void SetAxisView_Bottom_SetsYawAndPitch()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float minPitch = -MathHelper.PiOver2 + 0.0175f;

        // Act
        camera.SetAxisView(AxisView.Bottom);

        // Assert
        Assert.True(Math.Abs(camera.Yaw - 0f) < Tolerance);
        Assert.True(Math.Abs(camera.Pitch - minPitch) < Tolerance);
    }

    [Fact]
    public void SetAxisView_UpdatesMatrices()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.SetAxisView(AxisView.Top);

        // Assert
        Assert.NotEqual(initialView, camera.View);
    }

    [Theory]
    [InlineData(AxisView.Front)]
    [InlineData(AxisView.Back)]
    [InlineData(AxisView.Left)]
    [InlineData(AxisView.Right)]
    [InlineData(AxisView.Top)]
    [InlineData(AxisView.Bottom)]
    public void SetAxisView_AllViews_DoNotChangeDistance(AxisView view)
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialDistance = camera.Distance;

        // Act
        camera.SetAxisView(view);

        // Assert
        Assert.True(Math.Abs(camera.Distance - initialDistance) < Tolerance);
    }

    #endregion

    #region ToggleOrthographic Tests

    [Fact]
    public void ToggleOrthographic_FlipsIsOrthographicFlag()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        bool initialState = camera.IsOrthographic;

        // Act
        camera.ToggleOrthographic();

        // Assert
        Assert.NotEqual(initialState, camera.IsOrthographic);
        Assert.True(camera.IsOrthographic);
    }

    [Fact]
    public void ToggleOrthographic_TwiceReturnsToOriginalState()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        bool initialState = camera.IsOrthographic;

        // Act
        camera.ToggleOrthographic();
        camera.ToggleOrthographic();

        // Assert
        Assert.Equal(initialState, camera.IsOrthographic);
    }

    [Fact]
    public void ToggleOrthographic_ToOrthographicChangesProjection()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix perspectiveProjection = camera.Projection;

        // Act
        camera.ToggleOrthographic();
        Matrix orthographicProjection = camera.Projection;

        // Assert
        Assert.NotEqual(perspectiveProjection, orthographicProjection);
    }

    [Fact]
    public void ToggleOrthographic_BackToPerspectiveRestoresProjection()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialProjection = camera.Projection;

        // Act
        camera.ToggleOrthographic();
        camera.ToggleOrthographic();
        Matrix finalProjection = camera.Projection;

        // Assert
        Assert.Equal(initialProjection, finalProjection);
    }

    #endregion

    #region Orthographic Projection Tests

    [Fact]
    public void Orthographic_ProjectionUsesDistanceAsHeight()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float distance = camera.Distance;
        float height = distance;
        float width = height * AspectRatio;

        // Act
        camera.ToggleOrthographic();
        Matrix orthographicProjection = camera.Projection;

        // Create expected matrix
        Matrix expectedProjection = Matrix.CreateOrthographic(width, height, camera.NearPlane, camera.FarPlane);

        // Assert
        Assert.Equal(expectedProjection, orthographicProjection);
    }

    [Fact]
    public void Orthographic_HeightChangesWithZoom()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        camera.ToggleOrthographic();
        Matrix initialProjection = camera.Projection;

        // Act
        camera.Zoom(2f);
        Matrix projectionAfterZoom = camera.Projection;

        // Assert
        Assert.NotEqual(initialProjection, projectionAfterZoom);
    }

    #endregion

    #region View Matrix Tests

    [Fact]
    public void ViewMatrix_LooksAtTarget()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 position = camera.Position;
        Vector3 target = camera.Target;

        // Act
        Matrix expectedView = Matrix.CreateLookAt(position, target, Vector3.Up);
        Matrix actualView = camera.View;

        // Assert
        Assert.Equal(expectedView, actualView);
    }

    [Fact]
    public void ViewMatrix_UpdatesWhenPositionChanges()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.Orbit(0.1f, 0.1f);
        Matrix updatedView = camera.View;

        // Assert
        Assert.NotEqual(initialView, updatedView);
    }

    [Fact]
    public void ViewMatrix_UpdatesWhenTargetChanges()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Matrix initialView = camera.View;

        // Act
        camera.Pan(5f, 5f);
        Matrix updatedView = camera.View;

        // Assert
        Assert.NotEqual(initialView, updatedView);
    }

    #endregion

    #region Combined Operations Tests

    [Fact]
    public void CombinedOperations_OrbitThenPan()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        Vector3 initialPosition = camera.Position;

        // Act
        camera.Orbit(0.2f, 0.1f);
        camera.Pan(1f, 1f);

        // Assert
        Assert.NotEqual(initialPosition, camera.Position);
        Assert.NotEqual(Vector3.Zero, camera.Target); // Target should have moved from panning
    }

    [Fact]
    public void CombinedOperations_ZoomThenOrbit()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float initialDistance = camera.Distance;

        // Act
        camera.Zoom(1f);
        float distanceAfterZoom = camera.Distance;
        camera.Orbit(0.2f, 0.1f);
        float finalDistance = camera.Distance;

        // Assert
        Assert.True(distanceAfterZoom < initialDistance);
        Assert.Equal(distanceAfterZoom, finalDistance); // Orbit shouldn't change distance
    }

    [Fact]
    public void CombinedOperations_SetViewThenZoom()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.SetAxisView(AxisView.Top);
        float distanceBeforeZoom = camera.Distance;
        camera.Zoom(2f);
        float distanceAfterZoom = camera.Distance;

        // Assert
        Assert.True(distanceAfterZoom < distanceBeforeZoom);
        Assert.True(Math.Abs(camera.Pitch - (MathHelper.PiOver2 - 0.0175f)) < Tolerance);
    }

    #endregion

    #region Edge Cases Tests

    [Fact]
    public void EdgeCase_ZeroAspectRatio()
    {
        // Arrange
        float zeroAspect = 0f;

        // Act
        var camera = new Camera(zeroAspect);

        // Assert
        Assert.Equal(0f, camera.AspectRatio);
    }

    [Fact]
    public void EdgeCase_VeryLargeAspectRatio()
    {
        // Arrange
        float largeAspect = 1000f;

        // Act
        var camera = new Camera(largeAspect);

        // Assert
        Assert.Equal(largeAspect, camera.AspectRatio);
    }

    [Fact]
    public void EdgeCase_LargeYawValues()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        camera.Orbit(MathHelper.Pi * 10, 0); // Multiple full rotations

        // Assert
        Assert.True(float.IsFinite(camera.Yaw));
        Assert.NotEqual(Vector3.Zero, camera.Position);
    }

    [Fact]
    public void EdgeCase_MultipleOrbitsClampsCorrectly()
    {
        // Arrange
        var camera = new Camera(AspectRatio);
        float maxPitch = MathHelper.PiOver2 - 0.0175f;

        // Act - Multiple orbit calls trying to exceed bounds
        for (int i = 0; i < 10; i++)
        {
            camera.Orbit(0, 0.5f);
        }

        // Assert
        Assert.True(camera.Pitch <= maxPitch + Tolerance);
    }

    [Fact]
    public void EdgeCase_RepeatZoomAtMinDistance()
    {
        // Arrange
        var camera = new Camera(AspectRatio);

        // Act
        for (int i = 0; i < 10; i++)
        {
            camera.Zoom(100f);
        }

        // Assert
        Assert.True(Math.Abs(camera.Distance - 0.5f) < Tolerance);
    }

    #endregion
}
