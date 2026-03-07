using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Input;

namespace TinyMesh.Tests.Input;

public class RemoteInputManagerTests
{
    [Fact]
    public void InjectKeyPress_IsKeyDown_ReturnsTrue()
    {
        var input = new RemoteInputManager();
        input.InjectKeyPress(Keys.E);
        input.NextFrame();
        Assert.True(input.IsKeyDown(Keys.E));
    }

    [Fact]
    public void InjectKeyPress_IsKeyPressed_ReturnsTrueOnFirstFrame()
    {
        var input = new RemoteInputManager();
        input.NextFrame(); // snapshot empty state as previous
        input.InjectKeyPress(Keys.G);
        // G is in current but not previous → newly pressed
        Assert.True(input.IsKeyPressed(Keys.G));
    }

    [Fact]
    public void InjectKeyRelease_IsKeyReleased_ReturnsTrue()
    {
        var input = new RemoteInputManager();
        input.InjectKeyPress(Keys.G);
        input.NextFrame(); // prev={G}, current={G}
        input.InjectKeyRelease(Keys.G); // current={}
        Assert.True(input.IsKeyReleased(Keys.G));
    }

    [Fact]
    public void InjectKeyReleaseAll_ClearsAllKeys()
    {
        var input = new RemoteInputManager();
        input.InjectKeyPress(Keys.A);
        input.InjectKeyPress(Keys.B);
        input.InjectKeyReleaseAll();
        input.NextFrame();
        Assert.False(input.IsKeyDown(Keys.A));
        Assert.False(input.IsKeyDown(Keys.B));
    }

    [Fact]
    public void InjectMousePosition_UpdatesPositionAndDelta()
    {
        var input = new RemoteInputManager();
        input.InjectMousePosition(100, 200);
        input.NextFrame(); // prev=(100,200), current=(100,200)
        Assert.Equal(new Vector2(100, 200), input.MousePosition);

        input.InjectMousePosition(150, 220); // current=(150,220)
        Assert.Equal(new Vector2(50, 20), input.MouseDelta);
    }

    [Fact]
    public void InjectMouseButton_PressAndRelease()
    {
        var input = new RemoteInputManager();
        input.NextFrame(); // snapshot empty state
        input.InjectMouseButtonPress(MouseButton.Left);
        Assert.True(input.IsMouseButtonPressed(MouseButton.Left));
        Assert.True(input.IsMouseButtonDown(MouseButton.Left));

        input.NextFrame(); // prev={Left}, current={Left}
        input.InjectMouseButtonRelease(MouseButton.Left); // current={}
        Assert.True(input.IsMouseButtonReleased(MouseButton.Left));
        Assert.False(input.IsMouseButtonDown(MouseButton.Left));
    }

    [Fact]
    public void InjectScroll_UpdatesScrollDelta()
    {
        var input = new RemoteInputManager();
        input.InjectScrollValue(0);
        input.NextFrame(); // prevScroll=0, scroll=0
        input.InjectScrollValue(120); // scroll=120
        Assert.Equal(120, input.ScrollDelta); // 120 - 0
    }

    [Fact]
    public void DoubleTap_DetectedWithinWindow()
    {
        var input = new RemoteInputManager();
        // First press
        input.InjectKeyPress(Keys.E);
        input.NextFrame();
        input.InjectKeyRelease(Keys.E);
        input.NextFrame(0.1); // 100ms gap
        // Second press within 300ms window
        input.InjectKeyPress(Keys.E);
        Assert.True(input.IsKeyDoubleTapped(Keys.E));
    }

    [Fact]
    public void DoubleTap_NotDetectedOutsideWindow()
    {
        var input = new RemoteInputManager();
        input.InjectKeyPress(Keys.E);
        input.NextFrame();
        input.InjectKeyRelease(Keys.E);
        input.NextFrame(0.5); // 500ms gap — outside 300ms window
        input.InjectKeyPress(Keys.E);
        Assert.False(input.IsKeyDoubleTapped(Keys.E));
    }

    [Fact]
    public void Update_IsNoOp()
    {
        var input = new RemoteInputManager();
        input.InjectKeyPress(Keys.A);
        input.NextFrame();
        // Calling Update should not clear injected state
        input.Update(new GameTime());
        Assert.True(input.IsKeyDown(Keys.A));
    }

    [Fact]
    public void MiddleMouseDragging_DetectedWhenMovingWithMiddleButton()
    {
        var input = new RemoteInputManager();
        input.InjectMousePosition(100, 100);
        input.InjectMouseButtonPress(MouseButton.Middle);
        input.NextFrame(); // prev=(100,100), current=(100,100)
        input.InjectMousePosition(110, 100); // delta=(10,0)
        Assert.True(input.IsMiddleMouseDragging);
    }

    [Fact]
    public void Gamepad_AlwaysReturnDefaults()
    {
        var input = new RemoteInputManager();
        Assert.False(input.IsGamepadConnected);
        Assert.Equal(Vector2.Zero, input.LeftStick);
        Assert.Equal(0f, input.LeftTrigger);
        Assert.False(input.IsGamepadButtonDown(Buttons.A));
    }
}
