using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class Armature
{
    public string Name { get; set; }
    public List<Bone> Bones { get; } = new();
    private int _nextBoneId;

    public Bone RootBone => Bones.FirstOrDefault(b => b.Parent == null);

    public Armature(string name = "Armature")
    {
        Name = name;
    }

    public Bone AddBone(string name, Vector3 head, Vector3 tail, Bone parent = null)
    {
        var bone = new Bone(_nextBoneId++, name)
        {
            HeadPosition = head,
            TailPosition = tail,
            Parent = parent
        };

        parent?.Children.Add(bone);
        Bones.Add(bone);
        return bone;
    }

    public Bone FindBone(string name)
    {
        return Bones.FirstOrDefault(b => b.Name == name);
    }

    public Bone FindBone(int id)
    {
        return Bones.FirstOrDefault(b => b.Id == id);
    }

    public void RemoveBone(Bone bone)
    {
        // Reparent children to bone's parent
        foreach (var child in bone.Children.ToList())
        {
            child.Parent = bone.Parent;
            bone.Parent?.Children.Add(child);
        }
        bone.Parent?.Children.Remove(bone);
        Bones.Remove(bone);
    }

    /// <summary>
    /// Compute bind matrices for all bones from their head/tail positions.
    /// Call this after setting up the bone hierarchy.
    /// </summary>
    public void ComputeBindMatrices()
    {
        foreach (var bone in Bones)
        {
            var dir = bone.TailPosition - bone.HeadPosition;
            if (dir.LengthSquared() < 1e-8f)
                dir = Vector3.UnitY;
            else
                dir.Normalize();

            // Build bind matrix: translation to head position with orientation along bone direction
            var up = MathF.Abs(Vector3.Dot(dir, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
            var right = Vector3.Normalize(Vector3.Cross(up, dir));
            up = Vector3.Cross(dir, right);

            bone.BindMatrix = new Matrix(
                right.X, right.Y, right.Z, 0,
                dir.X, dir.Y, dir.Z, 0,
                up.X, up.Y, up.Z, 0,
                bone.HeadPosition.X, bone.HeadPosition.Y, bone.HeadPosition.Z, 1
            );
            bone.InverseBindMatrix = Matrix.Invert(bone.BindMatrix);
            bone.BindRotation = Quaternion.CreateFromRotationMatrix(bone.BindMatrix);
        }
    }

    /// <summary>
    /// Compute current pose matrices recursively from root.
    /// Must be called after modifying PoseRotation/PoseTranslation/PoseScale on any bone.
    /// </summary>
    public void ComputePoseMatrices()
    {
        var roots = Bones.Where(b => b.Parent == null);
        foreach (var root in roots)
            ComputePoseRecursive(root, Matrix.Identity);
    }

    private void ComputePoseRecursive(Bone bone, Matrix parentPose)
    {
        var localPose = Matrix.CreateScale(bone.PoseScale)
                      * Matrix.CreateFromQuaternion(bone.PoseRotation)
                      * Matrix.CreateTranslation(bone.HeadPosition + bone.PoseTranslation);

        bone.PoseMatrix = localPose * parentPose;

        foreach (var child in bone.Children)
            ComputePoseRecursive(child, bone.PoseMatrix);
    }

    /// <summary>
    /// Reset all bones to bind pose.
    /// </summary>
    public void ResetPose()
    {
        foreach (var bone in Bones)
        {
            bone.PoseRotation = Quaternion.Identity;
            bone.PoseTranslation = Vector3.Zero;
            bone.PoseScale = Vector3.One;
        }
        ComputePoseMatrices();
    }
}
