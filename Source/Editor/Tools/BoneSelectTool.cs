using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor.Selection;
using TinyMesh.Input;
using TinyMesh.Rendering;

using Ray = TinyMesh.Core.Math.Ray;

namespace TinyMesh.Editor.Tools;

public enum BoneTransformMode
{
    None,
    Move,
    Rotate,
    Scale
}

public class BoneSelectTool : ITool
{
    public string Name => "Bone Select";
    public bool IsActive { get; private set; }

    private Viewport _viewport;
    public int SelectedBoneId { get; set; } = -1;
    public int HoveredBoneId { get; set; } = -1;

    // Transform state
    public bool IsTransforming { get; private set; }
    public BoneTransformMode TransformMode { get; private set; }

    private Vector3? _axisConstraint;
    public Vector3? AxisConstraint => _axisConstraint;
    private Vector3 _startTranslation;
    private Quaternion _startRotation;
    private Vector3 _startScale;
    private Vector2 _startMousePos;

    /// <summary>
    /// Callback invoked when the bone pose is modified, so the caller can
    /// recompute pose matrices and mark the mesh dirty.
    /// </summary>
    public Action OnPoseModified { get; set; }
    public SnapSettings SnapSettings { get; set; }

    public void SetViewport(Viewport viewport) => _viewport = viewport;
    public void OnActivate() => IsActive = true;

