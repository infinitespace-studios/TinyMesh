using Microsoft.Xna.Framework.Input;

namespace TinyMesh.Input;

/// <summary>
/// Defines the gamepad control scheme for the 3D editor.
/// </summary>
public static class GamepadMapping
{
    // Camera controls
    // Left stick: orbit camera (yaw/pitch)
    // Right stick: pan camera (horizontal/vertical)
    // Left trigger: zoom out, Right trigger: zoom in

    // Action buttons
    public static readonly Buttons Confirm = Buttons.A;
    public static readonly Buttons Cancel = Buttons.B;
    public static readonly Buttons Extrude = Buttons.X;       // future
    public static readonly Buttons Delete = Buttons.Y;         // future

    // Selection mode cycling
    public static readonly Buttons PreviousSelectionMode = Buttons.LeftShoulder;
    public static readonly Buttons NextSelectionMode = Buttons.RightShoulder;

    // Tool cycling via D-pad
    public static readonly Buttons ToolUp = Buttons.DPadUp;
    public static readonly Buttons ToolDown = Buttons.DPadDown;
    public static readonly Buttons ToolLeft = Buttons.DPadLeft;
    public static readonly Buttons ToolRight = Buttons.DPadRight;

    // Menu / deselect
    public static readonly Buttons ToggleMenu = Buttons.Start;
    public static readonly Buttons DeselectAll = Buttons.Back;

    // Dead zone and sensitivity
    public const float StickDeadZone = 0.15f;
    public const float OrbitSensitivity = 2.5f;
    public const float PanSensitivity = 0.15f;
    public const float ZoomSensitivity = 0.3f;

    /// <summary>
    /// Applies dead zone to a stick axis value. Returns 0 if within dead zone.
    /// </summary>
    public static float ApplyDeadZone(float value)
    {
        if (System.MathF.Abs(value) < StickDeadZone)
            return 0f;

        // Remap from [deadzone..1] to [0..1]
        float sign = System.MathF.Sign(value);
        float magnitude = System.MathF.Abs(value);
        return sign * (magnitude - StickDeadZone) / (1f - StickDeadZone);
    }
}
