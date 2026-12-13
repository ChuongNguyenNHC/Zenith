using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Studio-grade diegetic character overlay for Sunburn & Shade Cooling:
/// Mirrors the Player's animated SkinnedMeshRenderer(s) onto a zero-collision overlay shell
/// driven by Zenith/URP/SunburnAuraOverlay (fiery licking silhouette outline + glowing Voronoi
/// molten ember cracks under sun exposure, transitioning seamlessly into a cool jade-frost
/// mountain-mist rim aura upon entering shade or breaking a water jar).
/// </summary>
public sealed class SunburnAuraVisualController : MonoBehaviour
{
    private const string ShaderName = "Zenith/URP/SunburnAuraOverlay";
    private const string NoiseResourcePath = "SunburnVFX/T_Sunburn_EmberNoise";

    private static readonly int HeatIntensityId = Shader.PropertyToID("_HeatIntensity");
    private static readonly int CoolIntensityId = Shader.PropertyToID("_CoolIntensity");
    private static readonly int BurnNoiseTexId = Shader.PropertyToID("_BurnNoiseTex");
    private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    public float CurrentHeatOverlayIntensity { get; private set; }
    public float CurrentCoolOverlayIntensity { get; private set; }
    public int ActiveOverlayShellCount => shellRenderers.Count;
    public bool HasValidOverlayShader => overlayMaterial != null && overlayMaterial.shader != null &&
                                         overlayMaterial.shader.name != "Hidden/InternalErrorShader";

    private readonly List<Renderer> shellRenderers = new List<Renderer>(4);
    private readonly List<GameObject> shellObjects = new List<GameObject>(4);
    private Material overlayMaterial;
    private Texture2D runtimeFallbackNoise;
    private MaterialPropertyBlock mpb;
    private float coolPulseTimer;
    private bool initialized;

    public void InitializeForPlayer(Transform playerRoot)
    {
        if (initialized || playerRoot == null) return;
        initialized = true;
        mpb = new MaterialPropertyBlock();

        Shader shader = Shader.Find(ShaderName);
        if (shader == null || !shader.isSupported)
        {
            // Fallback safe additive particle shader if custom shader hasn't compiled yet
            shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        }
        if (shader == null) return;

        Texture2D noiseTex = Resources.Load<Texture2D>(NoiseResourcePath);
        if (noiseTex == null)
        {
            noiseTex = CreateRuntimeFallbackEmberNoise(128);
            runtimeFallbackNoise = noiseTex;
        }

        overlayMaterial = new Material(shader);
        if (overlayMaterial.HasProperty(BurnNoiseTexId))
        {
            overlayMaterial.SetTexture(BurnNoiseTexId, noiseTex);
        }
        if (overlayMaterial.HasProperty(HeatIntensityId)) overlayMaterial.SetFloat(HeatIntensityId, 0f);
        if (overlayMaterial.HasProperty(CoolIntensityId)) overlayMaterial.SetFloat(CoolIntensityId, 0f);
        if (overlayMaterial.HasProperty(OutlineWidthId)) overlayMaterial.SetFloat(OutlineWidthId, 0.030f);

        // Mirror every character SkinnedMeshRenderer so the fiery outline & ember veins deform 1:1 with all animations!
        var skinned = playerRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            var src = skinned[i];
            if (src == null || src.sharedMesh == null) continue;
            if (src.gameObject.name.StartsWith("SunburnAuraShell_")) continue;

            var shellGo = new GameObject($"SunburnAuraShell_{i}");
            shellGo.transform.SetParent(src.transform.parent, false);
            shellGo.transform.localPosition = src.transform.localPosition;
            shellGo.transform.localRotation = src.transform.localRotation;
            shellGo.transform.localScale = src.transform.localScale;
            shellGo.layer = src.gameObject.layer;

            var dst = shellGo.AddComponent<SkinnedMeshRenderer>();
            dst.sharedMesh = src.sharedMesh;
            dst.bones = src.bones;
            dst.rootBone = src.rootBone;
            dst.localBounds = src.localBounds;
            dst.updateWhenOffscreen = src.updateWhenOffscreen;
            dst.shadowCastingMode = ShadowCastingMode.Off;
            dst.receiveShadows = false;
            dst.sharedMaterial = overlayMaterial;
            dst.enabled = false;

            shellObjects.Add(shellGo);
            shellRenderers.Add(dst);
        }

