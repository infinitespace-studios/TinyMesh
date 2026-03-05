using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.Tests.Fixtures;
using TinyMesh.Tests.Input;
using TinyMesh.UI;
using TinyMesh.UI.Panels;

namespace TinyMesh.Tests;

/// <summary>
/// Tests for ViewportPanel: rendering state, viewport sizing, and camera input
/// (keyboard/mouse and gamepad). Each test that calls HandleCameraInput wraps
/// the call in a BeginFrame/EndFrame so the ImGui context is active (required
/// by DockLayout.IsMouseOverUI).
/// </summary>
[Collection("GraphicsTest")]
public class ViewportTests
{
    private readonly GraphicsTestFixture _graphicsFixture;

    public ViewportTests(GraphicsTestFixture graphicsFixture)
    {
        _graphicsFixture = graphicsFixture;
    }

    private Camera CreateCamera() => new Camera(800f / 600f);

    private ViewportPanel CreatePanel() => new ViewportPanel(_graphicsFixture.GraphicsDevice);

    /// <summary>Runs an action inside a disposable ImGui frame.</summary>
    private void WithImGuiFrame(Action action)
    {
        using var backend = new ImGuiBackend();
        backend.Initialize(_graphicsFixture.Game);
        backend.BeginFrame(new GameTime());
        action();
        backend.EndFrame();
    }

    // ── Viewport basics ────────────────────────────────────

    [Fact]
    public void GetViewport_ReturnsDimensionsMatchingGraphicsDevice()
    {
        var panel = CreatePanel();
        var viewport = panel.GetViewport();
        Assert.Equal(_graphicsFixture.GraphicsDevice.Viewport.Width, viewport.Width);
        Assert.Equal(_graphicsFixture.GraphicsDevice.Viewport.Height, viewport.Height);
    }

    [Fact]
    public void ViewportSize_MatchesGraphicsDevice()
    {
        var panel = CreatePanel();
        var vp = _graphicsFixture.GraphicsDevice.Viewport;
        Assert.Equal(vp.Width, panel.ViewportSize.X);
        Assert.Equal(vp.Height, panel.ViewportSize.Y);
    }

    [Fact]
    public void Begin_SetsDepthStencilAndBlendState()
    {
        var gd = _graphicsFixture.GraphicsDevice;
        var panel = CreatePanel();

        gd.DepthStencilState = DepthStencilState.None;
        gd.BlendState = BlendState.Additive;

        WithImGuiFrame(() =>
        {
            panel.Begin(gd);
            Assert.Equal(DepthStencilState.Default, gd.DepthStencilState);
            Assert.Equal(BlendState.Opaque, gd.BlendState);
        });
    }

    [Fact]
    public void Begin_ClearsToViewportBackground()
    {
        var gd = _graphicsFixture.GraphicsDevice;
        var panel = CreatePanel();
        gd.Clear(Color.CornflowerBlue);

        WithImGuiFrame(() =>
        {
            panel.Begin(gd);
            panel.End(gd);
        });

        int w = gd.PresentationParameters.BackBufferWidth;
        int h = gd.PresentationParameters.BackBufferHeight;
        Color[] data = new Color[w * h];
        gd.GetBackBufferData(data);
        Assert.NotEqual(Color.CornflowerBlue, data[(h / 2) * w + (w / 2)]);
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        var panel = CreatePanel();
        var ex = Record.Exception(() => panel.Dispose());
        Assert.Null(ex);
    }

    // ── Camera input: no input ─────────────────────────────

