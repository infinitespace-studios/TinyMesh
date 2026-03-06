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

/// <summary>
/// Tool for editing armature bone positions (head/tail joints).
/// Active in ArmatureEdit mode. Supports G key to grab joints,
/// axis constraints, and confirm/cancel.
/// </summary>
public class BoneEditTool : ITool
{
    public string Name => "Bone Edit";
    public bool IsActive { get; private set; }

    private Viewport _viewport;

    public int SelectedBoneId { get; set; } = -1;
    public bool IsTailSelected { get; set; }
    public int HoveredBoneId { get; set; } = -1;

    // Transform state
    public bool IsTransforming { get; private set; }
    public Vector3? AxisConstraint { get; private set; }

    private Vector3 _startPosition;
    private Vector2 _startMousePos;
    private bool _isExtruding;
    private Bone _extrudedBone;

    /// <summary>Callback when bone positions are modified.</summary>
    public Action OnArmatureModified { get; set; }

    public void SetViewport(Viewport viewport) => _viewport = viewport;
    public void OnActivate() => IsActive = true;
    public void OnDeactivate()
    {
        IsActive = false;
        IsTransforming = false;
        AxisConstraint = null;
    }

    // ITool.Update is not used; use the armature-aware overload instead.
    public void Update(InputManager input, Camera camera, SelectionManager selection, HalfEdgeMesh mesh, GameTime gameTime)
    {
    }

    /// <summary>
    /// Main update with armature context.
    /// </summary>
    public void Update(InputManager input, Camera camera, Armature armature, Matrix worldTransform)
    {
        if (armature == null || armature.Bones.Count == 0)
        {
            HoveredBoneId = -1;
            return;
        }

        // Hover: raycast every frame
        UpdateHover(input, camera, armature, worldTransform);

        if (IsTransforming)
        {
            UpdateAxisConstraints(input);

            // Confirm: Enter or left click
            if (input.IsKeyPressed(Keys.Enter) || input.IsMouseButtonPressed(MouseButton.Left))
            {
                ConfirmTransform(armature);
                return;
            }

            // Cancel: Escape or right click
            if (input.IsKeyPressed(Keys.Escape) || input.IsMouseButtonPressed(MouseButton.Right))
            {
                CancelTransform(armature);
                return;
            }

            // Apply movement
            ApplyTransform(input, camera, armature);
            return;
        }

        // G key: start grab on selected joint
        if (input.IsKeyPressed(Keys.G) && SelectedBoneId >= 0)
        {
            var bone = armature.FindBone(SelectedBoneId);
            if (bone != null)
            {
                _startPosition = IsTailSelected ? bone.TailPosition : bone.HeadPosition;
                _startMousePos = input.MousePosition;
                IsTransforming = true;
                _isExtruding = false;
                _extrudedBone = null;
                AxisConstraint = null;
            }
        }

        // E key: extrude new bone from selected tail
        if (input.IsKeyPressed(Keys.E) && SelectedBoneId >= 0 && IsTailSelected && !IsTransforming)
        {
            var parentBone = armature.FindBone(SelectedBoneId);
            if (parentBone != null)
            {
                var tailPos = parentBone.TailPosition;
                var dir = Vector3.Normalize(parentBone.TailPosition - parentBone.HeadPosition);
                var newTail = tailPos + dir * parentBone.Length;

                string newName = parentBone.Name + ".001";
                var newBone = armature.AddBone(newName, tailPos, newTail, parentBone);
                armature.ComputeBindMatrices();

                // Enter grab mode on new bone's tail
                SelectedBoneId = newBone.Id;
                IsTailSelected = true;
                _startPosition = newTail;
                _startMousePos = input.MousePosition;
                IsTransforming = true;
                _isExtruding = true;
                _extrudedBone = newBone;
                AxisConstraint = null;
            }
        }

        // Click: select nearest joint
        if (!IsTransforming && input.IsMouseButtonPressed(MouseButton.Left))
        {
            SelectJoint(input, camera, armature, worldTransform);
        }
    }

    private void UpdateHover(InputManager input, Camera camera, Armature armature, Matrix worldTransform)
    {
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
    }

