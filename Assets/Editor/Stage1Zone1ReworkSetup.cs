using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Zenith.EditorTools
{
    /// <summary>
    /// Idempotent Zone 1 Sunlit Mountain Morning AAA Rework for Stage1_MountainForest.
    /// - 4-layer Handpainted Terrain Textures + Triplanar Cliffs + Texture-Derived Bump Normals
    /// - Multi-Layer Distant Mountain Vista Ring (eliminating the "boxed-in cage" feel)
    /// - Zone 1 Jade Pond, Winding Mountain Brook, Walkable Timber Footbridge & Rocky Shoreline
    /// - Real-Time Volumetric Sun Shafts (God Rays), Vefects Fire, LeavesFallEffect
    /// - Rich hillside forest, trail-border wildflowers & 3D meadow ground cover (zero bamboo in Zone 1)
    /// </summary>
    public static class Stage1Zone1ReworkSetup
    {
        private const string TargetSceneName = "Stage1_MountainForest";
        private const string MatDir = "Assets/Materials/Stage1";
        private const string VolumeProfilePath = MatDir + "/Stage1MountainVolumeProfile.asset";
        private const string PCRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string PCRPAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string SunShaftsMatPath = MatDir + "/Stage1_VolumetricSunShafts.mat";
        private const string SunShaftsFeatureName = "Zenith_VolumetricSunShafts";
        private const string DistantMountainMeshPath = MatDir + "/Stage1_DistantMountains.asset";
        private const string DistantMountainMatPath = MatDir + "/Stage1_DistantMountains.mat";
        private const string Z1PondMeshPath = MatDir + "/Stage1_Z1PondMesh.asset";
        private const string Z1BrookMeshPath = MatDir + "/Stage1_Z1BrookMesh.asset";

        // Handpainted Ground Textures
        private const string HpTexRoot = "Assets/MapAssets/Handpainted_Grass_and_Ground_Textures/Textures/";
        private const string GrassTexPath = HpTexRoot + "Grass/Grass_normal/Grass_normal_up.png";
        private const string GrassDarkTexPath = HpTexRoot + "Grass/Grass_darked/Grass_darked_up.png";
        private const string TrailTexPath = HpTexRoot + "Dirt/dirt_desatured_rocks/dirt_desatured_rocks_up.png";
        private const string CliffTexPath = HpTexRoot + "Dirt/dirt_overdesatured/dirt_overdesatured_up.png";
        private const string StoneTexPath = HpTexRoot + "Dirt/dirt_lighted_rocks/dirt_lighted_rocks_up.png";

        // Prefab Directories
        private const string LPWPrefabDir = "Assets/MapAssets/Nicrom/Shaders/Wind/Prefabs/";
        private const string LPWTexDir = "Assets/MapAssets/Nicrom/Shaders/Wind/Assets/Textures/";
        private const string SNPPrefabDir = "Assets/MapAssets/SimpleNaturePack/Prefabs/";
        private const string KayKitBossDir = "Assets/Boss/Environment/KayKit/";
        private const string KayKitDungeonDir = "Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/";
        private const string TeahouseDir = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/";
        private const string WuxiaInnDir = "Assets/MapAssets/Wuxia_Inn/Exports/FBX/";

        // Vefects & Leaves Prefabs
        private const string VefectsFireSmallPath = "Assets/MapAssets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Small_Smoke.prefab";
        private const string VefectsFireMedPath = "Assets/MapAssets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Medium_Smoke.prefab";
        private const string GreenLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/GreenLeafFall.prefab";
        private const string RedLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/RedLeafFall.prefab";
        private const string YellowLeafFallPath = "Assets/MapAssets/LeavesFallEffect/Prefabs/YellowLeafFall.prefab";

        private const string Zone1PoisRootName = "Zone1_Rework_POIs";

        // Zone 1 pruning bounds (leaves Zones 2-6 untouched)
        private const float Z1MinX = -75f;
        private const float Z1MaxX = 115f;
        private const float Z1MinZ = -205f;
        private const float Z1MaxZ = -38f;

        private static readonly (Vector2 a, Vector2 b)[] Zone1Trails =
        {
            (new Vector2(  0f, -162f), new Vector2(  6f, -142f)),
            (new Vector2(  6f, -142f), new Vector2( 18f, -112f)),
            (new Vector2( -8f, -154f), new Vector2(-22f, -158f)),
            (new Vector2(-22f, -158f), new Vector2(-26f, -165f)),
            (new Vector2(-26f, -165f), new Vector2(-30f, -172f)),
            (new Vector2( 18f, -112f), new Vector2( 42f, -104f)),
            (new Vector2( 42f, -104f), new Vector2( 64f, -102f)),
            (new Vector2( 42f, -104f), new Vector2( 54f, -114f)),
            (new Vector2( 64f, -102f), new Vector2( 74f,  -92f)),
            (new Vector2( 18f, -112f), new Vector2(-12f, -112f)),
            (new Vector2(-12f, -112f), new Vector2(-48f, -138f)),
            (new Vector2(-48f, -138f), new Vector2(-86f, -104f)),
            (new Vector2( 74f,  -92f), new Vector2(112f,  -62f)),
            (new Vector2( 14f, -136f), new Vector2( 26f, -136f)),
        };

        private static readonly (Vector2 center, float radius)[] Zone1ExclusionPads =
        {
            (new Vector2(  0.0f, -162.0f), 6.5f),  // Player Spawn
            (new Vector2( -8.9f, -153.1f), 4.5f),  // Master SuFu
            (new Vector2(-12.0f, -150.0f), 9.5f),  // Master Hermitage
            (new Vector2(  7.5f, -154.5f), 5.0f),  // Training Corner
            (new Vector2(-30.0f, -172.0f), 6.5f),  // Back-Garden Relic Hut
            (new Vector2( 54.0f, -114.0f), 7.5f),  // Guard Pavilion
            (new Vector2( 18.0f, -112.0f), 9.5f),  // Camp 1 Gate Road
            (new Vector2( 40.0f, -106.0f), 7.5f),  // Camp 3 East Fork
            (new Vector2( 64.0f, -102.0f), 8.5f),  // Camp 2 East Thicket
            (new Vector2( 26.0f, -136.0f), 6.2f),  // Eastern Vista Knoll
            (new Vector2(-48.0f, -138.0f), 6.0f),  // Gate Pass 1->2
            (new Vector2( -4.5f, -112.0f), 5.8f),  // Brook Footbridge
        };

        [MenuItem("Zenith/Rework Zone 1 (Open Horizon, Pond & Daylight AAA)", priority = 150)]
        public static void Apply()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Stage1Zone1ReworkSetup] Stop Play Mode before applying Zone 1 rework.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.name != TargetSceneName)
            {
                Debug.LogError($"[Stage1Zone1ReworkSetup] Active scene must be '{TargetSceneName}', found '{activeScene.name}'.");
                return;
            }

            GameObject stageRoot = GameObject.Find("Stage1_MountainForest");
            if (stageRoot == null)
            {
                Debug.LogError("[Stage1Zone1ReworkSetup] Missing 'Stage1_MountainForest' root object.");
                return;
            }

            // 1. Configure Handpainted textures, rebuild smooth 240x240 terrain (open horizon + Jade Pond & Brook)
            EnsureHandpaintedTextureImports();
            MeshCollider terrainCol = RebuildAndApplySmoothTerrain(stageRoot.transform);
            Physics.SyncTransforms();

            // 2. Build Multi-Layer Distant Mountain Vista Ring & Apply Sunlit Morning Atmosphere + God Rays
            Material autumnHeroMat = ApplyDaylightAtmosphereAndGodRays(stageRoot.transform);
            BuildDistantMountainVistaRing(stageRoot.transform);

            // 3. Remove all Zone 1 bamboo & stray low walls, then re-sculpt trees, hillside forest & rich meadow cover
            RemoveZone1ArchitectureBamboo(stageRoot.transform);
            CleanupStrayZone1Cliffs(stageRoot.transform);
            ResculptZone1Foliage(stageRoot.transform, terrainCol, autumnHeroMat);

            // 4. Build clean logical Zone 1 POIs including Jade Pond, Brook & Timber Footbridge + 100% solid colliders
            BuildZone1MicroPOIs(stageRoot.transform, terrainCol, autumnHeroMat);

            // 5. Re-ground critical Zone 1 actors cleanly
            GroundExistingZone1Anchors(terrainCol);

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(activeScene);
            SceneView.RepaintAll();

            Debug.Log("[Stage1Zone1ReworkSetup] Zone 1 Open Horizon, Jade Pond/Brook & Daylight AAA rework applied and saved.");
        }

        // ---------------------------------------------------------------------
        // 1. Handpainted Texture Imports & Smooth Terrain
        // ---------------------------------------------------------------------

        private static void EnsureHandpaintedTextureImports()
        {
            string[] texPaths =
            {
                GrassTexPath, GrassDarkTexPath, TrailTexPath, CliffTexPath, StoneTexPath
            };

            foreach (string path in texPaths)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool changed = false;
                if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (importer.filterMode != FilterMode.Trilinear) { importer.filterMode = FilterMode.Trilinear; changed = true; }
                if (importer.anisoLevel < 8) { importer.anisoLevel = 8; changed = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
        }

        private static MeshCollider RebuildAndApplySmoothTerrain(Transform stageRoot)
        {
            Transform terrainParent = stageRoot.Find("01_TerrainAndPaths")
                ?? throw new InvalidOperationException("Missing 01_TerrainAndPaths.");
            Transform terrainTf = terrainParent.Find("OpenWorldValleyTerrain")
                ?? throw new InvalidOperationException("Missing OpenWorldValleyTerrain.");

            Mesh smoothMesh = Stage1MountainForestSetup.BuildSmoothDarkWuxiaTerrainMesh(240);
            var mf = terrainTf.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = smoothMesh;

            var mc = terrainTf.GetComponent<MeshCollider>() ?? terrainTf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = smoothMesh;

            Shader terrainShader = Shader.Find("Zenith/Nature/LowPolyTerrainURP")
                ?? throw new InvalidOperationException("Missing shader Zenith/Nature/LowPolyTerrainURP.");

            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_OpenValleyTerrain.mat");
            if (terrainMat == null)
            {
                terrainMat = new Material(terrainShader);
                AssetDatabase.CreateAsset(terrainMat, $"{MatDir}/Stage1_OpenValleyTerrain.mat");
            }
            else if (terrainMat.shader != terrainShader)
            {
                terrainMat.shader = terrainShader;
            }

            terrainMat.SetTexture("_GrassTex", Load<Texture2D>(GrassTexPath));
            terrainMat.SetTexture("_GrassDarkTex", Load<Texture2D>(GrassDarkTexPath));
            terrainMat.SetTexture("_TrailTex", Load<Texture2D>(TrailTexPath));
            terrainMat.SetTexture("_CliffTex", Load<Texture2D>(CliffTexPath));
            terrainMat.SetTexture("_StoneTex", Load<Texture2D>(StoneTexPath));

            terrainMat.SetColor("_BaseColor", Color.white);
            terrainMat.SetFloat("_Smoothness", 0.14f);
            terrainMat.SetColor("_GrassTint", new Color(0.95f, 1.00f, 0.90f, 1f));
            terrainMat.SetColor("_TrailTint", new Color(0.92f, 0.88f, 0.82f, 1f));
            terrainMat.SetColor("_StoneTint", new Color(0.76f, 0.80f, 0.82f, 1f));
            terrainMat.SetColor("_CliffTint", new Color(0.66f, 0.73f, 0.78f, 1f));
            terrainMat.SetColor("_RiverbedTint", new Color(0.48f, 0.58f, 0.56f, 1f));
            terrainMat.SetFloat("_GrassTiling", 0.22f);
            terrainMat.SetFloat("_TrailTiling", 0.24f);
            terrainMat.SetFloat("_StoneTiling", 0.26f);
            terrainMat.SetFloat("_CliffTiling", 0.22f);
            terrainMat.SetFloat("_BumpStrength", 0.72f);
            EditorUtility.SetDirty(terrainMat);

            var mr = terrainTf.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = terrainMat;
            EditorUtility.SetDirty(terrainTf.gameObject);
            return mc;
        }

        // ---------------------------------------------------------------------
        // 2. Distant Mountain Vista Ring + Sunlit Atmosphere + God Rays
        // ---------------------------------------------------------------------

        private static Material ApplyDaylightAtmosphereAndGodRays(Transform stageRoot)
        {
            TuneWindMat("Stage1_LPW_TreeWind.mat", "#88A87E", 0.22f, "#627D60", "#BFD6AE", "#FFEBC2", 3.0f);
            TuneWindMat("Stage1_SNP_TreeWind.mat", "#84A47A", 0.24f, "#5E795C", "#BAD2A8", "#FFEBC2", 3.0f);
            TuneWindMat("Stage1_SNP_FoliageWind.mat", "#82A276", 0.18f, "#5C7858", "#B6CF9F", "#FFE9BA", 3.0f);
            TuneWindMat("Stage1_LPW_GrassWind.mat", "#86A678", 0.18f, "#5E7B5A", "#BCE0A8", "#FFEBC2", 3.0f);

            Material grassCutout = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_LPW_GrassCutoutWind.mat");
            if (grassCutout != null)
            {
                grassCutout.SetColor("_BaseColor", Hex("#6E9454"));
                if (grassCutout.HasProperty("_Desaturation")) grassCutout.SetFloat("_Desaturation", 0.15f);
                EditorUtility.SetDirty(grassCutout);
            }

            Material lpwSolid = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_LPW_Solid.mat");
            if (lpwSolid != null)
            {
                lpwSolid.SetColor("_BaseColor", Hex("#8C969C"));
                EditorUtility.SetDirty(lpwSolid);
            }

            Material snpSolid = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_SNP_Solid.mat");
            if (snpSolid != null)
            {
                snpSolid.SetColor("_BaseColor", Hex("#949DA2"));
                EditorUtility.SetDirty(snpSolid);
            }

            Material stonePathMat = Load<Material>($"{MatDir}/Stage1_StonePath.mat");
            stonePathMat.SetColor("_BaseColor", Hex("#7A8287"));
            EditorUtility.SetDirty(stonePathMat);

            Material autumnHeroMat = CreateOrUpdateHeroCrimsonTreeMat();

            Quaternion sunRot = Quaternion.Euler(33f, 205f, 0f);
            GameObject dirGo = GameObject.Find("Directional Light");
            if (dirGo != null)
            {
                dirGo.transform.rotation = sunRot;
                Light sun = dirGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.color = Hex("#FFF2D8");
                    sun.intensity = 2.85f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.65f;
                    RenderSettings.sun = sun;
                }
                EditorUtility.SetDirty(dirGo);
            }

            GameObject fillGo = GameObject.Find("MountainSkyFillLight");
            if (fillGo != null)
            {
                Light fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = Hex("#9CC5EB");
                    fill.intensity = 0.75f;
                    fill.shadows = LightShadows.None;
                }
                EditorUtility.SetDirty(fillGo);
            }

            Material sunbeamMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_Sunbeam.mat");
            if (sunbeamMat != null)
            {
                sunbeamMat.SetColor("_Color", Hex("#FFF0C4"));
                sunbeamMat.SetFloat("_Intensity", 0.22f);
                if (sunbeamMat.HasProperty("_DepthFade")) sunbeamMat.SetFloat("_DepthFade", 2.2f);
                EditorUtility.SetDirty(sunbeamMat);
            }

            Transform sunbeamsRoot = stageRoot.Find("07_LightingAndAtmosphere/LivingWorldAtmosphere/Sunbeams");
            if (sunbeamsRoot != null)
            {
                for (int i = 0; i < sunbeamsRoot.childCount; i++)
                {
                    sunbeamsRoot.GetChild(i).rotation = Quaternion.Euler(26f, 205f, 0f);
                }
            }

            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_MountainSkybox.mat");
            if (skyMat != null)
            {
                skyMat.SetColor("_ZenithColor", Hex("#2E6CB8"));
                skyMat.SetColor("_MidSkyColor", Hex("#6BA9E3"));
                skyMat.SetColor("_HorizonColor", Hex("#CBE1F2"));
                skyMat.SetColor("_GroundColor", Hex("#7C929E"));
                skyMat.SetColor("_SunColor", Hex("#FFF9E6"));
                skyMat.SetColor("_SunHaloColor", Hex("#FFE0A3"));
                skyMat.SetFloat("_SunHaloIntensity", 0.95f);
                skyMat.SetColor("_CloudLitColor", Hex("#FFFBF2"));
                skyMat.SetColor("_CloudShadowColor", Hex("#9AB8D4"));
                skyMat.SetColor("_CloudRimColor", Hex("#FFEBC2"));
                skyMat.SetFloat("_CloudCoverage", 0.44f);
                skyMat.SetFloat("_CloudSoftness", 0.14f);
                RenderSettings.skybox = skyMat;
                EditorUtility.SetDirty(skyMat);
            }

            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Stage1_StreamWater.mat");
            if (waterMat != null)
            {
                waterMat.SetColor("_DeepColor", Hex("#145463"));
                waterMat.SetColor("_ShallowColor", Hex("#2E8594"));
                waterMat.SetColor("_FoamColor", Hex("#D2F2F7"));
                if (waterMat.HasProperty("_FoamThreshold")) waterMat.SetFloat("_FoamThreshold", 0.84f);
                if (waterMat.HasProperty("_SpecularIntensity")) waterMat.SetFloat("_SpecularIntensity", 0.45f);
                if (waterMat.HasProperty("_SpecularPower")) waterMat.SetFloat("_SpecularPower", 64f);
                EditorUtility.SetDirty(waterMat);
            }

            // Extend Main Camera farClipPlane so 680m Distant Mountain Ring renders completely
            if (Camera.main != null && Camera.main.farClipPlane < 1200f)
            {
                Camera.main.farClipPlane = 1200f;
                EditorUtility.SetDirty(Camera.main);
            }

            // Lower exponential fog density slightly so distant mountain vista rings stay crisp
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#A8CCF0");
            RenderSettings.ambientEquatorColor = Hex("#8FAAB8");
            RenderSettings.ambientGroundColor = Hex("#4E5E48");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#C5DBE8");
            RenderSettings.fogDensity = 0.0022f;
            DynamicGI.UpdateEnvironment();

            UpdatePCRPAssetShadows();
            UpdatePCRendererFeatures();
            UpdateVolumeProfile();

            return autumnHeroMat;
        }

        private static void BuildDistantMountainVistaRing(Transform stageRoot)
        {
            Transform cliffsRoot = stageRoot.Find("02_CliffsAndBoundaries")
                ?? throw new InvalidOperationException("Missing 02_CliffsAndBoundaries.");

            Transform oldVista = cliffsRoot.Find("DistantMountainVistaRing");
            if (oldVista != null) Object.DestroyImmediate(oldVista.gameObject);

            Shader mtnShader = Shader.Find("Zenith/Environment/DistantMountainURP")
                ?? throw new InvalidOperationException("Missing shader Zenith/Environment/DistantMountainURP.");

            Material mtnMat = AssetDatabase.LoadAssetAtPath<Material>(DistantMountainMatPath);
            if (mtnMat == null)
            {
                mtnMat = new Material(mtnShader);
                AssetDatabase.CreateAsset(mtnMat, DistantMountainMatPath);
            }
            else if (mtnMat.shader != mtnShader)
            {
                mtnMat.shader = mtnShader;
            }

            mtnMat.SetColor("_BaseColor", Hex("#4A6978"));
            mtnMat.SetColor("_MidColor", Hex("#6B8AA3"));
            mtnMat.SetColor("_PeakColor", Hex("#CBD8E0"));
            mtnMat.SetColor("_MistColor", Hex("#C5DBE8"));
            mtnMat.SetColor("_SunRimColor", Hex("#FFE8BA"));
            mtnMat.SetFloat("_HeightMin", -10f);
            mtnMat.SetFloat("_HeightMax", 185f);
            mtnMat.SetFloat("_MistBottom", 26f);
            mtnMat.SetFloat("_MistStrength", 0.50f);
            EditorUtility.SetDirty(mtnMat);

            Mesh mtnMesh = BuildDistantMountainMeshAsset();

            var vistaGo = new GameObject("DistantMountainVistaRing");
            vistaGo.transform.SetParent(cliffsRoot, false);
            vistaGo.isStatic = true;
            vistaGo.AddComponent<MeshFilter>().sharedMesh = mtnMesh;
            var mr = vistaGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mtnMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            EditorUtility.SetDirty(vistaGo);
        }

        private static Mesh BuildDistantMountainMeshAsset()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            void AddRidgeRing(float innerR, float peakR, float outerR, int segs, float baseMinH, float peakMinH, float peakMaxH, float phaseOffset, bool carveSunSaddle)
            {
                var ringInner = new Vector3[segs];
                var ringPeak = new Vector3[segs];
                var ringOuter = new Vector3[segs];

                for (int i = 0; i < segs; i++)
                {
                    float ang = (i / (float)segs) * Mathf.PI * 2f;
                    float cos = Mathf.Cos(ang);
                    float sin = Mathf.Sin(ang);

                    float n1 = Mathf.Sin(ang * 5f + phaseOffset) * 0.5f + 0.5f;
                    float n2 = Mathf.Cos(ang * 11f - phaseOffset * 1.7f) * 0.5f + 0.5f;
                    float n3 = Mathf.Sin(ang * 19f + phaseOffset * 0.6f) * 0.5f + 0.5f;
                    float jagged = Mathf.Pow(n1 * 0.45f + n2 * 0.35f + n3 * 0.20f, 1.15f);

                    float rPeak = peakR + (n2 - 0.5f) * 42f;
                    float hPeak = Mathf.Lerp(peakMinH, peakMaxH, jagged);

                    // Carve a scenic NNE Sunbreak Saddle (around +X=0.42, +Z=0.91 -> angle ~1.13 rad) so God Rays stream through
                    if (carveSunSaddle)
                    {
                        float angDiff = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 65f));
                        if (angDiff < 26f)
                        {
                            float sT = 1f - (angDiff / 26f);
                            sT = sT * sT * (3f - 2f * sT);
                            hPeak = Mathf.Lerp(hPeak, peakMinH * 0.72f, sT * 0.68f);
                        }
                    }

                    ringInner[i] = new Vector3(cos * innerR, baseMinH, sin * innerR);
                    ringPeak[i] = new Vector3(cos * rPeak, hPeak, sin * rPeak);
                    ringOuter[i] = new Vector3(cos * outerR, baseMinH, sin * outerR);
                }

                for (int i = 0; i < segs; i++)
                {
                    int next = (i + 1) % segs;
                    // Inner slope (two faceted triangles facing inward)
                    AddFacetTri(verts, norms, tris, ringInner[i], ringPeak[i], ringPeak[next]);
                    AddFacetTri(verts, norms, tris, ringInner[i], ringPeak[next], ringInner[next]);
                    // Outer slope
                    AddFacetTri(verts, norms, tris, ringPeak[i], ringOuter[i], ringOuter[next]);
                    AddFacetTri(verts, norms, tris, ringPeak[i], ringOuter[next], ringPeak[next]);
                }
            }

            // Ring 1: Mid-distance forested ridges overlapping outer terrain edge (242m) with NNE Sunbreak Saddle
            AddRidgeRing(242f, 340f, 445f, 144, -25f, 58f, 138f, 0.4f, carveSunSaddle: true);
            // Ring 2: Majestic outer alpine silhouettes rising behind Ring 1 saddles
            AddRidgeRing(445f, 560f, 690f, 144, -25f, 108f, 222f, 2.15f, carveSunSaddle: false);

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(DistantMountainMeshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "Stage1_DistantMountains" };
            else mesh.Clear();

            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, DistantMountainMeshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddFacetTri(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static void TuneWindMat(string fileName, string baseHex, float desat, string botHex, string topHex, string rimHex, float rimPow)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{fileName}");
            if (mat == null) return;
            mat.SetColor("_BaseColor", Hex(baseHex));
            if (mat.HasProperty("_Desaturation")) mat.SetFloat("_Desaturation", desat);
            if (mat.HasProperty("_BottomTint")) mat.SetColor("_BottomTint", Hex(botHex));
            if (mat.HasProperty("_TopTint")) mat.SetColor("_TopTint", Hex(topHex));
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", Hex(rimHex));
            if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", rimPow);
            EditorUtility.SetDirty(mat);
        }

        private static Material CreateOrUpdateHeroCrimsonTreeMat()
        {
            Shader windShader = Shader.Find("Zenith/Nature/LowPolyWindURP")
                ?? throw new InvalidOperationException("Missing shader Zenith/Nature/LowPolyWindURP.");

            string path = $"{MatDir}/Stage1_AutumnAccentTreeWind.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(windShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != windShader)
            {
                mat.shader = windShader;
            }

            mat.SetTexture("_BaseMap", Load<Texture2D>(LPWTexDir + "LPW_TextureAtlas_01.png"));
            mat.SetTexture("_NoiseTex", Load<Texture2D>(LPWTexDir + "LPW_NoiseMap_01.png"));
            mat.SetColor("_BaseColor", Hex("#C9523B"));
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Desaturation", 0.48f);
            mat.SetColor("_BottomTint", Hex("#7D3326"));
            mat.SetColor("_TopTint", Hex("#F07A56"));
            mat.SetColor("_RimColor", Hex("#FFD79E"));
            mat.SetFloat("_RimPower", 3.0f);
            mat.SetFloat("_WindDir", 35f);
            mat.SetFloat("_WindSpeed", 1.15f);
            mat.SetFloat("_WindAmplitude", 0.22f);
            mat.SetFloat("_WindMaxHeight", 10.0f);
            mat.SetFloat("_NoiseScale", 0.04f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpdatePCRPAssetShadows()
        {
            var rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PCRPAssetPath);
            if (rpAsset == null) return;
            var so = new SerializedObject(rpAsset);
            var shadowDist = so.FindProperty("m_ShadowDistance");
            if (shadowDist != null) shadowDist.floatValue = 120f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rpAsset);
        }

        private static void UpdatePCRendererFeatures()
        {
            Shader shaftsShader = Shader.Find("Zenith/PostFX/VolumetricSunShaftsURP")
                ?? throw new InvalidOperationException("Missing shader Zenith/PostFX/VolumetricSunShaftsURP.");

            Material shaftsMat = AssetDatabase.LoadAssetAtPath<Material>(SunShaftsMatPath);
            if (shaftsMat == null)
            {
                shaftsMat = new Material(shaftsShader);
                AssetDatabase.CreateAsset(shaftsMat, SunShaftsMatPath);
            }
            else if (shaftsMat.shader != shaftsShader)
            {
                shaftsMat.shader = shaftsShader;
            }
            shaftsMat.SetColor("_SunColor", Hex("#FFE9B8"));
            shaftsMat.SetFloat("_Intensity", 0.42f);
            shaftsMat.SetFloat("_Density", 0.92f);
            shaftsMat.SetFloat("_Decay", 0.95f);
            shaftsMat.SetFloat("_Weight", 0.075f);
            shaftsMat.SetFloat("_MaxRadius", 0.95f);
            EditorUtility.SetDirty(shaftsMat);

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PCRendererPath);
            if (rendererData == null) return;

            FullScreenPassRendererFeature shaftsFeature = null;
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(PCRendererPath);
            foreach (Object sub in subAssets)
            {
                if (sub == null) continue;
                if (sub.name == "ScreenSpaceAmbientOcclusion" || sub.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    var soSsao = new SerializedObject(sub);
                    SerializedProperty settings = soSsao.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetSerializedFloat(settings, "Intensity", 0.50f);
                        SetSerializedFloat(settings, "Radius", 0.45f);
                        SetSerializedFloat(settings, "DirectLightingStrength", 0.18f);
                        soSsao.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(sub);
                    }
                }
                else if (sub is FullScreenPassRendererFeature fs && sub.name == SunShaftsFeatureName)
                {
                    shaftsFeature = fs;
                }
            }

            if (shaftsFeature == null)
            {
                shaftsFeature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                shaftsFeature.name = SunShaftsFeatureName;
                AssetDatabase.AddObjectToAsset(shaftsFeature, rendererData);
                AssetDatabase.SaveAssets();
            }

            shaftsFeature.SetActive(true);
            shaftsFeature.passMaterial = shaftsMat;
            shaftsFeature.passIndex = 0;
            shaftsFeature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            shaftsFeature.fetchColorBuffer = false;
            shaftsFeature.requirements = ScriptableRenderPassInput.Depth;
            shaftsFeature.bindDepthStencilAttachment = false;
            EditorUtility.SetDirty(shaftsFeature);

            var soRd = new SerializedObject(rendererData);
            var feats = soRd.FindProperty("m_RendererFeatures");
            var fmap = soRd.FindProperty("m_RendererFeatureMap");
            bool alreadyInList = false;
            for (int i = 0; i < feats.arraySize; i++)
            {
                if (feats.GetArrayElementAtIndex(i).objectReferenceValue == shaftsFeature)
                {
                    alreadyInList = true;
                    break;
                }
            }

            if (!alreadyInList && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shaftsFeature, out _, out long localId))
            {
                int idx = feats.arraySize;
                feats.InsertArrayElementAtIndex(idx);
                feats.GetArrayElementAtIndex(idx).objectReferenceValue = shaftsFeature;
                if (fmap != null)
                {
                    fmap.InsertArrayElementAtIndex(idx);
                    fmap.GetArrayElementAtIndex(idx).longValue = localId;
                }
                soRd.ApplyModifiedPropertiesWithoutUndo();
            }

            rendererData.SetDirty();
            MethodInfo validateMethod = typeof(ScriptableRendererData).GetMethod(
                "ValidateRendererFeatures", BindingFlags.NonPublic | BindingFlags.Instance);
            validateMethod?.Invoke(rendererData, null);
            EditorUtility.SetDirty(rendererData);
        }

        private static void SetSerializedFloat(SerializedProperty parent, string propName, float value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(propName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
            }
        }

        private static void UpdateVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) return;

            if (profile.TryGet<Bloom>(out var bloom))
            {
                bloom.active = true;
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.42f);
                bloom.scatter.Override(0.65f);
                bloom.tint.Override(Hex("#FFF0D4"));
                EditorUtility.SetDirty(bloom);
            }

            if (profile.TryGet<ColorAdjustments>(out var colorAdj))
            {
                colorAdj.active = true;
                colorAdj.postExposure.Override(0.15f);
                colorAdj.contrast.Override(10f);
                colorAdj.saturation.Override(6f);
                colorAdj.colorFilter.Override(Color.white);
                EditorUtility.SetDirty(colorAdj);
            }

            if (profile.TryGet<Vignette>(out var vig))
            {
                vig.active = true;
                vig.intensity.Override(0.10f);
                vig.smoothness.Override(0.45f);
                vig.color.Override(Hex("#0A1014"));
                EditorUtility.SetDirty(vig);
            }

            if (!profile.TryGet<SplitToning>(out var split))
            {
                split = profile.Add<SplitToning>(true);
                split.name = "SplitToning";
                split.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(split, profile);
            }
            split.active = true;
            split.shadows.Override(Hex("#6892B8"));
            split.highlights.Override(Hex("#FFF0D4"));
            split.balance.Override(10f);
            EditorUtility.SetDirty(split);

            EditorUtility.SetDirty(profile);
        }

        // ---------------------------------------------------------------------
        // 3. Remove Zone 1 Bamboo & Re-sculpt Foliage + Hillside Forest + Meadow Cover
        // ---------------------------------------------------------------------

        private static void RemoveZone1ArchitectureBamboo(Transform stageRoot)
        {
            string[] targetPaths =
            {
                "03_ArchitectureAndLandmarks/Zone1_MasterHermitage/GateBamboo_L",
                "03_ArchitectureAndLandmarks/Zone1_MasterHermitage/GateBamboo_R",
                "03_ArchitectureAndLandmarks/Zone1_BackGardenRelicHut/HutBamboo_L",
                "03_ArchitectureAndLandmarks/Zone1_BackGardenRelicHut/HutBamboo_R",
                "03_ArchitectureAndLandmarks/Zone1_GuardPavilion/BambooSide",
            };
            foreach (string rel in targetPaths)
            {
                Transform t = stageRoot.Find(rel);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }

        private static void CleanupStrayZone1Cliffs(Transform stageRoot)
        {
            Transform cliffs = stageRoot.Find("02_CliffsAndBoundaries");
            if (cliffs == null) return;
            var toDestroy = new List<GameObject>();
            for (int i = 0; i < cliffs.childCount; i++)
            {
                Transform c = cliffs.GetChild(i);
                if (c.name.StartsWith("Zone1_LowStoneWall_", StringComparison.Ordinal))
                {
                    toDestroy.Add(c.gameObject);
                }
            }
            foreach (var go in toDestroy)
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void ResculptZone1Foliage(Transform stageRoot, MeshCollider terrainCol, Material autumnHeroMat)
        {
            Transform foliageRoot = stageRoot.Find("04_FoliageAndTrees")
                ?? throw new InvalidOperationException("Missing 04_FoliageAndTrees.");

            Transform treesRoot = foliageRoot.Find("Trees") ?? CreateChild(foliageRoot, "Trees");
            Transform bushesRoot = foliageRoot.Find("BushesBambooAndStumps") ?? CreateChild(foliageRoot, "BushesBambooAndStumps");
            Transform grassRoot = foliageRoot.Find("GrassAndDetails") ?? CreateChild(foliageRoot, "GrassAndDetails");

            PruneZone1Children(treesRoot);
            PruneZone1Children(bushesRoot);
            PruneZone1Children(grassRoot);

            GameObject lpwTreeA = Load<GameObject>(LPWPrefabDir + "LPW_Tree_A1_6.5m_01.prefab");
            GameObject lpwTreeB1 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_B1_9m_01.prefab");
            GameObject lpwTreeB2 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_B1_9m_02.prefab");
            GameObject lpwTreeC1 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_C1_9m_01.prefab");
            GameObject lpwTreeC2 = Load<GameObject>(LPWPrefabDir + "LPW_Tree_C1_11m_01.prefab");
            GameObject snpTree1 = Load<GameObject>(SNPPrefabDir + "Tree_01.prefab");
            GameObject snpTree2 = Load<GameObject>(SNPPrefabDir + "Tree_02.prefab");
            GameObject snpTree3 = Load<GameObject>(SNPPrefabDir + "Tree_03.prefab");

            GameObject bush1 = Load<GameObject>(SNPPrefabDir + "Bush_01.prefab");
            GameObject bush2 = Load<GameObject>(SNPPrefabDir + "Bush_02.prefab");
            GameObject bush3 = Load<GameObject>(SNPPrefabDir + "Bush_03.prefab");
            GameObject rock1 = Load<GameObject>(SNPPrefabDir + "Rock_01.prefab");
            GameObject rock2 = Load<GameObject>(SNPPrefabDir + "Rock_02.prefab");
            GameObject rock3 = Load<GameObject>(SNPPrefabDir + "Rock_03.prefab");
            GameObject rock4 = Load<GameObject>(SNPPrefabDir + "Rock_04.prefab");
            GameObject rock5 = Load<GameObject>(SNPPrefabDir + "Rock_05.prefab");
            GameObject lpwBoulder = Load<GameObject>(LPWPrefabDir + "LPW_Rock_Boulder_A1_01.prefab");
            GameObject stump = Load<GameObject>(SNPPrefabDir + "Stump_01.prefab");
            GameObject branch = Load<GameObject>(SNPPrefabDir + "Branch_01.prefab");
            GameObject mush1 = Load<GameObject>(SNPPrefabDir + "Mushroom_01.prefab");
            GameObject mush2 = Load<GameObject>(SNPPrefabDir + "Mushroom_02.prefab");

            GameObject grassA1 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_A1_40cm_01.prefab");
            GameObject grassA2 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_A1_50cm_01.prefab");
            GameObject grassB1 = Load<GameObject>(LPWPrefabDir + "LPW_Grass_B1_40cm_01.prefab");
            GameObject lpwFlower = Load<GameObject>(LPWPrefabDir + "LPW_Flower_A1_H70cm_01.prefab");
            GameObject snpGrass1 = Load<GameObject>(SNPPrefabDir + "Grass_01.prefab");
            GameObject snpGrass2 = Load<GameObject>(SNPPrefabDir + "Grass_02.prefab");
            GameObject snpFlower1 = Load<GameObject>(SNPPrefabDir + "Flowers_01.prefab");
            GameObject snpFlower2 = Load<GameObject>(SNPPrefabDir + "Flowers_02.prefab");

            Material lpwTreeMat = Load<Material>($"{MatDir}/Stage1_LPW_TreeWind.mat");
            Material snpTreeMat = Load<Material>($"{MatDir}/Stage1_SNP_TreeWind.mat");
            Material snpFoliageMat = Load<Material>($"{MatDir}/Stage1_SNP_FoliageWind.mat");
            Material snpSolidMat = Load<Material>($"{MatDir}/Stage1_SNP_Solid.mat");
            Material lpwSolidMat = Load<Material>($"{MatDir}/Stage1_LPW_Solid.mat");
            Material lpwGrassMat = Load<Material>($"{MatDir}/Stage1_LPW_GrassWind.mat");

            // 1. Place 4 Hero Crimson Sentinel Trees (Master, Relic Shrine, Vista, & Pond-Side)
            PlaceZone1Tree(treesRoot, terrainCol, lpwTreeB1, "Z1_HeroCrimson_Master", new Vector2(-18.5f, -145.5f), 25f, 1.75f, autumnHeroMat);
            PlaceZone1Tree(treesRoot, terrainCol, lpwTreeB2, "Z1_HeroCrimson_RelicShrine", new Vector2(-35.5f, -175.5f), 115f, 1.68f, autumnHeroMat);
            PlaceZone1Tree(treesRoot, terrainCol, lpwTreeB1, "Z1_HeroCrimson_Vista", new Vector2(28.5f, -138.0f), 210f, 1.85f, autumnHeroMat);
            PlaceZone1Tree(treesRoot, terrainCol, lpwTreeB2, "Z1_HeroCrimson_Pond", new Vector2(-16.0f, -91.5f), 45f, 1.65f, autumnHeroMat);

            // 2. Structured Framing Groves inside Zone 1 (NO bamboo, clear of Jade Pond & Brook!)
            (Vector2 center, float minR, float maxR, int count)[] groves =
            {
                (new Vector2(-20f, -135f), 2.5f, 12.0f, 12),
                (new Vector2( 16f, -160f), 2.5f, 11.5f, 11),
                (new Vector2(  1f, -128f), 2.0f,  8.5f,  8),
                (new Vector2( 36f, -144f), 2.5f, 13.0f, 14),
                (new Vector2( 48f, -126f), 2.5f, 11.0f, 11),
                (new Vector2( 76f, -112f), 2.5f, 12.0f, 12),
                (new Vector2( 50f,  -86f), 2.5f, 12.0f, 12),
                (new Vector2( 16f,  -88f), 2.5f, 11.0f, 10),
                (new Vector2(-28f, -120f), 2.5f, 11.5f, 10),
                (new Vector2(-38f, -156f), 2.5f,  9.5f,  9),
            };

            var rng = new System.Random(4201);
            var placedTrees = new List<Vector2>
            {
                new Vector2(-18.5f, -145.5f),
                new Vector2(-35.5f, -175.5f),
                new Vector2(28.5f, -138.0f),
                new Vector2(-16.0f, -91.5f)
            };

            GameObject[] lpwChoices = { lpwTreeA, lpwTreeB1, lpwTreeB2, lpwTreeC1, lpwTreeC2 };
            GameObject[] snpChoices = { snpTree1, snpTree2, snpTree3 };
            GameObject[] bushChoices = { bush1, bush2, bush3 };
            GameObject[] rockChoices = { rock1, rock2, rock3, rock4 };
            GameObject[] lpwGrassChoices = { grassA1, grassA2, grassB1 };
            GameObject[] snpGrassChoices = { snpGrass1, snpGrass2 };
            GameObject[] flowerChoices = { lpwFlower, snpFlower1, snpFlower2 };

            foreach (var g in groves)
            {
                int placedInGrove = 0;
                for (int tries = 0; tries < g.count * 12 && placedInGrove < g.count; tries++)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float rad = g.minR + (float)rng.NextDouble() * (g.maxR - g.minR);
                    Vector2 pt = g.center + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                    if (!IsZone1WalkableClear(pt, terrainCol, 4.8f, 0.80f)) continue;

                    bool tooClose = false;
                    for (int k = 0; k < placedTrees.Count; k++)
                    {
                        if (Vector2.SqrMagnitude(pt - placedTrees[k]) < 7.8f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;

                    placedTrees.Add(pt);
                    placedInGrove++;

                    bool useBroad = (placedInGrove % 3 == 0);
                    GameObject prefab = useBroad
                        ? snpChoices[rng.Next(snpChoices.Length)]
                        : lpwChoices[rng.Next(lpwChoices.Length)];
                    Material mat = useBroad ? snpTreeMat : lpwTreeMat;
                    float scale = (placedInGrove == 1)
                        ? 1.48f + (float)rng.NextDouble() * 0.30f
                        : 0.92f + (float)rng.NextDouble() * 0.42f;
                    float yaw = (float)(rng.NextDouble() * 360.0);

                    PlaceZone1Tree(treesRoot, terrainCol, prefab, $"Z1Grove_{prefab.name}", pt, yaw, scale, mat);

                    for (int u = 0; u < 2; u++)
                    {
                        float uAng = (float)(rng.NextDouble() * Math.PI * 2.0);
                        Vector2 uPt = pt + new Vector2(Mathf.Cos(uAng), Mathf.Sin(uAng)) * (1.15f + (float)rng.NextDouble() * 1.1f);
                        if (!IsZone1WalkableClear(uPt, terrainCol, 3.4f, 0.72f)) continue;
                        float uy = SampleGroundY(terrainCol, uPt.x, uPt.y);

                        if ((u + placedInGrove) % 3 == 0)
                        {
                            GameObject rk = rockChoices[rng.Next(rockChoices.Length)];
                            var rkGo = InstantiateProp(rk, bushesRoot, $"Z1RootRock_{rk.name}", new Vector3(uPt.x, uy - 0.08f, uPt.y),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                                Vector3.one * (0.75f + (float)rng.NextDouble() * 0.55f), snpSolidMat, false);
                            EnsureSolidCollider(rkGo);
                        }
                        else
                        {
                            GameObject bs = bushChoices[rng.Next(bushChoices.Length)];
                            InstantiateProp(bs, bushesRoot, $"Z1RootBush_{bs.name}", new Vector3(uPt.x, uy - 0.04f, uPt.y),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                                Vector3.one * (0.85f + (float)rng.NextDouble() * 0.55f), snpFoliageMat, false);
                        }
                    }
                }
            }

            // 3. Hillside & Ridge Silhouette Trees + Boulders (makes surrounding rolling hills feel forested, not bare!)
            int hillsidePlaced = 0;
            for (int tries = 0; tries < 3200 && hillsidePlaced < 155; tries++)
            {
                float x = Mathf.Lerp(-72f, 112f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-202f, -42f, (float)rng.NextDouble());
                Vector2 pt = new Vector2(x, z);
                float carve = Stage1MountainForestSetup.EvaluateCarveMaskPublic(x, z);
                if (carve < 0.04f || carve > 0.78f) continue;

                if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 240f))
                {
                    if (hit.normal.y < 0.56f) continue;
                    bool tooClose = false;
                    for (int k = 0; k < placedTrees.Count; k++)
                    {
                        if (Vector2.SqrMagnitude(pt - placedTrees[k]) < 12.25f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;

                    placedTrees.Add(pt);
                    hillsidePlaced++;

                    bool isCrimsonAccent = (hillsidePlaced % 42 == 0);
                    bool useBroad = !isCrimsonAccent && (hillsidePlaced % 4 == 0);
                    GameObject prefab = isCrimsonAccent
                        ? lpwTreeB1
                        : (useBroad ? snpChoices[rng.Next(snpChoices.Length)] : lpwChoices[rng.Next(lpwChoices.Length)]);
                    Material mat = isCrimsonAccent ? autumnHeroMat : (useBroad ? snpTreeMat : lpwTreeMat);
                    float scale = 1.05f + (float)rng.NextDouble() * 0.85f;
                    InstantiateProp(prefab, treesRoot, $"Z1HillTree_{hillsidePlaced:000}", new Vector3(x, hit.point.y - 0.15f, z),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * scale, mat, false);

                    if (hillsidePlaced % 5 == 0)
                    {
                        bool useLpwB = (hillsidePlaced % 10 == 0);
                        GameObject bPref = useLpwB ? lpwBoulder : rock5;
                        Material bMat = useLpwB ? lpwSolidMat : snpSolidMat;
                        float bScale = useLpwB ? (0.9f + (float)rng.NextDouble() * 0.6f) : (0.8f + (float)rng.NextDouble() * 0.5f);
                        InstantiateProp(bPref, bushesRoot, $"Z1HillRock_{hillsidePlaced:000}", new Vector3(x + 1.8f, hit.point.y - 0.25f, z - 1.2f),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * bScale, bMat, false);
                    }
                }
            }

            // 4. Rich Layered 3D Ground Cover across Zone 1 Meadows, Trail Borders & Pond/Brook Banks
            int meadowClusters = 0;
            for (int tries = 0; tries < 2200 && meadowClusters < 280; tries++)
            {
                float x = Mathf.Lerp(-50f, 88f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-184f, -80f, (float)rng.NextDouble());
                Vector2 pt = new Vector2(x, z);

                if (Stage1MountainForestSetup.EvaluateCarveMaskPublic(x, z) < 0.78f) continue;
                if (IsInsideZone1Water(pt, 0.35f)) continue;
                if (IsInsideExclusionPad(pt, -0.6f)) continue;

                float trailDist = MinTrailDistance(pt);
                if (trailDist < 2.4f) continue; // Keep road surface clean

                // Bias placement toward trail edges, pond/brook banks, and open meadows
                float waterDist = DistanceToZone1WaterEdge(pt);
                bool nearTrail = trailDist <= 5.2f;
                bool nearShore = waterDist <= 3.6f;
                if (!nearTrail && !nearShore && rng.NextDouble() > 0.42) continue;

                if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 240f))
                {
                    if (hit.normal.y < 0.80f) continue;
                    float y = hit.point.y;
                    meadowClusters++;

                    int kind = meadowClusters % 12;
                    if (kind < 6)
                    {
                        // Layered 3D grass tuft (LPW or SNP)
                        bool useSnp = (kind % 2 == 0);
                        GameObject gp = useSnp ? snpGrassChoices[rng.Next(snpGrassChoices.Length)] : lpwGrassChoices[rng.Next(lpwGrassChoices.Length)];
                        Material gm = useSnp ? snpFoliageMat : lpwGrassMat;
                        float gScale = (nearShore ? 1.15f : 0.95f) + (float)rng.NextDouble() * 0.50f;
                        InstantiateProp(gp, grassRoot, $"Z1MeadowGrass_{meadowClusters:000}", new Vector3(x, y - 0.03f, z),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * gScale, gm, false);
                    }
                    else if (kind < 9)
                    {
                        // Wildflower cluster (especially lush near shore and trail borders)
                        GameObject fp = flowerChoices[rng.Next(flowerChoices.Length)];
                        Material fm = (fp == lpwFlower) ? lpwGrassMat : snpFoliageMat;
                        InstantiateProp(fp, grassRoot, $"Z1Flower_{meadowClusters:000}", new Vector3(x, y - 0.02f, z),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                            Vector3.one * (0.95f + (float)rng.NextDouble() * 0.45f), fm, false);
                    }
                    else if (kind == 9)
                    {
                        // Low shrub away from narrow road edges
                        if (trailDist > 3.5f)
                        {
                            GameObject bs = bushChoices[rng.Next(bushChoices.Length)];
                            InstantiateProp(bs, bushesRoot, $"Z1MeadowBush_{meadowClusters:000}", new Vector3(x, y - 0.04f, z),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                                Vector3.one * (0.70f + (float)rng.NextDouble() * 0.45f), snpFoliageMat, false);
                        }
                    }
                    else if (kind == 10)
                    {
                        // Mossy field pebble / small rock or mushroom
                        if (nearShore || rng.NextDouble() > 0.5)
                        {
                            GameObject rk = rockChoices[rng.Next(rockChoices.Length)];
                            InstantiateProp(rk, bushesRoot, $"Z1FieldRock_{meadowClusters:000}", new Vector3(x, y - 0.06f, z),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                                Vector3.one * (0.50f + (float)rng.NextDouble() * 0.45f), snpSolidMat, false);
                        }
                        else
                        {
                            GameObject m = (meadowClusters % 2 == 0) ? mush1 : mush2;
                            InstantiateProp(m, grassRoot, $"Z1Mush_{meadowClusters:000}", new Vector3(x, y, z),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * 1.05f, snpSolidMat, false);
                        }
                    }
                    else
                    {
                        // Occasional stump or fallen branch off trail
                        if (trailDist > 4.0f)
                        {
                            bool isStump = (meadowClusters % 2 == 0);
                            var go = InstantiateProp(isStump ? stump : branch, bushesRoot,
                                isStump ? $"Z1Stump_{meadowClusters:000}" : $"Z1Branch_{meadowClusters:000}",
                                new Vector3(x, y - (isStump ? 0.05f : -0.02f), z),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * 0.95f, snpSolidMat, false);
                            if (isStump) EnsureSolidCollider(go);
                        }
                    }
                }
            }
        }

        private static void PruneZone1Children(Transform container)
        {
            var toDestroy = new List<GameObject>();
            for (int i = 0; i < container.childCount; i++)
            {
                Transform c = container.GetChild(i);
                Vector3 p = c.position;
                if (p.x >= Z1MinX && p.x <= Z1MaxX && p.z >= Z1MinZ && p.z <= Z1MaxZ)
                {
                    toDestroy.Add(c.gameObject);
                }
            }
            foreach (var go in toDestroy)
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool IsInsideZone1Water(Vector2 pt, float extraPad)
        {
            Vector2 pondRel = new Vector2((pt.x + 5.0f) / (11.5f + extraPad), (pt.y + 94.0f) / (8.0f + extraPad));
            if (pondRel.magnitude < 1.05f) return true;

            float dBrook = Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-5.0f, -94.0f), new Vector2(-4.5f, -112.0f)),
                DistancePointToSegment(pt, new Vector2(-4.5f, -112.0f), new Vector2(-16.0f, -124.0f)));
            return dBrook < (3.4f + extraPad);
        }

        private static float DistanceToZone1WaterEdge(Vector2 pt)
        {
            float dPond = Mathf.Max(0f, new Vector2((pt.x + 5.0f) / 11.5f, (pt.y + 94.0f) / 8.0f).magnitude - 1.0f) * 9.5f;
            float dBrook = Mathf.Max(0f, Mathf.Min(
                DistancePointToSegment(pt, new Vector2(-5.0f, -94.0f), new Vector2(-4.5f, -112.0f)),
                DistancePointToSegment(pt, new Vector2(-4.5f, -112.0f), new Vector2(-16.0f, -124.0f))) - 3.0f);
            return Mathf.Min(dPond, dBrook);
        }

        private static bool IsInsideExclusionPad(Vector2 pt, float radiusOffset)
        {
            foreach (var pad in Zone1ExclusionPads)
            {
                if (Vector2.Distance(pt, pad.center) < (pad.radius + radiusOffset)) return true;
            }
            if (DistancePointToSegment(pt, new Vector2(0f, -162f), new Vector2(-8.9f, -153.1f)) < 4.5f) return true;
            return false;
        }

        private static float MinTrailDistance(Vector2 pt)
        {
            float best = 999f;
            foreach (var seg in Zone1Trails)
            {
                float d = DistancePointToSegment(pt, seg.a, seg.b);
                if (d < best) best = d;
            }
            return best;
        }

        private static bool IsZone1WalkableClear(Vector2 pt, MeshCollider terrainCol, float trailClear, float minCarve)
        {
            if (Stage1MountainForestSetup.EvaluateCarveMaskPublic(pt.x, pt.y) < minCarve) return false;
            if (IsInsideZone1Water(pt, 0.8f)) return false;
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(pt.x, 120f, pt.y), Vector3.down), out RaycastHit hit, 240f))
            {
                if (hit.normal.y < 0.85f) return false;
            }
            if (IsInsideExclusionPad(pt, 0f)) return false;
            if (MinTrailDistance(pt) < trailClear) return false;
            return true;
        }

        private static void PlaceZone1Tree(
            Transform parent, MeshCollider terrainCol, GameObject prefab, string name,
            Vector2 xz, float yaw, float scale, Material mat)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var inst = InstantiateProp(prefab, parent, name, new Vector3(xz.x, y, xz.y),
                Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, mat, false);
            var col = inst.AddComponent<CapsuleCollider>();
            col.radius = 0.36f;
            col.height = 3.6f;
            col.center = new Vector3(0f, 1.8f, 0f);
        }

        // ---------------------------------------------------------------------
        // 4. Clean Logical Zone 1 Micro-POIs + Jade Pond, Brook & Footbridge
        // ---------------------------------------------------------------------

        private static void BuildZone1MicroPOIs(Transform stageRoot, MeshCollider terrainCol, Material autumnHeroMat)
        {
            Transform archRoot = stageRoot.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("Missing 03_ArchitectureAndLandmarks.");

            Transform oldPois = archRoot.Find(Zone1PoisRootName);
            if (oldPois != null) Object.DestroyImmediate(oldPois.gameObject);

            Transform poisRoot = CreateChild(archRoot, Zone1PoisRootName);

            GameObject stonePaving = Load<GameObject>(WuxiaInnDir + "StonePaving.fbx");
            GameObject timberPost = Load<GameObject>(WuxiaInnDir + "TimberPost.fbx");
            GameObject lanternArm = Load<GameObject>(WuxiaInnDir + "LanternArm.fbx");
            GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
            GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
            GameObject travelChest = Load<GameObject>(WuxiaInnDir + "TravelChest.fbx");
            GameObject basket = Load<GameObject>(WuxiaInnDir + "Basket.fbx");
            GameObject bundle = Load<GameObject>(WuxiaInnDir + "Bundle.fbx");
            GameObject tavernBanner = Load<GameObject>(WuxiaInnDir + "TavernBanner.fbx");

            GameObject roundLantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
            GameObject longLantern = Load<GameObject>(TeahouseDir + "E06_Long_Lantern.fbx");
            GameObject brazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject waterJar = Load<GameObject>(TeahouseDir + "D04_Water_Jar.fbx");
            GameObject longBench = Load<GameObject>(TeahouseDir + "B04_Long_Bench.fbx");
            GameObject railing = Load<GameObject>(TeahouseDir + "A11_Straight_Railing.fbx");
            GameObject pottedPlant = Load<GameObject>(TeahouseDir + "E16_Potted_Plant.fbx");

            GameObject weaponRack = Load<GameObject>(KayKitDungeonDir + "weaponRack.fbx");
            GameObject crateDark = Load<GameObject>(KayKitDungeonDir + "crateDark.fbx");
            GameObject barrelDark = Load<GameObject>(KayKitDungeonDir + "barrelDark.fbx");
            GameObject lootSackA = Load<GameObject>(KayKitDungeonDir + "lootSackA.fbx");
            GameObject lootSackB = Load<GameObject>(KayKitDungeonDir + "lootSackB.fbx");

            GameObject rock1 = Load<GameObject>(SNPPrefabDir + "Rock_01.prefab");
            GameObject rock2 = Load<GameObject>(SNPPrefabDir + "Rock_02.prefab");
            GameObject rock3 = Load<GameObject>(SNPPrefabDir + "Rock_03.prefab");
            GameObject rock4 = Load<GameObject>(SNPPrefabDir + "Rock_04.prefab");
            GameObject rock5 = Load<GameObject>(SNPPrefabDir + "Rock_05.prefab");
            GameObject lpwBoulder = Load<GameObject>(LPWPrefabDir + "LPW_Rock_Boulder_A1_01.prefab");
            GameObject branch = Load<GameObject>(SNPPrefabDir + "Branch_01.prefab");

            GameObject fireSmallPrefab = Load<GameObject>(VefectsFireSmallPath);
            GameObject fireMedPrefab = Load<GameObject>(VefectsFireMedPath);
            GameObject greenLeafPrefab = Load<GameObject>(GreenLeafFallPath);
            GameObject redLeafPrefab = Load<GameObject>(RedLeafFallPath);
            GameObject yellowLeafPrefab = Load<GameObject>(YellowLeafFallPath);

            Material ancientStoneMat = Load<Material>($"{MatDir}/Stage1_AncientStone.mat");
            Material crimsonBannerMat = Load<Material>($"{MatDir}/Stage1_CrimsonBanner.mat");
            Material woodBridgeMat = Load<Material>($"{MatDir}/Stage1_WoodBridge.mat");
            Material snpSolidMat = Load<Material>($"{MatDir}/Stage1_SNP_Solid.mat");
            Material lpwSolidMat = Load<Material>($"{MatDir}/Stage1_LPW_Solid.mat");
            Material streamWaterMat = Load<Material>($"{MatDir}/Stage1_StreamWater.mat");

            // -----------------------------------------------------------------
            // POI 1: Son Trang Su Phu (Master's Hermitage Sanctuary & Neat Training Corner)
            // -----------------------------------------------------------------
            Transform poi1 = CreateChild(poisRoot, "POI1_MasterSanctuary");

            PlaceSolidProp(poi1, terrainCol, railing, "CourtyardRailing_S", new Vector2(-4.2f, -159.2f), 135f, Vector3.one, null, -0.02f);
            PlaceSolidProp(poi1, terrainCol, weaponRack, "Training_WeaponRack_A", new Vector2(8.0f, -155.4f), 205f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi1, terrainCol, weaponRack, "Training_WeaponRack_B", new Vector2(8.8f, -153.4f), 235f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi1, terrainCol, longBench, "Training_Bench", new Vector2(6.2f, -156.4f), 25f, Vector3.one, null, 0f);
            PlaceSolidProp(poi1, terrainCol, waterJar, "Training_WaterJar", new Vector2(5.1f, -155.3f), 40f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi1, terrainCol, wineUrn, "Training_WineUrn", new Vector2(8.1f, -151.9f), 10f, Vector3.one, null, 0f);
            PlaceBrazierWithVefectsFire(poi1, terrainCol, brazier, fireSmallPrefab, "Training_Brazier", new Vector2(6.0f, -152.6f), 0f, 1.8f);

            PlaceWayfindingLantern(poi1, terrainCol, timberPost, lanternArm, longLantern, "Lantern_SpawnCourtyard", new Vector2(-2.8f, -157.8f), 140f, 1.9f);
            PlaceWayfindingLantern(poi1, terrainCol, timberPost, lanternArm, longLantern, "Lantern_RoadBend", new Vector2(2.6f, -142.2f), 65f, 1.8f);

            PlaceSolidProp(poi1, terrainCol, rock3, "MasterWallRock_A", new Vector2(-16.2f, -151.0f), 32f, Vector3.one * 1.1f, snpSolidMat, -0.10f);
            PlaceSolidProp(poi1, terrainCol, rock4, "MasterWallRock_B", new Vector2(-12.5f, -144.8f), 118f, Vector3.one * 0.95f, snpSolidMat, -0.08f);

            PlaceFallingLeaves(poi1, terrainCol, redLeafPrefab, "Leaves_MasterCrimson", new Vector2(-18.5f, -145.5f), 8.5f, new Vector3(14f, 14f, 3f), 0.30f);
            PlaceFallingLeaves(poi1, terrainCol, greenLeafPrefab, "Leaves_Courtyard", new Vector2(0f, -152f), 9.0f, new Vector3(26f, 26f, 4f), 0.25f);

            // -----------------------------------------------------------------
            // POI 2: Hem Mieu Co & Loi Ruong An (Back-Garden Relic Shrine, Bamboo-Free)
            // -----------------------------------------------------------------
            Transform poi2 = CreateChild(poisRoot, "POI2_BackGardenRelicShrine");

            PlaceWayfindingLantern(poi2, terrainCol, timberPost, lanternArm, roundLantern, "ShrinePath_Lantern", new Vector2(-21.0f, -156.2f), -140f, 1.8f);
            PlaceBrazierWithVefectsFire(poi2, terrainCol, brazier, fireSmallPrefab, "Shrine_EntranceBrazier", new Vector2(-27.2f, -169.4f), 0f, 2.0f);
            PlaceSolidProp(poi2, terrainCol, pottedPlant, "Shrine_PottedPlant", new Vector2(-32.2f, -169.5f), 15f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi2, terrainCol, rock2, "Shrine_Boulder", new Vector2(-33.4f, -174.2f), 78f, Vector3.one * 1.25f, snpSolidMat, -0.10f);
            PlaceFallingLeaves(poi2, terrainCol, redLeafPrefab, "Leaves_RelicCrimson", new Vector2(-35.5f, -175.5f), 8.5f, new Vector3(14f, 14f, 3f), 0.30f);

            // -----------------------------------------------------------------
            // POI 3: Tram Gac Son Mon (Clean Archway + Cohesive Bandit Side Camp)
            // -----------------------------------------------------------------
            Transform poi3 = CreateChild(poisRoot, "POI3_MountainGateCamp");

            BuildMountainArchway(poi3, terrainCol, new Vector2(11.5f, -123.5f), 25f, 5.4f, 4.4f,
                ancientStoneMat, woodBridgeMat, crimsonBannerMat, fireSmallPrefab);

            PlaceStoneRingCampfire(poi3, terrainCol, rock1, rock2, branch, woodpile, fireMedPrefab, snpSolidMat,
                "GateCamp_StoneCampfire", new Vector2(24.8f, -116.0f), 35f, 3.0f);
            PlaceSolidProp(poi3, terrainCol, longBench, "GateCamp_Bench", new Vector2(22.9f, -117.2f), 35f, Vector3.one, null, 0f);
            PlaceSolidProp(poi3, terrainCol, crateDark, "GateCamp_Crate_A", new Vector2(26.6f, -114.2f), 18f, Vector3.one * 1.05f, null, 0f);
            PlaceSolidProp(poi3, terrainCol, crateDark, "GateCamp_Crate_B", new Vector2(27.5f, -115.1f), 42f, Vector3.one * 0.85f, null, 0f);
            PlaceSolidProp(poi3, terrainCol, barrelDark, "GateCamp_Barrel_A", new Vector2(26.2f, -112.9f), 0f, Vector3.one, null, 0f);
            PlaceSolidProp(poi3, terrainCol, lootSackA, "GateCamp_Sack", new Vector2(25.3f, -113.6f), 65f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi3, terrainCol, weaponRack, "GateCamp_WeaponRack", new Vector2(24.2f, -111.5f), -110f, Vector3.one * 1.1f, null, 0f);
            PlaceSolidProp(poi3, terrainCol, wineUrn, "GateCamp_WineUrn", new Vector2(26.1f, -117.0f), 15f, Vector3.one, null, 0f);
            PlaceSolidProp(poi3, terrainCol, tavernBanner, "GateCamp_Banner", new Vector2(27.8f, -112.6f), -135f, Vector3.one * 1.15f, null, 0f);

            // -----------------------------------------------------------------
            // POI 4: Ngoc Thon & Guard Pavilion (Supply Stash + Outpost, Bamboo-Free)
            // -----------------------------------------------------------------
            Transform poi4 = CreateChild(poisRoot, "POI4_ForestAmbushAndOutpost");

            PlaceSolidProp(poi4, terrainCol, travelChest, "Ambush_Chest", new Vector2(34.5f, -100.8f), 115f, Vector3.one * 1.15f, null, 0f);
            PlaceSolidProp(poi4, terrainCol, crateDark, "Ambush_Crate", new Vector2(33.2f, -101.6f), 28f, Vector3.one, null, 0f);
            PlaceSolidProp(poi4, terrainCol, barrelDark, "Ambush_Barrel", new Vector2(33.8f, -99.8f), 12f, Vector3.one, null, 0f);
            PlaceSolidProp(poi4, terrainCol, basket, "Ambush_Basket", new Vector2(35.6f, -100.0f), 45f, Vector3.one * 1.2f, null, 0f);
            PlaceSolidProp(poi4, terrainCol, bundle, "Ambush_Bundle", new Vector2(35.0f, -102.0f), 75f, Vector3.one * 1.2f, null, 0f);
            PlaceSolidProp(poi4, terrainCol, lootSackB, "Ambush_Sack", new Vector2(33.6f, -102.6f), 18f, Vector3.one * 1.15f, null, 0f);
            PlaceWayfindingLantern(poi4, terrainCol, timberPost, lanternArm, roundLantern, "EastFork_Lantern", new Vector2(32.4f, -103.6f), 30f, 1.8f);
            PlaceFallingLeaves(poi4, terrainCol, greenLeafPrefab, "Leaves_EastFork", new Vector2(40f, -104f), 9.0f, new Vector3(22f, 22f, 4f), 0.25f);

            PlaceSlopeAlignedProp(poi4, terrainCol, stonePaving, "GuardPavilion_EntrySlab", new Vector2(52.2f, -110.8f), 210f, Vector3.one, null, false, -0.01f);
            PlaceKayKitSolid(poi4, terrainCol, "GuardBanner_L", "banner_red", crimsonBannerMat, new Vector2(51.4f, -111.5f), 2.2f, 210f, addCollider: false);
            PlaceKayKitSolid(poi4, terrainCol, "GuardBanner_R", "banner_red", crimsonBannerMat, new Vector2(55.4f, -110.2f), 2.2f, 210f, addCollider: false);
            PlaceBrazierWithVefectsFire(poi4, terrainCol, brazier, fireSmallPrefab, "GuardPavilion_Brazier", new Vector2(50.8f, -112.6f), 0f, 2.0f);
            PlaceSolidProp(poi4, terrainCol, crateDark, "Guard_SupplyCrate", new Vector2(57.2f, -115.2f), 30f, Vector3.one, null, 0f);
            PlaceSolidProp(poi4, terrainCol, barrelDark, "Guard_SupplyBarrel", new Vector2(57.8f, -113.8f), 0f, Vector3.one, null, 0f);

            PlaceStoneRingCampfire(poi4, terrainCol, rock1, rock2, branch, woodpile, fireMedPrefab, snpSolidMat,
                "EastCamp_StoneCampfire", new Vector2(69.5f, -106.5f), -45f, 2.8f);
            PlaceWayfindingLantern(poi4, terrainCol, timberPost, lanternArm, longLantern, "EastPass_Lantern", new Vector2(72.0f, -95.0f), -135f, 1.8f);

            // -----------------------------------------------------------------
            // POI 5: Mom Da Ngam Canh (Eastern Vista Overlook at 26, -136)
            // -----------------------------------------------------------------
            Transform poi5 = CreateChild(poisRoot, "POI5_EasternVistaOverlook");

            PlaceKayKitSolid(poi5, terrainCol, "Vista_StonePillar", "pillar_decorated", ancientStoneMat, new Vector2(27.8f, -134.2f), 2.8f, -45f, addCollider: true);
            PlaceBrazierWithVefectsFire(poi5, terrainCol, brazier, fireSmallPrefab, "Vista_Brazier", new Vector2(24.6f, -134.5f), 0f, 2.0f);
            PlaceSolidProp(poi5, terrainCol, longBench, "Vista_Bench", new Vector2(26.8f, -137.4f), -38f, Vector3.one, null, 0f);
            PlaceKayKitSolid(poi5, terrainCol, "Vista_Rubble", "rubble_half", ancientStoneMat, new Vector2(28.8f, -135.5f), 0.7f, 25f, addCollider: true);
            PlaceSolidProp(poi5, terrainCol, rock3, "Vista_CliffBoulder", new Vector2(25.2f, -138.6f), 90f, Vector3.one * 1.15f, snpSolidMat, -0.10f);
            PlaceFallingLeaves(poi5, terrainCol, redLeafPrefab, "Leaves_VistaCrimson", new Vector2(28.5f, -138.0f), 8.5f, new Vector3(14f, 14f, 3f), 0.30f);
            PlaceFallingLeaves(poi5, terrainCol, yellowLeafPrefab, "Leaves_EastSun", new Vector2(56f, -106f), 9.0f, new Vector3(24f, 24f, 4f), 0.25f);

            // -----------------------------------------------------------------
            // POI 6: Ho Ngoc & Suoi Nui + Cau Go (Zone 1 Jade Pond, Brook & Timber Footbridge)
            // -----------------------------------------------------------------
            Transform poi6 = CreateChild(poisRoot, "POI6_JadeBrookAndPond");
            BuildZone1JadePondAndBrook(poi6, terrainCol, streamWaterMat, woodBridgeMat,
                rock1, rock2, rock3, rock4, rock5, lpwBoulder, snpSolidMat, lpwSolidMat,
                timberPost, lanternArm, roundLantern, redLeafPrefab);
        }

        private static void BuildZone1JadePondAndBrook(
            Transform parent, MeshCollider terrainCol, Material waterMat, Material woodMat,
            GameObject rock1, GameObject rock2, GameObject rock3, GameObject rock4, GameObject rock5, GameObject lpwBoulder,
            Material snpSolidMat, Material lpwSolidMat,
            GameObject timberPost, GameObject lanternArm, GameObject roundLantern, GameObject redLeafPrefab)
        {
            const float waterY = 1.85f;

            // 1. Fitted Pond Water Mesh (-5, 1.85, -94; rx=10.4, rz=7.2 tucked inside 11.5x8.0 carved bank)
            Mesh pondMesh = BuildPondDiscMeshAsset(10.4f, 7.2f, 36);
            var pondGo = new GameObject("Zone1_JadePondWater");
            pondGo.transform.SetParent(parent, false);
            pondGo.transform.position = new Vector3(-5.0f, waterY, -94.0f);
            pondGo.AddComponent<MeshFilter>().sharedMesh = pondMesh;
            var pondMr = pondGo.AddComponent<MeshRenderer>();
            pondMr.sharedMaterial = waterMat;
            pondMr.shadowCastingMode = ShadowCastingMode.Off;

            // 2. Fitted Curved Brook Water Ribbon (-5,-94) -> (-4.5,-112) -> (-16,-124)
            Mesh brookMesh = BuildBrookRibbonMeshAsset(waterY);
            var brookGo = new GameObject("Zone1_MountainBrookWater");
            brookGo.transform.SetParent(parent, false);
            brookGo.AddComponent<MeshFilter>().sharedMesh = brookMesh;
            var brookMr = brookGo.AddComponent<MeshRenderer>();
            brookMr.sharedMaterial = waterMat;
            brookMr.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Rocky Shoreline around Jade Pond & Brook Banks
            var rng = new System.Random(7709);
            GameObject[] smallRocks = { rock1, rock2, rock3, rock4 };
            const int pondStones = 24;
            for (int i = 0; i < pondStones; i++)
            {
                float ang = (i / (float)pondStones) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.14);
                // Leave south outlet open around angle -PI/2 where the brook exits toward (-4.5, -112)
                if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, -90f)) < 22f) continue;

                float rx = -5.0f + Mathf.Cos(ang) * (10.3f + (float)rng.NextDouble() * 1.8f);
                float rz = -94.0f + Mathf.Sin(ang) * (7.1f + (float)rng.NextDouble() * 1.4f);
                float ry = SampleGroundY(terrainCol, rx, rz);

                if (i % 5 == 0)
                {
                    bool useLpw = (i % 10 == 0);
                    GameObject bPref = useLpw ? lpwBoulder : rock5;
                    Material bMat = useLpw ? lpwSolidMat : snpSolidMat;
                    var bGo = InstantiateProp(bPref, parent, $"PondBoulder_{i:00}", new Vector3(rx, ry - 0.15f, rz),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                        Vector3.one * (0.75f + (float)rng.NextDouble() * 0.40f), bMat, true);
                    EnsureSolidCollider(bGo);
                }
                else
                {
                    GameObject rk = smallRocks[i % smallRocks.Length];
                    InstantiateProp(rk, parent, $"PondStone_{i:00}", new Vector3(rx, ry - 0.08f, rz),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                        Vector3.one * (0.75f + (float)rng.NextDouble() * 0.65f), snpSolidMat, false);
                }
            }

            // Brook bank rocks (skipping bridge zone around z in [-115.5, -108.5])
            Vector2[] brookPts =
            {
                new Vector2(-4.8f, -101f), new Vector2(-4.7f, -105f),
                new Vector2(-8.8f, -116.5f), new Vector2(-12.5f, -120.5f), new Vector2(-16.0f, -124.0f)
            };
            for (int i = 0; i < brookPts.Length; i++)
            {
                Vector2 bp = brookPts[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 offset = (i < 2) ? new Vector2(side * 2.9f, 0f) : new Vector2(side * 2.1f, -side * 2.1f);
                    Vector2 sp = bp + offset;
                    float sy = SampleGroundY(terrainCol, sp.x, sp.y);
                    GameObject rk = smallRocks[(i + (side > 0 ? 1 : 0)) % smallRocks.Length];
                    InstantiateProp(rk, parent, $"BrookStone_{i}_{(side < 0 ? "L" : "R")}", new Vector3(sp.x, sy - 0.08f, sp.y),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                        Vector3.one * (0.80f + (float)rng.NextDouble() * 0.50f), snpSolidMat, false);
                }
            }

            // 4. Walkable Timber Footbridge across Brook at (-4.5, -112.0) on Pass 1->2
            BuildZone1Footbridge(parent, terrainCol, woodMat, new Vector3(-4.5f, 2.48f, -112.0f), 9.2f, 4.6f);

            // 5. Waterside Lantern & Crimson Leaves under Pond-Side Hero Tree
            PlaceWayfindingLantern(parent, terrainCol, timberPost, lanternArm, roundLantern, "BrookBridge_Lantern", new Vector2(0.8f, -115.2f), -135f, 1.9f);
            PlaceFallingLeaves(parent, terrainCol, redLeafPrefab, "Leaves_PondCrimson", new Vector2(-16.0f, -91.5f), 8.5f, new Vector3(14f, 14f, 3f), 0.30f);
        }

        private static void BuildZone1Footbridge(Transform parent, MeshCollider terrainCol, Material woodMat, Vector3 center, float spanX, float widthZ)
        {
            var bridge = CreateChild(parent, "Zone1_BrookBridge");
            bridge.position = center;

            // Walkable Deck Collider (top at center.y)
            var deckColGo = new GameObject("BridgeDeckCollider");
            deckColGo.transform.SetParent(bridge, false);
            deckColGo.transform.localPosition = new Vector3(0f, -0.14f, 0f);
            deckColGo.isStatic = true;
            var deckBox = deckColGo.AddComponent<BoxCollider>();
            deckBox.size = new Vector3(spanX, 0.28f, widthZ);

            // Visual Deck Planks (12 weathered timber planks along X)
            int planks = 12;
            float plankStep = spanX / planks;
            for (int i = 0; i < planks; i++)
            {
                float lx = -spanX * 0.5f + plankStep * (i + 0.5f);
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = $"Plank_{i:00}";
                Object.DestroyImmediate(plank.GetComponent<Collider>());
                plank.transform.SetParent(bridge, false);
                plank.transform.localPosition = new Vector3(lx, -0.06f, 0f);
                plank.transform.localScale = new Vector3(plankStep * 0.88f, 0.12f, widthZ);
                plank.GetComponent<Renderer>().sharedMaterial = woodMat;
            }

            // Two underside support stringers + 6 corner/mid posts + side rails
            for (int side = -1; side <= 1; side += 2)
            {
                float lz = side * (widthZ * 0.5f - 0.18f);

                var stringer = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stringer.name = $"Stringer_{(side < 0 ? "S" : "N")}";
                Object.DestroyImmediate(stringer.GetComponent<Collider>());
                stringer.transform.SetParent(bridge, false);
                stringer.transform.localPosition = new Vector3(0f, -0.22f, lz * 0.85f);
                stringer.transform.localScale = new Vector3(spanX + 0.6f, 0.22f, 0.24f);
                stringer.GetComponent<Renderer>().sharedMaterial = woodMat;

                // Side handrail (with solid BoxCollider so player stays safely on the bridge)
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = $"Rail_{(side < 0 ? "S" : "N")}";
                rail.transform.SetParent(bridge, false);
                rail.transform.localPosition = new Vector3(0f, 0.78f, lz);
                rail.transform.localScale = new Vector3(spanX, 0.14f, 0.16f);
                rail.GetComponent<Renderer>().sharedMaterial = woodMat;

                for (int p = -1; p <= 1; p++)
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = $"Post_{(side < 0 ? "S" : "N")}_{p + 1}";
                    post.transform.SetParent(bridge, false);
                    post.transform.localPosition = new Vector3(p * (spanX * 0.46f), 0.35f, lz);
                    post.transform.localScale = new Vector3(0.24f, 1.35f, 0.24f);
                    post.GetComponent<Renderer>().sharedMaterial = woodMat;
                }
            }

            // Smooth walkable approach ramps connecting bridge ends to East & West banks
            float westBankY = SampleGroundY(terrainCol, center.x - spanX * 0.5f - 2.4f, center.z);
            float eastBankY = SampleGroundY(terrainCol, center.x + spanX * 0.5f + 2.4f, center.z);
            BuildBridgeApproachRamp(bridge, "ApproachWest",
                new Vector3(center.x - spanX * 0.5f - 2.4f, westBankY - 0.05f, center.z),
                new Vector3(center.x - spanX * 0.5f + 0.1f, center.y, center.z), widthZ, woodMat);
            BuildBridgeApproachRamp(bridge, "ApproachEast",
                new Vector3(center.x + spanX * 0.5f + 2.4f, eastBankY - 0.05f, center.z),
                new Vector3(center.x + spanX * 0.5f - 0.1f, center.y, center.z), widthZ, woodMat);
        }

        private static void BuildBridgeApproachRamp(Transform parent, string name, Vector3 bankPos, Vector3 deckEdgePos, float widthZ, Material woodMat)
        {
            Vector3 dir = deckEdgePos - bankPos;
            float len = dir.magnitude;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Vector3 mid = (bankPos + deckEdgePos) * 0.5f - (rot * Vector3.up) * 0.12f;

            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = name;
            ramp.transform.SetParent(parent, true);
            ramp.transform.SetPositionAndRotation(mid, rot);
            ramp.transform.localScale = new Vector3(widthZ, 0.24f, len + 0.35f);
            ramp.isStatic = true;
            ramp.GetComponent<Renderer>().sharedMaterial = woodMat;
        }

        private static Mesh BuildPondDiscMeshAsset(float rx, float rz, int segs)
        {
            var verts = new Vector3[segs + 1];
            var norms = new Vector3[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float organic = 1.0f + 0.06f * Mathf.Sin(ang * 3f) + 0.04f * Mathf.Cos(ang * 5f);
                verts[i + 1] = new Vector3(Mathf.Cos(ang) * rx * organic, 0f, Mathf.Sin(ang) * rz * organic);
                norms[i + 1] = Vector3.up;

                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Z1PondMeshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "Stage1_Z1PondMesh" };
            else mesh.Clear();

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, Z1PondMeshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh BuildBrookRibbonMeshAsset(float waterY)
        {
            // Smooth spline spine from Pond (-5,-94) -> Bridge (-4.5,-112) -> Outlet (-16,-124)
            Vector2[] ctrl =
            {
                new Vector2(-5.0f, -94.0f),
                new Vector2(-4.5f, -103.0f),
                new Vector2(-4.5f, -112.0f),
                new Vector2(-8.5f, -118.0f),
                new Vector2(-16.0f, -124.0f),
            };

            const int samples = 24;
            const float halfW = 2.55f;
            var verts = new Vector3[(samples + 1) * 2];
            var norms = new Vector3[(samples + 1) * 2];
            var tris = new int[samples * 6];

            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector2 pt = SampleCatmullRom(ctrl, t);
                Vector2 ptNext = SampleCatmullRom(ctrl, Mathf.Min(1f, t + 0.02f));
                Vector2 ptPrev = SampleCatmullRom(ctrl, Mathf.Max(0f, t - 0.02f));
                Vector2 tan = (ptNext - ptPrev).normalized;
                Vector2 perp = new Vector2(-tan.y, tan.x);

                float w = halfW * (t > 0.85f ? Mathf.Lerp(1.0f, 0.55f, (t - 0.85f) / 0.15f) : 1.0f);
                verts[i * 2 + 0] = new Vector3(pt.x - perp.x * w, waterY, pt.y - perp.y * w);
                verts[i * 2 + 1] = new Vector3(pt.x + perp.x * w, waterY, pt.y + perp.y * w);
                norms[i * 2 + 0] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;
            }

            for (int i = 0; i < samples; i++)
            {
                int i0 = i * 2;
                tris[i * 6 + 0] = i0; tris[i * 6 + 1] = i0 + 1; tris[i * 6 + 2] = i0 + 2;
                tris[i * 6 + 3] = i0 + 1; tris[i * 6 + 4] = i0 + 3; tris[i * 6 + 5] = i0 + 2;
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Z1BrookMeshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "Stage1_Z1BrookMesh" };
            else mesh.Clear();

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, Z1BrookMeshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Vector2 SampleCatmullRom(Vector2[] pts, float t)
        {
            float scaled = Mathf.Clamp01(t) * (pts.Length - 1);
            int idx = Mathf.Min(pts.Length - 2, Mathf.FloorToInt(scaled));
            float u = scaled - idx;
            Vector2 p0 = pts[Mathf.Max(0, idx - 1)];
            Vector2 p1 = pts[idx];
            Vector2 p2 = pts[idx + 1];
            Vector2 p3 = pts[Mathf.Min(pts.Length - 1, idx + 2)];

            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * u +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * (u * u) +
                (-p0 + 3f * p1 - 3f * p2 + p3) * (u * u * u));
        }

        private static void GroundExistingZone1Anchors(MeshCollider terrainCol)
        {
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                Vector3 p = player.transform.position;
                float gy = SampleGroundY(terrainCol, p.x, p.z);
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(p.x, gy + 0.97f, p.z);
                if (cc != null) cc.enabled = true;
            }

            GameObject sufu = GameObject.Find("RiggedSuFu");
            if (sufu != null)
            {
                Vector3 sp = sufu.transform.position;
                float gy = SampleGroundY(terrainCol, sp.x, sp.z);
                sufu.transform.position = new Vector3(sp.x, gy, sp.z);
            }

            string[] campPaths =
            {
                "Stage1_MountainForest/06_EnemyZones/Zone1_MountainGateForest/Z1_Camp1_GateRoad",
                "Stage1_MountainForest/06_EnemyZones/Zone1_MountainGateForest/Z1_Camp2_EastThicket",
                "Stage1_MountainForest/06_EnemyZones/Zone1_MountainGateForest/Z1_Camp3_BambooFork",
            };
            foreach (string cp in campPaths)
            {
                GameObject campGo = GameObject.Find(cp);
                if (campGo == null) continue;
                Vector3 cPos = campGo.transform.position;
                campGo.transform.position = new Vector3(cPos.x, SampleGroundY(terrainCol, cPos.x, cPos.z), cPos.z);
                for (int i = 0; i < campGo.transform.childCount; i++)
                {
                    Transform child = campGo.transform.GetChild(i);
                    Vector3 chPos = child.position;
                    child.position = new Vector3(chPos.x, SampleGroundY(terrainCol, chPos.x, chPos.z), chPos.z);
                }
            }
        }

        // ---------------------------------------------------------------------
        // Prop, Fire, Leaves & Solid Collider Builders
        // ---------------------------------------------------------------------

        private static void BuildMountainArchway(
            Transform parent, MeshCollider terrainCol, Vector2 centerXZ, float yaw, float span, float height,
            Material stoneMat, Material woodMat, Material bannerMat, GameObject fireSmallPrefab)
        {
            float cy = SampleGroundY(terrainCol, centerXZ.x, centerXZ.y);
            var arch = CreateChild(parent, "MountainGateArchway");
            arch.SetPositionAndRotation(new Vector3(centerXZ.x, cy, centerXZ.y), Quaternion.Euler(0f, yaw, 0f));

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pillarWorld = arch.TransformPoint(new Vector3(side * (span * 0.5f), 0f, 0f));
                float py = SampleGroundY(terrainCol, pillarWorld.x, pillarWorld.z);

                PlaceKayKitSolid(arch, terrainCol, $"ArchPillar_{(side < 0 ? "L" : "R")}", "pillar_decorated",
                    stoneMat, new Vector2(pillarWorld.x, pillarWorld.z), height, yaw, addCollider: true);

                Vector3 bannerWorld = arch.TransformPoint(new Vector3(side * (span * 0.5f + 0.85f), 0f, -0.25f));
                float by = SampleGroundY(terrainCol, bannerWorld.x, bannerWorld.z);
                PlaceKayKitPropRaw(arch, $"ArchBanner_{(side < 0 ? "L" : "R")}", "banner_red", bannerMat,
                    new Vector3(bannerWorld.x, by + 1.35f, bannerWorld.z), 2.1f, yaw + 180f, addCollider: false);

                Vector3 torchWorld = arch.TransformPoint(new Vector3(side * (span * 0.5f - 0.55f), 0f, -0.3f));
                torchWorld.y = py + 2.15f;
                var lGo = new GameObject($"ArchTorchLight_{(side < 0 ? "L" : "R")}");
                lGo.transform.SetParent(arch, true);
                lGo.transform.position = torchWorld;
                var pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.56f, 0.22f);
                pt.range = 9.0f;
                pt.intensity = 2.4f;
                pt.shadows = LightShadows.None;

                SpawnVefectsFire(lGo.transform, fireSmallPrefab, Vector3.zero, 0.28f);
            }

            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "ArchLintel";
            lintel.transform.SetParent(arch, false);
            lintel.transform.localPosition = new Vector3(0f, height - 0.35f, 0f);
            lintel.transform.localScale = new Vector3(span + 1.5f, 0.50f, 0.92f);
            lintel.GetComponent<Renderer>().sharedMaterial = woodMat;
        }

        private static void PlaceStoneRingCampfire(
            Transform parent, MeshCollider terrainCol,
            GameObject rockA, GameObject rockB, GameObject branchPrefab, GameObject woodpilePrefab, GameObject fireMedPrefab, Material snpSolidMat,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float cy = SampleGroundY(terrainCol, xz.x, xz.y);
            var root = CreateChild(parent, name);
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
            pt.range = 9.5f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;

            SpawnVefectsFire(root, fireMedPrefab, new Vector3(0f, 0.12f, 0f), 0.52f);
        }

        private static void PlaceWayfindingLantern(
            Transform parent, MeshCollider terrainCol,
            GameObject postPrefab, GameObject armPrefab, GameObject lanternPrefab,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var root = CreateChild(parent, name);
            root.SetPositionAndRotation(new Vector3(xz.x, y - 0.04f, xz.y), Quaternion.Euler(0f, yaw, 0f));

            var post = InstantiateProp(postPrefab, root, "Post", root.position, root.rotation, new Vector3(0.95f, 0.95f, 0.95f), null, true);
            EnsureSolidCollider(post);
            InstantiateProp(armPrefab, root, "Arm", root.TransformPoint(new Vector3(0f, 2.35f, 0.25f)), root.rotation, Vector3.one, null, false);
            var lan = InstantiateProp(lanternPrefab, root, "Lantern", root.TransformPoint(new Vector3(0f, 1.95f, 0.62f)), root.rotation, Vector3.one * 1.05f, null, false);

            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(lan.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.62f, 0.26f);
            pt.range = 8.0f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;
        }

        private static void PlaceBrazierWithVefectsFire(
            Transform parent, MeshCollider terrainCol, GameObject brazierPrefab, GameObject fireSmallPrefab,
            string name, Vector2 xz, float yaw, float intensity)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            var inst = InstantiateProp(brazierPrefab, parent, name, new Vector3(xz.x, y, xz.y), Quaternion.Euler(0f, yaw, 0f), Vector3.one * 1.2f, null, true);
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

            SpawnVefectsFire(inst.transform, fireSmallPrefab, new Vector3(0f, 0.68f, 0f), 0.30f);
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
                main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.7f, startSize * 1.2f);
                main.maxParticles = 35;
                var emission = ps.emission;
                emission.rateOverTime = 5.5f;
                var shape = ps.shape;
                shape.scale = boxScale;
            }
        }

        private static GameObject PlaceSolidProp(
            Transform parent, MeshCollider terrainCol, GameObject prefab, string name,
            Vector2 xz, float yaw, Vector3 scale, Material mat, float yOffset)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y) + yOffset;
            var inst = InstantiateProp(prefab, parent, name, new Vector3(xz.x, y, xz.y),
                Quaternion.Euler(0f, yaw, 0f), scale, mat, true);
            EnsureSolidCollider(inst);
            return inst;
        }

        private static GameObject PlaceSlopeAlignedProp(
            Transform parent, MeshCollider terrainCol, GameObject prefab, string name,
            Vector2 xz, float yaw, Vector3 scale, Material mat, bool keepColliders, float normalOffset)
        {
            SampleGroundPose(terrainCol, xz.x, xz.y, out float y, out Vector3 normal);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
            return InstantiateProp(prefab, parent, name, new Vector3(xz.x, y + normalOffset, xz.y),
                rot, scale, mat, keepColliders);
        }

        private static void PlaceKayKitSolid(
            Transform parent, MeshCollider terrainCol, string name, string fbxName, Material mat,
            Vector2 xz, float height, float yaw, bool addCollider)
        {
            float y = SampleGroundY(terrainCol, xz.x, xz.y);
            PlaceKayKitPropRaw(parent, name, fbxName, mat, new Vector3(xz.x, y, xz.y), height, yaw, addCollider);
        }

        private static void PlaceKayKitPropRaw(
            Transform parent, string name, string fbxName, Material mat, Vector3 worldPos, float height, float yaw, bool addCollider)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitBossDir + fbxName + ".fbx");
            if (prefab == null) throw new FileNotFoundException("Missing KayKit asset: " + KayKitBossDir + fbxName + ".fbx");

            var root = new GameObject(name);
            root.transform.SetParent(parent, true);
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

        private static void EnsureSolidCollider(GameObject go)
        {
            if (go == null) return;
            if (go.GetComponentInChildren<Collider>(true) != null) return;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                worldBounds.Encapsulate(renderers[i].bounds);
            }

            if (worldBounds.size.sqrMagnitude < 0.0001f) return;

            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = go.transform.lossyScale;
            box.size = new Vector3(
                worldBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                worldBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                worldBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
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

        private static void SampleGroundPose(MeshCollider terrainCol, float x, float z, out float y, out Vector3 normal)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 220f))
            {
                y = hit.point.y;
                normal = hit.normal;
                return;
            }
            y = Stage1MountainForestSetup.SampleTerrainHeightPublic(x, z);
            normal = Vector3.up;
        }

        private static float SampleGroundY(MeshCollider terrainCol, float x, float z)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 220f))
            {
                return hit.point.y;
            }
            return Stage1MountainForestSetup.SampleTerrainHeightPublic(x, z);
        }

        private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing required asset: " + path);
    }
}
