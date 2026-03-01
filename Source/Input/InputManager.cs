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

        public bool ShouldUICapture { get; set; }

        public void Update()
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
        }

        // Keyboard helpers

        public bool IsKeyDown(Keys key) => _currentKeyboard.IsKeyDown(key);

        public bool IsKeyPressed(Keys key) =>
            _currentKeyboard.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

        public bool IsKeyReleased(Keys key) =>
            _currentKeyboard.IsKeyUp(key) && _previousKeyboard.IsKeyDown(key);

        public bool IsModifierDown(Keys modifier) => _currentKeyboard.IsKeyDown(modifier);

        // Mouse helpers

        public Vector2 MousePosition => new Vector2(_currentMouse.X, _currentMouse.Y);

        public Vector2 MouseDelta => _mouseDelta;

        public int ScrollDelta => _scrollDelta;

        public bool IsMouseButtonDown(MouseButton button) => GetButtonState(_currentMouse, button) == ButtonState.Pressed;

        public bool IsMouseButtonPressed(MouseButton button) =>
            GetButtonState(_currentMouse, button) == ButtonState.Pressed &&
            GetButtonState(_previousMouse, button) == ButtonState.Released;

        public bool IsMouseButtonReleased(MouseButton button) =>
            GetButtonState(_currentMouse, button) == ButtonState.Released &&
            GetButtonState(_previousMouse, button) == ButtonState.Pressed;

        public bool IsMiddleMouseDragging =>
            _currentMouse.MiddleButton == ButtonState.Pressed &&
            (_mouseDelta.X != 0 || _mouseDelta.Y != 0);

        // Gamepad helpers

        public bool IsGamepadConnected => _currentGamepad.IsConnected;

        public Vector2 LeftStick => _currentGamepad.ThumbSticks.Left;

        public Vector2 RightStick => _currentGamepad.ThumbSticks.Right;

        public float LeftTrigger => _currentGamepad.Triggers.Left;

        public float RightTrigger => _currentGamepad.Triggers.Right;

        public bool IsGamepadButtonDown(Buttons button) => _currentGamepad.IsButtonDown(button);

        public bool IsGamepadButtonPressed(Buttons button) =>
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
