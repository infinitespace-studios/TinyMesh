using System;
using Microsoft.Xna.Framework;

namespace TinyMesh.Rendering;

public enum AxisView
{
    Front,
    Back,
    Left,
    Right,
    Top,
    Bottom
}

public class Camera
{
    public Matrix View { get; private set; }
    public Matrix Projection { get; private set; }
    public Vector3 Target { get; set; }
    public float Distance { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float FieldOfView { get; set; }
    public float NearPlane { get; set; }
    public float FarPlane { get; set; }
    public float AspectRatio { get; set; }
    public bool IsOrthographic { get; set; }

    private const float MinPitch = -MathHelper.PiOver2 + 0.0175f; // ~-89°
    private const float MaxPitch = MathHelper.PiOver2 - 0.0175f;  // ~89°
    private const float MinDistance = 0.5f;

    public Vector3 Position
    {
        get
        {
            float x = Distance * MathF.Cos(Pitch) * MathF.Cos(Yaw);
            float y = Distance * MathF.Sin(Pitch);
            float z = Distance * MathF.Cos(Pitch) * MathF.Sin(Yaw);
            return Target + new Vector3(x, y, z);
        }
    }

    public Camera(float aspectRatio)
    {
        Target = Vector3.Zero;
        Distance = 10f;
        Yaw = MathHelper.PiOver4;
        Pitch = MathHelper.PiOver4 * 0.5f;
        FieldOfView = MathHelper.PiOver4;
        NearPlane = 0.1f;
        FarPlane = 1000f;
        AspectRatio = aspectRatio;
        IsOrthographic = false;
        UpdateMatrices();
    }

    public void UpdateMatrices()
    {
        View = Matrix.CreateLookAt(Position, Target, Vector3.Up);

        if (IsOrthographic)
        {
            float height = Distance;
            float width = height * AspectRatio;
            Projection = Matrix.CreateOrthographic(width, height, NearPlane, FarPlane);
        }
        else
        {
            Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, NearPlane, FarPlane);
        }
    }

    public void Orbit(float deltaYaw, float deltaPitch)
    {
        Yaw += deltaYaw;
        Pitch = MathHelper.Clamp(Pitch + deltaPitch, MinPitch, MaxPitch);
        UpdateMatrices();
    }

    public void Pan(float deltaX, float deltaY)
    {
        Vector3 forward = Vector3.Normalize(Target - Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        Vector3 up = Vector3.Cross(right, forward);

        Target += right * deltaX + up * deltaY;
        UpdateMatrices();
    }

    public void Zoom(float delta)
    {
        Distance = MathF.Max(MinDistance, Distance - delta);
        UpdateMatrices();
    }

    public void SetAxisView(AxisView view)
    {
        switch (view)
        {
            case AxisView.Front:
                Yaw = 0f;
                Pitch = 0f;
                break;
            case AxisView.Back:
                Yaw = MathHelper.Pi;
                Pitch = 0f;
                break;
            case AxisView.Left:
                Yaw = -MathHelper.PiOver2;
                Pitch = 0f;
                break;
            case AxisView.Right:
                Yaw = MathHelper.PiOver2;
                Pitch = 0f;
                break;
            case AxisView.Top:
                Yaw = 0f;
                Pitch = MaxPitch;
                break;
            case AxisView.Bottom:
                Yaw = 0f;
                Pitch = MinPitch;
                break;
        }

        UpdateMatrices();
    }

    public void ToggleOrthographic()
    {
        IsOrthographic = !IsOrthographic;
        UpdateMatrices();
    }
}
