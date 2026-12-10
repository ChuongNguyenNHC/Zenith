using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zenith.Editor
{
    public static class Stage1Zone1AdditiveNatureSetup
    {
        private const string MaterialsDir = "Assets/Materials/Stage1";
        private const string ChunksDir = "Assets/Materials/Stage1/Zone1_GrassChunks";

        private const string SkyboxTexPath = "Assets/MapAssets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Day.png";
        private const string SkyboxMatPath = MaterialsDir + "/Stage1_FantasySkybox_FS003.mat";

        private const string CliffAlbedoPath = "Assets/MapAssets/Game Buffs/Free Stylized Textures/Textures/Sandy_Rock_Surface_17/Sandy_Rock_Surface_17_Albedo.png";
        private const string CliffNormalPath = "Assets/MapAssets/Game Buffs/Free Stylized Textures/Textures/Sandy_Rock_Surface_17/Sandy_Rock_Surface_17_Normal.png";

        private const string RockGrayAlbedoPath = "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Textures/Gray/rocks_gray_small_Albedo.tga";
        private const string RockBrownAlbedoPath = "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Textures/Brown/rocks_brown_small_Albedo.tga";
        private const string RockNormalPath = "Assets/MapAssets/Meanwhile On The Moon/Stylized Rocks Sample/Textures/rocks_small_Normal.tga";

        private const string RockGrayMatPath = MaterialsDir + "/Stage1_StylizedRock_Gray.mat";
        private const string RockBrownMatPath = MaterialsDir + "/Stage1_StylizedRock_Brown.mat";

        private const string SnpTexPath = "Assets/MapAssets/SimpleNaturePack/Textures/NaturePackLite_Texture_01.png";
        private const string GrassFieldMatPath = MaterialsDir + "/Stage1_SNP_GrassField.mat";
        private const string FlowerFieldMatPath = MaterialsDir + "/Stage1_SNP_FlowerField.mat";

        private const string TerrainMatPath = MaterialsDir + "/Stage1_OpenValleyTerrain.mat";
        private const string DistantMtMatPath = MaterialsDir + "/Stage1_DistantMountains.mat";

        private const string Grass01PrefabPath = "Assets/MapAssets/SimpleNaturePack/Prefabs/Grass_01.prefab";
        private const string Grass02PrefabPath = "Assets/MapAssets/SimpleNaturePack/Prefabs/Grass_02.prefab";
        private const string Flowers01PrefabPath = "Assets/MapAssets/SimpleNaturePack/Prefabs/Flowers_01.prefab";
        private const string Flowers02PrefabPath = "Assets/MapAssets/SimpleNaturePack/Prefabs/Flowers_02.prefab";

        private const string Grass01FbxPath = "Assets/MapAssets/SimpleNaturePack/Models/Grass_01.fbx";
        private const string Grass02FbxPath = "Assets/MapAssets/SimpleNaturePack/Models/Grass_02.fbx";
        private const string Flowers01FbxPath = "Assets/MapAssets/SimpleNaturePack/Models/Flowers_01.fbx";
        private const string Flowers02FbxPath = "Assets/MapAssets/SimpleNaturePack/Models/Flowers_02.fbx";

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

        [MenuItem("Zenith/Zone 1/Apply Additive Sky, Cliffs & Grass")]
        public static void ApplyFromMenu()
        {
            string report = Apply();
            Debug.Log("[Zenith Additive Setup] " + report);
        }

        public static string Apply()
        {
            var sb = new StringBuilder();
            EnsureFolder(MaterialsDir);
            EnsureFolder(ChunksDir);

            // Phase 1: Texture importers, FBX readability, and URP materials
            EnsureNormalMap(CliffNormalPath);
            EnsureNormalMap(RockNormalPath);
            EnsureAlbedoAniso(CliffAlbedoPath, 8);

            EnsureFbxReadable(Grass01FbxPath);
            EnsureFbxReadable(Grass02FbxPath);
            EnsureFbxReadable(Flowers01FbxPath);
            EnsureFbxReadable(Flowers02FbxPath);

            Material skyboxMat = CreateOrUpdateSkyboxMaterial();
            Material rockGrayMat = CreateOrUpdateRockMaterial(RockGrayMatPath, RockGrayAlbedoPath, new Color(0.42f, 0.48f, 0.54f, 1f), 1.15f, 0.14f);
            Material rockBrownMat = CreateOrUpdateRockMaterial(RockBrownMatPath, RockBrownAlbedoPath, new Color(0.60f, 0.58f, 0.56f, 1f), 1.10f, 0.14f);
            Material grassFieldMat = CreateOrUpdateGrassFieldMaterial(
                GrassFieldMatPath,
                new Color(0.94f, 1.00f, 0.86f, 1f),
                new Color(0.58f, 0.72f, 0.50f, 1f),
                new Color(1.16f, 1.20f, 0.92f, 1f),
                new Color(1.08f, 1.06f, 0.88f, 1f),
                new Color(0.84f, 0.98f, 0.84f, 1f),
                0.45f,
                0.14f);
            Material flowerFieldMat = CreateOrUpdateGrassFieldMaterial(
                FlowerFieldMatPath,
                Color.white,
                new Color(0.76f, 0.82f, 0.74f, 1f),
                new Color(1.12f, 1.12f, 1.08f, 1f),
                new Color(1.03f, 1.02f, 0.98f, 1f),
                new Color(0.96f, 1.00f, 1.02f, 1f),
                0.28f,
                0.10f);

            UpdateTerrainCliffMaterialSlots();
            UpdateDistantMountainMaterial();

            // Phase 2: Skybox & non-destructive disable of boxy DriftingClouds
            RenderSettings.skybox = skyboxMat;
            RenderSettings.fogColor = new Color(0.76f, 0.87f, 0.95f, 1f);
            bool cloudsDisabled = DisableBlockyCloudsNonDestructively();
            DynamicGI.UpdateEnvironment();

            // Locate live terrain and water/bridge exclusions without touching any user-edited objects
            var terrainGo = GameObject.Find("OpenWorldValleyTerrain");
            if (terrainGo == null)
            {
                throw new InvalidOperationException("OpenWorldValleyTerrain not found in active scene.");
            }
            var terrainCollider = terrainGo.GetComponent<MeshCollider>();
            var terrainFilter = terrainGo.GetComponent<MeshFilter>();
            if (terrainCollider == null || terrainFilter == null || terrainFilter.sharedMesh == null)
            {
                throw new InvalidOperationException("OpenWorldValleyTerrain requires a MeshCollider and sharedMesh.");
            }
            Mesh terrainMesh = terrainFilter.sharedMesh;
            int[] terrainTris = terrainMesh.triangles;
            Color[] terrainColors = terrainMesh.colors;

            List<Bounds> waterExclusions = CollectWaterAndBridgeExclusions();

            // Phase 3: Additive Stylized Rock Crags
            var rockResult = BuildAdditiveRockCrags(terrainCollider, terrainTris, terrainColors, waterExclusions, rockGrayMat, rockBrownMat);
            Physics.SyncTransforms();

            // Phase 4: Additive SimpleNaturePack Grass & Wildflower Chunks
            var grassResult = BuildAdditiveGrassAndFlowerChunks(terrainCollider, terrainTris, terrainColors, waterExclusions, grassFieldMat, flowerFieldMat);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            sb.AppendLine($"Skybox={skyboxMat.name}, DriftingCloudsDisabled={cloudsDisabled}");
            sb.AppendLine($"RockCrags: cliffRocks={rockResult.cliffRocks}, groundBoulders={rockResult.boulders}");
            sb.AppendLine($"GrassField: grass02={grassResult.grass02Count}, grass01={grassResult.grass01Count}, flowers={grassResult.flowerCount}, grassChunks={grassResult.grassChunks}, flowerChunks={grassResult.flowerChunks}");
            return sb.ToString();
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static void EnsureNormalMap(string texturePath)
        {
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null) return;
            if (importer.textureType != TextureImporterType.NormalMap || importer.anisoLevel < 4)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureAlbedoAniso(string texturePath, int aniso)
        {
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null) return;
            if (importer.anisoLevel != aniso)
            {
                importer.anisoLevel = aniso;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFbxReadable(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }

        private static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Material CreateOrUpdateSkyboxMaterial()
        {
            Shader skyShader = Shader.Find("Skybox/Panoramic");
            Material mat = LoadOrCreateMaterial(SkyboxMatPath, skyShader);
            Texture skyTex = AssetDatabase.LoadAssetAtPath<Texture>(SkyboxTexPath);
            mat.SetTexture("_MainTex", skyTex);
            mat.SetFloat("_Mapping", 1f);
            mat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            mat.SetFloat("_ImageType", 0f);
            mat.SetColor("_Tint", new Color(0.52f, 0.54f, 0.57f, 1.0f));
            mat.SetFloat("_Exposure", 1.05f);
            // FS003_Day sun disc sits around u ~ 0.765; rotate skybox to match Directional Light Euler(33, 205, 0) (sun in NNE azimuth ~25 deg).
            mat.SetFloat("_Rotation", 160f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateRockMaterial(string matPath, string albedoPath, Color baseTint, float bumpScale, float smoothness)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = LoadOrCreateMaterial(matPath, litShader);
            Texture albedo = AssetDatabase.LoadAssetAtPath<Texture>(albedoPath);
            Texture normal = AssetDatabase.LoadAssetAtPath<Texture>(RockNormalPath);

            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", baseTint);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateGrassFieldMaterial(
            string matPath,
            Color baseColor,
            Color rootTint,
            Color tipTint,
            Color meadowVarA,
            Color meadowVarB,
            float translucency,
            float windAmp)
        {
            Shader grassShader = Shader.Find("Zenith/Nature/StylizedGrassFieldURP");
            if (grassShader == null)
            {
                throw new InvalidOperationException("Shader Zenith/Nature/StylizedGrassFieldURP not found.");
            }
            Material mat = LoadOrCreateMaterial(matPath, grassShader);
            Texture snpTex = AssetDatabase.LoadAssetAtPath<Texture>(SnpTexPath);

            mat.SetTexture("_BaseMap", snpTex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_RootTint", rootTint);
            mat.SetColor("_TipTint", tipTint);
            mat.SetColor("_MeadowVarA", meadowVarA);
            mat.SetColor("_MeadowVarB", meadowVarB);
            mat.SetColor("_TranslucencyColor", new Color(0.85f, 0.95f, 0.45f, 1f));
            mat.SetFloat("_TranslucencyStrength", translucency);
            mat.SetFloat("_WindSpeed", 1.65f);
            mat.SetFloat("_WindAmplitude", windAmp);
            mat.SetFloat("_WindFrequency", 0.16f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpdateTerrainCliffMaterialSlots()
        {
            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMatPath);
            if (terrainMat == null) return;

            Texture cliffAlbedo = AssetDatabase.LoadAssetAtPath<Texture>(CliffAlbedoPath);
            Texture cliffNormal = AssetDatabase.LoadAssetAtPath<Texture>(CliffNormalPath);
            if (cliffAlbedo != null) terrainMat.SetTexture("_CliffTex", cliffAlbedo);
            if (cliffNormal != null) terrainMat.SetTexture("_CliffNormalTex", cliffNormal);
            terrainMat.SetFloat("_CliffTiling", 0.095f);
            terrainMat.SetColor("_CliffTint", new Color(0.36f, 0.45f, 0.54f, 1f));
            terrainMat.SetFloat("_CliffNormalStrength", 0.95f);
            EditorUtility.SetDirty(terrainMat);
        }

        private static void UpdateDistantMountainMaterial()
        {
            Material dmMat = AssetDatabase.LoadAssetAtPath<Material>(DistantMtMatPath);
            if (dmMat == null) return;

            Texture cliffAlbedo = AssetDatabase.LoadAssetAtPath<Texture>(CliffAlbedoPath);
            Texture cliffNormal = AssetDatabase.LoadAssetAtPath<Texture>(CliffNormalPath);
            if (cliffAlbedo != null) dmMat.SetTexture("_RockTex", cliffAlbedo);
            if (cliffNormal != null) dmMat.SetTexture("_RockNormalTex", cliffNormal);
            dmMat.SetFloat("_RockTiling", 0.022f);
            dmMat.SetFloat("_RockDetailStrength", 0.62f);
            dmMat.SetFloat("_RockNormalStrength", 1.15f);
            dmMat.SetColor("_MistColor", new Color(0.76f, 0.87f, 0.95f, 1f));
            EditorUtility.SetDirty(dmMat);
        }

        private static bool DisableBlockyCloudsNonDestructively()
        {
            var atm = GameObject.Find("Stage1_MountainForest/07_LightingAndAtmosphere/LivingWorldAtmosphere");
            if (atm == null) return false;
            Transform clouds = atm.transform.Find("DriftingClouds");
            if (clouds == null) return false;
            if (clouds.gameObject.activeSelf)
            {
                clouds.gameObject.SetActive(false);
            }
            return true;
        }

        private static List<Bounds> CollectWaterAndBridgeExclusions()
        {
            var list = new List<Bounds>();
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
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
                    b.Expand(new Vector3(1.5f, 20f, 1.5f));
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

        private static (int cliffRocks, int boulders) BuildAdditiveRockCrags(
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material rockGrayMat,
            Material rockBrownMat)
        {
            var cliffsRoot = GameObject.Find("Stage1_MountainForest/02_CliffsAndBoundaries");
            if (cliffsRoot == null)
            {
                throw new InvalidOperationException("02_CliffsAndBoundaries not found.");
            }

            Transform existing = cliffsRoot.transform.Find("Zone1_StylizedRockCrags");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var container = new GameObject("Zone1_StylizedRockCrags");
            container.transform.SetParent(cliffsRoot.transform, false);

            Mesh[] rockMeshes = new Mesh[3];
            Mesh[] rockClds = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                rockMeshes[i] = LoadMeshFromAsset(RockFbxPaths[i]);
                rockClds[i] = LoadMeshFromAsset(RockCldPaths[i]);
                if (rockMeshes[i] == null || rockClds[i] == null)
                {
                    throw new InvalidOperationException("Failed to load Stylized Rock Sample meshes/colliders.");
                }
            }

            var rng = new System.Random(202612101);
            var placedClusterCenters = new List<Vector2>();
            int cliffClusterCount = 0;
            int cliffRockCount = 0;
            int boulderCount = 0;

            // Tier 1: Bold Hillside Cliff Crags anchored deeply so downhill edges never float
            for (int attempt = 0; attempt < 1100 && cliffClusterCount < 30; attempt++)
            {
                float x = Mathf.Lerp(-92f, 118f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-195f, -5f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 2.5f)) continue;

                // Keep spacing between separate cliff formations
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
                bool isHillside = pt.y > 6.5f || (norm.y < 0.86f && norm.y > 0.65f);
                if (!isHillside || norm.y < 0.64f) continue;
                if (splat.r >= 0.08f || splat.g >= 0.08f || splat.a >= 0.15f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 1.2f, 3.8f, terrainCollider, container.transform)) continue;

                int pieces = rng.Next(2, 4);
                bool anyPlaced = false;
                for (int p = 0; p < pieces; p++)
                {
                    float ox = x + (float)(rng.NextDouble() * 3.8 - 1.9);
                    float oz = z + (float)(rng.NextDouble() * 3.8 - 1.9);
                    if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, ox, oz, out Vector3 pPt, out Vector3 pNorm, out Color pSplat, out float pBlockY))
                        continue;
                    if (pBlockY > pPt.y + 0.12f || pSplat.r >= 0.08f || pSplat.a >= 0.15f) continue;

                    int variant = rng.Next(0, 3);
                    float sx = Mathf.Lerp(2.4f, 4.6f, (float)rng.NextDouble());
                    float sy = Mathf.Lerp(2.2f, 4.4f, (float)rng.NextDouble());
                    float sz = Mathf.Lerp(2.4f, 4.6f, (float)rng.NextDouble());

                    // Sample perimeter ground heights around the rock footprint so downhill sides never hang in thin air
                    float perimR = Mathf.Max(sx, sz) * 0.85f;
                    float minEdgeY = pPt.y;
                    for (int k = 0; k < 4; k++)
                    {
                        float dx = (k == 0 ? perimR : (k == 1 ? -perimR : 0f));
                        float dz = (k == 2 ? perimR : (k == 3 ? -perimR : 0f));
                        if (TrySampleTerrain(terrainCollider, terrainTris, terrainColors, ox + dx, oz + dz, out Vector3 edgePt, out _, out _, out _))
                        {
                            if (edgePt.y < minEdgeY) minEdgeY = edgePt.y;
                        }
                    }

                    // Skip if slope drops more than the rock height can absorb cleanly
                    if (pPt.y - minEdgeY > sy * 0.95f) continue;

                    float anchoredY = Mathf.Min(pPt.y - 0.55f, minEdgeY - 0.25f);
                    Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, pNorm), 0.55f);
                    Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

                    var rockGo = new GameObject($"Z1_HillCrag_{(cliffClusterCount + 1):00}_{p}");
                    rockGo.transform.SetParent(container.transform, false);
                    rockGo.transform.position = new Vector3(ox, anchoredY, oz);
                    rockGo.transform.rotation = tilt * yaw;
                    rockGo.transform.localScale = new Vector3(sx, sy, sz);

                    var mf = rockGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = rockMeshes[variant];
                    var mr = rockGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = rng.NextDouble() < 0.72 ? rockGrayMat : rockBrownMat;
                    var mc = rockGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = rockClds[variant];

                    cliffRockCount++;
                    anyPlaced = true;
                }

                if (anyPlaced)
                {
                    placedClusterCenters.Add(new Vector2(x, z));
                    cliffClusterCount++;
                }
            }

            // Tier 2A: Pond-bank & Brook accent boulders around (-5, -94)
            Vector2 pondCenter = new Vector2(-5f, -94f);
            for (int attempt = 0; attempt < 220 && boulderCount < 10; attempt++)
            {
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float rad = Mathf.Lerp(7.2f, 12.8f, (float)rng.NextDouble());
                float x = pondCenter.x + Mathf.Cos(ang) * rad;
                float z = pondCenter.y + Mathf.Sin(ang) * rad;

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 0.25f)) continue;
                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (splat.r >= 0.10f || splat.g >= 0.10f || splat.a >= 0.28f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 0.5f, 2.0f, terrainCollider, container.transform)) continue;

                SpawnGroundBoulder(container.transform, $"Z1_PondBoulder_{boulderCount:00}", x, z, pt, norm, rng, rockMeshes, rockClds, rockGrayMat, rockBrownMat);
                boulderCount++;
            }

            // Tier 2B: Hillside base & rocky edge boulders
            for (int attempt = 0; attempt < 360 && boulderCount < 22; attempt++)
            {
                float x = Mathf.Lerp(-68f, 94f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-172f, -12f, (float)rng.NextDouble());

                if (IsInsideWaterOrBridge(x, z, waterExclusions, 1.0f)) continue;
                if (!TrySampleTerrain(terrainCollider, terrainTris, terrainColors, x, z, out Vector3 pt, out Vector3 norm, out Color splat, out float blockY))
                    continue;
                if (blockY > pt.y + 0.12f) continue;
                if (pt.y < 1.6f || pt.y > 10.5f || norm.y < 0.72f) continue;
                if (splat.r >= 0.10f || splat.g >= 0.10f || splat.a >= 0.25f) continue;
                if (HasNearbyForeignCollider(pt + Vector3.up * 0.6f, 2.2f, terrainCollider, container.transform)) continue;

                SpawnGroundBoulder(container.transform, $"Z1_EdgeBoulder_{boulderCount:00}", x, z, pt, norm, rng, rockMeshes, rockClds, rockGrayMat, rockBrownMat);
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
            float sx = Mathf.Lerp(0.75f, 1.95f, (float)rng.NextDouble());
            float sy = Mathf.Lerp(0.65f, 1.45f, (float)rng.NextDouble());
            float sz = Mathf.Lerp(0.75f, 1.95f, (float)rng.NextDouble());

            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, norm), 0.45f);
            Quaternion yaw = Quaternion.Euler((float)(rng.NextDouble() * 10f - 5f), (float)(rng.NextDouble() * 360f), (float)(rng.NextDouble() * 10f - 5f));

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, pt.y - 0.18f, z);
            go.transform.rotation = tilt * yaw;
            go.transform.localScale = new Vector3(sx, sy, sz);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = rockMeshes[variant];
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rng.NextDouble() < 0.55 ? grayMat : brownMat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = rockClds[variant];
        }

        private static SourceMeshData ExtractSourceMeshData(string prefabPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (go == null)
            {
                throw new InvalidOperationException("Prefab not found: " + prefabPath);
            }
            var mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                throw new InvalidOperationException("Mesh not found on prefab: " + prefabPath);
            }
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

        private static (int grass02Count, int grass01Count, int flowerCount, int grassChunks, int flowerChunks) BuildAdditiveGrassAndFlowerChunks(
            MeshCollider terrainCollider,
            int[] terrainTris,
            Color[] terrainColors,
            List<Bounds> waterExclusions,
            Material grassMat,
            Material flowerMat)
        {
            var foliageRoot = GameObject.Find("Stage1_MountainForest/04_FoliageAndTrees");
            if (foliageRoot == null)
            {
                throw new InvalidOperationException("04_FoliageAndTrees not found.");
            }

            Transform existing = foliageRoot.transform.Find("Zone1_StylizedGrassField");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            // Clean old chunk assets strictly inside our dedicated folder
            string[] oldAssets = AssetDatabase.FindAssets("", new[] { ChunksDir });
            for (int i = 0; i < oldAssets.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(oldAssets[i]);
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }

            var container = new GameObject("Zone1_StylizedGrassField");
            container.transform.SetParent(foliageRoot.transform, false);

            SourceMeshData grass01 = ExtractSourceMeshData(Grass01PrefabPath);
            SourceMeshData grass02 = ExtractSourceMeshData(Grass02PrefabPath);
            SourceMeshData flowers01 = ExtractSourceMeshData(Flowers01PrefabPath);
            SourceMeshData flowers02 = ExtractSourceMeshData(Flowers02PrefabPath);

            const float minX = -58f;
            const float maxX = 88f;
            const float minZ = -168f;
            const float maxZ = -16f;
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

            // Stratified jittered grid across Zone 1 meadows (~0.64m base spacing => lush stylized meadow coverage)
            const int sampleCols = 228;
            const int sampleRows = 236;
            float stepX = (maxX - minX) / sampleCols;
            float stepZ = (maxZ - minZ) / sampleRows;

            var rng = new System.Random(20261210);
            int g02Count = 0;
            int g01Count = 0;
            int flwCount = 0;

            for (int row = 0; row < sampleRows; row++)
            {
                for (int col = 0; col < sampleCols; col++)
                {
                    float x = minX + (col + (float)rng.NextDouble()) * stepX;
                    float z = minZ + (row + (float)rng.NextDouble()) * stepZ;

                    if (IsInsideWaterOrBridge(x, z, waterExclusions, 0.15f)) continue;

                    // Organic meadow clumping via layered Perlin noise before expensive physics checks
                    float clumpA = Mathf.PerlinNoise(x * 0.068f + 13.7f, z * 0.068f + 29.1f);
                    float clumpB = Mathf.PerlinNoise(x * 0.185f + 71.3f, z * 0.185f + 43.9f);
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

                    // Decide tuft composition smoothly based on road border + clump density
                    float nearRoad = Mathf.Clamp01((splat.r - 0.05f) / 0.15f);
                    float acceptProb = Mathf.Lerp(0.55f, 0.96f, Mathf.InverseLerp(0.24f, 0.72f, clump));
                    if (rng.NextDouble() > acceptProb) continue;

                    // Primary short/medium grass tuft (Grass_02)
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
                            grass02,
                            rootPos,
                            alignNorm * yaw,
                            new Vector3(xzScale, yScale, xzScale),
                            (float)rng.NextDouble(),
                            patchVar,
                            0.95f);
                        g02Count++;
                    }
                    // Taller accent grass tuft (Grass_01) in lush patches
                    else if (g01Count < 2600 && clump > 0.40f && nearRoad < 0.35f)
                    {
                        float xzScale = Mathf.Lerp(1.30f, 2.15f, (float)rng.NextDouble());
                        float yScale = Mathf.Lerp(1.30f, 2.15f, (float)rng.NextDouble());
                        Quaternion yaw = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                        grassBuilders[cz, cx].Append(
                            grass01,
                            rootPos,
                            alignNorm * yaw,
                            new Vector3(xzScale, yScale, xzScale),
                            (float)rng.NextDouble(),
                            patchVar,
                            0.85f);
                        g01Count++;
                    }

                    // Wildflower clusters (Flowers_01 / Flowers_02) in sunlit meadow pockets & pond/brook surroundings
                    float distToPond = Vector2.Distance(new Vector2(x, z), new Vector2(-5f, -94f));
                    float flowerChance = distToPond < 22f ? 0.14f : (clump > 0.50f ? 0.055f : 0.025f);
                    if (flwCount < 340 && nearRoad < 0.25f && rng.NextDouble() < flowerChance)
                    {
                        SourceMeshData flwSrc = rng.NextDouble() < 0.5 ? flowers01 : flowers02;
                        float s = Mathf.Lerp(1.15f, 1.75f, (float)rng.NextDouble());
                        Quaternion yaw = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360f), 0f);
                        flowerBuilders[cz, cx].Append(
                            flwSrc,
                            rootPos + new Vector3(0.18f, 0f, -0.14f),
                            alignNorm * yaw,
                            new Vector3(s, s, s),
                            (float)rng.NextDouble(),
                            patchVar,
                            0.55f);
                        flwCount++;
                    }
                }
            }

            int grassChunkCount = 0;
            int flowerChunkCount = 0;

            for (int r = 0; r < gridChunks; r++)
            {
                for (int c = 0; c < gridChunks; c++)
                {
                    if (grassBuilders[r, c].TuftCount > 0)
                    {
                        string assetName = $"Zone1_GrassChunk_{r}_{c}";
                        Mesh m = grassBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{ChunksDir}/{assetName}.asset");

                        var chunkGo = new GameObject(assetName);
                        chunkGo.transform.SetParent(container.transform, false);
                        var mf = chunkGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = m;
                        var mr = chunkGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = grassMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        grassChunkCount++;
                    }

                    if (flowerBuilders[r, c].TuftCount > 0)
                    {
                        string assetName = $"Zone1_FlowerChunk_{r}_{c}";
                        Mesh m = flowerBuilders[r, c].BuildMeshAsset(assetName);
                        AssetDatabase.CreateAsset(m, $"{ChunksDir}/{assetName}.asset");

                        var chunkGo = new GameObject(assetName);
                        chunkGo.transform.SetParent(container.transform, false);
                        var mf = chunkGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = m;
                        var mr = chunkGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = flowerMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        flowerChunkCount++;
                    }
                }
            }

            return (g02Count, g01Count, flwCount, grassChunkCount, flowerChunkCount);
        }
    }
}
