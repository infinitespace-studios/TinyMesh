using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.Editor.Texturing;

/// <summary>
/// Automatic vertex weight assignment based on bone proximity.
/// Uses an envelope/distance method: closer bones get higher weights.
/// </summary>
public static class AutoWeights
{
    /// <summary>
    /// Generate weights for all (or selected) vertices based on distance to bone segments.
    /// </summary>
    /// <param name="mesh">The mesh to assign weights to</param>
    /// <param name="armature">The armature with bones</param>
    /// <param name="vertexIds">Optional subset of vertex IDs to process. Null = all vertices.</param>
    /// <param name="falloff">Controls how quickly influence drops with distance (higher = sharper falloff)</param>
    public static void Generate(HalfEdgeMesh mesh, Armature armature,
        HashSet<int> vertexIds = null, float falloff = 2.0f)
    {
        if (armature == null || armature.Bones.Count == 0) return;

        foreach (var vertex in mesh.Vertices)
        {
            if (vertexIds != null && !vertexIds.Contains(vertex.Id))
                continue;

            var bw = new BoneWeight();

            if (armature.Bones.Count == 1)
            {
                bw.SetWeight(armature.Bones[0].Id, 1.0f);
            }
            else
            {
                var weights = new List<(int boneId, float weight)>();

                foreach (var bone in armature.Bones)
                {
                    float dist = DistanceToSegment(vertex.Position,
                        bone.HeadPosition, bone.TailPosition);
                    float invDist = 1.0f / MathF.Max(dist, 0.0001f);
                    float w = MathF.Pow(invDist, falloff);
                    weights.Add((bone.Id, w));
                }

                weights.Sort((a, b) => b.weight.CompareTo(a.weight));

                float total = 0f;
                int count = Math.Min(4, weights.Count);
                for (int i = 0; i < count; i++)
                    total += weights[i].weight;

                for (int i = 0; i < count; i++)
                {
                    float normalized = weights[i].weight / total;
                    bw.SetWeight(weights[i].boneId, normalized);
                }
            }

            bw.Normalize();
            mesh.VertexWeights[vertex.Id] = bw;
        }
    }

    /// <summary>
    /// Compute minimum distance from a point to a line segment.
    /// </summary>
    private static float DistanceToSegment(Vector3 point, Vector3 segA, Vector3 segB)
    {
        var ab = segB - segA;
        float lengthSq = ab.LengthSquared();

        if (lengthSq < 0.0001f)
            return Vector3.Distance(point, segA);

        float t = MathHelper.Clamp(Vector3.Dot(point - segA, ab) / lengthSq, 0f, 1f);
        Vector3 closest = segA + ab * t;
        return Vector3.Distance(point, closest);
    }
}
