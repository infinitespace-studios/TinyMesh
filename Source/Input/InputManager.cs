using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace TinyMesh.Input
{
    public enum MouseButton { Left, Right, Middle }

    public class InputManager
    {
        private KeyboardState _currentKeyboard;
        private KeyboardState _previousKeyboard;
        private MouseState _currentMouse;
        private MouseState _previousMouse;
        private GamePadState _currentGamepad;
        private GamePadState _previousGamepad;
        private Vector2 _mouseDelta;
        private int _scrollDelta;

        private readonly Dictionary<Keys, double> _lastPressTime = new();
        private readonly Dictionary<Keys, double> _prevPressTime = new();
        private double _totalTime;
        private const double DoubleTapWindow = 0.3;

        public virtual bool ShouldUICapture { get; set; }

        public virtual void Update(GameTime gameTime)
        {
            _previousKeyboard = _currentKeyboard;
            _previousMouse = _currentMouse;
            _previousGamepad = _currentGamepad;

            _currentKeyboard = Keyboard.GetState();
            _currentMouse = Mouse.GetState();
            _currentGamepad = GamePad.GetState(PlayerIndex.One);

            _mouseDelta = new Vector2(
                _currentMouse.X - _previousMouse.X,
                _currentMouse.Y - _previousMouse.Y);

            _scrollDelta = _currentMouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;

            // Track double-tap timing for all newly pressed keys
            foreach (var key in _currentKeyboard.GetPressedKeys())
            {
                if (IsKeyPressed(key))
                {
                    if (_lastPressTime.TryGetValue(key, out double last))
                        _prevPressTime[key] = last;
                    _lastPressTime[key] = _totalTime;
                }
            }

            _totalTime += gameTime.ElapsedGameTime.TotalSeconds;
        }

        // Keyboard helpers

        public virtual bool IsKeyDown(Keys key) => _currentKeyboard.IsKeyDown(key);

        public virtual bool IsKeyPressed(Keys key) =>
            _currentKeyboard.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public virtual bool IsKeyReleased(Keys key) =>
            _currentKeyboard.IsKeyUp(key) && _previousKeyboard.IsKeyDown(key);

        public virtual bool IsKeyDoubleTapped(Keys key)
        {
            if (!IsKeyPressed(key)) return false;
            return _prevPressTime.TryGetValue(key, out double prev) && (_totalTime - prev) < DoubleTapWindow;
        }

        public virtual bool IsModifierDown(Keys modifier) => _currentKeyboard.IsKeyDown(modifier);

        // Mouse helpers

        public virtual Vector2 MousePosition => new Vector2(_currentMouse.X, _currentMouse.Y);

        public virtual Vector2 MouseDelta => _mouseDelta;

        public virtual int ScrollDelta => _scrollDelta;

        public virtual bool IsMouseButtonDown(MouseButton button) => GetButtonState(_currentMouse, button) == ButtonState.Pressed;

        public virtual bool IsMouseButtonPressed(MouseButton button) =>
            GetButtonState(_currentMouse, button) == ButtonState.Pressed &&
            GetButtonState(_previousMouse, button) == ButtonState.Released;

        public virtual bool IsMouseButtonReleased(MouseButton button) =>
            GetButtonState(_currentMouse, button) == ButtonState.Released &&
            GetButtonState(_previousMouse, button) == ButtonState.Pressed;

        public virtual bool IsMiddleMouseDragging =>
            _currentMouse.MiddleButton == ButtonState.Pressed &&
            (_mouseDelta.X != 0 || _mouseDelta.Y != 0);

        // Gamepad helpers

        public virtual bool IsGamepadConnected => _currentGamepad.IsConnected;

        public virtual Vector2 LeftStick => _currentGamepad.ThumbSticks.Left;

        public virtual Vector2 RightStick => _currentGamepad.ThumbSticks.Right;

        public virtual float LeftTrigger => _currentGamepad.Triggers.Left;

        public virtual float RightTrigger => _currentGamepad.Triggers.Right;

        public virtual bool IsGamepadButtonDown(Buttons button) => _currentGamepad.IsButtonDown(button);

        public virtual bool IsGamepadButtonPressed(Buttons button) =>
            _currentGamepad.IsButtonDown(button) && _previousGamepad.IsButtonUp(button);

        // Private helpers

        private static ButtonState GetButtonState(MouseState state, MouseButton button) => button switch
        {
            MouseButton.Left => state.LeftButton,
            MouseButton.Right => state.RightButton,
            MouseButton.Middle => state.MiddleButton,
            _ => ButtonState.Released
        };
    }
}
