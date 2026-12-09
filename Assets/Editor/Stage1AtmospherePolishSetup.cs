using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zenith.Environment;

namespace Zenith.EditorTools
{
    /// <summary>
    /// Non-destructive Tone 1 (Golden Morning) Living World & Atmosphere setup for Stage1_MountainForest.
    /// Never moves, deletes, or resets any existing world geometry, trees, houses, chests, NPCs, or Player.
    /// </summary>
    public static class Stage1AtmospherePolishSetup
    {
        private const string TargetSceneName = "Stage1_MountainForest";
        private const string MatDir = "Assets/Materials/Stage1";

        private const string SkyboxShaderName = "Zenith/Environment/StylizedCloudSkyURP";
        private const string WaterShaderName = "Zenith/Environment/StylizedWaterURP";
        private const string SunbeamShaderName = "Zenith/VFX/StylizedSunbeamURP";

        private const string SkyboxMatPath = MatDir + "/Stage1_MountainSkybox.mat";
        private const string WaterMatPath = MatDir + "/Stage1_StreamWater.mat";
        private const string VolumeProfilePath = MatDir + "/Stage1MountainVolumeProfile.asset";

        private const string LeafTexPath = MatDir + "/Stage1_LeafTex.png";
        private const string LeafMatPath = MatDir + "/Stage1_LeafParticle.mat";
        private const string SunMoteTexPath = "Assets/UI/Art/FX_Ember_SoftDot.png";
        private const string SunMoteMatPath = MatDir + "/Stage1_SunMoteParticle.mat";
        private const string SunbeamMatPath = MatDir + "/Stage1_Sunbeam.mat";
        private const string Cloud3DMatPath = MatDir + "/Stage1_Cloud3D.mat";
        private const string BirdMatPath = MatDir + "/Stage1_BirdMat.mat";

        private const string AtmosphereRootName = "07_LightingAndAtmosphere";
        private const string LivingWorldName = "LivingWorldAtmosphere";

        [MenuItem("Zenith/Apply Stage 1 Living Atmosphere (Non-Destructive)")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Stage1AtmospherePolishSetup] Stop Play Mode before applying atmosphere changes.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.name != TargetSceneName)
            {
                Debug.LogError($"[Stage1AtmospherePolishSetup] Active scene must be '{TargetSceneName}', found '{activeScene.name}'. Aborting.");
                return;
            }

            GameObject atmosParent = GameObject.Find(AtmosphereRootName);
            if (atmosParent == null)
            {
                Debug.LogError($"[Stage1AtmospherePolishSetup] Could not find '{AtmosphereRootName}' in {TargetSceneName}. Aborting to avoid creating a mismatched hierarchy.");
                return;
            }

            EnsureFolder(MatDir);

            // 1. Update Skybox material in-place (preserving GUID)
            Material skyboxMat = ConfigureSkyboxMaterial();

            // 2. Update Stream Water material in-place (preserving GUID on all existing creek meshes)
            ConfigureWaterMaterial();

            // 3. Create supporting stylized FX textures & materials
            Texture2D leafTex = CreateOrUpdateLeafTexture();
            Material leafMat = CreateOrUpdateParticleMaterial(
                LeafMatPath, leafTex, isAdditive: false, new Color(1f, 1f, 1f, 0.92f));

