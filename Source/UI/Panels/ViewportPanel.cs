using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ImGuiNET;
using TinyMesh.Input;
using TinyMesh.Rendering;

using NumVector2 = System.Numerics.Vector2;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Manages the 3D viewport. Renders directly to the backbuffer (fullscreen).
/// ImGui panels overlay on top.
/// </summary>
public class ViewportPanel : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private NumVector2 _viewportSize;

    private const float OrbitSensitivity = 0.005f;
    private const float PanSensitivity = 0.02f;
    private const float ZoomSensitivity = 0.01f;

    public NumVector2 ViewportSize => _viewportSize;
    public bool SuppressScrollZoom { get; set; }

    public ViewportPanel(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        UpdateSize();
    }

    public void UpdateSize()
    {
        var vp = _graphicsDevice.Viewport;
        _viewportSize = new NumVector2(vp.Width, vp.Height);
    }

    public void Begin(GraphicsDevice gd)
    {
        // Render directly to backbuffer — ensure clean state
        gd.SetRenderTarget(null);
        gd.DepthStencilState = DepthStencilState.Default;
        gd.BlendState = BlendState.Opaque;
        gd.Clear(new Color(
            Theme.ViewportBg.X,
            Theme.ViewportBg.Y,
            Theme.ViewportBg.Z,
            Theme.ViewportBg.W));
    }

    public void End(GraphicsDevice gd)
    {
        // No-op: backbuffer rendering needs no finalization
    }

    public Viewport GetViewport()
    {
        return _graphicsDevice.Viewport;
    }

    public void HandleCameraInput(Camera camera, InputManager input)
    {
        // Don't handle camera input when mouse is over a UI panel
        if (DockLayout.IsMouseOverUI())
            return;

        // MMB drag: orbit or pan
        if (input.IsMouseButtonDown(MouseButton.Middle))
        {
            var delta = input.MouseDelta;

            if (input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift))
            {
                camera.Pan(-delta.X * PanSensitivity, delta.Y * PanSensitivity);
            }
            else
            {
                camera.Orbit(delta.X * OrbitSensitivity, -delta.Y * OrbitSensitivity);
            }
        }

        // Scroll wheel: zoom (suppressed when circle select consumes it)
        if (input.ScrollDelta != 0 && !SuppressScrollZoom)
        {
            camera.Zoom(input.ScrollDelta * ZoomSensitivity);
        }

        // Numpad axis views
        if (input.IsKeyPressed(Keys.NumPad1))
            camera.SetAxisView(AxisView.Front);
        else if (input.IsKeyPressed(Keys.NumPad3))
            camera.SetAxisView(AxisView.Right);
        else if (input.IsKeyPressed(Keys.NumPad7))
            camera.SetAxisView(AxisView.Top);
        else if (input.IsKeyPressed(Keys.NumPad5))
            camera.ToggleOrthographic();

        // Gamepad camera controls
        if (input.IsGamepadConnected)
            HandleGamepadCamera(camera, input);
    }

    private static void HandleGamepadCamera(Camera camera, InputManager input)
    {
        float orbitX = GamepadMapping.ApplyDeadZone(input.LeftStick.X);
        float orbitY = GamepadMapping.ApplyDeadZone(input.LeftStick.Y);
        if (orbitX != 0f || orbitY != 0f)
        {
            camera.Orbit(
                -orbitX * GamepadMapping.OrbitSensitivity * OrbitSensitivity,
                orbitY * GamepadMapping.OrbitSensitivity * OrbitSensitivity);
        }

        float panX = GamepadMapping.ApplyDeadZone(input.RightStick.X);
        float panY = GamepadMapping.ApplyDeadZone(input.RightStick.Y);
        if (panX != 0f || panY != 0f)
        {
            camera.Pan(
                -panX * GamepadMapping.PanSensitivity,
                panY * GamepadMapping.PanSensitivity);
        }

        float zoomIn = input.RightTrigger;
        float zoomOut = input.LeftTrigger;
        float zoomDelta = zoomIn - zoomOut;
        if (System.MathF.Abs(zoomDelta) > GamepadMapping.StickDeadZone)
        {
            camera.Zoom(zoomDelta * GamepadMapping.ZoomSensitivity);
        }
    }

    public void Dispose()
    {
        // No resources to dispose — backbuffer is owned by GraphicsDevice
    }
}