    public void OnDeactivate()
    {
        if (IsTransforming)
            CancelTransformInternal(null, null);
        IsActive = false;
    }

    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
        // This tool operates on armatures, not meshes directly.
        // The actual bone picking is done via UpdateWithArmature.
    }

    /// <summary>
    /// Update bone selection with armature context.
    /// </summary>
    public void UpdateWithArmature(InputManager input, Camera camera, Armature armature, Matrix worldTransform)
    {
        if (armature == null || armature.Bones.Count == 0)
        {
            HoveredBoneId = -1;
            return;
        }

        // Raycast every frame for hover preview
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);

        var invWorld = Matrix.Invert(worldTransform);
        var localOrigin = Vector3.Transform(ray.Origin, invWorld);
        var localDir = Vector3.TransformNormal(ray.Direction, invWorld);
        if (localDir.LengthSquared() > 0f)
            localDir.Normalize();

        float closestDist = float.MaxValue;
        int closestBoneId = -1;

        foreach (var bone in armature.Bones)
        {
            float dist = RayBoneDistance(localOrigin, localDir, bone);
            float threshold = bone.Length * 0.15f;
            if (threshold < 0.05f) threshold = 0.05f;

            if (dist < threshold)
            {
                var boneCenter = (bone.HeadPosition + bone.TailPosition) * 0.5f;
                float rayT = Vector3.Dot(boneCenter - localOrigin, localDir);
                if (rayT > 0f && rayT < closestDist)
                {
                    closestDist = rayT;
                    closestBoneId = bone.Id;
                }
            }
        }

        HoveredBoneId = closestBoneId;

        // Select on click
        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            SelectedBoneId = closestBoneId;
        }
    }

    /// <summary>
    /// Full pose-mode update: handles bone selection, starting/applying/confirming/cancelling
    /// Move (G), Rotate (R) and Scale (S) transforms with axis constraints.
    /// </summary>
    public void UpdatePose(InputManager input, Camera camera, Armature armature, Matrix worldTransform,
        bool keyboardFree, bool mouseFree)
    {
        if (armature == null || armature.Bones.Count == 0) return;

        var selectedBone = SelectedBoneId >= 0 ? armature.FindBone(SelectedBoneId) : null;

        if (IsTransforming)
        {
            UpdateAxisConstraints(input, keyboardFree);

            // Confirm with left click or Enter
            if ((mouseFree && input.IsMouseButtonPressed(MouseButton.Left)) ||
                (keyboardFree && input.IsKeyPressed(Keys.Enter)))
            {
                ConfirmTransform();
                return;
            }

            // Cancel with right click or Escape
            if ((mouseFree && input.IsMouseButtonPressed(MouseButton.Right)) ||
                (keyboardFree && input.IsKeyPressed(Keys.Escape)))
            {
                CancelTransformInternal(selectedBone, armature);
                return;
            }

            // Apply interactive transform
            if (selectedBone != null)
                ApplyTransform(input, camera, selectedBone, armature);

            return;
        }

        // Not transforming — check for transform initiation keys
        if (keyboardFree && selectedBone != null)
        {
            if (input.IsKeyPressed(Keys.G))
                BeginTransform(BoneTransformMode.Move, selectedBone, input.MousePosition);
            else if (input.IsKeyPressed(Keys.R))
                BeginTransform(BoneTransformMode.Rotate, selectedBone, input.MousePosition);
            else if (input.IsKeyPressed(Keys.S))
                BeginTransform(BoneTransformMode.Scale, selectedBone, input.MousePosition);
        }

        // Bone selection when not transforming
        if (!IsTransforming && mouseFree)
            UpdateWithArmature(input, camera, armature, worldTransform);
    }

    private void BeginTransform(BoneTransformMode mode, Bone bone, Vector2 mousePos)
    {
        IsTransforming = true;
        TransformMode = mode;
        _axisConstraint = null;
        _startTranslation = bone.PoseTranslation;
        _startRotation = bone.PoseRotation;
        _startScale = bone.PoseScale;
        _startMousePos = mousePos;
    }

    private void UpdateAxisConstraints(InputManager input, bool keyboardFree)
    {
        if (!keyboardFree) return;

        bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
        if (input.IsKeyPressed(Keys.X))
            _axisConstraint = shift ? new Vector3(0, 1, 1) : Vector3.UnitX;
        else if (input.IsKeyPressed(Keys.Y))
            _axisConstraint = shift ? new Vector3(1, 0, 1) : Vector3.UnitY;
        else if (input.IsKeyPressed(Keys.Z))
            _axisConstraint = shift ? new Vector3(1, 1, 0) : Vector3.UnitZ;
    }

    private void ApplyTransform(InputManager input, Camera camera, Bone bone, Armature armature)
    {
        var mouseDelta = input.MousePosition - _startMousePos;

        switch (TransformMode)
        {
            case BoneTransformMode.Move:
                ApplyMove(camera, bone, mouseDelta);
                break;
            case BoneTransformMode.Rotate:
                ApplyRotate(camera, bone, mouseDelta);
                break;
            case BoneTransformMode.Scale:
                ApplyScale(bone, mouseDelta);
                break;
        }

        armature.ComputePoseMatrices();
        OnPoseModified?.Invoke();
    }

    private void ApplyMove(Camera camera, Bone bone, Vector2 mouseDelta)
    {
        float sensitivity = 0.002f * camera.Distance;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        var up = Vector3.Cross(right, forward);

        var movement = right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;

        if (_axisConstraint.HasValue)
        {
            var c = _axisConstraint.Value;
            movement = new Vector3(movement.X * c.X, movement.Y * c.Y, movement.Z * c.Z);
        }

        bone.PoseTranslation = _startTranslation + movement;
        if (SnapSettings is { IsEnabled: true })
            bone.PoseTranslation = SnapSettings.SnapVector(bone.PoseTranslation, SnapSettings.TranslationIncrement);
    }

    private void ApplyRotate(Camera camera, Bone bone, Vector2 mouseDelta)
    {
        float sensitivity = 0.005f;
        float snapIncRad = SnapSettings is { IsEnabled: true } ? SnapSettings.RotationIncrementRadians : 0f;

        if (_axisConstraint.HasValue)
        {
            var c = _axisConstraint.Value;
            // Single axis constraint: the axis component that is 1
            if (c == Vector3.UnitX)
            {
                float angle = mouseDelta.X * sensitivity;
                if (snapIncRad > 0f) angle = SnapSettings.Snap(angle, snapIncRad);
                var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
                bone.PoseRotation = rot * _startRotation;
            }
            else if (c == Vector3.UnitY)
            {
                float angle = mouseDelta.X * sensitivity;
                if (snapIncRad > 0f) angle = SnapSettings.Snap(angle, snapIncRad);
                var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
                bone.PoseRotation = rot * _startRotation;
            }
            else if (c == Vector3.UnitZ)
            {
                float angle = mouseDelta.X * sensitivity;
                if (snapIncRad > 0f) angle = SnapSettings.Snap(angle, snapIncRad);
                var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
                bone.PoseRotation = rot * _startRotation;
            }
            else
            {
                ApplyFreeCameraRotation(camera, bone, mouseDelta, sensitivity);
            }
        }
        else
        {
            ApplyFreeCameraRotation(camera, bone, mouseDelta, sensitivity);
        }
    }

    private void ApplyFreeCameraRotation(Camera camera, Bone bone, Vector2 mouseDelta, float sensitivity)
    {
        float angleY = mouseDelta.X * sensitivity;
        float angleX = mouseDelta.Y * sensitivity;
        if (SnapSettings is { IsEnabled: true })
        {
            float snapInc = SnapSettings.RotationIncrementRadians;
            angleY = SnapSettings.Snap(angleY, snapInc);
            angleX = SnapSettings.Snap(angleX, snapInc);
        }
        var rotY = Quaternion.CreateFromAxisAngle(Vector3.Up, angleY);
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        var rotX = Quaternion.CreateFromAxisAngle(right, angleX);
        bone.PoseRotation = rotX * rotY * _startRotation;
    }

    private void ApplyScale(Bone bone, Vector2 mouseDelta)
    {
        float sensitivity = 0.005f;
        float scaleDelta = mouseDelta.X * sensitivity;
        if (SnapSettings is { IsEnabled: true })
            scaleDelta = SnapSettings.Snap(scaleDelta, SnapSettings.ScaleIncrement);

        if (_axisConstraint.HasValue)
        {
            var c = _axisConstraint.Value;
            bone.PoseScale = new Vector3(
                _startScale.X + scaleDelta * c.X,
                _startScale.Y + scaleDelta * c.Y,
                _startScale.Z + scaleDelta * c.Z);
        }
        else
        {
            bone.PoseScale = _startScale + new Vector3(scaleDelta, scaleDelta, scaleDelta);
        }
    }

    private void ConfirmTransform()
    {
        IsTransforming = false;
        TransformMode = BoneTransformMode.None;
        _axisConstraint = null;
    }

    /// <summary>
    /// Cancel the current transform and restore the bone's original pose values.
    /// </summary>
    public void CancelTransform(Bone selectedBone, Armature armature)
    {
        CancelTransformInternal(selectedBone, armature);
    }

    private void CancelTransformInternal(Bone selectedBone, Armature armature)
    {
        if (selectedBone != null)
        {
            selectedBone.PoseTranslation = _startTranslation;
            selectedBone.PoseRotation = _startRotation;
            selectedBone.PoseScale = _startScale;
            armature?.ComputePoseMatrices();
            OnPoseModified?.Invoke();
        }

        IsTransforming = false;
        TransformMode = BoneTransformMode.None;
        _axisConstraint = null;
    }

    /// <summary>
    /// Compute distance from a ray to a bone (modeled as a line segment from head to tail).
    /// </summary>
    private static float RayBoneDistance(Vector3 rayOrigin, Vector3 rayDir, Bone bone)
    {
        var segStart = bone.HeadPosition;
        var segEnd = bone.TailPosition;
        var segDir = segEnd - segStart;
        float segLen = segDir.Length();
        if (segLen < 1e-6f) return Vector3.Distance(rayOrigin, segStart);

        segDir /= segLen;

        var w0 = rayOrigin - segStart;
        float a = Vector3.Dot(rayDir, rayDir);
        float b = Vector3.Dot(rayDir, segDir);
        float c = Vector3.Dot(segDir, segDir);
        float d = Vector3.Dot(rayDir, w0);
        float e = Vector3.Dot(segDir, w0);

        float denom = a * c - b * b;
        float sc, tc;

        if (denom < 1e-6f)
        {
            sc = 0f;
            tc = d / b;
        }
        else
        {
            sc = (b * e - c * d) / denom;
            tc = (a * e - b * d) / denom;
        }

        sc = MathF.Max(0f, sc);
        tc = MathHelper.Clamp(tc, 0f, segLen);

        var closestRay = rayOrigin + rayDir * sc;
        var closestSeg = segStart + segDir * tc;

        return Vector3.Distance(closestRay, closestSeg);
    }

    public void Draw() { }
}
