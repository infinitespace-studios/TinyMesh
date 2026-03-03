using System;
using Microsoft.Xna.Framework;

namespace TinyMesh.Core.Mesh;

/// Per-vertex bone influence weights. Supports up to 4 bones per vertex.
public struct BoneWeight
{
    public int BoneIndex0, BoneIndex1, BoneIndex2, BoneIndex3;
    public float Weight0, Weight1, Weight2, Weight3;

    public BoneWeight(int boneIndex, float weight)
    {
        BoneIndex0 = boneIndex;
        Weight0 = weight;
        BoneIndex1 = BoneIndex2 = BoneIndex3 = 0;
        Weight1 = Weight2 = Weight3 = 0f;
    }

    /// Normalize weights so they sum to 1.0.
    public void Normalize()
    {
        float total = Weight0 + Weight1 + Weight2 + Weight3;
        if (total > 1e-6f)
        {
            float inv = 1f / total;
            Weight0 *= inv;
            Weight1 *= inv;
            Weight2 *= inv;
            Weight3 *= inv;
        }
        else
        {
            Weight0 = 1f;
            Weight1 = Weight2 = Weight3 = 0f;
        }
    }

    /// Add or update weight for a specific bone index.
    /// If the bone is already present, updates its weight.
    /// If not, replaces the smallest weight if the new weight is larger.
    public void SetWeight(int boneIndex, float weight)
    {
        // Check if bone already assigned
        if (BoneIndex0 == boneIndex) { Weight0 = weight; return; }
        if (BoneIndex1 == boneIndex) { Weight1 = weight; return; }
        if (BoneIndex2 == boneIndex) { Weight2 = weight; return; }
        if (BoneIndex3 == boneIndex) { Weight3 = weight; return; }

        // Find slot with smallest weight and replace if new weight is larger
        float minWeight = Weight0;
        int minSlot = 0;
        if (Weight1 < minWeight) { minWeight = Weight1; minSlot = 1; }
        if (Weight2 < minWeight) { minWeight = Weight2; minSlot = 2; }
        if (Weight3 < minWeight) { minWeight = Weight3; minSlot = 3; }

        if (weight > minWeight)
        {
            switch (minSlot)
            {
                case 0: BoneIndex0 = boneIndex; Weight0 = weight; break;
                case 1: BoneIndex1 = boneIndex; Weight1 = weight; break;
                case 2: BoneIndex2 = boneIndex; Weight2 = weight; break;
                case 3: BoneIndex3 = boneIndex; Weight3 = weight; break;
            }
        }
    }

    /// Get the weight for a specific bone index. Returns 0 if not found.
    public readonly float GetWeight(int boneIndex)
    {
        if (BoneIndex0 == boneIndex) return Weight0;
        if (BoneIndex1 == boneIndex) return Weight1;
        if (BoneIndex2 == boneIndex) return Weight2;
        if (BoneIndex3 == boneIndex) return Weight3;
        return 0f;
    }

    /// Get all bone indices and weights as arrays.
    public readonly void GetIndicesAndWeights(out int[] indices, out float[] weights)
    {
        indices = new[] { BoneIndex0, BoneIndex1, BoneIndex2, BoneIndex3 };
        weights = new[] { Weight0, Weight1, Weight2, Weight3 };
    }
}
