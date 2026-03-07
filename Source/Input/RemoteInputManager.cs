#if DEBUG
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace TinyMesh.Input;

/// <summary>
/// Input manager that accepts programmatic input injection from the debug server.
/// Used to remotely control the editor via HTTP commands.
/// Only available in DEBUG builds.
/// </summary>
public class RemoteInputManager : InputManager
{
    private HashSet<Keys> _currentKeys = new();
    private HashSet<Keys> _previousKeys = new();

    private HashSet<MouseButton> _currentMouseButtons = new();
    private HashSet<MouseButton> _previousMouseButtons = new();

    private Vector2 _mousePosition;
    private Vector2 _previousMousePosition;
    private int _scrollValue;
    private int _previousScrollValue;

    private readonly Dictionary<Keys, double> _lastPressTime = new();
    private readonly Dictionary<Keys, double> _prevPressTime = new();
    private double _totalTime;
    private const double DoubleTapWindow = 0.3;

    private bool _shouldUICapture;

    // No-op: input comes from injection, not hardware
    public override void Update(GameTime gameTime) { }

    // ── Frame advancement ──────────────────────────────────────

    /// <summary>
    /// Advances one logical frame: snapshots current state as previous.
    /// Called by the debug server's input_frame command.
    /// </summary>
    public void NextFrame(double elapsedSeconds = 1.0 / 60.0)
    {
        _previousKeys = new HashSet<Keys>(_currentKeys);
        _previousMouseButtons = new HashSet<MouseButton>(_currentMouseButtons);
        _previousMousePosition = _mousePosition;
        _previousScrollValue = _scrollValue;
        _totalTime += elapsedSeconds;
    }

    // ── Injection methods (called by debug server on game thread) ──

    public void InjectKeyPress(Keys key)
    {
        if (!_currentKeys.Contains(key))
        {
            if (_lastPressTime.TryGetValue(key, out double last))
                _prevPressTime[key] = last;
            _lastPressTime[key] = _totalTime;
        }
        _currentKeys.Add(key);
    }

    public void InjectKeyRelease(Keys key) => _currentKeys.Remove(key);

    public void InjectKeyReleaseAll() => _currentKeys.Clear();

    public void InjectMousePosition(float x, float y) => _mousePosition = new Vector2(x, y);

    public void InjectMouseButtonPress(MouseButton button) => _currentMouseButtons.Add(button);

    public void InjectMouseButtonRelease(MouseButton button) => _currentMouseButtons.Remove(button);

    public void InjectScrollValue(int value) => _scrollValue = value;

    // ── InputManager overrides ─────────────────────────────────

    public override bool ShouldUICapture { get => _shouldUICapture; set => _shouldUICapture = value; }

    // Keyboard
    public override bool IsKeyDown(Keys key) => _currentKeys.Contains(key);
    public override bool IsKeyPressed(Keys key) => _currentKeys.Contains(key) && !_previousKeys.Contains(key);
    public override bool IsKeyReleased(Keys key) => !_currentKeys.Contains(key) && _previousKeys.Contains(key);
    public override bool IsKeyDoubleTapped(Keys key)
    {
        if (!IsKeyPressed(key)) return false;
        return _prevPressTime.TryGetValue(key, out double prev) && (_totalTime - prev) < DoubleTapWindow;
    }
    public override bool IsModifierDown(Keys modifier) => _currentKeys.Contains(modifier);

    // Mouse
    public override Vector2 MousePosition => _mousePosition;
    public override Vector2 MouseDelta => _mousePosition - _previousMousePosition;
    public override int ScrollDelta => _scrollValue - _previousScrollValue;
    public override bool IsMouseButtonDown(MouseButton button) => _currentMouseButtons.Contains(button);
    public override bool IsMouseButtonPressed(MouseButton button) =>
        _currentMouseButtons.Contains(button) && !_previousMouseButtons.Contains(button);
    public override bool IsMouseButtonReleased(MouseButton button) =>
        !_currentMouseButtons.Contains(button) && _previousMouseButtons.Contains(button);
    public override bool IsMiddleMouseDragging =>
        _currentMouseButtons.Contains(MouseButton.Middle) && (MouseDelta.X != 0 || MouseDelta.Y != 0);

    // Gamepad — not supported via remote, always return defaults
    public override bool IsGamepadConnected => false;
    public override Vector2 LeftStick => Vector2.Zero;
    public override Vector2 RightStick => Vector2.Zero;
    public override float LeftTrigger => 0f;
    public override float RightTrigger => 0f;
    public override bool IsGamepadButtonDown(Buttons button) => false;
    public override bool IsGamepadButtonPressed(Buttons button) => false;
}
#endif
