using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Zenith.Editor
{
    public static class Stage1Zone2ReworkSetup
    {
        private const string MatDir = "Assets/Materials/Stage1";
        private const string ChunksDir = "Assets/Materials/Stage1/Zone2_GrassChunks";

        private const string LPWPrefabDir = "Assets/MapAssets/Nicrom/Shaders/Wind/Prefabs/";
        private const string SNPPrefabDir = "Assets/MapAssets/SimpleNaturePack/Prefabs/";
        private const string KayKitBossDir = "Assets/Boss/Environment/KayKit/";
        private const string KayKitDungeonDir = "Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/";
        private const string TeahouseDir = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/";
        private const string WuxiaInnDir = "Assets/MapAssets/Wuxia_Inn/Exports/FBX/";

        private const string VefectsFireSmallPath = "Assets/MapAssets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Small_Smoke.prefab";
        private const string VefectsFireMedPath = "Assets/MapAssets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Medium_Smoke.prefab";
        private const string GreenLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/GreenLeafFall.prefab";
        private const string RedLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/RedLeafFall.prefab";
        private const string YellowLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/YellowLeafFall.prefab";

        private static readonly string[] RockFbxPaths =
        {
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Small_Rock_000.fbx",
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Small_Rock_001.fbx",
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Small_Rock_002.fbx"
        };

        private static readonly string[] RockCldPaths =
        {
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Custom_Colliders/Small_Rock_000_CLD.fbx",
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Custom_Colliders/Small_Rock_001_CLD.fbx",
            "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Models/Custom_Colliders/Small_Rock_002_CLD.fbx"
        };

        private sealed class SourceMeshData
        {
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Vector2[] UVs;
            public int[] Triangles;
            public float MinY;
            public float HeightSpan;
        }

        private sealed class ChunkMeshBuilder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(8192);
            public readonly List<Vector3> Normals = new List<Vector3>(8192);
            public readonly List<Vector2> UVs = new List<Vector2>(8192);
            public readonly List<Color> Colors = new List<Color>(8192);
            public readonly List<int> Triangles = new List<int>(16384);
            public int TuftCount;

            public void Append(
                SourceMeshData src,
                Vector3 worldPos,
                Quaternion rotation,
                Vector3 scale,
                float randPhase,
                float patchVar,
                float windFlex)
            {
                int baseIndex = Vertices.Count;
                Vector3[] sVerts = src.Vertices;
                Vector3[] sNorms = src.Normals;
                Vector2[] sUVs = src.UVs;
                int[] sTris = src.Triangles;

                float invH = 1f / Mathf.Max(0.05f, src.HeightSpan);
                bool hasNorm = sNorms != null && sNorms.Length == sVerts.Length;
                bool hasUV = sUVs != null && sUVs.Length == sVerts.Length;

                for (int i = 0; i < sVerts.Length; i++)
                {
                    Vector3 v = Vector3.Scale(sVerts[i], scale);
                    Vertices.Add(worldPos + rotation * v);

                    Vector3 n = hasNorm ? (rotation * sNorms[i]).normalized : Vector3.up;
                    Normals.Add(n);
                    UVs.Add(hasUV ? sUVs[i] : Vector2.zero);

                    float hNorm = Mathf.Clamp01((sVerts[i].y - src.MinY) * invH);
                    Colors.Add(new Color(hNorm, randPhase, patchVar, windFlex));
                }

                for (int i = 0; i < sTris.Length; i++)
                {
                    Triangles.Add(baseIndex + sTris[i]);
                }

                TuftCount++;
            }

            public Mesh BuildMeshAsset(string meshName)
            {
                var mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, UVs);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Triangles, 0, true);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        [MenuItem("Zenith/Zone 2/Apply Zone 2 Rework")]
        public static void ApplyFromMenu()
        {
            string report = Apply();
            Debug.Log("[Stage1Zone2ReworkSetup] " + report);
        }

        public static string RebuildGrassFieldOnly()
        {
            GameObject stageRoot = GameObject.Find("Stage1_MountainForest")
                ?? throw new InvalidOperationException("Stage1_MountainForest not found.");
            GameObject terrainGo = GameObject.Find("OpenWorldValleyTerrain")
                ?? throw new InvalidOperationException("OpenWorldValleyTerrain not found.");
            var terrainCollider = terrainGo.GetComponent<MeshCollider>();
            var terrainFilter = terrainGo.GetComponent<MeshFilter>();
            if (terrainCollider == null || terrainFilter == null || terrainFilter.sharedMesh == null)
            {
                throw new InvalidOperationException("OpenWorldValleyTerrain requires a MeshCollider and sharedMesh.");
            }
            EnsureFolder(MatDir);
            EnsureFolder(ChunksDir);

            Mesh terrainMesh = terrainFilter.sharedMesh;
            List<Bounds> waterExclusions = CollectWaterAndBridgeExclusions();
            Material grassMat = Load<Material>(MatDir + "/Stage1_SNP_GrassField.mat");
            Material flowerMat = Load<Material>(MatDir + "/Stage1_SNP_FlowerField.mat");
            var grassCounts = BuildAdditiveGrassAndFlowerChunks(
                stageRoot.transform, terrainCollider, terrainMesh.triangles, terrainMesh.colors, waterExclusions, grassMat, flowerMat);
            return $"GrassFieldRebuilt: grass02={grassCounts.grass02}, grass01={grassCounts.grass01}, flowers={grassCounts.flowers}, grassChunks={grassCounts.grassChunks}, flowerChunks={grassCounts.flowerChunks}";
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play Mode before applying Zone 2 rework.");
            }

            GameObject stageRoot = GameObject.Find("Stage1_MountainForest")
                ?? throw new InvalidOperationException("Stage1_MountainForest not found.");
            GameObject terrainGo = GameObject.Find("OpenWorldValleyTerrain")
                ?? throw new InvalidOperationException("OpenWorldValleyTerrain not found.");

            var terrainCollider = terrainGo.GetComponent<MeshCollider>();
            var terrainFilter = terrainGo.GetComponent<MeshFilter>();
            if (terrainCollider == null || terrainFilter == null || terrainFilter.sharedMesh == null)
            {
                throw new InvalidOperationException("OpenWorldValleyTerrain requires a MeshCollider and sharedMesh.");
            }

            Mesh terrainMesh = terrainFilter.sharedMesh;
            int[] terrainTris = terrainMesh.triangles;
            Color[] terrainColors = terrainMesh.colors;

            EnsureFolder(MatDir);
            EnsureFolder(ChunksDir);

            // Phase 1: Remove ONLY Zone 2 bamboo (strictly preserves all non-bamboo objects & Zone 1)
            int bambooRemoved = RemoveZone2Bamboo(stageRoot.transform);
            Physics.SyncTransforms();

            List<Bounds> waterExclusions = CollectWaterAndBridgeExclusions();

            // Phase 2: Additive Stylized Cliff Crags & Creek Boulders
            Material rockGrayMat = Load<Material>(MatDir + "/Stage1_StylizedRock_Gray.mat");
            Material rockBrownMat = Load<Material>(MatDir + "/Stage1_StylizedRock_Brown.mat");
            var rockCounts = BuildAdditiveRockCrags(
                stageRoot.transform, terrainCollider, terrainTris, terrainColors, waterExclusions, rockGrayMat, rockBrownMat);
            Physics.SyncTransforms();

            // Phase 3: Additive Ridge-Top Silhouette Forest & 4 Autumn Crimson Hero Landmark Trees
            var treeCounts = BuildHorizonAndHeroTrees(
                stageRoot.transform, terrainCollider, terrainTris, terrainColors, waterExclusions);
            Physics.SyncTransforms();

            // Phase 4: Additive Curated Zone 2 Storytelling POIs (fixed lantern arms, solid colliders, URP materials)
            int poiPropCount = BuildZone2POIs(stageRoot.transform, terrainCollider);
            Physics.SyncTransforms();

            // Phase 5: Additive Dense SimpleNaturePack Grass & Wildflower Chunks (excludes trails, water, teahouse, props)
            Material grassMat = Load<Material>(MatDir + "/Stage1_SNP_GrassField.mat");
            Material flowerMat = Load<Material>(MatDir + "/Stage1_SNP_FlowerField.mat");
            var grassCounts = BuildAdditiveGrassAndFlowerChunks(
                stageRoot.transform, terrainCollider, terrainTris, terrainColors, waterExclusions, grassMat, flowerMat);

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            var sb = new StringBuilder();
            sb.AppendLine($"BambooRemoved={bambooRemoved}");
            sb.AppendLine($"RockCrags: cliffRocks={rockCounts.cliffRocks}, creekAndBaseBoulders={rockCounts.boulders}");
            sb.AppendLine($"Trees: ridgeTrees={treeCounts.ridgeTrees}, heroCrimsonTrees={treeCounts.heroTrees}");
            sb.AppendLine($"POIs: totalPlacedProps={poiPropCount}");
            sb.AppendLine($"GrassField: grass02={grassCounts.grass02}, grass01={grassCounts.grass01}, flowers={grassCounts.flowers}, grassChunks={grassCounts.grassChunks}, flowerChunks={grassCounts.flowerChunks}");
            sb.AppendLine($"isDirty={scene.isDirty}");
            return sb.ToString();
        }

        // ---------------------------------------------------------------------
        // Phase 1: Remove Zone 2 Bamboo Only
        // ---------------------------------------------------------------------

        private static int RemoveZone2Bamboo(Transform stageRoot)
        {
            int removed = 0;

            string[] teahouseBamboo =
            {
                "03_ArchitectureAndLandmarks/AbandonedTeahouse/Bamboo_OuterL",
                "03_ArchitectureAndLandmarks/AbandonedTeahouse/Bamboo_OuterR"
            };
            foreach (string rel in teahouseBamboo)
            {
                Transform t = stageRoot.Find(rel);
                if (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
            }

            Transform folRoot = stageRoot.Find("04_FoliageAndTrees");
            if (folRoot != null)
            {
                var toDestroy = new List<GameObject>();
                foreach (Transform sub in folRoot)
                {
                    if (sub.name.StartsWith("Zone1_", StringComparison.Ordinal) ||
                        sub.name.StartsWith("Zone2_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (Transform item in sub)
                    {
                        if (item.name.IndexOf("Bamboo", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Vector3 p = item.position;
                            if (p.x >= -196f && p.x <= -54f && p.z >= -162f && p.z <= -10f)
                            {
                                toDestroy.Add(item.gameObject);
                            }
                        }
                    }
                }

                for (int i = 0; i < toDestroy.Count; i++)
                {
                    Object.DestroyImmediate(toDestroy[i]);
                    removed++;
                }
            }

            return removed;
        }

        // ---------------------------------------------------------------------
        // Phase 2: Additive Stylized Cliff Crags & Creek Boulders
        // ---------------------------------------------------------------------

        private static (int cliffRocks, int boulders) BuildAdditiveRockCrags(
            Transform stageRoot,
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material rockGrayMat,
            Material rockBrownMat)
        {
            Transform cliffsRoot = stageRoot.Find("02_CliffsAndBoundaries")
                ?? throw new InvalidOperationException("02_CliffsAndBoundaries not found.");

            Transform old = cliffsRoot.Find("Zone2_StylizedRockCrags");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var container = new GameObject("Zone2_StylizedRockCrags");
            container.transform.SetParent(cliffsRoot, false);

            Mesh[] rockMeshes = new Mesh[3];
            Mesh[] rockClds = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                rockMeshes[i] = LoadMeshFromAsset(RockFbxPaths[i]);
                rockClds[i] = LoadMeshFromAsset(RockCldPaths[i]);
                if (rockMeshes[i] == null || rockClds[i] == null)
                {
                    throw new InvalidOperationException("Failed to load Stylized Rocks Sample meshes/colliders.");
                }
            }

            var rng = new System.Random(202612102);
            var placedClusterCenters = new List<Vector2>();
            int cliffClusterCount = 0;
            int cliffRockCount = 0;
            int boulderCount = 0;

            // Tier 1: Hillside & Canyon Rim Cliff Crags with strict 4-corner grounding
            for (int attempt = 0; attempt < 1300 && cliffClusterCount < 30; attempt++)
            {
                float x = Mathf.Lerp(-202f, -56f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-164f, -18f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 2.5f)) continue;

                bool tooClose = false;
                for (int c = 0; c < placedClusterCenters.Count; c++)
                {
                    if (Vector2.Distance(placedClusterCenters[c], new Vector2(x, z)) < 14.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;

                if (blockY > pt.y + 0.12f) continue;
                bool isHillside = pt.y > 5.5f || (norm.y < 0.86f && norm.y > 0.64f);
                if (!isHillside || norm.y < 0.64f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.15f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 1.2f, 3.6f, terrainCollider, container.transform)) continue;

                int pieces = rng.Next(2, 4);
                bool anyPlaced = false;
                for (int p = 0; p < pieces; p++)
                {
                    float ox = x + (float)(rng.NextDouble() * 3.8 - 1.9);
                    float oz = z + (float)(rng.NextDouble() * 3.8 - 1.9);
                    if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, ox, oz, out Vector3 pPt, out Vector3 pNorm, out Color pSplat, out float pBlockY))
                        continue;
                    if (pBlockY > pPt.y + 0.12f || pSplat.r >= 0.08f || pSplat.g >= 0.08f || pSplat.a >= 0.15f) continue;

                    int variant = rng.Next(0, 3);
                    float sx = Mathf.Lerp(2.4f, 4.8f, (float)rng.NextDouble());
                    float sy = Mathf.Lerp(2.2f, 4.4f, (float)rng.NextDouble());
                    float sz = Mathf.Lerp(2.4f, 4.8f, (float)rng.NextDouble());

                    // Sample 4 perimeter corners so downhill edges never overhang or float
                    float perimR = Mathf.Max(sx, sz) * 0.85f;
                    float minEdgeY = pPt.y;
                    for (int k = 0; k < 4; k++)
                    {
                        float dx = k == 0 ? perimR : (k == 1 ? -perimR : 0f);
                        float dz = k == 2 ? perimR : (k == 3 ? -perimR : 0f);
                        if (TrySampleTerrain(terrainCollider, terrainTris, terrainColors, ox + dx, oz + dz, out Vector3 edgePt, out _, out _, out _))
                        {
                            if (edgePt.y < minEdgeY) minEdgeY = edgePt.y;
                        }
                    }

                    if (pPt.y - minEdgeY > sy * 0.95f) continue;

                    float anchoredY = Mathf.Min(pPt.y - 0.55f, minEdgeY - 0.25f);
                    Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, pNorm), 0.55f);
                    Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

                    var rockGo = new GameObject($"Z2_HillCrag_{(cliffClusterCount + 1):00}_{p}");
                    rockGo.transform.SetParent(container.transform, false);
                    rockGo.transform.position = new Vector3(ox, anchoredY, oz);
                    rockGo.transform.rotation = tilt * yaw;
                    rockGo.transform.localScale = new Vector3(sx, sy, sz);

                    rockGo.AddComponent<MeshFilter>().sharedMesh = rockMeshes[variant];
                    rockGo.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.72 ? rockGrayMat : rockBrownMat;
                    rockGo.AddComponent<MeshCollider>().sharedMesh = rockClds[variant];

                    cliffRockCount++;
                    anyPlaced = true;
                }

                if (anyPlaced)
                {
                    placedClusterCenters.Add(new Vector2(x, z));
                    cliffClusterCount++;
                }
            }

            // Tier 2A: West Creek Grotto & Bank Boulders
            int creekBoulders = 0;
            for (int attempt = 0; attempt < 340 && creekBoulders < 10; attempt++)
            {
                float x = Mathf.Lerp(-178f, -144f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-86f, -24f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 0.35f)) continue;
                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (pt.y > 4.2f || norm.y < 0.65f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.25f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-168f, -74f)) < 3.2f) continue; // Keep chest access clear
                if (HasNearbyForeignCollider(pt + Vector3.up * 0.5f, 2.2f, terrainCollider, container.transform)) continue;

                SpawnGroundBoulder(container.transform, $"Z2_CreekBoulder_{creekBoulders:00}", x, z, pt, norm, rng, rockMeshes, rockClds, rockGrayMat, rockBrownMat);
                creekBoulders++;
                boulderCount++;
            }

            // Tier 2B: Hillside Base Boulders across Zone 2
            for (int attempt = 0; attempt < 420 && boulderCount < 21; attempt++)
            {
                float x = Mathf.Lerp(-165f, -72f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-145f, -24f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 1.2f)) continue;
                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (pt.y < 1.6f || pt.y > 9.5f || norm.y < 0.72f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.22f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 0.6f, 2.5f, terrainCollider, container.transform)) continue;

                SpawnGroundBoulder(container.transform, $"Z2_BaseBoulder_{boulderCount:00}", x, z, pt, norm, rng, rockMeshes, rockClds, rockGrayMat, rockBrownMat);
                boulderCount++;
            }

            return (cliffRockCount, boulderCount);
        }

        private static void SpawnGroundBoulder(
            Transform parent,
            string name,
            float x,
            float z,
            Vector3 pt,
            Vector3 norm,
            System.Random rng,
            Mesh[] rockMeshes,
            Mesh[] rockClds,
            Material grayMat,
            Material brownMat)
        {
            int variant = rng.Next(0, 3);
            float sx = Mathf.Lerp(0.80f, 1.95f, (float)rng.NextDouble());
            float sy = Mathf.Lerp(0.65f, 1.45f, (float)rng.NextDouble());
            float sz = Mathf.Lerp(0.80f, 1.95f, (float)rng.NextDouble());

            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, norm), 0.45f);
            Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, pt.y - 0.18f, z);
            go.transform.rotation = tilt * yaw;
            go.transform.localScale = new Vector3(sx, sy, sz);

            go.AddComponent<MeshFilter>().sharedMesh = rockMeshes[variant];
            go.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.55 ? grayMat : brownMat;
            go.AddComponent<MeshCollider>().sharedMesh = rockClds[variant];
        }

        // ---------------------------------------------------------------------
        // Phase 3: Additive Ridge-Top Silhouette Forest & Hero Crimson Trees
        // ---------------------------------------------------------------------

        private static (int ridgeTrees, int heroTrees) BuildHorizonAndHeroTrees(
            Transform stageRoot,
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions)
        {
            Transform folRoot = stageRoot.Find("04_FoliageAndTrees")
                ?? throw new InvalidOperationException("04_FoliageAndTrees not found.");

            Transform old = folRoot.Find("Zone2_HorizonAndHeroTrees");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var container = new GameObject("Zone2_HorizonAndHeroTrees");
            container.transform.SetParent(folRoot, false);

            GameObject lpwA = Load<GameObject>(LPWPrefabDir + "LPW_Tree_A1_6.5m_01.prefab");
            GameObject lpwB = Load<GameObject>(LPWPrefabDir + "LPW_Tree_B1_9m_01.prefab");
            GameObject lpwC = Load<GameObject>(LPWPrefabDir + "LPW_Tree_C1_11m_01.prefab");
            GameObject snp1 = Load<GameObject>(SNPPrefabDir + "Tree_01.prefab");
            GameObject snp3 = Load<GameObject>(SNPPrefabDir + "Tree_03.prefab");
            GameObject snp4 = Load<GameObject>(SNPPrefabDir + "Tree_04.prefab");

            Material lpwMat = Load<Material>(MatDir + "/Stage1_LPW_TreeWind.mat");
            Material snpMat = Load<Material>(MatDir + "/Stage1_SNP_TreeWind.mat");
            Material autumnHeroMat = Load<Material>(MatDir + "/Stage1_AutumnAccentTreeWind.mat");

            GameObject[] ridgePrefabs = { lpwA, lpwB, lpwC, snp1, snp3, snp4 };
            Material[] ridgeMats = { lpwMat, lpwMat, lpwMat, snpMat, snpMat, snpMat };

            var rng = new System.Random(202612103);
            var placedRidge = new List<Vector2>();
            int ridgeCount = 0;

            for (int attempt = 0; attempt < 1500 && ridgeCount < 42; attempt++)
            {
                float x = Mathf.Lerp(-210f, -58f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-172f, -16f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 2.0f)) continue;

                bool tooClose = false;
                for (int i = 0; i < placedRidge.Count; i++)
                {
                    if (Vector2.Distance(placedRidge[i], new Vector2(x, z)) < 6.6f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;

                if (blockY > pt.y + 0.12f) continue;
                if (pt.y < 11.5f || norm.y < 0.72f) continue;
                if (splat.r >= 0.10f || splat.g >= 0.10f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 1.4f, 3.2f, terrainCollider, container.transform)) continue;

                int pick = rng.Next(ridgePrefabs.Length);
                float scale = Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble());
                float yaw = (float)(rng.NextDouble() * 360.0);

                var inst = InstantiateProp(
                    ridgePrefabs[pick],
                    container.transform,
                    $"Z2_RidgeTree_{ridgeCount:00}",
                    new Vector3(x, pt.y - 0.35f, z),
                    Quaternion.Euler(0f, yaw, 0f),
                    Vector3.one * scale,
                    ridgeMats[pick],
                    false);
                AddTrunkCollider(inst, 0.36f, 3.6f);
                placedRidge.Add(new Vector2(x, z));
                ridgeCount++;
            }

            // 4 Autumn Crimson Hero Landmark Trees
            (string name, Vector2 xz, bool useBroadLpw, float scale)[] heroSpecs =
            {
                ("Z2_HeroCrimson_TeahouseWest", new Vector2(-132.5f, -108.5f), false, 1.15f),
                ("Z2_HeroCrimson_TeahouseSE", new Vector2(-120.0f, -113.5f), false, 1.18f),
                ("Z2_HeroCrimson_GrottoBeacon", new Vector2(-158.0f, -76.5f), true, 1.12f),
                ("Z2_HeroCrimson_BridgeFrame", new Vector2(-153.5f, -44.5f), false, 1.22f)
            };

            int heroCount = 0;
            foreach (var spec in heroSpecs)
            {
                bool placed = false;

                // Small radial search if an existing tree or boulder occupies exact coordinate
                float[] radii = { 0f, 2.2f, 4.0f };
                foreach (float rad in radii)
                {
                    if (placed) break;
                    int steps = rad < 0.1f ? 1 : 8;
                    for (int s = 0; s < steps; s++)
                    {
                        float ang = (s / (float)steps) * Mathf.PI * 2f;
                        Vector2 cand = spec.xz + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                        if (IsInsideWaterOrBridge(cand.x, cand.y, waterExclusions, 1.2f)) continue;
                        if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, cand.x, cand.y, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                            continue;
                        if (blockY > pt.y + 0.12f || norm.y < 0.78f || splat.r >= 0.15f) continue;
                        if (HasNearbyForeignCollider(pt + Vector3.up * 1.3f, 2.2f, terrainCollider, container.transform)) continue;

                        GameObject pfb = spec.useBroadLpw ? lpwB : snp1;
                        var inst = InstantiateProp(
                            pfb,
                            container.transform,
                            spec.name,
                            new Vector3(cand.x, pt.y - 0.12f, cand.y),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                            Vector3.one * spec.scale,
                            autumnHeroMat,
                            false);
                        AddTrunkCollider(inst, 0.40f, 3.8f);
                        heroCount++;
                        placed = true;
                        break;
                    }
                }
            }

            return (ridgeCount, heroCount);
        }

        private static void AddTrunkCollider(GameObject treeGo, float radius, float height)
        {
            var col = treeGo.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
            col.center = new Vector3(0f, height * 0.5f, 0f);
        }

        // ---------------------------------------------------------------------
        // Phase 4: Additive Curated Zone 2 POIs (Verified Fixed Lantern Arms!)
        // ---------------------------------------------------------------------

        private static int BuildZone2POIs(Transform stageRoot, MeshCollider terrainCol)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find("Zone2_Rework_POIs");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("Zone2_Rework_POIs").transform;
            root.SetParent(archRoot, false);

            GameObject roundTable = Load<GameObject>(TeahouseDir + "B02_Round_Tea_Table.fbx");
            GameObject longBench = Load<GameObject>(TeahouseDir + "B04_Long_Bench.fbx");
            GameObject roundStool = Load<GameObject>(TeahouseDir + "B05_Round_Stool.fbx");
            GameObject teaBrazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject waterJar = Load<GameObject>(TeahouseDir + "D04_Water_Jar.fbx");
            GameObject woodenBucket = Load<GameObject>(TeahouseDir + "D05_Wooden_Bucket.fbx");
            GameObject verticalSign = Load<GameObject>(TeahouseDir + "E02_Vertical_Tea_Sign.fbx");
            GameObject menuBoard = Load<GameObject>(TeahouseDir + "E03_Standing_Menu_Board.fbx");
            GameObject roundLantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
            GameObject longLantern = Load<GameObject>(TeahouseDir + "E06_Long_Lantern.fbx");
            GameObject pottedPlant = Load<GameObject>(TeahouseDir + "E16_Potted_Plant.fbx");

            GameObject timberPost = Load<GameObject>(WuxiaInnDir + "TimberPost.fbx");
            GameObject lanternArm = Load<GameObject>(WuxiaInnDir + "LanternArm.fbx");
            GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
            GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
            GameObject travelChest = Load<GameObject>(WuxiaInnDir + "TravelChest.fbx");
            GameObject tavernBanner = Load<GameObject>(WuxiaInnDir + "TavernBanner.fbx");

            GameObject weaponRack = Load<GameObject>(KayKitDungeonDir + "weaponRack.fbx");
            GameObject crateDark = Load<GameObject>(KayKitDungeonDir + "crateDark.fbx");
            GameObject barrelDark = Load<GameObject>(KayKitDungeonDir + "barrelDark.fbx");
            GameObject lootSackA = Load<GameObject>(KayKitDungeonDir + "lootSackA.fbx");
            GameObject lootSackB = Load<GameObject>(KayKitDungeonDir + "lootSackB.fbx");

            GameObject rock1 = Load<GameObject>(SNPPrefabDir + "Rock_01.prefab");
            GameObject rock2 = Load<GameObject>(SNPPrefabDir + "Rock_02.prefab");
            GameObject branch = Load<GameObject>(SNPPrefabDir + "Branch_01.prefab");

            GameObject fireSmall = Load<GameObject>(VefectsFireSmallPath);
            GameObject fireMed = Load<GameObject>(VefectsFireMedPath);
            GameObject greenLeaf = Load<GameObject>(GreenLeafFallPath);
            GameObject redLeaf = Load<GameObject>(RedLeafFallPath);
            GameObject yellowLeaf = Load<GameObject>(YellowLeafFallPath);

            Material snpSolidMat = Load<Material>(MatDir + "/Stage1_SNP_Solid.mat");
            Material ancientStoneMat = Load<Material>(MatDir + "/Stage1_AncientStone.mat");

            int count = 0;

            // POI 1: Abandoned Teahouse Courtyard (around -124, -104; open door side +X/+Z)
            var poi1 = new GameObject("POI1_TeahouseCourtyard").transform;
            poi1.SetParent(root, false);

            PlaceSolidPropSafe(poi1, terrainCol, roundTable, "Teahouse_PatioTable", new Vector2(-117.0f, -106.5f), 25f, Vector3.one * 1.05f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, longBench, "Teahouse_PatioBench_A", new Vector2(-115.6f, -105.6f), 125f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, roundStool, "Teahouse_PatioStool_A", new Vector2(-117.6f, -107.6f), 40f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, roundStool, "Teahouse_PatioStool_B", new Vector2(-118.2f, -105.8f), 10f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, waterJar, "Teahouse_WaterJar", new Vector2(-119.2f, -107.0f), 30f, Vector3.one * 1.15f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, woodenBucket, "Teahouse_Bucket", new Vector2(-119.6f, -106.0f), 15f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, pottedPlant, "Teahouse_PottedPlant", new Vector2(-120.2f, -100.8f), 45f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, menuBoard, "Teahouse_MenuBoard", new Vector2(-119.5f, -100.2f), 50f, Vector3.one * 1.05f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, verticalSign, "Teahouse_TeaSign", new Vector2(-118.2f, -104.2f), 45f, Vector3.one * 1.05f, null); count++;

            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireSmall, "Teahouse_CourtyardBrazier", new Vector2(-118.4f, -104.6f), 0f, 1.8f); count++;
            PlaceFixedWayfindingLantern(poi1, terrainCol, timberPost, lanternArm, roundLantern, false, "Teahouse_Lantern_NE", new Vector2(-120.2f, -105.0f), 45f, 1.6f); count++;
            PlaceFixedWayfindingLantern(poi1, terrainCol, timberPost, lanternArm, roundLantern, false, "Teahouse_Lantern_NW", new Vector2(-124.5f, -98.4f), 45f, 1.6f); count++;
            PlaceFallingLeaves(poi1, terrainCol, redLeaf, "Leaves_TeahouseCrimson", new Vector2(-128.0f, -107.0f), 8.5f, new Vector3(8f, 8f, 2f), 0.24f); count++;

            // POI 2: Riverside Bandit Camp (off-road beside Z2_Camp2_RiversideClearing -142, -68)
            var poi2 = new GameObject("POI2_RiversideBanditCamp").transform;
            poi2.SetParent(root, false);

            PlaceStoneRingCampfire(poi2, terrainCol, rock1, rock2, branch, woodpile, fireMed, snpSolidMat,
                "Riverside_StoneCampfire", new Vector2(-148.5f, -72.5f), 30f, 2.8f); count++;
            PlaceSolidPropSafe(poi2, terrainCol, crateDark, "Riverside_Crate_A", new Vector2(-146.4f, -71.0f), 20f, Vector3.one * 1.05f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, crateDark, "Riverside_Crate_B", new Vector2(-146.0f, -72.2f), 55f, Vector3.one * 0.85f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, barrelDark, "Riverside_Barrel", new Vector2(-147.2f, -70.4f), 0f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, lootSackA, "Riverside_LootSack", new Vector2(-147.0f, -73.8f), 75f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, longBench, "Riverside_Bench", new Vector2(-150.3f, -73.4f), 35f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, weaponRack, "Riverside_WeaponRack", new Vector2(-150.8f, -71.2f), -95f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, wineUrn, "Riverside_WineUrn", new Vector2(-149.4f, -74.5f), 25f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, tavernBanner, "Riverside_Banner", new Vector2(-145.6f, -74.0f), -130f, Vector3.one * 1.15f, null); count++;
            PlaceFixedWayfindingLantern(poi2, terrainCol, timberPost, lanternArm, longLantern, true, "Riverside_BridgeBendLantern", new Vector2(-137.0f, -61.5f), -35f, 1.6f); count++;
            PlaceFallingLeaves(poi2, terrainCol, greenLeaf, "Leaves_RiversideClearing", new Vector2(-142.0f, -66.0f), 9.0f, new Vector3(8f, 8f, 2f), 0.22f); count++;

            // POI 3: North Pass Outpost & Waystone Fork (-92, -66 & -112, -92)
            var poi3 = new GameObject("POI3_NorthPassOutpost").transform;
            poi3.SetParent(root, false);

            PlaceStoneRingCampfire(poi3, terrainCol, rock1, rock2, branch, woodpile, fireSmall, snpSolidMat,
                "NorthPass_Campfire", new Vector2(-86.0f, -70.5f), -25f, 2.2f); count++;
            PlaceSolidPropSafe(poi3, terrainCol, crateDark, "NorthPass_Crate", new Vector2(-84.4f, -69.4f), 18f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, barrelDark, "NorthPass_Barrel", new Vector2(-84.9f, -68.2f), 0f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, lootSackB, "NorthPass_Sack", new Vector2(-85.6f, -72.0f), 40f, Vector3.one * 1.15f, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, longBench, "NorthPass_Bench", new Vector2(-87.9f, -71.2f), -40f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, tavernBanner, "NorthPass_Banner", new Vector2(-83.6f, -71.5f), 145f, Vector3.one * 1.15f, null); count++;
            PlaceFixedWayfindingLantern(poi3, terrainCol, timberPost, lanternArm, roundLantern, false, "Waystone_RoadForkLantern", new Vector2(-108.5f, -89.8f), 35f, 1.6f); count++;

            // POI 4: West Grotto Relic Shrine (guides to Chest_S1_Z2_WestGrotto at -168, -74)
            var poi4 = new GameObject("POI4_WestGrottoShrine").transform;
            poi4.SetParent(root, false);

            PlaceKayKitSolid(poi4, terrainCol, "Grotto_AncientPillar", "pillar_decorated", ancientStoneMat, new Vector2(-165.0f, -77.5f), 2.1f, 35f, addCollider: true); count++;
            PlaceBrazierWithVefectsFire(poi4, terrainCol, teaBrazier, fireSmall, "Grotto_ShrineBrazier", new Vector2(-165.5f, -74.0f), 0f, 1.8f); count++;
            PlaceSolidPropSafe(poi4, terrainCol, travelChest, "Grotto_RelicTravelChest", new Vector2(-166.5f, -78.2f), 55f, Vector3.one * 1.05f, null); count++;
            PlaceFallingLeaves(poi4, terrainCol, yellowLeaf, "Leaves_WestGrotto", new Vector2(-164.0f, -75.0f), 8.0f, new Vector3(8f, 8f, 2f), 0.24f); count++;

            return count;
        }

        private static GameObject PlaceSolidPropSafe(
            Transform parent, MeshCollider terrainCol, GameObject prefab, string name,
            Vector2 xz, float yaw, Vector3 scale, Material mat)
        {
            Vector2 posXZ = xz;
            // Small radial nudge only if exact point collides with an existing non-terrain tree/rock
            float y = SampleGroundY(terrainCol, posXZ.x, posXZ.y);
            if (HasNearbyForeignCollider(new Vector3(posXZ.x, y + 0.5f, posXZ.y), 0.55f, terrainCol, parent))
            {
                for (int a = 0; a < 8; a++)
                {
                    float ang = (a / 8f) * Mathf.PI * 2f;
                    Vector2 cand = xz + new Vector2(Mathf.Cos(ang) * 1.25f, Mathf.Sin(ang) * 1.25f);
                    float cy = SampleGroundY(terrainCol, cand.x, cand.y);
                    if (!HasNearbyForeignCollider(new Vector3(cand.x, cy + 0.5f, cand.y), 0.55f, terrainCol, parent))
                    {
                        posXZ = cand;
                        y = cy;
                        break;
                    }
                }
            }

            var inst = InstantiateProp(prefab, parent, name, new Vector3(posXZ.x, y, posXZ.y),
                Quaternion.Euler(0f, yaw, 0f), scale, mat, true);
            EnsureSolidCollider(inst);
            return inst;
        }

        private static void PlaceFixedWayfindingLantern(
            Transform parent, MeshCollider terrainCol,
            GameObject postPrefab, GameObject armPrefab, GameObject lanternPrefab, bool isLongLantern,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(new Vector3(xz.x, y - 0.04f, xz.y), Quaternion.Euler(0f, yaw, 0f));

            var post = InstantiateProp(postPrefab, root, "Post", root.position, root.rotation, new Vector3(0.95f, 0.95f, 0.95f), null, true);
            EnsureSolidCollider(post);

            var arm = InstantiateProp(armPrefab, root, "Arm", root.TransformPoint(new Vector3(0f, 2.35f, 0.25f)), root.rotation, Vector3.one, null, false);
            if (arm.transform.childCount > 0)
            {
                Transform armModel = arm.transform.GetChild(0);
                armModel.localPosition = new Vector3(0.0f, 0.312f, -0.191f);
                armModel.localEulerAngles = new Vector3(270.0f, 90.0f, 0.0f);
            }

            float hookY = isLongLantern ? 1.756f : 1.903f;
            var lan = InstantiateProp(lanternPrefab, root, "Lantern", root.TransformPoint(new Vector3(0f, hookY, 0.451f)), root.rotation, Vector3.one * 1.05f, null, false);

            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(lan.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.745f, 0.463f); // #FFBE76 warm lantern glow
            pt.range = 7.5f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;
        }

        private static void PlaceStoneRingCampfire(
            Transform parent, MeshCollider terrainCol,
            GameObject rockA, GameObject rockB, GameObject branchPrefab, GameObject woodpilePrefab, GameObject firePrefab, Material snpSolidMat,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float cy = SampleGroundY(terrainCol, xz.x, xz.y);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(new Vector3(xz.x, cy, xz.y), Quaternion.Euler(0f, yaw, 0f));

            const int stones = 7;
            for (int i = 0; i < stones; i++)
            {
                float ang = (i / (float)stones) * Mathf.PI * 2f;
                float rx = xz.x + Mathf.Cos(ang) * 0.72f;
                float rz = xz.y + Mathf.Sin(ang) * 0.72f;
                float ry = SampleGroundY(terrainCol, rx, rz);
                GameObject rk = (i % 2 == 0) ? rockA : rockB;
                InstantiateProp(rk, root, $"Stone_{i:00}", new Vector3(rx, ry - 0.04f, rz),
                    Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), new Vector3(0.45f, 0.38f, 0.45f), snpSolidMat, false);
            }

            InstantiateProp(branchPrefab, root, "Log_A", new Vector3(xz.x, cy + 0.06f, xz.y),
                Quaternion.Euler(0f, 22f, 8f), new Vector3(0.75f, 0.75f, 0.75f), snpSolidMat, false);
            InstantiateProp(branchPrefab, root, "Log_B", new Vector3(xz.x, cy + 0.08f, xz.y),
                Quaternion.Euler(0f, 112f, -8f), new Vector3(0.75f, 0.75f, 0.75f), snpSolidMat, false);

            Vector3 stackPos = root.TransformPoint(new Vector3(1.25f, 0f, -0.35f));
            stackPos.y = SampleGroundY(terrainCol, stackPos.x, stackPos.z);
            var wp = InstantiateProp(woodpilePrefab, root, "Firewood", stackPos,
                root.rotation * Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.8f, null, true);
            EnsureSolidCollider(wp);

            var pitCol = root.gameObject.AddComponent<CapsuleCollider>();
            pitCol.radius = 0.85f;
            pitCol.height = 1.6f;
            pitCol.center = new Vector3(0f, 0.8f, 0f);

            var lightGo = new GameObject("CampfireLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.50f, 0.16f);
            pt.range = 9.0f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;

            SpawnVefectsFire(root, firePrefab, new Vector3(0f, 0.12f, 0f), 0.46f);
        }

        private static void PlaceBrazierWithVefectsFire(
            Transform parent, MeshCollider terrainCol, GameObject brazierPrefab, GameObject firePrefab,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var inst = InstantiateProp(brazierPrefab, parent, name, new Vector3(xz.x, y, xz.y),
                Quaternion.Euler(0f, yaw, 0f), Vector3.one * 1.2f, null, true);
            EnsureSolidCollider(inst);

            var lightGo = new GameObject("EmberLight");
            lightGo.transform.SetParent(inst.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.54f, 0.18f);
            pt.range = 7.5f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;

            SpawnVefectsFire(inst.transform, firePrefab, new Vector3(0f, 0.68f, 0f), 0.30f);
        }

        private static void SpawnVefectsFire(Transform parent, GameObject firePrefab, Vector3 localPos, float scale)
        {
            if (firePrefab == null) return;
            var fire = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab, parent);
            fire.name = firePrefab.name;
            fire.transform.localPosition = localPos;
            fire.transform.localRotation = Quaternion.identity;
            fire.transform.localScale = Vector3.one * scale;
        }

        private static void PlaceFallingLeaves(
            Transform parent, MeshCollider terrainCol, GameObject leafPrefab,
            string name, Vector2 xz, float heightAboveGround, Vector3 boxScale, float startSize)
        {
            if (leafPrefab == null) return;
            float y = SampleGroundY(terrainCol, xz.x, xz.y) + heightAboveGround;
            var leaves = (GameObject)PrefabUtility.InstantiatePrefab(leafPrefab, parent);
            leaves.name = name;
            leaves.transform.SetPositionAndRotation(new Vector3(xz.x, y, xz.y), Quaternion.identity);

            foreach (var ps in leaves.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.6f, startSize);
                main.maxParticles = 32;
                var emission = ps.emission;
                emission.rateOverTime = 5.0f;
                var shape = ps.shape;
                shape.scale = boxScale;
            }
        }

        private static void PlaceKayKitSolid(
            Transform parent, MeshCollider terrainCol, string name, string fbxName, Material mat,
            Vector2 xz, float height, float yaw, bool addCollider)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitBossDir + fbxName + ".fbx")
                ?? throw new FileNotFoundException("Missing KayKit asset: " + KayKitBossDir + fbxName + ".fbx");

            var root = new GameObject(name);
            root.transform.SetParent(parent, true);
            Vector3 worldPos = new Vector3(xz.x, y, xz.y);
            root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    if (mat != null) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                }
                visual.transform.localScale *= height / Mathf.Max(0.001f, bounds.size.y);
                bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                Vector3 shift = new Vector3(worldPos.x - bounds.center.x, worldPos.y - bounds.min.y, worldPos.z - bounds.center.z);
                visual.transform.position += shift;

                if (addCollider)
                {
                    var box = root.AddComponent<BoxCollider>();
                    box.center = root.transform.InverseTransformPoint(bounds.center + shift);
                    box.size = new Vector3(Mathf.Min(bounds.size.x, 2.2f), bounds.size.y, Mathf.Min(bounds.size.z, 2.2f));
                }
            }
        }

        // ---------------------------------------------------------------------
        // Phase 5: Additive Dense SimpleNaturePack Grass & Wildflower Chunks
        // ---------------------------------------------------------------------

        private static (int grass02, int grass01, int flowers, int grassChunks, int flowerChunks) BuildAdditiveGrassAndFlowerChunks(
            Transform stageRoot,
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material grassMat,
            Material flowerMat)
        {
            Transform foliageRoot = stageRoot.Find("04_FoliageAndTrees")
                ?? throw new InvalidOperationException("04_FoliageAndTrees not found.");

            Transform old = foliageRoot.Find("Zone2_StylizedGrassField");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            string[] oldAssets = AssetDatabase.FindAssets("", new[] { ChunksDir });
            for (int i = 0; i < oldAssets.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(oldAssets[i]);
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }

            var container = new GameObject("Zone2_StylizedGrassField");
            container.transform.SetParent(foliageRoot, false);

            // Exclude AbandonedTeahouse and Zone2_TeaManorCompound so zero grass clips inside floors or courtyards
            var buildingExclusions = new List<Bounds>();
            string[] buildingPaths =
            {
                "Stage1_MountainForest/03_ArchitectureAndLandmarks/AbandonedTeahouse",
                "Stage1_MountainForest/03_ArchitectureAndLandmarks/Zone2_TeaManorCompound"
            };
            foreach (string bp in buildingPaths)
            {
                var building = GameObject.Find(bp);
                if (building == null) continue;
                var trs = building.GetComponentsInChildren<Renderer>(true);
                if (trs.Length > 0)
                {
                    Bounds b = trs[0].bounds;
                    for (int i = 1; i < trs.Length; i++) b.Encapsulate(trs[i].bounds);
                    b.Expand(new Vector3(2.4f, 30f, 2.4f));
                    buildingExclusions.Add(b);
                }
            }

            SourceMeshData grass01 = ExtractSourceMeshData(SNPPrefabDir + "Grass_01.prefab");
            SourceMeshData grass02 = ExtractSourceMeshData(SNPPrefabDir + "Grass_02.prefab");
            SourceMeshData flowers01 = ExtractSourceMeshData(SNPPrefabDir + "Flowers_01.prefab");
            SourceMeshData flowers02 = ExtractSourceMeshData(SNPPrefabDir + "Flowers_02.prefab");

            const float minX = -192f;
            const float maxX = -56f;
            const float minZ = -158f;
            const float maxZ = -18f;
            const int gridChunks = 4;
            float chunkWidth = (maxX - minX) / gridChunks;
            float chunkDepth = (maxZ - minZ) / gridChunks;

            var grassBuilders = new ChunkMeshBuilder[gridChunks, gridChunks];
            var flowerBuilders = new ChunkMeshBuilder[gridChunks, gridChunks];
            for (int r = 0; r < gridChunks; r++)
            {
                for (int c = 0; c < gridChunks; c++)
                {
                    grassBuilders[r, c] = new ChunkMeshBuilder();
                    flowerBuilders[r, c] = new ChunkMeshBuilder();
                }
            }

            const int sampleCols = 228;
            const int sampleRows = 228;
            float stepX = (maxX - minX) / sampleCols;
            float stepZ = (maxZ - minZ) / sampleRows;

            var rng = new System.Random(202612104);
            int g02Count = 0;
            int g01Count = 0;
            int flwCount = 0;

            for (int row = 0; row < sampleRows; row++)
            {
                for (int col = 0; col < sampleCols; col++)
                {
                    float x = minX + (col + (float)rng.NextDouble()) * stepX;
                    float z = minZ + (row + (float)rng.NextDouble()) * stepZ;

                    if (IsInsideWaterOrBridge(x, z, waterExclusions, 0.25f)) continue;
                    if (IsInsideWaterOrBridge(x, z, buildingExclusions, 0.0f)) continue;

                    float clumpA = Mathf.PerlinNoise(x * 0.068f + 41.3f, z * 0.068f + 17.9f);
                    float clumpB = Mathf.PerlinNoise(x * 0.185f + 89.1f, z * 0.185f + 53.7f);
                    float clump = clumpA * 0.68f + clumpB * 0.32f;
                    if (clump < 0.24f) continue;

                    if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                        continue;

                    if (blockY > pt.y + 0.12f) continue;
                    if (norm.y < 0.80f) continue;
                    if (splat.r >= 0.20f || splat.g >= 0.16f || splat.b >= 0.24f || splat.a >= 0.14f) continue;
                    if (HasNearbyForeignCollider(pt + Vector3.up * 0.55f, 0.72f, terrainCollider, null)) continue;

                    int cx = Mathf.Clamp(Mathf.FloorToInt((x - minX) / chunkWidth), 0, gridChunks - 1);
                    int cz = Mathf.Clamp(Mathf.FloorToInt((z - minZ) / chunkDepth), 0, gridChunks - 1);

                    Quaternion alignNorm = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, norm), 0.35f);
                    float patchVar = Mathf.Clamp01(clumpA * 0.80f + (float)rng.NextDouble() * 0.20f);
                    Vector3 rootPos = pt - norm * 0.03f;

                    float nearRoad = Mathf.Clamp01((splat.r - 0.05f) / 0.15f);
                    float acceptProb = Mathf.Lerp(0.55f, 0.96f, Mathf.InverseLerp(0.24f, 0.72f, clump));
                    if (rng.NextDouble() > acceptProb) continue;

                    if (g02Count < 7200 && rng.NextDouble() < 0.76)
                    {
                        float xzScale = Mathf.Lerp(1.65f, 2.65f, (float)rng.NextDouble());
                        float yScale = Mathf.Lerp(1.50f, 2.50f, (float)rng.NextDouble());
                        if (nearRoad > 0.05f)
                        {
                            float borderShrink = Mathf.Lerp(1.0f, 0.60f, nearRoad);
                            xzScale *= borderShrink;
                            yScale *= Mathf.Lerp(1.0f, 0.55f, nearRoad);
                        }
                        Quaternion yaw = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                        grassBuilders[cz, cx].Append(
                            grass02, rootPos, alignNorm * yaw,
                            new Vector3(xzScale, yScale, xzScale),
                            (float)rng.NextDouble(), patchVar, 0.95f);
                        g02Count++;
                    }
                    else if (g01Count < 2600 && clump > 0.40f && nearRoad < 0.35f)
                    {
                        float xzScale = Mathf.Lerp(1.30f, 2.15f, (float)rng.NextDouble());
                        float yScale = Mathf.Lerp(1.30f, 2.15f, (float)rng.NextDouble());
                        Quaternion yaw = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                        grassBuilders[cz, cx].Append(
                            grass01, rootPos, alignNorm * yaw,
                            new Vector3(xzScale, yScale, xzScale),
                            (float)rng.NextDouble(), patchVar, 0.85f);
                        g01Count++;
                    }

                    float distToTeahouse = Vector2.Distance(new Vector2(x, z), new Vector2(-124f, -104f));
                    float distToCreek = Mathf.Abs(x + 158f) + Mathf.Abs(z + 52f) * 0.4f;
                    float flowerChance = (distToTeahouse < 22f || distToCreek < 24f) ? 0.13f : (clump > 0.50f ? 0.055f : 0.025f);
                    if (flwCount < 360 && nearRoad < 0.25f && rng.NextDouble() < flowerChance)
                    {
                        SourceMeshData flwSrc = rng.NextDouble() < 0.5 ? flowers01 : flowers02;
                        float s = Mathf.Lerp(1.15f, 1.75f, (float)rng.NextDouble());
                        Quaternion yaw = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                        flowerBuilders[cz, cx].Append(
                            flwSrc, rootPos + new Vector3(0.18f, 0f, -0.14f), alignNorm * yaw,
                            new Vector3(s, s, s),
                            (float)rng.NextDouble(), patchVar, 0.55f);
                        flwCount++;
                    }
                }
            }

            int grassChunks = 0;
            int flowerChunks = 0;
            for (int r = 0; r < gridChunks; r++)
            {
                for (int c = 0; c < gridChunks; c++)
                {
                    if (grassBuilders[r, c].TuftCount > 0)
                    {
                        string assetName = $"Zone2_GrassChunk_{r}_{c}";
                        Mesh m = grassBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{ChunksDir}/{assetName}.asset");

                        var go = new GameObject(assetName);
                        go.transform.SetParent(container.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = m;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = grassMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        grassChunks++;
                    }

                    if (flowerBuilders[r, c].TuftCount > 0)
                    {
                        string assetName = $"Zone2_FlowerChunk_{r}_{c}";
                        Mesh m = flowerBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{ChunksDir}/{assetName}.asset");

                        var go = new GameObject(assetName);
                        go.transform.SetParent(container.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = m;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = flowerMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        flowerChunks++;
                    }
                }
            }

            return (g02Count, g01Count, flwCount, grassChunks, flowerChunks);
        }

        // ---------------------------------------------------------------------
        // Shared Utilities
        // ---------------------------------------------------------------------

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static List<Bounds> CollectWaterAndBridgeExclusions()
        {
            var list = new List<Bounds>();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name;
                if (n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Pond", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Brook", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Stream", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Bounds b = r.bounds;
                    b.Expand(new Vector3(1.5f, 25f, 1.5f));
                    list.Add(b);
                }
            }
            return list;
        }

        private static bool IsInsideWaterOrBridge(float x, float z, List<Bounds> exclusions, float extraMargin)
        {
            for (int i = 0; i < exclusions.Count; i++)
            {
                Bounds b = exclusions[i];
                if (x >= b.min.x - extraMargin && x <= b.max.x + extraMargin &&
                    z >= b.min.z - extraMargin && z <= b.max.z + extraMargin)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TrySampleTerrain(
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            float x,
            float z,
            out Vector3 point,
            out Vector3 normal,
            out Color splat,
            out float blockingColliderHeight)
        {
            point = Vector3.zero;
            normal = Vector3.up;
            splat = Color.black;
            blockingColliderHeight = float.MinValue;

            Ray ray = new Ray(new Vector3(x, 85f, z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, 160f, ~0, QueryTriggerInteraction.Ignore);
            bool foundTerrain = false;
            RaycastHit terrainHit = default;

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == terrainCollider)
                {
                    if (!foundTerrain || hits[i].point.y > terrainHit.point.y)
                    {
                        terrainHit = hits[i];
                        foundTerrain = true;
                    }
                }
                else
                {
                    if (hits[i].point.y > blockingColliderHeight)
                    {
                        blockingColliderHeight = hits[i].point.y;
                    }
                }
            }

            if (!foundTerrain) return false;

            point = terrainHit.point;
            normal = terrainHit.normal;

            int triIdx = terrainHit.triangleIndex;
            if (terrainColors != null && terrainColors.Length > 0 && triIdx >= 0 && triIdx * 3 + 2 < terrainTris.Length)
            {
                int i0 = terrainTris[triIdx * 3];
                int i1 = terrainTris[triIdx * 3 + 1];
                int i2 = terrainTris[triIdx * 3 + 2];
                Vector3 bary = terrainHit.barycentricCoordinate;
                splat = terrainColors[i0] * bary.x + terrainColors[i1] * bary.y + terrainColors[i2] * bary.z;
            }

            return true;
        }

        private static bool HasNearbyForeignCollider(Vector3 center, float radius, Collider terrainCollider, Transform ignoredParent)
        {
            Collider[] overlaps = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider col = overlaps[i];
                if (col == null || col == terrainCollider) continue;
                if (ignoredParent != null && col.transform.IsChildOf(ignoredParent)) continue;
                return true;
            }
            return false;
        }

        private static Mesh LoadMeshFromAsset(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) return null;
            var mf = go.GetComponentInChildren<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        private static SourceMeshData ExtractSourceMeshData(string prefabPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)
                ?? throw new InvalidOperationException("Prefab not found: " + prefabPath);
            var mf = go.GetComponentInChildren<MeshFilter>()
                ?? throw new InvalidOperationException("Mesh not found on prefab: " + prefabPath);
            Mesh m = mf.sharedMesh;
            Bounds b = m.bounds;
            return new SourceMeshData
            {
                Vertices = m.vertices,
                Normals = m.normals,
                UVs = m.uv,
                Triangles = m.triangles,
                MinY = b.min.y,
                HeightSpan = b.size.y
            };
        }

        private static float SampleGroundY(MeshCollider terrainCol, float x, float z)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 220f))
            {
                return hit.point.y;
            }
            return Stage1MountainForestSetup.SampleTerrainHeightPublic(x, z);
        }

        private static GameObject InstantiateProp(
            GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool keepColliders)
        {
            GameObject inst;
            bool hasBakedTransform = Quaternion.Angle(prefab.transform.localRotation, Quaternion.identity) > 0.01f;
            if (hasBakedTransform)
            {
                inst = new GameObject(name);
                inst.transform.SetParent(parent, false);
                inst.transform.SetPositionAndRotation(pos, rot);
                inst.transform.localScale = scale;

                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, inst.transform);
                model.name = prefab.name + "_Model";
                model.transform.localPosition = Vector3.zero;
            }
            else
            {
                inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = name;
                inst.transform.SetPositionAndRotation(pos, rot);
                inst.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
            }

            if (!keepColliders)
            {
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            if (mat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                }
            }
            return inst;
        }

        private static void EnsureSolidCollider(GameObject go)
        {
            if (go == null) return;
            if (go.GetComponentInChildren<Collider>(true) != null) return;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) worldBounds.Encapsulate(renderers[i].bounds);
            if (worldBounds.size.sqrMagnitude < 0.0001f) return;

            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = go.transform.lossyScale;
            box.size = new Vector3(
                worldBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                worldBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                worldBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing required asset: " + path);
    }
}
