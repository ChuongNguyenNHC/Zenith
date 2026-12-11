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
    /// <summary>
    /// Additive world-building rework for Stage 1 Zones 4, 5, and 6:
    /// - Removes all remaining bamboo across Zones 4, 5, 6 (plus any stray foliage bamboo), preserving bridges & water.
    /// - Adds 4-corner grounded Stylized Rock Crags & boulders, horizon & autumn crimson hero trees.
    /// - Adds curated Zone 4, 5, 6 storytelling POIs (Vefects fire, falling leaves, solid props) and fixed-arm roadside lanterns.
    /// - Bakes chunked stylized grass & wildflower fields (excluding MeshRenderer footprints, water, bridges, and Boss Arena).
    /// Strictly additive: never modifies Zone 1-3 or user-placed assets.
    /// </summary>
    public static class Stage1Zones456ReworkSetup
    {
        private const string MatDir = "Assets/Materials/Stage1";
        private const string Z4ChunksDir = "Assets/Materials/Stage1/Zone4_GrassChunks";
        private const string Z5ChunksDir = "Assets/Materials/Stage1/Zone5_GrassChunks";
        private const string Z6ChunksDir = "Assets/Materials/Stage1/Zone6_GrassChunks";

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

        [MenuItem("Zenith/Zones 4-6/Apply Zones 4, 5, 6 Rework")]
        public static void ApplyFromMenu()
        {
            string report = ApplyAll();
            Debug.Log("[Stage1Zones456ReworkSetup]\n" + report);
        }

        public static string ApplyAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode before applying Zones 4-6 rework.");

            GameObject stageRoot = GameObject.Find("Stage1_MountainForest")
                ?? throw new InvalidOperationException("Stage1_MountainForest not found.");
            GameObject terrainGo = GameObject.Find("OpenWorldValleyTerrain")
                ?? throw new InvalidOperationException("OpenWorldValleyTerrain not found.");

            var terrainCol = terrainGo.GetComponent<MeshCollider>();
            var terrainFilter = terrainGo.GetComponent<MeshFilter>();
            if (terrainCol == null || terrainFilter == null || terrainFilter.sharedMesh == null)
                throw new InvalidOperationException("OpenWorldValleyTerrain requires a MeshCollider and sharedMesh.");

            Mesh terrainMesh = terrainFilter.sharedMesh;
            int[] terrainTris = terrainMesh.triangles;
            Color[] terrainColors = terrainMesh.colors;

            EnsureFolder(MatDir);
            EnsureFolder(Z4ChunksDir);
            EnsureFolder(Z5ChunksDir);
            EnsureFolder(Z6ChunksDir);

            // Phase 1: Remove all remaining bamboo (Z4, Z5, Z6 + stray foliage bamboo; never touches bridges/water)
            int bambooRemoved = RemoveRemainingBamboo(stageRoot.transform);
            Physics.SyncTransforms();

            List<Bounds> waterExclusions = CollectWaterAndBridgeExclusions();
            Material rockGrayMat = Load<Material>(MatDir + "/Stage1_StylizedRock_Gray.mat");
            Material rockBrownMat = Load<Material>(MatDir + "/Stage1_StylizedRock_Brown.mat");
            Material grassMat = Load<Material>(MatDir + "/Stage1_SNP_GrassField.mat");
            Material flowerMat = Load<Material>(MatDir + "/Stage1_SNP_FlowerField.mat");

            // Phase 2: Rock Crags & Boulders per zone
            var z4Rocks = BuildZoneRockCrags(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, rockGrayMat, rockBrownMat,
                "Zone4_StylizedRockCrags", "Z4", 202612401,
                -64f, 64f, 6f, 126f, 16, 13.5f, 20.5f,
                -56f, 56f, 12f, 108f, 16, 8.8f, 13.5f,
                new Vector2[] { new(23.35f, 75.85f), new(18f, 70f), new(-24f, 78f) }, 5.0f, null, 0f);

            var z5Rocks = BuildZoneRockCrags(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, rockGrayMat, rockBrownMat,
                "Zone5_StylizedRockCrags", "Z5", 202612501,
                68f, 196f, -52f, 142f, 22, 13.5f, 21.5f,
                74f, 182f, -38f, 122f, 18, 6.5f, 15.8f,
                new Vector2[] { new(148f, 48f), new(122.2f, 22f) }, 6.0f, null, 0f);

            var z6Rocks = BuildZoneRockCrags(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, rockGrayMat, rockBrownMat,
                "Zone6_StylizedRockCrags", "Z6", 202612601,
                -68f, 84f, 128f, 214f, 14, 19.0f, 30.0f,
                -58f, 74f, 134f, 204f, 12, 19.5f, 24.0f,
                new Vector2[] { new(-38f, 174f) }, 4.2f, new Vector2(0f, 168f), 25.0f);
            Physics.SyncTransforms();

            // Phase 3: Horizon Silhouette & Autumn Crimson Hero Trees
            var z4Trees = BuildZoneTrees(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions,
                "Zone4_HorizonAndHeroTrees", "Z4", 202612402,
                -70f, 70f, 4f, 130f, 22, 14.5f, 24.5f, null, 0f,
                new (string, Vector2, bool, float)[]
                {
                    ("Z4_HeroCrimson_MoonGateEast", new Vector2(28.5f, 77.0f), false, 1.18f),
                    ("Z4_HeroCrimson_MonkHermitage", new Vector2(-31.0f, 82.0f), true, 1.15f),
                    ("Z4_HeroCrimson_BrookSouth", new Vector2(-16.5f, 35.0f), false, 1.15f),
                });

            var z5Trees = BuildZoneTrees(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions,
                "Zone5_HorizonAndHeroTrees", "Z5", 202612502,
                68f, 204f, -54f, 146f, 30, 14.5f, 25.5f, null, 0f,
                new (string, Vector2, bool, float)[]
                {
                    ("Z5_HeroCrimson_WatchtowerEast", new Vector2(157.0f, 44.0f), false, 1.20f),
                    ("Z5_HeroCrimson_SouthPine", new Vector2(117.0f, 21.0f), true, 1.14f),
                    ("Z5_HeroCrimson_WestRidge", new Vector2(95.5f, 62.5f), false, 1.16f),
                });

            var z6Trees = BuildZoneTrees(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions,
                "Zone6_HorizonAndHeroTrees", "Z6", 202612602,
                -74f, 90f, 126f, 218f, 18, 22.0f, 32.0f, new Vector2(0f, 168f), 26.0f,
                new (string, Vector2, bool, float)[]
                {
                    ("Z6_HeroCrimson_SummitWest", new Vector2(-26.5f, 186.0f), false, 1.24f),
                    ("Z6_HeroCrimson_SummitEast", new Vector2(26.5f, 186.0f), false, 1.24f),
                });
            Physics.SyncTransforms();

            // Phase 4: Curated POIs & Fixed-Arm Roadside Lanterns
            int z4Pois = BuildZone4POIs(stageRoot.transform, terrainCol);
            int z4Lanterns = BuildZone4RoadsideLanterns(stageRoot.transform, terrainCol, terrainTris, terrainColors);

            int z5Pois = BuildZone5POIs(stageRoot.transform, terrainCol);
            int z5Lanterns = BuildZone5RoadsideLanterns(stageRoot.transform, terrainCol, terrainTris, terrainColors);

            int z6Pois = BuildZone6POIs(stageRoot.transform, terrainCol);
            int z6Lanterns = BuildZone6RoadsideLanterns(stageRoot.transform, terrainCol, terrainTris, terrainColors);
            Physics.SyncTransforms();

            // Phase 5: Dense Stylized Grass & Wildflower Chunks (MeshRenderer-only building exclusions!)
            var z4Grass = BuildZoneGrassField(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, grassMat, flowerMat,
                "Zone4_StylizedGrassField", "Zone4", Z4ChunksDir, 202612404,
                -64f, 66f, 6f, 126f, 240, 240, 10000, 3400, 450,
                new[]
                {
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/Zone4_MoonGateRuinedTemple",
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/Zone4_MonkCabin",
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/GrandSummitColonnade"
                },
                new Vector2(18f, 70f), new Vector2(0f, 44f), null, 0f);

            var z5Grass = BuildZoneGrassField(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, grassMat, flowerMat,
                "Zone5_StylizedGrassField", "Zone5", Z5ChunksDir, 202612504,
                66f, 196f, -52f, 144f, 260, 260, 12500, 4200, 520,
                new[]
                {
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/EastCliffWatchtower"
                },
                new Vector2(148f, 48f), new Vector2(126f, 26f), null, 0f);

            var z6Grass = BuildZoneGrassField(
                stageRoot.transform, terrainCol, terrainTris, terrainColors, waterExclusions, grassMat, flowerMat,
                "Zone6_StylizedGrassField", "Zone6", Z6ChunksDir, 202612604,
                -68f, 86f, 126f, 214f, 220, 220, 6500, 2200, 280,
                new[]
                {
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/Zone6_SummitBossAltar",
                    "Stage1_MountainForest/03_ArchitectureAndLandmarks/GrandSummitColonnade"
                },
                new Vector2(-38f, 174f), new Vector2(30f, 168f), new Vector2(0f, 168f), 20.5f);

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            var sb = new StringBuilder();
            sb.AppendLine($"BambooRemoved={bambooRemoved}");
            sb.AppendLine($"Zone4: cliffRocks={z4Rocks.cliffRocks}, boulders={z4Rocks.boulders}, ridgeTrees={z4Trees.ridgeTrees}, heroTrees={z4Trees.heroTrees}, pois={z4Pois}, roadLanterns={z4Lanterns}, grass02={z4Grass.g02}, grass01={z4Grass.g01}, flowers={z4Grass.flw} (chunks {z4Grass.gChunks}/{z4Grass.fChunks})");
            sb.AppendLine($"Zone5: cliffRocks={z5Rocks.cliffRocks}, boulders={z5Rocks.boulders}, ridgeTrees={z5Trees.ridgeTrees}, heroTrees={z5Trees.heroTrees}, pois={z5Pois}, roadLanterns={z5Lanterns}, grass02={z5Grass.g02}, grass01={z5Grass.g01}, flowers={z5Grass.flw} (chunks {z5Grass.gChunks}/{z5Grass.fChunks})");
            sb.AppendLine($"Zone6: cliffRocks={z6Rocks.cliffRocks}, boulders={z6Rocks.boulders}, ridgeTrees={z6Trees.ridgeTrees}, heroTrees={z6Trees.heroTrees}, pois={z6Pois}, roadLanterns={z6Lanterns}, grass02={z6Grass.g02}, grass01={z6Grass.g01}, flowers={z6Grass.flw} (chunks {z6Grass.gChunks}/{z6Grass.fChunks})");
            sb.AppendLine($"isDirty={scene.isDirty}, _ZenithEditModeFreeze={Shader.GetGlobalFloat("_ZenithEditModeFreeze")}");
            return sb.ToString();
        }

        // ---------------------------------------------------------------------
        // Phase 1: Remove Remaining Bamboo Only
        // ---------------------------------------------------------------------

        private static int RemoveRemainingBamboo(Transform stageRoot)
        {
            int removed = 0;

            string[] explicitArchBamboo =
            {
                "03_ArchitectureAndLandmarks/Zone4_MoonGateRuinedTemple/TempleBamboo_1",
                "03_ArchitectureAndLandmarks/Zone4_MoonGateRuinedTemple/TempleBamboo_2",
                "03_ArchitectureAndLandmarks/Zone4_MonkCabin/BambooSide"
            };
            foreach (string rel in explicitArchBamboo)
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
                    if (sub.name.StartsWith("Zone", StringComparison.Ordinal))
                        continue;

                    foreach (Transform item in sub)
                    {
                        if (item.name.IndexOf("Bamboo", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            toDestroy.Add(item.gameObject);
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
        // Phase 2: Additive Stylized Cliff Crags & Ground Boulders
        // ---------------------------------------------------------------------

        private static (int cliffRocks, int boulders) BuildZoneRockCrags(
            Transform stageRoot,
            MeshCollider terrainCol,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material rockGrayMat,
            Material rockBrownMat,
            string containerName,
            string prefix,
            int seed,
            float cliffMinX, float cliffMaxX, float cliffMinZ, float cliffMaxZ, int targetClusters, float minHillY, float maxHillY,
            float bMinX, float bMaxX, float bMinZ, float bMaxZ, int targetBoulders, float minBY, float maxBY,
            Vector2[] clearPoints, float clearRadius,
            Vector2? arenaCenter, float arenaExcludeRadius)
        {
            Transform cliffsRoot = stageRoot.Find("02_CliffsAndBoundaries")
                ?? throw new InvalidOperationException("02_CliffsAndBoundaries not found.");

            Transform old = cliffsRoot.Find(containerName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var container = new GameObject(containerName);
            container.transform.SetParent(cliffsRoot, false);

            Mesh[] rockMeshes = new Mesh[3];
            Mesh[] rockClds = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                rockMeshes[i] = LoadMeshFromAsset(RockFbxPaths[i]);
                rockClds[i] = LoadMeshFromAsset(RockCldPaths[i]);
                if (rockMeshes[i] == null || rockClds[i] == null)
                    throw new InvalidOperationException("Failed to load Stylized Rocks Sample meshes/colliders.");
            }

            var rng = new System.Random(seed);
            var placedClusterCenters = new List<Vector2>();
            int cliffClusterCount = 0;
            int cliffRockCount = 0;
            int boulderCount = 0;

            bool IsCleared(float x, float z)
            {
                if (arenaCenter.HasValue && Vector2.Distance(new Vector2(x, z), arenaCenter.Value) < arenaExcludeRadius)
                    return true;
                if (clearPoints != null)
                {
                    for (int i = 0; i < clearPoints.Length; i++)
                        if (Vector2.Distance(new Vector2(x, z), clearPoints[i]) < clearRadius) return true;
                }
                return false;
            }

            // Tier 1: Hillside & Rim Cliff Crags with strict 4-corner grounding
            for (int attempt = 0; attempt < 1100 && cliffClusterCount < targetClusters; attempt++)
            {
                float x = Mathf.Lerp(cliffMinX, cliffMaxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(cliffMinZ, cliffMaxZ, (float)rng.NextDouble());

                if (IsInsideExclusions(x, z, waterExclusions, 2.8f)) continue;
                if (IsCleared(x, z)) continue;

                bool tooClose = false;
                for (int c = 0; c < placedClusterCenters.Count; c++)
                {
                    if (Vector2.Distance(placedClusterCenters[c], new Vector2(x, z)) < 13.5f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;

                bool isHillside = (pt.y >= minHillY && pt.y <= maxHillY) || (norm.y < 0.86f && norm.y > 0.64f && pt.y <= maxHillY);
                if (!isHillside || norm.y < 0.64f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.15f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 1.4f, 4.0f, terrainCol, container.transform)) continue;

                int pieces = rng.Next(2, 4);
                bool anyPlaced = false;
                for (int p = 0; p < pieces; p++)
                {
                    float ox = x + (float)(rng.NextDouble() * 3.8 - 1.9);
                    float oz = z + (float)(rng.NextDouble() * 3.8 - 1.9);
                    if (IsCleared(ox, oz)) continue;
                    if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, ox, oz, out Vector3 pPt, out Vector3 pNorm, out Color pSplat, out float pBlockY))
                        continue;
                    if (pBlockY > pPt.y + 0.12f || pSplat.r >= 0.08f || pSplat.g >= 0.08f || pSplat.a >= 0.15f) continue;

                    int variant = rng.Next(0, 3);
                    float sx = Mathf.Lerp(2.3f, 4.6f, (float)rng.NextDouble());
                    float sy = Mathf.Lerp(2.1f, 4.2f, (float)rng.NextDouble());
                    float sz = Mathf.Lerp(2.3f, 4.6f, (float)rng.NextDouble());

                    float perimR = Mathf.Max(sx, sz) * 0.85f;
                    float minEdgeY = pPt.y;
                    for (int k = 0; k < 4; k++)
                    {
                        float dx = k == 0 ? perimR : (k == 1 ? -perimR : 0f);
                        float dz = k == 2 ? perimR : (k == 3 ? -perimR : 0f);
                        if (TrySampleTerrain(terrainCol, terrainTris, terrainColors, ox + dx, oz + dz, out Vector3 edgePt, out _, out _, out _))
                            if (edgePt.y < minEdgeY) minEdgeY = edgePt.y;
                    }
                    if (pPt.y - minEdgeY > sy * 0.95f) continue;

                    float anchoredY = Mathf.Min(pPt.y - 0.55f, minEdgeY - 0.25f);
                    Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, pNorm), 0.55f);
                    Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

                    var rockGo = new GameObject($"{prefix}_HillCrag_{(cliffClusterCount + 1):00}_{p}");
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

            // Tier 2: Ground Boulders
            for (int attempt = 0; attempt < 600 && boulderCount < targetBoulders; attempt++)
            {
                float x = Mathf.Lerp(bMinX, bMaxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(bMinZ, bMaxZ, (float)rng.NextDouble());

                if (IsInsideExclusions(x, z, waterExclusions, 1.2f)) continue;
                if (IsCleared(x, z)) continue;
                if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (pt.y < minBY || pt.y > maxBY || norm.y < 0.72f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.22f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 0.6f, 2.6f, terrainCol, container.transform)) continue;

                int variant = rng.Next(0, 3);
                float sx = Mathf.Lerp(0.80f, 1.90f, (float)rng.NextDouble());
                float sy = Mathf.Lerp(0.65f, 1.40f, (float)rng.NextDouble());
                float sz = Mathf.Lerp(0.80f, 1.90f, (float)rng.NextDouble());
                Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, norm), 0.45f);
                Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

                var go = new GameObject($"{prefix}_BaseBoulder_{boulderCount:00}");
                go.transform.SetParent(container.transform, false);
                go.transform.position = new Vector3(x, pt.y - 0.18f, z);
                go.transform.rotation = tilt * yaw;
                go.transform.localScale = new Vector3(sx, sy, sz);

                go.AddComponent<MeshFilter>().sharedMesh = rockMeshes[variant];
                go.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.55 ? rockGrayMat : rockBrownMat;
                go.AddComponent<MeshCollider>().sharedMesh = rockClds[variant];
                boulderCount++;
            }

            return (cliffRockCount, boulderCount);
        }

        // ---------------------------------------------------------------------
        // Phase 3: Horizon Silhouette Forest & Autumn Crimson Hero Trees
        // ---------------------------------------------------------------------

        private static (int ridgeTrees, int heroTrees) BuildZoneTrees(
            Transform stageRoot,
            MeshCollider terrainCol,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            string containerName,
            string prefix,
            int seed,
            float minX, float maxX, float minZ, float maxZ, int targetRidge, float minY, float maxY,
            Vector2? arenaCenter, float arenaExcludeRadius,
            (string name, Vector2 xz, bool useBroadLpw, float scale)[] heroSpecs)
        {
            Transform folRoot = stageRoot.Find("04_FoliageAndTrees")
                ?? throw new InvalidOperationException("04_FoliageAndTrees not found.");

            Transform old = folRoot.Find(containerName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var container = new GameObject(containerName);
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

            var rng = new System.Random(seed);
            var placedRidge = new List<Vector2>();
            int ridgeCount = 0;

            for (int attempt = 0; attempt < 1200 && ridgeCount < targetRidge; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

                if (IsInsideExclusions(x, z, waterExclusions, 2.0f)) continue;
                if (arenaCenter.HasValue && Vector2.Distance(new Vector2(x, z), arenaCenter.Value) < arenaExcludeRadius) continue;

                bool tooClose = false;
                for (int i = 0; i < placedRidge.Count; i++)
                    if (Vector2.Distance(placedRidge[i], new Vector2(x, z)) < 6.8f) { tooClose = true; break; }
                if (tooClose) continue;

                if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (pt.y < minY || pt.y > maxY || norm.y < 0.72f) continue;
                if (splat.r >= 0.10f || splat.g >= 0.10f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 1.5f, 3.6f, terrainCol, container.transform)) continue;

                int pick = rng.Next(ridgePrefabs.Length);
                float scale = Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble());
                float yaw = (float)(rng.NextDouble() * 360.0);

                var inst = InstantiateProp(
                    ridgePrefabs[pick], container.transform, $"{prefix}_RidgeTree_{ridgeCount:00}",
                    new Vector3(x, pt.y - 0.35f, z), Quaternion.Euler(0f, yaw, 0f),
                    Vector3.one * scale, ridgeMats[pick], false);
                AddTrunkCollider(inst, 0.36f, 3.6f);
                placedRidge.Add(new Vector2(x, z));
                ridgeCount++;
            }

            int heroCount = 0;
            foreach (var spec in heroSpecs)
            {
                bool placed = false;
                float[] radii = { 0f, 2.4f, 4.5f };
                foreach (float rad in radii)
                {
                    if (placed) break;
                    int steps = rad < 0.1f ? 1 : 8;
                    for (int s = 0; s < steps; s++)
                    {
                        float ang = (s / (float)steps) * Mathf.PI * 2f;
                        Vector2 cand = spec.xz + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                        if (IsInsideExclusions(cand.x, cand.y, waterExclusions, 1.2f)) continue;
                        if (arenaCenter.HasValue && Vector2.Distance(cand, arenaCenter.Value) < arenaExcludeRadius) continue;
                        if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, cand.x, cand.y, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                            continue;
                        if (blockY > pt.y + 0.12f || norm.y < 0.76f || splat.r >= 0.15f) continue;
                        if (HasNearbyForeignCollider(pt + Vector3.up * 1.3f, 2.4f, terrainCol, container.transform)) continue;

                        GameObject pfb = spec.useBroadLpw ? lpwB : snp1;
                        var inst = InstantiateProp(
                            pfb, container.transform, spec.name,
                            new Vector3(cand.x, pt.y - 0.12f, cand.y),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                            Vector3.one * spec.scale, autumnHeroMat, false);
                        AddTrunkCollider(inst, 0.40f, 3.8f);
                        heroCount++;
                        placed = true;
                        break;
                    }
                }
            }

            return (ridgeCount, heroCount);
        }

        // ---------------------------------------------------------------------
        // Phase 4: Curated POIs & Roadside Lanterns for Zones 4, 5, 6
        // ---------------------------------------------------------------------

        private static int BuildZone4POIs(Transform stageRoot, MeshCollider terrainCol)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find("Zone4_Rework_POIs");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("Zone4_Rework_POIs").transform;
            root.SetParent(archRoot, false);

            GameObject roundTable = Load<GameObject>(TeahouseDir + "B02_Round_Tea_Table.fbx");
            GameObject longBench = Load<GameObject>(TeahouseDir + "B04_Long_Bench.fbx");
            GameObject roundStool = Load<GameObject>(TeahouseDir + "B05_Round_Stool.fbx");
            GameObject teaBrazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject waterJar = Load<GameObject>(TeahouseDir + "D04_Water_Jar.fbx");
            GameObject woodenBucket = Load<GameObject>(TeahouseDir + "D05_Wooden_Bucket.fbx");
            GameObject pottedPlant = Load<GameObject>(TeahouseDir + "E16_Potted_Plant.fbx");
            GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
            GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
            GameObject crateDark = Load<GameObject>(KayKitDungeonDir + "crateDark.fbx");
            GameObject rock1 = Load<GameObject>(SNPPrefabDir + "Rock_01.prefab");
            GameObject rock2 = Load<GameObject>(SNPPrefabDir + "Rock_02.prefab");
            GameObject branch = Load<GameObject>(SNPPrefabDir + "Branch_01.prefab");
            GameObject fireSmall = Load<GameObject>(VefectsFireSmallPath);
            GameObject greenLeaf = Load<GameObject>(GreenLeafFallPath);
            GameObject redLeaf = Load<GameObject>(RedLeafFallPath);
            GameObject yellowLeaf = Load<GameObject>(YellowLeafFallPath);
            Material snpSolidMat = Load<Material>(MatDir + "/Stage1_SNP_Solid.mat");

            int count = 0;

            // POI 1: Moon Gate Temple Courtyard (18, 70)
            var poi1 = new GameObject("POI1_MoonGateTempleCourtyard").transform;
            poi1.SetParent(root, false);
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireSmall, "Temple_GateBrazier_L", new Vector2(13.5f, 61.5f), 0f, 1.85f); count++;
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireSmall, "Temple_GateBrazier_R", new Vector2(22.5f, 61.5f), 0f, 1.85f); count++;
            PlaceSolidPropSafe(poi1, terrainCol, waterJar, "Temple_WaterJar", new Vector2(10.5f, 67.5f), 30f, Vector3.one * 1.15f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, woodenBucket, "Temple_Bucket", new Vector2(11.4f, 66.2f), 10f, Vector3.one * 1.05f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, pottedPlant, "Temple_PottedPlant_L", new Vector2(12.2f, 63.0f), 25f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, pottedPlant, "Temple_PottedPlant_R", new Vector2(24.0f, 63.0f), -25f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, longBench, "Temple_MeditationBench", new Vector2(27.0f, 68.5f), 85f, Vector3.one, null); count++;
            PlaceFallingLeaves(poi1, terrainCol, redLeaf, "Leaves_MoonGateTemple", new Vector2(20.0f, 70.0f), 8.5f, new Vector3(10f, 8f, 2f), 0.24f); count++;

            // POI 2: Monk Cabin Hermitage (-24, 78)
            var poi2 = new GameObject("POI2_MonkCabinHermitage").transform;
            poi2.SetParent(root, false);
            PlaceBrazierWithVefectsFire(poi2, terrainCol, teaBrazier, fireSmall, "Monk_HermitageBrazier", new Vector2(-19.2f, 76.2f), 0f, 1.75f); count++;
            PlaceSolidPropSafe(poi2, terrainCol, roundTable, "Monk_TeaTable", new Vector2(-18.2f, 79.8f), 20f, Vector3.one * 1.02f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, roundStool, "Monk_Stool_A", new Vector2(-17.2f, 79.0f), 0f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, roundStool, "Monk_Stool_B", new Vector2(-19.2f, 80.5f), 45f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, woodpile, "Monk_Woodpile", new Vector2(-28.8f, 76.0f), 80f, Vector3.one * 0.9f, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, waterJar, "Monk_WaterJar", new Vector2(-21.0f, 73.8f), 15f, Vector3.one * 1.1f, null); count++;
            PlaceFallingLeaves(poi2, terrainCol, yellowLeaf, "Leaves_MonkHermitage", new Vector2(-24.0f, 78.0f), 8.5f, new Vector3(9f, 8f, 2f), 0.22f); count++;

            // POI 3: South Brook Courtyard (Z4_Camp1_SouthCourtyard at 0, 30)
            var poi3 = new GameObject("POI3_SouthBrookCourtyard").transform;
            poi3.SetParent(root, false);
            PlaceStoneRingCampfire(poi3, terrainCol, rock1, rock2, branch, woodpile, fireSmall, snpSolidMat,
                "BrookCourtyard_Campfire", new Vector2(6.8f, 29.0f), -25f, 2.2f); count++;
            PlaceSolidPropSafe(poi3, terrainCol, longBench, "BrookCourtyard_Bench", new Vector2(9.2f, 30.2f), 75f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, wineUrn, "BrookCourtyard_WineUrn", new Vector2(8.0f, 26.8f), 35f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, crateDark, "BrookCourtyard_Crate", new Vector2(4.6f, 26.6f), 18f, Vector3.one * 0.95f, null); count++;
            PlaceFallingLeaves(poi3, terrainCol, greenLeaf, "Leaves_SanctuaryBridge", new Vector2(0.0f, 44.0f), 9.0f, new Vector3(12f, 8f, 2f), 0.22f); count++;

            return count;
        }

        private static int BuildZone4RoadsideLanterns(Transform stageRoot, MeshCollider terrainCol, int[] terrainTris, Color[] terrainColors)
        {
            (string name, Vector2 roadCenter, Vector2 sideDir, bool useLong)[] specs =
            {
                ("Z4_RoadLantern_Pass3Entry",   new Vector2(-48f, 20f), new Vector2( 0.7f, -0.7f), false),
                ("Z4_RoadLantern_WestBend",     new Vector2(-36f, 36f), new Vector2(-0.8f,  0.6f), true),
                ("Z4_RoadLantern_BridgeWest",   new Vector2(-16f, 46f), new Vector2( 0.1f,  1.0f), false),
                ("Z4_RoadLantern_SouthYard",    new Vector2( -6f, 32f), new Vector2(-1.0f,  0.0f), true),
                ("Z4_RoadLantern_NorthBridge",  new Vector2(  4f, 62f), new Vector2(-0.4f,  0.9f), false),
                ("Z4_RoadLantern_TempleRoad",   new Vector2( 16f, 60f), new Vector2( 0.5f, -0.85f), true),
                ("Z4_RoadLantern_MonkTurn",     new Vector2(-12f, 74f), new Vector2( 0.8f,  0.6f), false),
                ("Z4_RoadLantern_EastTrailA",   new Vector2( 36f, 56f), new Vector2(-0.5f,  0.85f), true),
                ("Z4_RoadLantern_EastTrailB",   new Vector2( 54f, 70f), new Vector2( 0.6f, -0.8f), false),
                ("Z4_RoadLantern_SummitFoot",   new Vector2(-12f, 96f), new Vector2( 0.9f,  0.4f), true),
            };
            return PlaceRoadsideLanternSet(stageRoot, terrainCol, terrainTris, terrainColors, "Zone4_RoadsideLanterns", specs);
        }

        private static int BuildZone5POIs(Transform stageRoot, MeshCollider terrainCol)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find("Zone5_Rework_POIs");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("Zone5_Rework_POIs").transform;
            root.SetParent(archRoot, false);

            GameObject longBench = Load<GameObject>(TeahouseDir + "B04_Long_Bench.fbx");
            GameObject teaBrazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
            GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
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

            // POI 1: Watchtower Garrison Base (around 148, 54)
            var poi1 = new GameObject("POI1_WatchtowerGarrison").transform;
            poi1.SetParent(root, false);
            PlaceStoneRingCampfire(poi1, terrainCol, rock1, rock2, branch, woodpile, fireMed, snpSolidMat,
                "Watchtower_StoneCampfire", new Vector2(142.2f, 52.8f), 25f, 2.6f); count++;
            PlaceSolidPropSafe(poi1, terrainCol, crateDark, "Watchtower_Crate_A", new Vector2(140.0f, 54.4f), 20f, Vector3.one * 1.05f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, crateDark, "Watchtower_Crate_B", new Vector2(139.5f, 53.0f), 60f, Vector3.one * 0.85f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, barrelDark, "Watchtower_Barrel", new Vector2(140.8f, 55.2f), 0f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, weaponRack, "Watchtower_WeaponRack", new Vector2(144.6f, 55.6f), -90f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, tavernBanner, "Watchtower_Banner", new Vector2(144.0f, 49.8f), 140f, Vector3.one * 1.15f, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, longBench, "Watchtower_Bench", new Vector2(144.2f, 51.6f), 45f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi1, terrainCol, lootSackA, "Watchtower_Sack", new Vector2(141.6f, 50.8f), 30f, Vector3.one * 1.1f, null); count++;
            PlaceFallingLeaves(poi1, terrainCol, redLeaf, "Leaves_Watchtower", new Vector2(148.0f, 48.0f), 9.0f, new Vector3(10f, 8f, 2f), 0.24f); count++;

            // POI 2: South Pine Clearing (Z5_Camp1_SouthPineClearing at 126, 26)
            var poi2 = new GameObject("POI2_SouthPineCamp").transform;
            poi2.SetParent(root, false);
            PlaceStoneRingCampfire(poi2, terrainCol, rock1, rock2, branch, woodpile, fireSmall, snpSolidMat,
                "SouthPine_StoneCampfire", new Vector2(132.5f, 25.5f), -20f, 2.2f); count++;
            PlaceSolidPropSafe(poi2, terrainCol, crateDark, "SouthPine_Crate", new Vector2(134.4f, 26.8f), 15f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, barrelDark, "SouthPine_Barrel", new Vector2(134.8f, 25.2f), 0f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, longBench, "SouthPine_Bench", new Vector2(130.6f, 23.6f), -30f, Vector3.one, null); count++;
            PlaceSolidPropSafe(poi2, terrainCol, wineUrn, "SouthPine_WineUrn", new Vector2(133.6f, 23.4f), 25f, Vector3.one, null); count++;
            PlaceFallingLeaves(poi2, terrainCol, greenLeaf, "Leaves_SouthPine", new Vector2(126.0f, 26.0f), 9.0f, new Vector3(10f, 8f, 2f), 0.22f); count++;

            // POI 3: West Ridge Overlook (Z5_Camp3_WestRidgeOverlook at 104, 56)
            var poi3 = new GameObject("POI3_WestRidgeOverlook").transform;
            poi3.SetParent(root, false);
            PlaceBrazierWithVefectsFire(poi3, terrainCol, teaBrazier, fireSmall, "WestRidge_Brazier", new Vector2(100.5f, 59.5f), 0f, 1.8f); count++;
            PlaceKayKitSolid(poi3, terrainCol, "WestRidge_BoundaryPillar", "pillar_decorated", ancientStoneMat, new Vector2(97.5f, 60.5f), 2.3f, 40f, addCollider: true); count++;
            PlaceSolidPropSafe(poi3, terrainCol, weaponRack, "WestRidge_WeaponRack", new Vector2(101.8f, 61.0f), 110f, Vector3.one * 1.1f, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, lootSackB, "WestRidge_Sack", new Vector2(99.0f, 58.6f), 45f, Vector3.one * 1.15f, null); count++;
            PlaceSolidPropSafe(poi3, terrainCol, tavernBanner, "WestRidge_Banner", new Vector2(102.6f, 59.8f), -135f, Vector3.one * 1.15f, null); count++;
            PlaceFallingLeaves(poi3, terrainCol, yellowLeaf, "Leaves_WestRidge", new Vector2(104.0f, 56.0f), 8.5f, new Vector3(9f, 8f, 2f), 0.22f); count++;

            return count;
        }

        private static int BuildZone5RoadsideLanterns(Transform stageRoot, MeshCollider terrainCol, int[] terrainTris, Color[] terrainColors)
        {
            (string name, Vector2 roadCenter, Vector2 sideDir, bool useLong)[] specs =
            {
                ("Z5_RoadLantern_EastBridgeN",   new Vector2(124f, -44f), new Vector2(-0.85f,  0.5f), false),
                ("Z5_RoadLantern_SouthClimbA",   new Vector2(132f, -26f), new Vector2( 0.90f,  0.3f), true),
                ("Z5_RoadLantern_SouthClimbB",   new Vector2(128f,  -4f), new Vector2(-1.00f,  0.0f), false),
                ("Z5_RoadLantern_SouthClearing", new Vector2(128f,  14f), new Vector2( 1.00f,  0.0f), true),
                ("Z5_RoadLantern_CentralFork",   new Vector2(120f,  34f), new Vector2(-0.80f, -0.6f), false),
                ("Z5_RoadLantern_WatchtowerAppr",new Vector2(138f,  42f), new Vector2( 0.30f, -0.95f), true),
                ("Z5_RoadLantern_WestPassA",     new Vector2( 96f,  56f), new Vector2( 0.45f, -0.90f), false),
                ("Z5_RoadLantern_WestPassB",     new Vector2( 76f,  68f), new Vector2(-0.55f,  0.85f), true),
                ("Z5_RoadLantern_ShortcutA",     new Vector2(112f,  84f), new Vector2( 1.00f,  0.0f), false),
                ("Z5_RoadLantern_ShortcutB",     new Vector2(112f, 108f), new Vector2(-1.00f,  0.0f), true),
                ("Z5_RoadLantern_ShortcutC",     new Vector2(100f, 132f), new Vector2( 0.70f,  0.7f), false),
            };
            return PlaceRoadsideLanternSet(stageRoot, terrainCol, terrainTris, terrainColors, "Zone5_RoadsideLanterns", specs);
        }

        private static int BuildZone6POIs(Transform stageRoot, MeshCollider terrainCol)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find("Zone6_Rework_POIs");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("Zone6_Rework_POIs").transform;
            root.SetParent(archRoot, false);

            GameObject teaBrazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject tavernBanner = Load<GameObject>(WuxiaInnDir + "TavernBanner.fbx");
            GameObject weaponRack = Load<GameObject>(KayKitDungeonDir + "weaponRack.fbx");
            GameObject fireSmall = Load<GameObject>(VefectsFireSmallPath);
            GameObject fireMed = Load<GameObject>(VefectsFireMedPath);
            GameObject redLeaf = Load<GameObject>(RedLeafFallPath);
            GameObject yellowLeaf = Load<GameObject>(YellowLeafFallPath);
            Material ancientStoneMat = Load<Material>(MatDir + "/Stage1_AncientStone.mat");

            int count = 0;

            // POI 1: Ceremonial Summit Perimeter (strictly outside r=21m boss arena around (0,168))
            var poi1 = new GameObject("POI1_SummitSanctumPerimeter").transform;
            poi1.SetParent(root, false);
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireMed, "Summit_StairBrazier_L", new Vector2(-9.5f, 145.0f), 0f, 2.3f); count++;
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireMed, "Summit_StairBrazier_R", new Vector2(3.5f, 145.0f), 0f, 2.3f); count++;
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireMed, "Summit_EastGateBrazier_S", new Vector2(24.0f, 163.5f), 0f, 2.2f); count++;
            PlaceBrazierWithVefectsFire(poi1, terrainCol, teaBrazier, fireMed, "Summit_EastGateBrazier_N", new Vector2(24.0f, 173.5f), 0f, 2.2f); count++;
            PlaceKayKitSolid(poi1, terrainCol, "Summit_EntrancePillar_L", "pillar_decorated", ancientStoneMat, new Vector2(-11.8f, 146.5f), 2.8f, 20f, addCollider: true); count++;
            PlaceKayKitSolid(poi1, terrainCol, "Summit_EntrancePillar_R", "pillar_decorated", ancientStoneMat, new Vector2(5.8f, 146.5f), 2.8f, -20f, addCollider: true); count++;
            PlaceSolidPropSafe(poi1, terrainCol, weaponRack, "Summit_EntranceRack", new Vector2(-13.2f, 149.8f), 65f, Vector3.one * 1.15f, null); count++;
            PlaceFallingLeaves(poi1, terrainCol, redLeaf, "Leaves_SummitWest", new Vector2(-18.0f, 168.0f), 9.5f, new Vector3(12f, 10f, 2f), 0.25f); count++;
            PlaceFallingLeaves(poi1, terrainCol, redLeaf, "Leaves_SummitEast", new Vector2(18.0f, 168.0f), 9.5f, new Vector3(12f, 10f, 2f), 0.25f); count++;

            // POI 2: Summit Cleft Relic Shrine (guiding to Chest_S1_Z6_SummitCleft at -38, 174)
            var poi2 = new GameObject("POI2_SummitCleftShrine").transform;
            poi2.SetParent(root, false);
            PlaceKayKitSolid(poi2, terrainCol, "SummitCleft_AncientPillar", "pillar_decorated", ancientStoneMat, new Vector2(-34.0f, 171.0f), 2.3f, 35f, addCollider: true); count++;
            PlaceBrazierWithVefectsFire(poi2, terrainCol, teaBrazier, fireSmall, "SummitCleft_Brazier", new Vector2(-35.2f, 174.5f), 0f, 1.9f); count++;
            PlaceFallingLeaves(poi2, terrainCol, yellowLeaf, "Leaves_SummitCleft", new Vector2(-36.0f, 174.0f), 8.0f, new Vector3(8f, 8f, 2f), 0.22f); count++;

            return count;
        }

        private static int BuildZone6RoadsideLanterns(Transform stageRoot, MeshCollider terrainCol, int[] terrainTris, Color[] terrainColors)
        {
            // GrandSummitColonnade already has stone torch pillars lining both sides of the stairs;
            // place wooden lanterns strictly along the Pass 5->6 eastern shortcut trail.
            (string name, Vector2 roadCenter, Vector2 sideDir, bool useLong)[] specs =
            {
                ("Z6_RoadLantern_EastRidgeA",   new Vector2( 78f, 150f), new Vector2(-0.45f, -0.90f), true),
                ("Z6_RoadLantern_EastRidgeB",   new Vector2( 58f, 160f), new Vector2( 0.30f,  0.95f), false),
                ("Z6_RoadLantern_EastArrival",  new Vector2( 36f, 168f), new Vector2( 0.00f, -1.00f), true),
            };
            return PlaceRoadsideLanternSet(stageRoot, terrainCol, terrainTris, terrainColors, "Zone6_RoadsideLanterns", specs);
        }

        private static int PlaceRoadsideLanternSet(
            Transform stageRoot,
            MeshCollider terrainCol,
            int[] terrainTris,
            Color[] terrainColors,
            string containerName,
            (string name, Vector2 roadCenter, Vector2 sideDir, bool useLong)[] specs)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find(containerName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject(containerName).transform;
            root.SetParent(archRoot, false);

            GameObject timberPost = Load<GameObject>(WuxiaInnDir + "TimberPost.fbx");
            GameObject lanternArm = Load<GameObject>(WuxiaInnDir + "LanternArm.fbx");
            GameObject roundLantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
            GameObject longLantern = Load<GameObject>(TeahouseDir + "E06_Long_Lantern.fbx");

            int placed = 0;
            foreach (var spec in specs)
            {
                Vector2 dir = spec.sideDir.normalized;
                Vector2 tangent = new Vector2(-dir.y, dir.x);
                Vector2 chosen = spec.roadCenter + dir * 4.4f;
                bool foundSpot = false;

                float[] tangentOffsets = { 0f, 1.5f, -1.5f, 3.0f, -3.0f };
                foreach (float tOff in tangentOffsets)
                {
                    if (foundSpot) break;
                    for (float d = 3.4f; d <= 6.8f; d += 0.4f)
                    {
                        Vector2 cand = spec.roadCenter + tangent * tOff + dir * d;
                        if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, cand.x, cand.y, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                            continue;
                        if (blockY > pt.y + 0.12f) continue;
                        if (norm.y < 0.76f) continue;
                        if (splat.r > 0.28f) continue;
                        if (HasNearbyForeignCollider(pt + Vector3.up * 0.9f, 0.95f, terrainCol, root)) continue;

                        chosen = cand;
                        foundSpot = true;
                        break;
                    }
                }

                Vector2 toRoad = spec.roadCenter - chosen;
                float yaw = Mathf.Atan2(toRoad.x, toRoad.y) * Mathf.Rad2Deg;
                PlaceFixedWayfindingLantern(
                    root, terrainCol, timberPost, lanternArm,
                    spec.useLong ? longLantern : roundLantern, spec.useLong,
                    spec.name, chosen, yaw, 1.65f);
                placed++;
            }

            return placed;
        }

        // ---------------------------------------------------------------------
        // Phase 5: Dense Stylized Grass & Wildflower Chunks
        // ---------------------------------------------------------------------

        private static (int g02, int g01, int flw, int gChunks, int fChunks) BuildZoneGrassField(
            Transform stageRoot,
            MeshCollider terrainCol,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material grassMat,
            Material flowerMat,
            string containerName,
            string chunkPrefix,
            string chunksDir,
            int seed,
            float minX, float maxX, float minZ, float maxZ,
            int sampleCols, int sampleRows,
            int maxG02, int maxG01, int maxFlw,
            string[] buildingExcludePaths,
            Vector2 flowerFocusA, Vector2 flowerFocusB,
            Vector2? arenaCenter, float arenaExcludeRadius)
        {
            Transform foliageRoot = stageRoot.Find("04_FoliageAndTrees")
                ?? throw new InvalidOperationException("04_FoliageAndTrees not found.");

            Transform old = foliageRoot.Find(containerName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            string[] oldAssets = AssetDatabase.FindAssets("", new[] { chunksDir });
            for (int i = 0; i < oldAssets.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(oldAssets[i]);
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    AssetDatabase.DeleteAsset(path);
            }

            var container = new GameObject(containerName);
            container.transform.SetParent(foliageRoot, false);

            // Strictly use MeshRenderers only (never ParticleSystemRenderers whose edit-mode bounds collapse to origin)
            var buildingExclusions = new List<Bounds>();
            if (buildingExcludePaths != null)
            {
                foreach (string bp in buildingExcludePaths)
                {
                    var building = GameObject.Find(bp);
                    if (building == null) continue;
                    var trs = building.GetComponentsInChildren<MeshRenderer>(true);
                    bool hasBounds = false;
                    Bounds b = default;
                    for (int i = 0; i < trs.Length; i++)
                    {
                        if (trs[i].bounds.size.sqrMagnitude < 0.01f) continue;
                        if (!hasBounds) { b = trs[i].bounds; hasBounds = true; }
                        else b.Encapsulate(trs[i].bounds);
                    }
                    if (hasBounds)
                    {
                        b.Expand(new Vector3(1.8f, 30f, 1.8f));
                        buildingExclusions.Add(b);
                    }
                }
            }

            SourceMeshData grass01 = ExtractSourceMeshData(SNPPrefabDir + "Grass_01.prefab");
            SourceMeshData grass02 = ExtractSourceMeshData(SNPPrefabDir + "Grass_02.prefab");
            SourceMeshData flowers01 = ExtractSourceMeshData(SNPPrefabDir + "Flowers_01.prefab");
            SourceMeshData flowers02 = ExtractSourceMeshData(SNPPrefabDir + "Flowers_02.prefab");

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

            float stepX = (maxX - minX) / sampleCols;
            float stepZ = (maxZ - minZ) / sampleRows;

            var rng = new System.Random(seed);
            int g02Count = 0, g01Count = 0, flwCount = 0;

            for (int row = 0; row < sampleRows; row++)
            {
                for (int col = 0; col < sampleCols; col++)
                {
                    float x = minX + (col + (float)rng.NextDouble()) * stepX;
                    float z = minZ + (row + (float)rng.NextDouble()) * stepZ;

                    if (arenaCenter.HasValue && Vector2.Distance(new Vector2(x, z), arenaCenter.Value) < arenaExcludeRadius) continue;
                    if (IsInsideExclusions(x, z, waterExclusions, 0.25f)) continue;
                    if (IsInsideExclusions(x, z, buildingExclusions, 0.0f)) continue;

                    float clumpA = Mathf.PerlinNoise(x * 0.068f + 41.3f, z * 0.068f + 17.9f);
                    float clumpB = Mathf.PerlinNoise(x * 0.185f + 89.1f, z * 0.185f + 53.7f);
                    float clump = clumpA * 0.68f + clumpB * 0.32f;
                    if (clump < 0.24f) continue;

                    if (!TrySampleTerrain(terrainCol, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                        continue;

                    if (blockY > pt.y + 0.12f) continue;
                    if (norm.y < 0.80f) continue;
                    if (splat.r >= 0.20f || splat.g >= 0.16f || splat.b >= 0.24f || splat.a >= 0.14f) continue;
                    if (HasNearbyForeignCollider(pt + Vector3.up * 0.55f, 0.72f, terrainCol, null)) continue;

                    int cx = Mathf.Clamp(Mathf.FloorToInt((x - minX) / chunkWidth), 0, gridChunks - 1);
                    int cz = Mathf.Clamp(Mathf.FloorToInt((z - minZ) / chunkDepth), 0, gridChunks - 1);

                    Quaternion alignNorm = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, norm), 0.35f);
                    float patchVar = Mathf.Clamp01(clumpA * 0.80f + (float)rng.NextDouble() * 0.20f);
                    Vector3 rootPos = pt - norm * 0.03f;

                    float nearRoad = Mathf.Clamp01((splat.r - 0.05f) / 0.15f);
                    float acceptProb = Mathf.Lerp(0.55f, 0.96f, Mathf.InverseLerp(0.24f, 0.72f, clump));
                    if (rng.NextDouble() > acceptProb) continue;

                    if (g02Count < maxG02 && rng.NextDouble() < 0.76)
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
                    else if (g01Count < maxG01 && clump > 0.40f && nearRoad < 0.35f)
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

                    float distA = Vector2.Distance(new Vector2(x, z), flowerFocusA);
                    float distB = Vector2.Distance(new Vector2(x, z), flowerFocusB);
                    float flowerChance = (distA < 22f || distB < 22f) ? 0.13f : (clump > 0.50f ? 0.055f : 0.025f);
                    if (flwCount < maxFlw && nearRoad < 0.25f && rng.NextDouble() < flowerChance)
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

            int grassChunks = 0, flowerChunks = 0;
            for (int r = 0; r < gridChunks; r++)
            {
                for (int c = 0; c < gridChunks; c++)
                {
                    if (grassBuilders[r, c].TuftCount > 0)
                    {
                        string assetName = $"{chunkPrefix}_GrassChunk_{r}_{c}";
                        Mesh m = grassBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{chunksDir}/{assetName}.asset");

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
                        string assetName = $"{chunkPrefix}_FlowerChunk_{r}_{c}";
                        Mesh m = flowerBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{chunksDir}/{assetName}.asset");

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
        // Shared Placement & Utility Helpers
        // ---------------------------------------------------------------------

        private static void AddTrunkCollider(GameObject treeGo, float radius, float height)
        {
            var col = treeGo.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
            col.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private static GameObject PlaceSolidPropSafe(
            Transform parent, MeshCollider terrainCol, GameObject prefab, string name,
            Vector2 xz, float yaw, Vector3 scale, Material mat)
        {
            Vector2 posXZ = xz;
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
            pt.color = new Color(1.0f, 0.745f, 0.463f);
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

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static List<Bounds> CollectWaterAndBridgeExclusions()
        {
            var list = new List<Bounds>();
            string[] names =
            {
                "Zone1_JadePondWater",
                "Zone1_MountainBrookWater",
                "Zone1_BrookBridge",
                "WestGorgeBridge",
                "EastGorgeBridge",
                "BambooSanctuaryBridge",
                "BambooBrookWater"
            };
            foreach (string n in names)
            {
                var go = GameObject.Find(n);
                if (go == null) continue;
                var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length == 0) continue;
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                b.Expand(new Vector3(1.6f, 20f, 1.6f));
                list.Add(b);
            }
            return list;
        }

        private static bool IsInsideExclusions(float x, float z, List<Bounds> exclusions, float extraMargin)
        {
            for (int i = 0; i < exclusions.Count; i++)
            {
                Bounds b = exclusions[i];
                if (x >= b.min.x - extraMargin && x <= b.max.x + extraMargin &&
                    z >= b.min.z - extraMargin && z <= b.max.z + extraMargin)
                    return true;
            }
            return false;
        }

        private static bool TrySampleTerrain(
            MeshCollider terrainCol,
            int[] terrainTris,
            Color[] terrainColors,
            float x, float z,
            out Vector3 hitPoint, out Vector3 hitNormal, out Color splat, out float highestBlockingY)
        {
            hitPoint = Vector3.zero;
            hitNormal = Vector3.up;
            splat = Color.black;
            highestBlockingY = float.MinValue;

            Ray ray = new Ray(new Vector3(x, 120f, z), Vector3.down);
            if (!terrainCol.Raycast(ray, out RaycastHit tHit, 220f))
                return false;

            hitPoint = tHit.point;
            hitNormal = tHit.normal;

            int triIdx = tHit.triangleIndex * 3;
            if (terrainColors != null && triIdx >= 0 && triIdx + 2 < terrainTris.Length)
            {
                Color c0 = terrainColors[terrainTris[triIdx]];
                Color c1 = terrainColors[terrainTris[triIdx + 1]];
                Color c2 = terrainColors[terrainTris[triIdx + 2]];
                Vector3 bc = tHit.barycentricCoordinate;
                splat = c0 * bc.x + c1 * bc.y + c2 * bc.z;
            }

            RaycastHit[] allHits = Physics.RaycastAll(ray, 220f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < allHits.Length; i++)
            {
                if (allHits[i].collider == terrainCol) continue;
                if (allHits[i].point.y > highestBlockingY) highestBlockingY = allHits[i].point.y;
            }
            return true;
        }

        private static bool HasNearbyForeignCollider(Vector3 center, float radius, Collider terrainCol, Transform ignoredParent)
        {
            Collider[] cols = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || c == terrainCol) continue;
                if (ignoredParent != null && c.transform.IsChildOf(ignoredParent)) continue;
                return true;
            }
            return false;
        }

        private static Mesh LoadMeshFromAsset(string path)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
                if (all[i] is Mesh m) return m;
            return null;
        }

        private static SourceMeshData ExtractSourceMeshData(string prefabPath)
        {
            GameObject prefab = Load<GameObject>(prefabPath);
            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null)
                throw new InvalidOperationException("No MeshFilter found on " + prefabPath);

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
                return hit.point.y;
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
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            if (mat != null)
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();

            return inst;
        }

        private static void EnsureSolidCollider(GameObject go)
        {
            if (go == null || go.GetComponentInChildren<Collider>(true) != null) return;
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
