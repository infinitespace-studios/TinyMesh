using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

public class Bone
{
    public int Id { get; set; }
    public string Name { get; set; }
    public Bone Parent { get; set; }
    public List<Bone> Children { get; } = new();

    // Bind pose (rest position)
    public Vector3 HeadPosition { get; set; }      // Joint start in armature space
    public Vector3 TailPosition { get; set; }      // Joint end in armature space
    public Quaternion BindRotation { get; set; } = Quaternion.Identity;
    public Matrix BindMatrix { get; set; } = Matrix.Identity;         // Local-to-armature-space in bind pose
    public Matrix InverseBindMatrix { get; set; } = Matrix.Identity;  // Armature-to-bone-space (for skinning)

    // Current pose (animated/user-posed)
    public Quaternion PoseRotation { get; set; } = Quaternion.Identity;
    public Vector3 PoseTranslation { get; set; } = Vector3.Zero;
    public Vector3 PoseScale { get; set; } = Vector3.One;
    public Matrix PoseMatrix { get; set; } = Matrix.Identity;         // Current world-space pose matrix

    public float Length => Vector3.Distance(HeadPosition, TailPosition);

    public Bone(int id, string name)
    {
        Id = id;
        Name = name;
    }
}