    [Fact]
    public void HandleCameraInput_NoInput_CameraUnchanged()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float yaw = camera.Yaw, pitch = camera.Pitch, dist = camera.Distance;
        var target = camera.Target;

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(yaw, camera.Yaw);
        Assert.Equal(pitch, camera.Pitch);
        Assert.Equal(dist, camera.Distance);
        Assert.Equal(target, camera.Target);
    }

    // ── Camera input: MMB orbit ────────────────────────────

    [Fact]
    public void HandleCameraInput_MMBDrag_OrbitsCamera()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialYaw = camera.Yaw;
        float initialPitch = camera.Pitch;

        input.SetMousePosition(100, 100).PressMouseButton(MouseButton.Middle);
        input.NextFrame();
        input.SetMousePosition(110, 95); // delta = (10, -5)

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.Yaw > initialYaw, "Yaw should increase with positive X delta");
        Assert.True(camera.Pitch > initialPitch, "Pitch should increase with negative Y delta");
    }

    [Fact]
    public void HandleCameraInput_MMBDrag_OrbitAmountMatchesSensitivity()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialYaw = camera.Yaw;

        input.SetMousePosition(100, 100).PressMouseButton(MouseButton.Middle);
        input.NextFrame();
        input.SetMousePosition(200, 100); // delta X = 100, delta Y = 0

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        float expectedYaw = initialYaw + 100 * 0.005f; // OrbitSensitivity = 0.005
        Assert.Equal(expectedYaw, camera.Yaw, 5);
    }

    // ── Camera input: Shift+MMB pan ────────────────────────

    [Fact]
    public void HandleCameraInput_ShiftMMBDrag_PansCamera()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        var initialTarget = camera.Target;

        input.SetMousePosition(100, 100)
             .PressMouseButton(MouseButton.Middle)
             .PressKey(Keys.LeftShift);
        input.NextFrame();
        input.SetMousePosition(110, 95);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.NotEqual(initialTarget, camera.Target);
    }

    [Fact]
    public void HandleCameraInput_RightShiftMMBDrag_AlsoPans()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        var initialTarget = camera.Target;

        input.SetMousePosition(100, 100)
             .PressMouseButton(MouseButton.Middle)
             .PressKey(Keys.RightShift);
        input.NextFrame();
        input.SetMousePosition(110, 95);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.NotEqual(initialTarget, camera.Target);
    }

    // ── Camera input: scroll zoom ──────────────────────────

    [Fact]
    public void HandleCameraInput_ScrollUp_ZoomsIn()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialDist = camera.Distance;

        input.SetScrollValue(120);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.Distance < initialDist);
    }

    [Fact]
    public void HandleCameraInput_ScrollDown_ZoomsOut()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialDist = camera.Distance;

        input.SetScrollValue(-120);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.Distance > initialDist);
    }

    [Fact]
    public void HandleCameraInput_ScrollZoom_AmountMatchesSensitivity()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialDist = camera.Distance;

        input.SetScrollValue(100);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        float expectedDist = initialDist - 100 * 0.01f; // ZoomSensitivity = 0.01
        Assert.Equal(expectedDist, camera.Distance, 5);
    }

    // ── Camera input: numpad axis views ────────────────────

    [Fact]
    public void HandleCameraInput_Numpad1_SetsFrontView()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        input.PressKey(Keys.NumPad1);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(0f, camera.Yaw);
        Assert.Equal(0f, camera.Pitch);
    }

    [Fact]
    public void HandleCameraInput_Numpad3_SetsRightView()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        input.PressKey(Keys.NumPad3);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(MathHelper.PiOver2, camera.Yaw);
        Assert.Equal(0f, camera.Pitch);
    }

    [Fact]
    public void HandleCameraInput_Numpad7_SetsTopView()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        input.PressKey(Keys.NumPad7);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(0f, camera.Yaw);
        Assert.True(camera.Pitch > MathHelper.PiOver4, "Top view should have high pitch");
    }

    [Fact]
    public void HandleCameraInput_Numpad5_TogglesOrthographic()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        Assert.False(camera.IsOrthographic);

        input.PressKey(Keys.NumPad5);
        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.IsOrthographic);
    }

    [Fact]
    public void HandleCameraInput_Numpad5Twice_TogglesBackToPerspective()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();

        input.PressKey(Keys.NumPad5);
        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));
        Assert.True(camera.IsOrthographic);

        input.NextFrame().ReleaseKey(Keys.NumPad5);
        input.NextFrame().PressKey(Keys.NumPad5);
        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));
        Assert.False(camera.IsOrthographic);
    }

    // ── Camera input: gamepad ──────────────────────────────

    [Fact]
    public void HandleCameraInput_GamepadLeftStick_OrbitsCamera()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialYaw = camera.Yaw;

        input.SetGamepadConnected(true).SetLeftStick(new Vector2(0.5f, 0f));

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.NotEqual(initialYaw, camera.Yaw);
    }

    [Fact]
    public void HandleCameraInput_GamepadRightStick_PansCamera()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        var initialTarget = camera.Target;

        input.SetGamepadConnected(true).SetRightStick(new Vector2(0.5f, 0.5f));

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.NotEqual(initialTarget, camera.Target);
    }

    [Fact]
    public void HandleCameraInput_GamepadRightTrigger_ZoomsIn()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialDist = camera.Distance;

        input.SetGamepadConnected(true).SetRightTrigger(1.0f);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.Distance < initialDist);
    }

    [Fact]
    public void HandleCameraInput_GamepadLeftTrigger_ZoomsOut()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float initialDist = camera.Distance;

        input.SetGamepadConnected(true).SetLeftTrigger(1.0f);

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.True(camera.Distance > initialDist);
    }

    [Fact]
    public void HandleCameraInput_GamepadDeadZone_IgnoresSmallInput()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float yaw = camera.Yaw;
        var target = camera.Target;

        input.SetGamepadConnected(true)
             .SetLeftStick(new Vector2(0.1f, 0.1f))
             .SetRightStick(new Vector2(0.1f, 0.1f));

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(yaw, camera.Yaw);
        Assert.Equal(target, camera.Target);
    }

    [Fact]
    public void HandleCameraInput_GamepadNotConnected_SkipsGamepadInput()
    {
        var camera = CreateCamera();
        var input = new TestInputManager();
        float yaw = camera.Yaw;

        input.SetGamepadConnected(false).SetLeftStick(new Vector2(1f, 1f));

        WithImGuiFrame(() => CreatePanel().HandleCameraInput(camera, input));

        Assert.Equal(yaw, camera.Yaw);
    }
}