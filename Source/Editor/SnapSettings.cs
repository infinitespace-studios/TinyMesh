using System;
using Microsoft.Xna.Framework;

namespace TinyMesh.Editor;

public class SnapSettings
{
    public bool IsEnabled { get; set; }
    public float TranslationIncrement { get; set; } = 0.25f;
    public float RotationIncrementDegrees { get; set; } = 15f;
    public float ScaleIncrement { get; set; } = 0.1f;

    public float RotationIncrementRadians => MathHelper.ToRadians(RotationIncrementDegrees);

    public static float Snap(float value, float increment)
    {
        if (increment <= 0f) return value;
        return MathF.Round(value / increment) * increment;
    }

    public static Vector3 SnapVector(Vector3 value, float increment)
    {
        if (increment <= 0f) return value;
        return new Vector3(
            Snap(value.X, increment),
            Snap(value.Y, increment),
            Snap(value.Z, increment));
    }
}
