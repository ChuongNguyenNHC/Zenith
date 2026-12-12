using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Procedural 3D Ink & Ember Bonfire / Waystone shrine visual & VFX assembly.
/// Builds carved basalt Waystone stele, glowing crimson rune seal, optional stone-ring hearth
/// & charred logs (when standalone), plus sumi-e flame/ember ParticleSystems and warm flickering light.
/// </summary>
public sealed class BonfireWaystoneVisual : MonoBehaviour
{
    private readonly List<Object> ownedAssets = new List<Object>();
    private Material basaltMat;
    private Material charcoalMat;
    private Material runeSealMat;
    private Material emberCoreMat;
    private ParticleSystem flameParticles;
    private ParticleSystem emberParticles;
    private ParticleSystem smokeParticles;
    private Light bonfireLight;
    private bool isLit;
    private bool isActiveCheckpoint;
    private float flickerSeed;

    private static readonly Color BasaltColor = new Color(0.114f, 0.110f, 0.129f, 1f);
    private static readonly Color CharcoalColor = new Color(0.075f, 0.062f, 0.060f, 1f);
    private static readonly Color LitRuneEmission = new Color(0.86f, 0.22f, 0.12f, 1f) * 2.4f;
    private static readonly Color ActiveRuneEmission = new Color(0.95f, 0.34f, 0.14f, 1f) * 3.1f;
    private static readonly Color UnlitRuneEmission = new Color(0.26f, 0.07f, 0.05f, 1f) * 0.45f;
    private static readonly Color EmberFlameColor = new Color(1.0f, 0.46f, 0.16f, 1f);

    public ParticleSystem FlameParticles => flameParticles;
    public ParticleSystem EmberParticles => emberParticles;
    public Light BonfireLight => bonfireLight;
    public bool IsLit => isLit;

    public void Build(bool standaloneShrine)
    {
        if (basaltMat != null) return;
        flickerSeed = (transform.position.x * 0.37f + transform.position.z * 0.53f) % 10f;

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        basaltMat = CreateLitMaterial(litShader, "Bonfire_BasaltStone", BasaltColor, 0.12f, 0.32f, Color.black);
        charcoalMat = CreateLitMaterial(litShader, "Bonfire_CharredWood", CharcoalColor, 0.05f, 0.18f, Color.black);
        runeSealMat = CreateLitMaterial(litShader, "Bonfire_RuneSeal", new Color(0.18f, 0.06f, 0.05f, 1f), 0.18f, 0.42f, UnlitRuneEmission);
        emberCoreMat = CreateLitMaterial(litShader, "Bonfire_EmberBed", new Color(0.16f, 0.05f, 0.04f, 1f), 0.0f, 0.20f, UnlitRuneEmission);

        var visualRoot = new GameObject("BonfireVisualRoot").transform;
        visualRoot.SetParent(transform, false);

        // 1. Carved Waystone Stele (behind the hearth center when standalone, or directly at stele root when attached)
        float steleZ = standaloneShrine ? -0.58f : 0f;
        var steleRoot = new GameObject("WaystoneStele").transform;
        steleRoot.SetParent(visualRoot, false);
        steleRoot.localPosition = new Vector3(0f, 0f, steleZ);

        CreatePart(PrimitiveType.Cube, "StelePlinth", steleRoot,
            new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.78f, 0.16f, 0.56f), basaltMat);
        CreatePart(PrimitiveType.Cube, "SteleMonolith", steleRoot,
            new Vector3(0f, 0.84f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.46f, 1.48f, 0.26f), basaltMat);
        CreatePart(PrimitiveType.Cube, "SteleEaveCap", steleRoot,
            new Vector3(0f, 1.56f, -0.04f), new Vector3(-4f, 0f, 0f), new Vector3(0.64f, 0.13f, 0.40f), basaltMat);
        CreatePart(PrimitiveType.Cube, "SteleCrest", steleRoot,
            new Vector3(0f, 1.68f, -0.05f), new Vector3(-4f, 0f, 0f), new Vector3(0.32f, 0.10f, 0.22f), basaltMat);

        // Glowing crimson Waystone rune seal on front & back faces of the monolith
        CreatePart(PrimitiveType.Cube, "RuneSealFront", steleRoot,
            new Vector3(0f, 1.02f, 0.125f), new Vector3(-4f, 0f, 45f), new Vector3(0.18f, 0.18f, 0.05f), runeSealMat);
        CreatePart(PrimitiveType.Cube, "RuneSealCore", steleRoot,
            new Vector3(0f, 1.02f, 0.145f), new Vector3(-4f, 0f, 0f), new Vector3(0.06f, 0.36f, 0.04f), runeSealMat);

