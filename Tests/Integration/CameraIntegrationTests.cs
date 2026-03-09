using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Integration;

[Collection("GraphicsTest")]
public class CameraIntegrationTests : IntegrationTestBase
{
    public CameraIntegrationTests(GraphicsTestFixture fixture) : base(fixture) { }

    [Fact]
    public void CameraReset_SetsDefaultValues()
    {
        AssertSuccess(Execute("camera_reset"));

        Assert.Equal(10f, State.Camera.Distance, 1);
        Assert.False(State.Camera.IsOrthographic);
    }

    [Fact]
    public void CameraOrbit_ChangesYawAndPitch()
    {
        AssertSuccess(Execute("camera_reset"));
        float yawBefore = State.Camera.Yaw;
        float pitchBefore = State.Camera.Pitch;

        AssertSuccess(ExecuteWithNumbers("camera_orbit", ("yaw", 30f), ("pitch", 15f)));

        Assert.NotEqual(yawBefore, State.Camera.Yaw);
        Assert.NotEqual(pitchBefore, State.Camera.Pitch);
    }

    [Fact]
    public void CameraZoom_ChangesDistance()
    {
        AssertSuccess(Execute("camera_reset"));
        float distBefore = State.Camera.Distance;

        AssertSuccess(ExecuteWithNumbers("camera_zoom", ("delta", 3f)));

        Assert.NotEqual(distBefore, State.Camera.Distance);
    }

    [Fact]
    public void CameraFront_SetsCorrectAngle()
    {
        AssertSuccess(Execute("camera_front"));

        // Front view: looking along Z axis
        // Yaw should be 0 (or close), pitch should be 0
        Assert.Equal(0f, Microsoft.Xna.Framework.MathHelper.ToDegrees(State.Camera.Yaw), 1);
        Assert.Equal(0f, Microsoft.Xna.Framework.MathHelper.ToDegrees(State.Camera.Pitch), 1);
    }

    [Fact]
    public void CameraRight_SetsCorrectAngle()
    {
        AssertSuccess(Execute("camera_right"));

        // Right view: 90 degrees yaw
        Assert.Equal(90f, Microsoft.Xna.Framework.MathHelper.ToDegrees(State.Camera.Yaw), 1);
        Assert.Equal(0f, Microsoft.Xna.Framework.MathHelper.ToDegrees(State.Camera.Pitch), 1);
    }

    [Fact]
    public void CameraTop_SetsCorrectAngle()
    {
        AssertSuccess(Execute("camera_top"));

        // Top view: ~90 degrees pitch (allow floating point tolerance)
        Assert.InRange(Math.Abs(Microsoft.Xna.Framework.MathHelper.ToDegrees(State.Camera.Pitch)), 88f, 91f);
    }

    [Fact]
    public void CameraOrtho_TogglesProjection()
    {
        bool before = State.Camera.IsOrthographic;
        AssertSuccess(Execute("camera_ortho"));
        Assert.NotEqual(before, State.Camera.IsOrthographic);
    }

    [Fact]
    public void CameraStatus_ReflectsChanges()
    {
        AssertSuccess(Execute("camera_reset"));
        AssertSuccess(ExecuteWithNumbers("camera_zoom", ("delta", 5f)));

        using var status = GetFullStatus();
        var camera = status.RootElement.GetProperty("camera");
        Assert.NotEqual(10.0, camera.GetProperty("distance").GetDouble(), 0.5);
    }
}