        // Fallback for non-skinned test capsule/mesh players in PlayMode unit tests
        if (shellRenderers.Count == 0)
        {
            var meshRends = playerRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < meshRends.Length; i++)
            {
                var src = meshRends[i];
                if (src == null || src.gameObject.name.StartsWith("SunburnAuraShell_")) continue;
                var mf = src.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                var shellGo = new GameObject($"SunburnAuraShell_M{i}");
                shellGo.transform.SetParent(src.transform, false);
                shellGo.transform.localPosition = Vector3.zero;
                shellGo.transform.localRotation = Quaternion.identity;
                shellGo.transform.localScale = Vector3.one;
                shellGo.layer = src.gameObject.layer;

                var dstMf = shellGo.AddComponent<MeshFilter>();
                dstMf.sharedMesh = mf.sharedMesh;
                var dstMr = shellGo.AddComponent<MeshRenderer>();
                dstMr.shadowCastingMode = ShadowCastingMode.Off;
                dstMr.receiveShadows = false;
                dstMr.sharedMaterial = overlayMaterial;
                dstMr.enabled = false;

                shellObjects.Add(shellGo);
                shellRenderers.Add(dstMr);
            }
        }
    }

    public void TriggerCoolReliefPulse(float durationSec = 1.35f)
    {
        coolPulseTimer = Mathf.Max(coolPulseTimer, durationSec);
    }

    public void UpdateAura(bool isActive, float sunburnNormalized, SunburnTier tier, bool isExposed, bool isCooled, float dt)
    {
        if (!initialized || overlayMaterial == null) return;

        if (coolPulseTimer > 0f)
        {
            coolPulseTimer = Mathf.Max(0f, coolPulseTimer - dt);
        }

        float targetHeat = 0f;
        if (isActive && isExposed)
        {
            if (tier == SunburnTier.Sunburned)
            {
                targetHeat = 1.0f;
            }
            else if (tier == SunburnTier.ScorchedEdge)
            {
                // Smoothly escalates fiery outline & molten cracks from 0.45 -> 0.85 across 50%..99%
                float sub = Mathf.InverseLerp(0.50f, 1.0f, sunburnNormalized);
                targetHeat = Mathf.Lerp(0.45f, 0.86f, sub);
            }
            else if (sunburnNormalized >= 0.25f)
            {
                // Subtle early thermal edge rim warning before hitting Scorched Edge
                targetHeat = Mathf.InverseLerp(0.25f, 0.50f, sunburnNormalized) * 0.28f;
            }
        }

        float targetCool = 0f;
        if (isActive)
        {
            if (isCooled)
            {
                targetCool = 0.82f;
            }
            else if (!isExposed && sunburnNormalized > 0.04f)
            {
                // Visible cooling mountain-mist breath aura while actively shedding heat in shade
                targetCool = Mathf.Clamp01(0.38f + sunburnNormalized * 0.45f);
            }
            else if (coolPulseTimer > 0f)
            {
                targetCool = Mathf.Clamp01(coolPulseTimer * 0.72f);
            }
        }

        float heatRate = targetHeat < CurrentHeatOverlayIntensity ? 9.0f : 4.2f;
        float coolRate = targetCool > CurrentCoolOverlayIntensity ? 7.0f : 3.2f;
        CurrentHeatOverlayIntensity = Mathf.MoveTowards(CurrentHeatOverlayIntensity, targetHeat, dt * heatRate);
        CurrentCoolOverlayIntensity = Mathf.MoveTowards(CurrentCoolOverlayIntensity, targetCool, dt * coolRate);

        bool visible = CurrentHeatOverlayIntensity > 0.01f || CurrentCoolOverlayIntensity > 0.01f;
        for (int i = 0; i < shellRenderers.Count; i++)
        {
            var r = shellRenderers[i];
            if (r == null) continue;
            if (r.enabled != visible) r.enabled = visible;
            if (!visible) continue;

            r.GetPropertyBlock(mpb);
            mpb.SetFloat(HeatIntensityId, CurrentHeatOverlayIntensity);
            mpb.SetFloat(CoolIntensityId, CurrentCoolOverlayIntensity);
            r.SetPropertyBlock(mpb);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < shellObjects.Count; i++)
        {
            if (shellObjects[i] != null) Destroy(shellObjects[i]);
        }
        shellObjects.Clear();
        shellRenderers.Clear();
        if (overlayMaterial != null) Destroy(overlayMaterial);
        if (runtimeFallbackNoise != null) Destroy(runtimeFallbackNoise);
    }

    private static Texture2D CreateRuntimeFallbackEmberNoise(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size * 6f;
                float v = y / (float)size * 6f;
                float n = Mathf.PerlinNoise(u, v);
                float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(u * 1.8f + 3.1f, v * 1.8f + 7.4f) * 2f - 1f);
                float cracks = Mathf.Pow(Mathf.Clamp01(ridge), 4.0f);
                float flame = Mathf.PerlinNoise(u * 2.2f + 1.3f, v * 0.9f + 4.7f);
                px[y * size + x] = new Color32(
                    (byte)(n * 255f),
                    (byte)(cracks * 255f),
                    (byte)(flame * 255f),
                    (byte)(n * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}
