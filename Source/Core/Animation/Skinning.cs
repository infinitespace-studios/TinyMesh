using System;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Core.Animation;

/// <summary>
/// CPU-side mesh skinning: deforms vertex positions based on bone weights and armature pose.
/// </summary>
public static class Skinning
{
    /// <summary>
    /// Compute skinned vertex positions from the bind-pose mesh and current armature pose.
    /// Returns an array indexed by vertex.Id containing the deformed world-space positions.
    /// Vertices without weights are returned at their original positions.
    /// </summary>
    public static Vector3[] ComputeSkinnedPositions(HalfEdgeMesh mesh, Armature armature)
    {
        if (mesh == null) throw new ArgumentNullException(nameof(mesh));
        if (armature == null) throw new ArgumentNullException(nameof(armature));

        // Pre-compute skinning matrices: poseMatrix * inverseBindMatrix for each bone
        var skinMatrices = new Matrix[armature.Bones.Count];
        for (int i = 0; i < armature.Bones.Count; i++)
        {
            var bone = armature.Bones[i];
            skinMatrices[bone.Id] = bone.InverseBindMatrix * bone.PoseMatrix;
        }

        // Find max vertex ID to size the output array
        int maxId = 0;
        foreach (var v in mesh.Vertices)
            if (v.Id > maxId) maxId = v.Id;

        var result = new Vector3[maxId + 1];

        foreach (var vertex in mesh.Vertices)
        {
            if (mesh.VertexWeights.TryGetValue(vertex.Id, out var bw))
            {
                var skinned = Vector3.Zero;

                if (bw.Weight0 > 0f && bw.BoneIndex0 < skinMatrices.Length)
                    skinned += Vector3.Transform(vertex.Position, skinMatrices[bw.BoneIndex0]) * bw.Weight0;
                if (bw.Weight1 > 0f && bw.BoneIndex1 < skinMatrices.Length)
                    skinned += Vector3.Transform(vertex.Position, skinMatrices[bw.BoneIndex1]) * bw.Weight1;
                if (bw.Weight2 > 0f && bw.BoneIndex2 < skinMatrices.Length)
                    skinned += Vector3.Transform(vertex.Position, skinMatrices[bw.BoneIndex2]) * bw.Weight2;
                if (bw.Weight3 > 0f && bw.BoneIndex3 < skinMatrices.Length)
                    skinned += Vector3.Transform(vertex.Position, skinMatrices[bw.BoneIndex3]) * bw.Weight3;

                result[vertex.Id] = skinned;
            }
            else
            {
                result[vertex.Id] = vertex.Position;
            }
        }

        return result;
    }

    /// <summary>
    /// Apply skinned positions to mesh vertices using bind-pose positions as input.
    /// Useful for partial updates when only some bones have changed.
    /// </summary>
    public static void ApplySkinnedPositions(HalfEdgeMesh mesh, Armature armature, Vector3[] bindPositions)
    {
        if (mesh == null || armature == null || bindPositions == null) return;

        var skinMatrices = new Matrix[armature.Bones.Count];
        for (int i = 0; i < armature.Bones.Count; i++)
        {
            var bone = armature.Bones[i];
            skinMatrices[bone.Id] = bone.InverseBindMatrix * bone.PoseMatrix;
        }

        foreach (var vertex in mesh.Vertices)
        {
            if (vertex.Id >= bindPositions.Length) continue;

            if (mesh.VertexWeights.TryGetValue(vertex.Id, out var bw))
            {
                var original = bindPositions[vertex.Id];
                var skinned = Vector3.Zero;

                if (bw.Weight0 > 0f && bw.BoneIndex0 < skinMatrices.Length)
                    skinned += Vector3.Transform(original, skinMatrices[bw.BoneIndex0]) * bw.Weight0;
                if (bw.Weight1 > 0f && bw.BoneIndex1 < skinMatrices.Length)
                    skinned += Vector3.Transform(original, skinMatrices[bw.BoneIndex1]) * bw.Weight1;
                if (bw.Weight2 > 0f && bw.BoneIndex2 < skinMatrices.Length)
                    skinned += Vector3.Transform(original, skinMatrices[bw.BoneIndex2]) * bw.Weight2;
                if (bw.Weight3 > 0f && bw.BoneIndex3 < skinMatrices.Length)
                    skinned += Vector3.Transform(original, skinMatrices[bw.BoneIndex3]) * bw.Weight3;

                vertex.Position = skinned;
            }
        }
    }
}
