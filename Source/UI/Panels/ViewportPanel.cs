using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ImGuiNET;
using MonoGame.ImGuiNet;
using TinyMesh.Input;
using TinyMesh.Rendering;

using NumVector2 = System.Numerics.Vector2;

namespace TinyMesh.UI.Panels;

public class ViewportPanel : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private RenderTarget2D _renderTarget;
    private IntPtr _renderTargetImGuiBinding;
    private bool _isHovered;
    private bool _isFocused;
    private NumVector2 _viewportSize;

    // Camera input sensitivity
    private const float OrbitSensitivity = 0.005f;
    private const float PanSensitivity = 0.02f;
    private const float ZoomSensitivity = 0.01f;

    public bool IsHovered => _isHovered;
    public bool IsFocused => _isFocused;
    public NumVector2 ViewportSize => _viewportSize;
    public RenderTarget2D RenderTarget => _renderTarget;

    public ViewportPanel(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        _renderTarget = new RenderTarget2D(graphicsDevice, 800, 600,
            false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
    }

    public void Begin(GraphicsDevice gd)
    {
        gd.SetRenderTarget(_renderTarget);
        gd.Clear(new Color(
            Theme.ViewportBg.X,
            Theme.ViewportBg.Y,
            Theme.ViewportBg.Z,
            Theme.ViewportBg.W));
    }

    public void End(GraphicsDevice gd)
    {
        gd.SetRenderTarget(null);
    }

    public void RenderImGui(ImGuiRenderer imGuiRenderer)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, NumVector2.Zero);
        ImGui.SetNextWindowSize(new NumVector2(800, 600), ImGuiCond.FirstUseEver);
        ImGui.Begin("Viewport",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

        var contentSize = ImGui.GetContentRegionAvail();

        if (contentSize.X > 0 && contentSize.Y > 0 &&
            (contentSize.X != _viewportSize.X || contentSize.Y != _viewportSize.Y))
        {
            _viewportSize = contentSize;

            // Unbind the old texture before disposing
            if (_renderTargetImGuiBinding != IntPtr.Zero)
                imGuiRenderer.UnbindTexture(_renderTargetImGuiBinding);

            _renderTarget.Dispose();
            _renderTarget = new RenderTarget2D(_graphicsDevice,
                (int)contentSize.X, (int)contentSize.Y,
                false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);

            _renderTargetImGuiBinding = imGuiRenderer.BindTexture(_renderTarget);
        }

        if (_renderTargetImGuiBinding == IntPtr.Zero)
            _renderTargetImGuiBinding = imGuiRenderer.BindTexture(_renderTarget);

        ImGui.Image(_renderTargetImGuiBinding, contentSize);

        _isHovered = ImGui.IsWindowHovered();
        _isFocused = ImGui.IsWindowFocused();

        ImGui.End();
        ImGui.PopStyleVar();
    }

    public void HandleCameraInput(Camera camera, InputManager input)
    {
        if (!_isHovered && !_isFocused)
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
                camera.Orbit(-delta.X * OrbitSensitivity, -delta.Y * OrbitSensitivity);
            }
        }

        // Scroll wheel: zoom
        if (input.ScrollDelta != 0)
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
        // Left stick → orbit
        float orbitX = GamepadMapping.ApplyDeadZone(input.LeftStick.X);
        float orbitY = GamepadMapping.ApplyDeadZone(input.LeftStick.Y);
        if (orbitX != 0f || orbitY != 0f)
        {
            camera.Orbit(
                -orbitX * GamepadMapping.OrbitSensitivity * OrbitSensitivity,
                orbitY * GamepadMapping.OrbitSensitivity * OrbitSensitivity);
        }

        // Right stick → pan
        float panX = GamepadMapping.ApplyDeadZone(input.RightStick.X);
        float panY = GamepadMapping.ApplyDeadZone(input.RightStick.Y);
        if (panX != 0f || panY != 0f)
        {
            camera.Pan(
                -panX * GamepadMapping.PanSensitivity,
                panY * GamepadMapping.PanSensitivity);
        }

        // Triggers → zoom (right = in, left = out)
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
        _renderTarget?.Dispose();
    }
}