        // 2. Hearth ring & charred logs (only for standalone shrines — Stage 1 campfires already have Chuong's ring)
        if (standaloneShrine)
        {
            var hearthRoot = new GameObject("HearthRing").transform;
            hearthRoot.SetParent(visualRoot, false);

            CreatePart(PrimitiveType.Cylinder, "AshBed", hearthRoot,
                new Vector3(0f, 0.04f, 0.12f), Vector3.zero, new Vector3(1.18f, 0.05f, 1.18f), charcoalMat);
            CreatePart(PrimitiveType.Cylinder, "EmberCore", hearthRoot,
                new Vector3(0f, 0.08f, 0.12f), Vector3.zero, new Vector3(0.56f, 0.04f, 0.56f), emberCoreMat);

            const int stoneCount = 8;
            for (int i = 0; i < stoneCount; i++)
            {
                float angle = (i / (float)stoneCount) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 0.62f, 0.11f, 0.12f + Mathf.Sin(angle) * 0.62f);
                Quaternion rot = Quaternion.Euler(RandomTilt(i, 7f), -angle * Mathf.Rad2Deg, RandomTilt(i + 3, 6f));
                Vector3 scl = new Vector3(0.24f + (i % 2) * 0.05f, 0.17f, 0.20f);
                CreatePart(PrimitiveType.Cube, $"RingStone_{i}", hearthRoot, pos, rot.eulerAngles, scl, basaltMat);
            }

            for (int i = 0; i < 4; i++)
            {
                float angle = (i * 90f + 22f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 0.16f, 0.22f, 0.12f + Mathf.Sin(angle) * 0.16f);
                Vector3 rot = new Vector3(26f, i * 90f + 22f, 0f);
                CreatePart(PrimitiveType.Cylinder, $"CharredLog_{i}", hearthRoot, pos, rot, new Vector3(0.08f, 0.34f, 0.08f), charcoalMat);
            }

