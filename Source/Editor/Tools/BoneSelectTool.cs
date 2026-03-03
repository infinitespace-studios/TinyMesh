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

public class BoneSelectTool : ITool
{
    public string Name => "Bone Select";
    public bool IsActive { get; private set; }

    private Viewport _viewport;
    public int SelectedBoneId { get; set; } = -1;

    public void SetViewport(Viewport viewport) => _viewport = viewport;
    public void OnActivate() => IsActive = true;
    public void OnDeactivate() => IsActive = false;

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
        if (armature == null || armature.Bones.Count == 0) return;

        if (input.IsMouseButtonPressed(MouseButton.Left))
        {
            var ray = RayCaster.ScreenToWorldRay(input.MousePosition, camera.View, camera.Projection, _viewport);

            // Transform ray to local space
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

                if (dist < threshold && dist < closestDist)
                {
                    // Use ray parameter for depth sorting
                    var boneCenter = (bone.HeadPosition + bone.TailPosition) * 0.5f;
                    float rayT = Vector3.Dot(boneCenter - localOrigin, localDir);
                    if (rayT > 0f && rayT < closestDist)
                    {
                        closestDist = rayT;
                        closestBoneId = bone.Id;
                    }
                }
            }

            SelectedBoneId = closestBoneId;
        }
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
