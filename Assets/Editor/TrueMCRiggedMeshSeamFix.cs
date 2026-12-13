using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fixes split centerline seam vertices and mismatched left/right thigh bone weights
/// on Assets/Characters/TrueMCRigged.fbx so the pants crotch and fingertip UV seams
/// never tear open during wide combat stances or animations.
/// </summary>
public sealed class TrueMCRiggedMeshSeamFix : AssetPostprocessor
{
    private const string TargetAssetPath = "Assets/Characters/TrueMCRigged.fbx";

    private void OnPostprocessModel(GameObject root)
    {
        if (assetPath != TargetAssetPath || root == null)
        {
            return;
        }

        var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var smr in smrs)
        {
            if (smr == null || smr.sharedMesh == null) continue;
            FixSeamWeightsAndPositions(smr, root.transform);
        }
    }

    private static void FixSeamWeightsAndPositions(SkinnedMeshRenderer smr, Transform rootTransform)
    {
        Mesh mesh = smr.sharedMesh;
        Vector3[] verts = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        if (verts == null || weights == null || verts.Length == 0 || weights.Length != verts.Length)
        {
            return;
        }

        int n = verts.Length;
        Vector3[] rootPos = new Vector3[n];
        Matrix4x4 toRoot = rootTransform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
        Matrix4x4 fromRoot = toRoot.inverse;
        for (int i = 0; i < n; i++)
        {
            rootPos[i] = toRoot.MultiplyPoint3x4(verts[i]);
        }

        // Spatial grid with 2mm cell size to find coincident seam vertices quickly
        const float cellSize = 0.002f;
        const float globalSeamDistSq = 0.0008f * 0.0008f;  // 0.8mm everywhere (catches +/-0.2mm split seams)
        const float crotchSeamDistSq = 0.0020f * 0.0020f;  // 2.0mm along pants centerline seam (catches 1.4mm fly gap)

        var grid = new Dictionary<(int, int, int), List<int>>(n);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = rootPos[i];
            var key = (
                Mathf.FloorToInt(p.x / cellSize),
                Mathf.FloorToInt(p.y / cellSize),
                Mathf.FloorToInt(p.z / cellSize));
            if (!grid.TryGetValue(key, out var list))
            {
                list = new List<int>(4);
                grid[key] = list;
            }
            list.Add(i);
        }

        // Union-Find to cluster seam vertices that should move identically
        int[] parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int a, int b)
        {
            int ra = Find(a);
            int rb = Find(b);
            if (ra != rb) parent[rb] = ra;
        }

        for (int i = 0; i < n; i++)
        {
            Vector3 pi = rootPos[i];
            bool inCrotchCenterline = Mathf.Abs(pi.x) < 0.005f && pi.y > 0.78f && pi.y < 1.06f;
            float maxDistSq = inCrotchCenterline ? crotchSeamDistSq : globalSeamDistSq;

            int cx = Mathf.FloorToInt(pi.x / cellSize);
            int cy = Mathf.FloorToInt(pi.y / cellSize);
            int cz = Mathf.FloorToInt(pi.z / cellSize);

            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue((cx + dx, cy + dy, cz + dz), out var bucket)) continue;
                for (int k = 0; k < bucket.Count; k++)
                {
                    int j = bucket[k];
                    if (j <= i) continue;
                    Vector3 diff = pi - rootPos[j];
                    if (diff.sqrMagnitude <= maxDistSq)
                    {
                        Union(i, j);
                    }
                }
            }
        }

        var clusters = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++)
        {
            int r = Find(i);
            if (!clusters.TryGetValue(r, out var list))
            {
                list = new List<int>(4);
                clusters[r] = list;
            }
            list.Add(i);
        }

        bool modified = false;
        var boneAccum = new Dictionary<int, float>(8);
        var sortedBones = new List<KeyValuePair<int, float>>(8);

        foreach (var kv in clusters)
        {
            List<int> group = kv.Value;
            if (group.Count < 2) continue;

            // Check if this cluster has either position discrepancy or bone weight discrepancy
            bool needFix = false;
            Vector3 p0 = rootPos[group[0]];
            BoneWeight w0 = weights[group[0]];
            for (int i = 1; i < group.Count; i++)
            {
                int idx = group[i];
                if ((rootPos[idx] - p0).sqrMagnitude > 1e-10f || !WeightsNearlyEqual(w0, weights[idx]))
                {
                    needFix = true;
                    break;
                }
            }
            if (!needFix) continue;

            // 1. Snap all vertices in the seam cluster to their exact average position
            Vector3 avgRootPos = Vector3.zero;
            boneAccum.Clear();
            for (int i = 0; i < group.Count; i++)
            {
                int idx = group[i];
                avgRootPos += rootPos[idx];
                AccumulateWeight(boneAccum, weights[idx]);
            }
            avgRootPos /= group.Count;
            Vector3 avgLocalPos = fromRoot.MultiplyPoint3x4(avgRootPos);

            // 2. Build unified top-4 normalized BoneWeight
            sortedBones.Clear();
            foreach (var b in boneAccum)
            {
                if (b.Value > 1e-5f) sortedBones.Add(b);
            }
            sortedBones.Sort((a, b) => b.Value.CompareTo(a.Value));

            int count = Mathf.Min(4, sortedBones.Count);
            float totalW = 0f;
            for (int i = 0; i < count; i++) totalW += sortedBones[i].Value;

            var unified = new BoneWeight();
            if (totalW > 1e-5f)
            {
                if (count > 0) { unified.boneIndex0 = sortedBones[0].Key; unified.weight0 = sortedBones[0].Value / totalW; }
                if (count > 1) { unified.boneIndex1 = sortedBones[1].Key; unified.weight1 = sortedBones[1].Value / totalW; }
                if (count > 2) { unified.boneIndex2 = sortedBones[2].Key; unified.weight2 = sortedBones[2].Value / totalW; }
                if (count > 3) { unified.boneIndex3 = sortedBones[3].Key; unified.weight3 = sortedBones[3].Value / totalW; }
            }
            else
            {
                unified = w0;
            }

            for (int i = 0; i < group.Count; i++)
            {
                int idx = group[i];
                verts[idx] = avgLocalPos;
                weights[idx] = unified;
            }
            modified = true;
        }

        if (modified)
        {
            mesh.vertices = verts;
            mesh.boneWeights = weights;
            mesh.RecalculateBounds();
        }
    }

    private static void AccumulateWeight(Dictionary<int, float> accum, BoneWeight bw)
    {
        if (bw.weight0 > 0f) { accum.TryGetValue(bw.boneIndex0, out float v); accum[bw.boneIndex0] = v + bw.weight0; }
        if (bw.weight1 > 0f) { accum.TryGetValue(bw.boneIndex1, out float v); accum[bw.boneIndex1] = v + bw.weight1; }
        if (bw.weight2 > 0f) { accum.TryGetValue(bw.boneIndex2, out float v); accum[bw.boneIndex2] = v + bw.weight2; }
        if (bw.weight3 > 0f) { accum.TryGetValue(bw.boneIndex3, out float v); accum[bw.boneIndex3] = v + bw.weight3; }
    }

    private static bool WeightsNearlyEqual(BoneWeight a, BoneWeight b)
    {
        return a.boneIndex0 == b.boneIndex0 && Mathf.Abs(a.weight0 - b.weight0) < 0.001f
            && a.boneIndex1 == b.boneIndex1 && Mathf.Abs(a.weight1 - b.weight1) < 0.001f
            && a.boneIndex2 == b.boneIndex2 && Mathf.Abs(a.weight2 - b.weight2) < 0.001f
            && a.boneIndex3 == b.boneIndex3 && Mathf.Abs(a.weight3 - b.weight3) < 0.001f;
    }
}