            // Coiled martial blade-staff silhouette planted in the ember bed
            CreatePart(PrimitiveType.Cylinder, "MartialStaff", hearthRoot,
                new Vector3(0.06f, 0.56f, 0.14f), new Vector3(9f, 14f, -7f), new Vector3(0.036f, 0.54f, 0.036f), charcoalMat);
            CreatePart(PrimitiveType.Cube, "MartialGuard", hearthRoot,
                new Vector3(0.11f, 0.88f, 0.18f), new Vector3(9f, 14f, 38f), new Vector3(0.16f, 0.04f, 0.04f), basaltMat);
        }

        // 3. VFX (Crimson-amber flame + rising embers + subtle sumi-e ink wisp)
        Vector3 vfxCenter = standaloneShrine ? new Vector3(0f, 0.26f, 0.12f) : new Vector3(0f, 0.96f, 0.24f);
        BuildVfx(visualRoot, vfxCenter, standaloneShrine);

        // 4. Warm flickering PointLight (LightShadows.None for clean mobile/URP performance)
        var lightGo = new GameObject("BonfirePointLight");
        lightGo.transform.SetParent(visualRoot, false);
        lightGo.transform.localPosition = standaloneShrine ? new Vector3(0f, 0.92f, 0.12f) : new Vector3(0f, 1.32f, 0.30f);
        bonfireLight = lightGo.AddComponent<Light>();
        bonfireLight.type = LightType.Point;
        bonfireLight.range = standaloneShrine ? 10.5f : 7.5f;
        bonfireLight.color = EmberFlameColor;
        bonfireLight.shadows = LightShadows.None;
        bonfireLight.intensity = 0.35f;

        SetLitState(false, false);
    }

    public void SetLitState(bool lit, bool activeCheckpoint)
    {
        isLit = lit;
        isActiveCheckpoint = activeCheckpoint;

        Color emission = lit
            ? (activeCheckpoint ? ActiveRuneEmission : LitRuneEmission)
            : UnlitRuneEmission;

        if (runeSealMat != null && runeSealMat.HasProperty("_EmissionColor"))
        {
            runeSealMat.SetColor("_EmissionColor", emission);
        }
        if (emberCoreMat != null && emberCoreMat.HasProperty("_EmissionColor"))
        {
            emberCoreMat.SetColor("_EmissionColor", lit ? emission * 0.72f : UnlitRuneEmission);
        }

        if (flameParticles != null)
        {
            var em = flameParticles.emission;
            em.rateOverTime = lit ? 18f : 4f;
            if (!flameParticles.isPlaying) flameParticles.Play();
        }
        if (emberParticles != null)
        {
            var em = emberParticles.emission;
            em.rateOverTime = lit ? 16f : 3f;
            if (!emberParticles.isPlaying) emberParticles.Play();
        }
        if (smokeParticles != null)
        {
            var em = smokeParticles.emission;
            em.rateOverTime = lit ? 6f : 1.5f;
            if (!smokeParticles.isPlaying) smokeParticles.Play();
        }
    }

    private void Update()
    {
        if (bonfireLight == null) return;
        float t = Time.unscaledTime + flickerSeed;
        float baseIntensity = isLit ? (isActiveCheckpoint ? 3.2f : 2.5f) : 0.45f;
        float amp = isLit ? 0.42f : 0.08f;
        bonfireLight.intensity = baseIntensity + amp * Mathf.Sin(t * 7.3f) + (amp * 0.55f) * Mathf.Sin(t * 13.1f);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedAssets.Count; i++)
        {
            if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
        }
        ownedAssets.Clear();
    }

    private void BuildVfx(Transform parent, Vector3 localPos, bool standalone)
    {
        Material flameMat = CreateFlameMaterial();
        Material sparkMat = CreateSoftParticleMaterial(additive: true, wispy: false);
        Material smokeMat = CreateSoftParticleMaterial(additive: false, wispy: true);

        // Layer A: Crimson-amber sumi-e flame
        var flameGo = new GameObject("BonfireFlameVFX");
        flameGo.transform.SetParent(parent, false);
        flameGo.transform.localPosition = localPos;
        flameParticles = flameGo.AddComponent<ParticleSystem>();
        flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var fMain = flameParticles.main;
        fMain.loop = true;
        fMain.playOnAwake = false;
        fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.92f);
        fMain.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
        fMain.startSize = new ParticleSystem.MinMaxCurve(standalone ? 0.34f : 0.22f, standalone ? 0.62f : 0.36f);
        fMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        fMain.simulationSpace = ParticleSystemSimulationSpace.World;
        fMain.maxParticles = 36;
        var fEm = flameParticles.emission;
        fEm.rateOverTime = 16f;
        var fShape = flameParticles.shape;
        fShape.shapeType = ParticleSystemShapeType.Cone;
        fShape.angle = 10f;
        fShape.radius = standalone ? 0.16f : 0.08f;
        fShape.rotation = new Vector3(-90f, 0f, 0f);
        var fCol = flameParticles.colorOverLifetime;
        fCol.enabled = true;
        var flameGrad = new Gradient();
        flameGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.86f, 0.48f), 0f),
                new GradientColorKey(new Color(0.92f, 0.26f, 0.12f), 0.48f),
                new GradientColorKey(new Color(0.18f, 0.06f, 0.06f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.92f, 0.18f),
                new GradientAlphaKey(0.55f, 0.68f),
                new GradientAlphaKey(0f, 1f)
            });
        fCol.color = new ParticleSystem.MinMaxGradient(flameGrad);
        var fRend = flameGo.GetComponent<ParticleSystemRenderer>();
        fRend.shadowCastingMode = ShadowCastingMode.Off;
        fRend.sharedMaterial = flameMat;

        // Layer B: Rising ember sparks
        var emberGo = new GameObject("BonfireEmberSparksVFX");
        emberGo.transform.SetParent(parent, false);
        emberGo.transform.localPosition = localPos;
        emberParticles = emberGo.AddComponent<ParticleSystem>();
        emberParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var eMain = emberParticles.main;
        eMain.loop = true;
        eMain.playOnAwake = false;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.060f);
        eMain.simulationSpace = ParticleSystemSimulationSpace.World;
        eMain.maxParticles = 40;
        var eEm = emberParticles.emission;
        eEm.rateOverTime = 14f;
        var eShape = emberParticles.shape;
        eShape.shapeType = ParticleSystemShapeType.Cone;
        eShape.angle = 20f;
        eShape.radius = standalone ? 0.26f : 0.16f;
        eShape.rotation = new Vector3(-90f, 0f, 0f);
        var eNoise = emberParticles.noise;
        eNoise.enabled = true;
        eNoise.strength = 0.42f;
        eNoise.frequency = 1.6f;
        eNoise.scrollSpeed = 0.65f;
        var eCol = emberParticles.colorOverLifetime;
        eCol.enabled = true;
        var emberGrad = new Gradient();
        emberGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.90f, 0.56f), 0f),
                new GradientColorKey(new Color(0.88f, 0.22f, 0.12f), 0.55f),
                new GradientColorKey(new Color(0.45f, 0.08f, 0.06f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.14f),
                new GradientAlphaKey(0f, 1f)
            });
        eCol.color = new ParticleSystem.MinMaxGradient(emberGrad);
        var eRend = emberGo.GetComponent<ParticleSystemRenderer>();
        eRend.shadowCastingMode = ShadowCastingMode.Off;
        eRend.renderMode = ParticleSystemRenderMode.Stretch;
        eRend.velocityScale = 0.09f;
        eRend.lengthScale = 1.5f;
        eRend.sharedMaterial = sparkMat;

        // Layer C: Subtle sumi-e ink wisp
        var smokeGo = new GameObject("BonfireInkSmokeVFX");
        smokeGo.transform.SetParent(parent, false);
        smokeGo.transform.localPosition = localPos + new Vector3(0f, 0.28f, 0f);
        smokeParticles = smokeGo.AddComponent<ParticleSystem>();
        smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sMain = smokeParticles.main;
        sMain.loop = true;
        sMain.playOnAwake = false;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
        sMain.startColor = new Color(0.05f, 0.05f, 0.06f, 0.34f);
        sMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sMain.maxParticles = 18;
        var sEm = smokeParticles.emission;
        sEm.rateOverTime = 5f;
        var sShape = smokeParticles.shape;
        sShape.shapeType = ParticleSystemShapeType.Cone;
        sShape.angle = 14f;
        sShape.radius = 0.16f;
        sShape.rotation = new Vector3(-90f, 0f, 0f);
        var sRend = smokeGo.GetComponent<ParticleSystemRenderer>();
        sRend.shadowCastingMode = ShadowCastingMode.Off;
        sRend.sharedMaterial = smokeMat;
    }

    private Material CreateLitMaterial(Shader shader, string matName, Color baseColor, float metallic, float smoothness, Color emission)
    {
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = matName };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        else mat.color = baseColor;
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        ownedAssets.Add(mat);
        return mat;
    }

    private Material CreateFlameMaterial()
    {
        Shader erosionShader = Shader.Find("Zenith/VFX/ErosionFire");
        Texture2D smokeTex = ResolveTexture("FX_Smoke", "Assets/VFX/Textures/FX_Smoke.png");
        Texture2D noiseTex = ResolveTexture("FX_Tileable_PerlinNoise", "Assets/VFX/Textures/FX_Tileable_PerlinNoise.png");
        Texture2D rampTex = ResolveTexture("FX_Ramp_InkEmber", "Assets/VFX/Textures/FX_Ramp_InkEmber.png");

        if (erosionShader != null && erosionShader.isSupported && smokeTex != null && noiseTex != null && rampTex != null)
        {
            var mat = new Material(erosionShader) { name = "Bonfire_ErosionFlame" };
            mat.SetTexture("_MainTex", smokeTex);
            mat.SetTexture("_NoiseTex", noiseTex);
            mat.SetTexture("_RampTex", rampTex);
            mat.SetColor("_Tint", Color.white);
            mat.SetFloat("_EmissionIntensity", 3.1f);
            mat.SetFloat("_TintWeight", 0f);
            mat.SetFloat("_EdgeSoftness", 0.06f);
            mat.SetFloat("_DissolveOffset", 0.03f);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ownedAssets.Add(mat);
            return mat;
        }

        return CreateSoftParticleMaterial(additive: true, wispy: true);
    }

    private Material CreateSoftParticleMaterial(bool additive, bool wispy)
    {
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Texture2D tex = CreateSoftRadialTexture(wispy ? 96 : 64, wispy ? 1.85f : 2.6f, wispy);
        ownedAssets.Add(tex);

        var mat = new Material(shader) { name = wispy ? "Bonfire_SoftWispyParticle" : "Bonfire_SoftEmberParticle" };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        else mat.color = Color.white;
        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
        }
        if (mat.HasProperty("_AlphaClip"))
        {
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
        }
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.renderQueue = 3000;
        ownedAssets.Add(mat);
        return mat;
    }

    private static Texture2D ResolveTexture(string texName, string editorPath)
    {
        var loaded = Resources.FindObjectsOfTypeAll<Texture2D>();
        for (int i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null && loaded[i].name == texName) return loaded[i];
        }
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(editorPath);
#else
        return null;
#endif
    }

    private static Texture2D CreateSoftRadialTexture(int size, float power, bool wispy)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        float invHalf = 2f / size;
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * invHalf - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * invHalf - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float falloff = Mathf.Pow(Mathf.Clamp01(1f - r), power);
                if (wispy)
                {
                    float n = Mathf.PerlinNoise(nx * 2.6f + 4.3f, ny * 2.6f + 7.9f);
                    falloff *= Mathf.Lerp(0.45f, 1.15f, n);
                }
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private static void CreatePart(PrimitiveType primitive, string partName, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(primitive);
        go.name = partName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localEulerAngles = localEuler;
        go.transform.localScale = localScale;

        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static float RandomTilt(int seed, float range) => Mathf.Sin(seed * 2.17f) * range;
}