            Texture2D moteTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SunMoteTexPath);
            Material moteMat = CreateOrUpdateParticleMaterial(
                SunMoteMatPath, moteTex, isAdditive: true, new Color(1.0f, 0.92f, 0.65f, 0.75f));

            Material sunbeamMat = ConfigureSunbeamMaterial();
            Material cloud3DMat = CreateOrUpdateLitMat(Cloud3DMatPath, Hex("#FFF8EC"), 0.05f, 0.0f);
            Material birdMat = CreateOrUpdateLitMat(BirdMatPath, Hex("#242E3B"), 0.12f, 0.0f);

            // 4. Update Directional Light, Sky Fill Light, Fog, and Ambient lighting (without moving world props)
            ConfigureLightingAndRenderSettings(atmosParent.transform, skyboxMat);

            // 5. Update VolumeProfile in-place
            UpdateVolumeProfile();

            // 6. Rebuild ONLY LivingWorldAtmosphere under 07_LightingAndAtmosphere
            BuildLivingWorldAtmosphere(
                atmosParent.transform,
                sunbeamMat,
                leafMat,
                moteMat,
                cloud3DMat,
                birdMat);

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log("[Stage1AtmospherePolishSetup] Applied Golden Morning Living World upgrade cleanly (non-destructive).");
        }

        private static Material ConfigureSkyboxMaterial()
        {
            Shader skyShader = Shader.Find(SkyboxShaderName);
            if (skyShader == null)
            {
                throw new InvalidOperationException($"Missing shader: {SkyboxShaderName}");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, SkyboxMatPath);
            }
            else if (mat.shader != skyShader)
            {
                mat.shader = skyShader;
            }

            mat.SetColor("_ZenithColor", Hex("#2870C7"));
            mat.SetColor("_MidSkyColor", Hex("#62AEEC"));
            mat.SetColor("_HorizonColor", Hex("#C7E3F5"));
            mat.SetColor("_GroundColor", Hex("#8FAAC0"));
            mat.SetColor("_SunColor", Hex("#FFF2C2"));
            mat.SetColor("_SunHaloColor", Hex("#FFD284"));
            mat.SetFloat("_SunSize", 0.9990f);
            mat.SetFloat("_SunHaloPower", 16.0f);
            mat.SetFloat("_SunHaloIntensity", 0.82f);
            mat.SetColor("_CloudLitColor", Hex("#FFF9ED"));
            mat.SetColor("_CloudShadowColor", Hex("#9EC0E6"));
            mat.SetColor("_CloudRimColor", Hex("#FFE3B2"));
            mat.SetFloat("_CloudCoverage", 0.48f);
            mat.SetFloat("_CloudSoftness", 0.14f);
            mat.SetFloat("_CloudScale", 1.30f);
            mat.SetVector("_CloudSpeed", new Vector4(0.011f, 0.004f, 0.020f, -0.003f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ConfigureWaterMaterial()
        {
            Shader waterShader = Shader.Find(WaterShaderName);
            if (waterShader == null)
            {
                throw new InvalidOperationException($"Missing shader: {WaterShaderName}");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            if (mat == null)
            {
                mat = new Material(waterShader);
                AssetDatabase.CreateAsset(mat, WaterMatPath);
            }
            else if (mat.shader != waterShader)
            {
                mat.shader = waterShader;
            }

            mat.SetColor("_DeepColor", Hex("#21687A"));
            mat.SetColor("_ShallowColor", Hex("#4BA6B2"));
            mat.SetColor("_FoamColor", Hex("#E6FAFF"));
            mat.SetVector("_FlowSpeed", new Vector4(0.36f, -0.50f, -0.22f, -0.32f));
            mat.SetFloat("_RippleScale", 0.55f);
            mat.SetFloat("_FoamThreshold", 0.72f);
            mat.SetFloat("_SpecularPower", 48.0f);
            mat.SetFloat("_SpecularIntensity", 0.90f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ConfigureSunbeamMaterial()
        {
            Shader shader = Shader.Find(SunbeamShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Missing shader: {SunbeamShaderName}");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SunbeamMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, SunbeamMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", new Color(1.0f, 0.89f, 0.62f, 1.0f));
            mat.SetFloat("_Intensity", 0.28f);
            mat.SetFloat("_ShimmerSpeed", 0.42f);
            mat.SetFloat("_EdgeFade", 1.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateOrUpdateLeafTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f; // -1..1 along leaf length
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    // Bamboo-style tapered lance leaf curved slightly
                    float curveX = nx - ny * ny * 0.14f;
                    float halfWidth = Mathf.Max(0f, (1f - ny * ny) * 0.34f);
                    float d = Mathf.Abs(curveX) / Mathf.Max(0.001f, halfWidth);
                    float alpha = halfWidth > 0.01f ? Mathf.Clamp01((1f - d) * 2.4f) : 0f;
                    // Subtle central vein shading
                    float vein = 0.88f + 0.12f * Mathf.Clamp01(1f - Mathf.Abs(curveX) * 8f);
                    tex.SetPixel(x, y, new Color(vein, vein, vein, alpha));
                }
            }

            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.GetFullPath(LeafTexPath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(LeafTexPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(LeafTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(LeafTexPath);
        }

        private static Material CreateOrUpdateParticleMaterial(string path, Texture2D mainTex, bool isAdditive, Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                throw new InvalidOperationException("Missing shader: Universal Render Pipeline/Particles/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetTexture("_BaseMap", mainTex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", isAdditive ? 2f : 0f); // 0=Alpha, 2=Additive
            mat.SetFloat("_ColorMode", 0f); // Multiply
            mat.SetFloat("_Cull", 0f); // Double-sided
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (isAdditive)
            {
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.One);
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else
            {
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }

            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateLitMat(string path, Color baseColor, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("Missing shader: Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureLightingAndRenderSettings(Transform atmosParent, Material skyboxMat)
        {
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Light keyLight = null;
            Light fillLight = null;

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type != LightType.Directional)
                {
                    continue;
                }

                if (lights[i].name == "Directional Light")
                {
                    keyLight = lights[i];
                }
                else if (lights[i].name == "MountainSkyFillLight")
                {
                    fillLight = lights[i];
                }
            }

            if (keyLight != null)
            {
                // Oblique golden-morning angle casting crisp long valley shadows
                keyLight.transform.rotation = Quaternion.Euler(26f, -42f, 0f);
                keyLight.color = Hex("#FFE4B5");
                keyLight.intensity = 2.45f;
                keyLight.shadows = LightShadows.Soft;
                keyLight.shadowStrength = 0.70f;
                EditorUtility.SetDirty(keyLight);
            }

            if (fillLight != null)
            {
                fillLight.transform.rotation = Quaternion.Euler(34f, 138f, 0f);
                fillLight.color = Hex("#8BBDF0");
                fillLight.intensity = 0.58f;
                fillLight.shadows = LightShadows.None;
                EditorUtility.SetDirty(fillLight);
            }

            RenderSettings.skybox = skyboxMat;
            if (keyLight != null)
            {
                RenderSettings.sun = keyLight;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#8FBCE8");
            RenderSettings.ambientEquatorColor = Hex("#92ABBA");
            RenderSettings.ambientGroundColor = Hex("#525D49");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#BCD4E6");
            RenderSettings.fogDensity = 0.0019f;

            DynamicGI.UpdateEnvironment();
        }

        private static void UpdateVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Stage1MountainVolumeProfile";
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                bloom.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.52f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1.0f, 0.94f, 0.80f));

            if (!profile.TryGet(out Tonemapping tone))
            {
                tone = profile.Add<Tonemapping>(true);
                tone.name = "Tonemapping";
                tone.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(tone, profile);
            }
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Vignette vig))
            {
                vig = profile.Add<Vignette>(true);
                vig.name = "Vignette";
                vig.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(vig, profile);
            }
            vig.active = true;
            vig.intensity.Override(0.12f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(new Color(0.05f, 0.07f, 0.09f));

            if (!profile.TryGet(out ColorAdjustments colorAdj))
            {
                colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.name = "ColorAdjustments";
                colorAdj.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(colorAdj, profile);
            }
            colorAdj.active = true;
            colorAdj.postExposure.Override(0.12f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(14f);
            colorAdj.colorFilter.Override(new Color(1.02f, 0.99f, 0.94f));

            EditorUtility.SetDirty(profile);

            // Ensure existing Global Volume points to this updated profile
            Volume[] volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].name == "Global Volume")
                {
                    volumes[i].sharedProfile = profile;
                    EditorUtility.SetDirty(volumes[i]);
                }
            }
        }

        private static void BuildLivingWorldAtmosphere(
            Transform atmosParent,
            Material sunbeamMat,
            Material leafMat,
            Material moteMat,
            Material cloudMat,
            Material birdMat)
        {
            Transform existing = atmosParent.Find(LivingWorldName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var rootGo = new GameObject(LivingWorldName);
            rootGo.transform.SetParent(atmosParent, false);
            var ambientLife = rootGo.AddComponent<Stage1AmbientLife>();

            BuildSunbeams(rootGo.transform, sunbeamMat);
            BuildFallingLeaves(rootGo.transform, leafMat);
            BuildSunMotes(rootGo.transform, moteMat);
            BuildDriftingClouds(rootGo.transform, cloudMat, out Transform[] cloudTransforms, out float[] cloudSpeeds);
            BuildSkyBirds(rootGo.transform, birdMat, out Stage1AmbientLife.BirdFlock[] flocks);

            ambientLife.Configure(cloudTransforms, cloudSpeeds, 240f, flocks);
            EditorUtility.SetDirty(rootGo);
        }

        private static void BuildSunbeams(Transform parent, Material sunbeamMat)
        {
            var container = CreateChild(parent, "Sunbeams");

            // Placed above key clearings across Zones 1-6, tilted along golden morning rays
            Vector3[] beamBasePositions =
            {
                new Vector3(  -6f, 20f, -152f), // Zone 1 Master's Hermitage
                new Vector3( -28f, 20f, -168f), // Zone 1 Back-Garden Bamboo Trail
                new Vector3(  22f, 20f, -112f), // Zone 1 Outer Forest Courtyard
                new Vector3(-116f, 21f, -100f), // Zone 2 Abandoned Teahouse Glade
                new Vector3(-140f, 19f,  -66f), // Zone 2 West Riverside
                new Vector3(-120f, 27f,   36f), // Zone 3 Wuxia Inn Valley
                new Vector3(   0f, 28f,   48f), // Zone 4 Bamboo Brook Courtyard
                new Vector3(  20f, 29f,   74f), // Zone 4 Moon Gate Temple Plaza
                new Vector3( 146f, 32f,   48f), // Zone 5 East Watchtower Terrace
                new Vector3(   0f, 40f,  166f), // Zone 6 Northern Summit Altar
            };

            // Light points down along Euler(26, -42, 0). Tilt rays roughly parallel to sun shaft.
            Quaternion rayTilt = Quaternion.Euler(28f, -42f, 0f);
            Vector3 raySize = new Vector3(11f, 44f, 1f);

            for (int i = 0; i < beamBasePositions.Length; i++)
            {
                var anchor = CreateChild(container, $"Sunbeam_{i:00}");
                anchor.position = beamBasePositions[i];
                anchor.rotation = rayTilt;

                CreateSunbeamQuad(anchor, "RayPlane_A", Quaternion.Euler(0f, -35f, 0f), raySize, sunbeamMat);
                CreateSunbeamQuad(anchor, "RayPlane_B", Quaternion.Euler(0f, 35f, 0f), raySize, sunbeamMat);
            }
        }

        private static void CreateSunbeamQuad(Transform parent, string name, Quaternion localRot, Vector3 scale, Material mat)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localRotation = localRot;
            quad.transform.localScale = scale;

            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void BuildFallingLeaves(Transform parent, Material leafMat)
        {
            var container = CreateChild(parent, "FallingLeaves");

            Vector3[] leafZones =
            {
                new Vector3(  -4f, 16f, -150f), // Zone 1 Hermitage & Bamboo
                new Vector3(  24f, 16f, -110f), // Zone 1 East Forest
                new Vector3(-118f, 16f,  -92f), // Zone 2 Teahouse Woods
                new Vector3(-122f, 22f,   40f), // Zone 3 Wuxia Inn
                new Vector3(   4f, 24f,   56f), // Zone 4 Bamboo Sanctuary
                new Vector3( 138f, 27f,   42f), // Zone 5 Pine Ridge
            };

            Gradient leafColors = new Gradient();
            leafColors.SetKeys(
                new[]
                {
                    new GradientColorKey(Hex("#8FBE56"), 0.0f),
                    new GradientColorKey(Hex("#B7CC5A"), 0.5f),
                    new GradientColorKey(Hex("#D6B656"), 1.0f),
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.15f),
                    new GradientAlphaKey(0.95f, 0.80f),
                    new GradientAlphaKey(0.0f, 1.0f),
                });

            for (int i = 0; i < leafZones.Length; i++)
            {
                var go = new GameObject($"LeafEmitter_{i:00}");
                go.transform.SetParent(container, false);
                go.transform.position = leafZones[i];

                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 160;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 9.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.03f;
                main.startColor = new ParticleSystem.MinMaxGradient(leafColors);

                var emission = ps.emission;
                emission.rateOverTime = 14f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(44f, 2f, 44f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                vel.y = new ParticleSystem.MinMaxCurve(-1.45f, -0.85f);
                vel.z = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);

                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
                rot.y = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
                rot.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);

                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = leafMat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static void BuildSunMotes(Transform parent, Material moteMat)
        {
            var container = CreateChild(parent, "SunMotes");

            Vector3[] moteZones =
            {
                new Vector3(  -4f,  7f, -152f), // Zone 1 Master's Hermitage
                new Vector3(-116f,  7f, -100f), // Zone 2 Teahouse Glade
                new Vector3(   6f, 15f,   56f), // Zone 4 Bamboo Sanctuary
                new Vector3(   0f, 26f,  166f), // Zone 6 Summit Altar
            };

            Gradient moteAlpha = new Gradient();
            moteAlpha.SetKeys(
                new[]
                {
                    new GradientColorKey(Hex("#FFF0B8"), 0f),
                    new GradientColorKey(Hex("#FFE08E"), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.25f),
                    new GradientAlphaKey(0.85f, 0.75f),
                    new GradientAlphaKey(0.0f, 1.0f),
                });

            for (int i = 0; i < moteZones.Length; i++)
            {
                var go = new GameObject($"SunMotes_{i:00}");
                go.transform.SetParent(container, false);
                go.transform.position = moteZones[i];

                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 100;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                main.startColor = new ParticleSystem.MinMaxGradient(moteAlpha);

                var emission = ps.emission;
                emission.rateOverTime = 14f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(32f, 8f, 32f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.26f);
                vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = moteMat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static void BuildDriftingClouds(
            Transform parent,
            Material cloudMat,
            out Transform[] cloudTransforms,
            out float[] cloudSpeeds)
        {
            var container = CreateChild(parent, "DriftingClouds");
            const int cloudCount = 16;
            cloudTransforms = new Transform[cloudCount];
            cloudSpeeds = new float[cloudCount];

            // Deterministic pleasant distribution high above the 520x520 valley
            var rng = new System.Random(20261210);

            for (int i = 0; i < cloudCount; i++)
            {
                float px = Mathf.Lerp(-215f, 215f, i / (float)(cloudCount - 1)) + (float)(rng.NextDouble() * 24.0 - 12.0);
                float py = 86f + (float)(rng.NextDouble() * 38.0);
                float pz = Mathf.Lerp(-195f, 195f, (float)rng.NextDouble());

                var cloudRoot = CreateChild(container, $"CloudCluster_{i:00}");
                cloudRoot.localPosition = new Vector3(px, py, pz);
                cloudRoot.localRotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 35.0 - 17.5), 0f);

                float scaleMult = 0.85f + (float)rng.NextDouble() * 0.65f;
                int puffCount = 3 + (i % 2);
                // Unified soft base slab + overlapping upper puffs so there are zero gaps between blocks
                GameObject baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseSlab.name = "CloudBase";
                baseSlab.transform.SetParent(cloudRoot, false);
                baseSlab.transform.localPosition = Vector3.zero;
                baseSlab.transform.localScale = new Vector3(28f * scaleMult, 3.6f * scaleMult, 12f * scaleMult);
                Collider baseCol = baseSlab.GetComponent<Collider>();
                if (baseCol != null) UnityEngine.Object.DestroyImmediate(baseCol);
                var baseMr = baseSlab.GetComponent<MeshRenderer>();
                baseMr.sharedMaterial = cloudMat;
                baseMr.shadowCastingMode = ShadowCastingMode.Off;
                baseMr.receiveShadows = false;

                for (int p = 0; p < puffCount; p++)
                {
                    float tNorm = puffCount > 1 ? (p / (float)(puffCount - 1)) * 2f - 1f : 0f;
                    bool isCenter = Mathf.Abs(tNorm) < 0.35f;
                    Vector3 puffOffset = new Vector3(
                        tNorm * 7.2f * scaleMult,
                        (isCenter ? 2.6f : 1.4f) * scaleMult,
                        (p % 2 == 0 ? -0.9f : 0.9f) * scaleMult);

                    Vector3 puffScale = new Vector3(
                        (isCenter ? 15f : 11f) * scaleMult,
                        (isCenter ? 4.6f : 3.2f) * scaleMult,
                        (isCenter ? 10.5f : 8.5f) * scaleMult);

                    GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    puff.name = $"Puff_{p}";
                    puff.transform.SetParent(cloudRoot, false);
                    puff.transform.localPosition = puffOffset;
                    puff.transform.localScale = puffScale;

                    Collider col = puff.GetComponent<Collider>();
                    if (col != null)
                    {
                        UnityEngine.Object.DestroyImmediate(col);
                    }

                    var mr = puff.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = cloudMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }

                cloudTransforms[i] = cloudRoot;
                cloudSpeeds[i] = 1.8f + (float)rng.NextDouble() * 2.2f;
            }
        }

        private static void BuildSkyBirds(
            Transform parent,
            Material birdMat,
            out Stage1AmbientLife.BirdFlock[] flocks)
        {
            var container = CreateChild(parent, "SkyBirds");

            Vector3[] centers =
            {
                new Vector3(  10f, 44f, -85f), // Zone 1 -> 4 valley sky
                new Vector3(-115f, 47f, -20f), // Zone 2 -> 3 gorge sky
                new Vector3(  32f, 56f, 108f), // Zone 4 -> 6 summit sky
            };
            float[] radii = { 34f, 30f, 38f };
            float[] speeds = { 13f, -11f, 10f };
            float[] flapSpeeds = { 6.2f, 5.6f, 6.8f };

            flocks = new Stage1AmbientLife.BirdFlock[centers.Length];

            for (int f = 0; f < centers.Length; f++)
            {
                var flockRoot = CreateChild(container, $"BirdFlock_{f:00}");
                float startDeg = f * 75f;
                float rad = startDeg * Mathf.Deg2Rad;
                flockRoot.position = new Vector3(
                    centers[f].x + Mathf.Cos(rad) * radii[f],
                    centers[f].y,
                    centers[f].z + Mathf.Sin(rad) * radii[f]);

                const int birdsPerFlock = 5;
                var leftWings = new Transform[birdsPerFlock];
                var rightWings = new Transform[birdsPerFlock];

                for (int b = 0; b < birdsPerFlock; b++)
                {
                    // Gentle V-formation offsets
                    int row = (b + 1) / 2;
                    float side = b == 0 ? 0f : (b % 2 == 1 ? -1f : 1f);
                    Vector3 offset = new Vector3(side * row * 2.2f, row * 0.35f, -row * 2.1f);

                    var bird = CreateChild(flockRoot, $"Bird_{b:00}");
                    bird.localPosition = offset;

                    // Slender low-poly body
                    CreateBirdPart(bird, "Body", Vector3.zero, Quaternion.identity, new Vector3(0.24f, 0.16f, 0.85f), birdMat);

                    // Hinged V-wings at shoulders
                    var leftPivot = CreateChild(bird, "LeftWingPivot");
                    leftPivot.localPosition = new Vector3(-0.08f, 0.04f, 0f);
                    CreateBirdPart(leftPivot, "Wing", new Vector3(-0.48f, 0f, -0.05f), Quaternion.Euler(0f, 12f, 0f), new Vector3(0.95f, 0.05f, 0.32f), birdMat);

                    var rightPivot = CreateChild(bird, "RightWingPivot");
                    rightPivot.localPosition = new Vector3(0.08f, 0.04f, 0f);
                    CreateBirdPart(rightPivot, "Wing", new Vector3(0.48f, 0f, -0.05f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.95f, 0.05f, 0.32f), birdMat);

                    leftWings[b] = leftPivot;
                    rightWings[b] = rightPivot;
                }

                flocks[f] = new Stage1AmbientLife.BirdFlock
                {
                    root = flockRoot,
                    center = centers[f],
                    radius = radii[f],
                    speedDeg = speeds[f],
                    startAngleDeg = startDeg,
                    flapSpeed = flapSpeeds[f],
                    leftWings = leftWings,
                    rightWings = rightWings,
                };
            }
        }

        private static void CreateBirdPart(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localRotation = localRot;
            cube.transform.localScale = localScale;

            Collider col = cube.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            var mr = cube.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void EnsureFolder(string assetPath)
        {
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

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