    private void SelectJoint(InputManager input, Camera camera, Armature armature, Matrix worldTransform)
    {
        var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);
        var invWorld = Matrix.Invert(worldTransform);
        var localOrigin = Vector3.Transform(ray.Origin, invWorld);
        var localDir = Vector3.TransformNormal(ray.Direction, invWorld);
        if (localDir.LengthSquared() > 0f)
            localDir.Normalize();

        float closestDist = float.MaxValue;
        int closestBoneId = -1;
        bool closestIsTail = false;

        foreach (var bone in armature.Bones)
        {
            // Check head joint
            float headDist = RayPointDistance(localOrigin, localDir, bone.HeadPosition);
            float jointThreshold = bone.Length * 0.2f;
            if (jointThreshold < 0.08f) jointThreshold = 0.08f;

            if (headDist < jointThreshold)
            {
                float rayT = Vector3.Dot(bone.HeadPosition - localOrigin, localDir);
                if (rayT > 0f && rayT < closestDist)
                {
                    closestDist = rayT;
                    closestBoneId = bone.Id;
                    closestIsTail = false;
                }
            }

            // Check tail joint
            float tailDist = RayPointDistance(localOrigin, localDir, bone.TailPosition);
            if (tailDist < jointThreshold)
            {
                float rayT = Vector3.Dot(bone.TailPosition - localOrigin, localDir);
                if (rayT > 0f && rayT < closestDist)
                {
                    closestDist = rayT;
                    closestBoneId = bone.Id;
                    closestIsTail = true;
                }
            }
        }

        SelectedBoneId = closestBoneId;
        IsTailSelected = closestIsTail;
    }

    private void UpdateAxisConstraints(InputManager input)
    {
        bool shift = input.IsKeyDown(Keys.LeftShift) || input.IsKeyDown(Keys.RightShift);
        if (input.IsKeyPressed(Keys.X))
            AxisConstraint = shift ? new Vector3(0, 1, 1) : Vector3.UnitX;
        else if (input.IsKeyPressed(Keys.Y))
            AxisConstraint = shift ? new Vector3(1, 0, 1) : Vector3.UnitY;
        else if (input.IsKeyPressed(Keys.Z))
            AxisConstraint = shift ? new Vector3(1, 1, 0) : Vector3.UnitZ;
    }

    private void ApplyTransform(InputManager input, Camera camera, Armature armature)
    {
        var bone = armature.FindBone(SelectedBoneId);
        if (bone == null) return;

        float sensitivity = 0.002f * camera.Distance;
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
        var up = Vector3.Cross(right, forward);

        var mouseDelta = input.MousePosition - _startMousePos;
        var movement = right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;

        if (AxisConstraint.HasValue)
        {
            var c = AxisConstraint.Value;
            movement = new Vector3(movement.X * c.X, movement.Y * c.Y, movement.Z * c.Z);
        }

        var newPos = _startPosition + movement;

        if (IsTailSelected)
            bone.TailPosition = newPos;
        else
            bone.HeadPosition = newPos;

        armature.ComputeBindMatrices();
        OnArmatureModified?.Invoke();
    }

    private void ConfirmTransform(Armature armature)
    {
        IsTransforming = false;
        _isExtruding = false;
        _extrudedBone = null;
        AxisConstraint = null;
        armature.ComputeBindMatrices();
        OnArmatureModified?.Invoke();
    }

    private void CancelTransform(Armature armature)
    {
        if (_isExtruding && _extrudedBone != null)
        {
            // Remove the extruded bone entirely
            armature.RemoveBone(_extrudedBone);
            SelectedBoneId = _extrudedBone.Parent?.Id ?? -1;
            IsTailSelected = true;
            _extrudedBone = null;
        }
        else
        {
            var bone = armature.FindBone(SelectedBoneId);
            if (bone != null)
            {
                if (IsTailSelected)
                    bone.TailPosition = _startPosition;
                else
                    bone.HeadPosition = _startPosition;
            }
        }

        armature.ComputeBindMatrices();
        OnArmatureModified?.Invoke();
        IsTransforming = false;
        _isExtruding = false;
        AxisConstraint = null;
    }

    private static float RayPointDistance(Vector3 rayOrigin, Vector3 rayDir, Vector3 point)
    {
        var w = point - rayOrigin;
        float t = Vector3.Dot(w, rayDir);
        if (t < 0f) t = 0f;
        var closestOnRay = rayOrigin + rayDir * t;
        return Vector3.Distance(closestOnRay, point);
    }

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
