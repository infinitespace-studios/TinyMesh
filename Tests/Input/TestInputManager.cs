using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Input;

namespace TinyMesh.Tests.Input;

/// <summary>
/// Test double for InputManager. All state is set programmatically via
/// fluent methods. Call NextFrame() to advance so that pressed/released
/// edge-detection works correctly.
/// </summary>
public class TestInputManager : InputManager
{
    private HashSet<Keys> _currentKeys = new();
    private HashSet<Keys> _previousKeys = new();

    private HashSet<MouseButton> _currentMouseButtons = new();
    private HashSet<MouseButton> _previousMouseButtons = new();

    private Vector2 _mousePosition;
    private Vector2 _previousMousePosition;
    private int _scrollValue;
    private int _previousScrollValue;

    private HashSet<Buttons> _currentGamepadButtons = new();
    private HashSet<Buttons> _previousGamepadButtons = new();
    private bool _gamepadConnected;
    private Vector2 _leftStick;
    private Vector2 _rightStick;
    private float _leftTrigger;
    private float _rightTrigger;

    private readonly Dictionary<Keys, double> _lastPressTime = new();
    private readonly Dictionary<Keys, double> _prevPressTime = new();
    private double _totalTime;
    private const double DoubleTapWindow = 0.3;

    private bool _shouldUICapture;

    // No-op: avoids static XNA calls that require a game window.
    public override void Update(GameTime gameTime) { }

    // ── Frame advancement ──────────────────────────────────────

    /// <summary>
    /// Snapshots current state as previous, advancing one logical frame.
    /// Set up the desired state for the NEW frame before calling this.
    /// </summary>
    public TestInputManager NextFrame(double elapsedSeconds = 1.0 / 60.0)
    {
        _previousKeys = new HashSet<Keys>(_currentKeys);
        _previousMouseButtons = new HashSet<MouseButton>(_currentMouseButtons);
        _previousMousePosition = _mousePosition;
        _previousScrollValue = _scrollValue;
        _previousGamepadButtons = new HashSet<Buttons>(_currentGamepadButtons);

        // Double-tap bookkeeping for keys newly pressed this frame
        foreach (var key in _currentKeys)
        {
            if (!_previousKeys.Contains(key))
            {
                if (_lastPressTime.TryGetValue(key, out double last))
                    _prevPressTime[key] = last;
                _lastPressTime[key] = _totalTime;
            }
        }

        _totalTime += elapsedSeconds;
        return this;
    }

    // ── Keyboard setup ─────────────────────────────────────────

    public TestInputManager PressKey(Keys key) { _currentKeys.Add(key); return this; }
    public TestInputManager ReleaseKey(Keys key) { _currentKeys.Remove(key); return this; }
    public TestInputManager ReleaseAllKeys() { _currentKeys.Clear(); return this; }

    // ── Mouse setup ────────────────────────────────────────────

    public TestInputManager SetMousePosition(float x, float y) { _mousePosition = new Vector2(x, y); return this; }
    public TestInputManager SetMousePosition(Vector2 pos) { _mousePosition = pos; return this; }
    public TestInputManager SetScrollValue(int value) { _scrollValue = value; return this; }
    public TestInputManager PressMouseButton(MouseButton button) { _currentMouseButtons.Add(button); return this; }
    public TestInputManager ReleaseMouseButton(MouseButton button) { _currentMouseButtons.Remove(button); return this; }

    // ── Gamepad setup ──────────────────────────────────────────

    public TestInputManager SetGamepadConnected(bool connected) { _gamepadConnected = connected; return this; }
    public TestInputManager SetLeftStick(Vector2 value) { _leftStick = value; return this; }
    public TestInputManager SetRightStick(Vector2 value) { _rightStick = value; return this; }
    public TestInputManager SetLeftTrigger(float value) { _leftTrigger = value; return this; }
    public TestInputManager SetRightTrigger(float value) { _rightTrigger = value; return this; }
    public TestInputManager PressGamepadButton(Buttons button) { _currentGamepadButtons.Add(button); return this; }
    public TestInputManager ReleaseGamepadButton(Buttons button) { _currentGamepadButtons.Remove(button); return this; }

    // ── IInputManager overrides ────────────────────────────────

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

    // Gamepad
    public override bool IsGamepadConnected => _gamepadConnected;
    public override Vector2 LeftStick => _leftStick;
    public override Vector2 RightStick => _rightStick;
    public override float LeftTrigger => _leftTrigger;
    public override float RightTrigger => _rightTrigger;
    public override bool IsGamepadButtonDown(Buttons button) => _currentGamepadButtons.Contains(button);
    public override bool IsGamepadButtonPressed(Buttons button) =>
        _currentGamepadButtons.Contains(button) && !_previousGamepadButtons.Contains(button);
}
