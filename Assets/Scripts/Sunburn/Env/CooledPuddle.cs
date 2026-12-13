using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Temporary cooling water puddle spawned when a WaterJarInteractable shatters.
/// - Immediately cools -50 Sunburn and applies 4.0s Cooled immunity when the player steps in.
/// - Amplifies Thunder Ring Tier 2 (ThunderTier2FifthHitShock) AoE shockwave radius from 3.2m to 5.4m.
/// </summary>
public sealed class CooledPuddle : MonoBehaviour
{
    private static readonly List<CooledPuddle> ActivePuddles = new List<CooledPuddle>();

    public const float WetThunderBoostedRadius = 5.4f;

    [SerializeField] private float radius = 2.8f;
    [SerializeField] private float lifetime = 8.0f;
    [SerializeField] private float coolAmount = 50.0f;
    [SerializeField] private float cooledBuffDuration = 4.0f;
    [SerializeField] private float retriggerCooldown = 1.0f;

    public float Radius => radius;
    public float RemainingLifetime => Mathf.Max(0f, lifetime - elapsed);
    public bool IsActive => isActiveAndEnabled && elapsed < lifetime;
    public static int ActiveCount => ActivePuddles.Count;

    private float elapsed;
    private float lastPlayerCoolTime = -99f;
    private Transform discVisual;
    private Material discMat;
    private ParticleSystem mistParticles;
    private Material mistMat;
    private PlayerSunburnController cachedSunburn;

    public static CooledPuddle Spawn(Vector3 worldPos, float puddleRadius = 2.8f, float durationSec = 8.0f)
    {
        var go = new GameObject("CooledPuddle");
        go.transform.position = worldPos + Vector3.up * 0.03f;
        var puddle = go.AddComponent<CooledPuddle>();
        puddle.radius = Mathf.Max(1.0f, puddleRadius);
        puddle.lifetime = Mathf.Max(1.0f, durationSec);
        puddle.BuildVisuals();
        return puddle;
    }

    /// <summary>
    /// Returns true if an active wet puddle overlaps the shockwave origin, amplifying Thunder Ring AoE.
    /// </summary>
    public static bool TryGetWetShockwaveBonus(Vector3 origin, float baseRadius, out float boostedRadius)
    {
        for (int i = ActivePuddles.Count - 1; i >= 0; i--)
        {
            CooledPuddle p = ActivePuddles[i];
            if (p == null || !p.IsActive)
            {
                ActivePuddles.RemoveAt(i);
                continue;
            }

            Vector3 delta = origin - p.transform.position;
            delta.y = 0f;
            if (delta.magnitude <= p.radius + baseRadius * 0.5f)
            {
                boostedRadius = Mathf.Max(baseRadius, WetThunderBoostedRadius);
                return true;
            }
        }

        boostedRadius = baseRadius;
        return false;
    }

    private void OnEnable()
    {
        if (!ActivePuddles.Contains(this)) ActivePuddles.Add(this);
    }

    private void OnDisable()
    {
        ActivePuddles.Remove(this);
    }

    private void OnDestroy()
    {
        ActivePuddles.Remove(this);
        if (discMat != null) Destroy(discMat);
        if (mistMat != null) Destroy(mistMat);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        CheckPlayerContact();
        UpdateVisualFade();
    }

    public void CheckPlayerContact()
    {
        if ((Time.time - lastPlayerCoolTime) < retriggerCooldown) return;

        var controllers = FindObjectsByType<PlayerSunburnController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            var sb = controllers[i];
            if (sb == null || !sb.IsActive) continue;
            Vector3 delta = sb.transform.position - transform.position;
            float planarSq = delta.x * delta.x + delta.z * delta.z;
            if (planarSq <= radius * radius && Mathf.Abs(delta.y) <= 3.0f)
            {
                lastPlayerCoolTime = Time.time;
                sb.ApplyCooling(coolAmount, cooledBuffDuration);
                return;
            }
        }
    }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private void BuildVisuals()
    {
        // Replace ugly flat opaque baby-blue cylinder with a soft concentric animated WaterRipple decal quad!
        var rippleQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        rippleQuad.name = "WaterRippleSurface";
        rippleQuad.transform.SetParent(transform, false);
        rippleQuad.transform.localPosition = Vector3.up * 0.04f;
        rippleQuad.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        rippleQuad.transform.localScale = new Vector3(radius * 1.95f, radius * 1.95f, 1f);
        Destroy(rippleQuad.GetComponent<Collider>());
        discVisual = rippleQuad.transform;

        Material anchor = Resources.Load<Material>("SunburnVFX/Mat_WaterRipple");
        if (anchor != null)
        {
            discMat = new Material(anchor);
        }
        else
        {
            Shader rShader = Shader.Find("Zenith/VFX/WaterRipple") ?? Shader.Find("Zenith/URP/SoftParticle") ?? Shader.Find("Sprites/Default");
            discMat = new Material(rShader);
            Texture2D noiseTex = Resources.Load<Texture2D>("SunburnVFX/FX_Tileable_PerlinNoise") ?? Resources.Load<Texture2D>("SunburnVFX/T_Sunburn_EmberNoise");
            if (noiseTex != null && discMat.HasProperty("_NoiseTex")) discMat.SetTexture("_NoiseTex", noiseTex);
        }
        var quadRend = rippleQuad.GetComponent<Renderer>();
        quadRend.sharedMaterial = discMat;
        quadRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quadRend.receiveShadows = false;

        // Soft feathered mist & micro-droplet evaporation rising off wet ground (ZERO untextured square cubes!)
        var mistGo = new GameObject("CoolMist");
        mistGo.transform.SetParent(transform, false);
        mistGo.transform.localPosition = Vector3.up * 0.14f;
        mistParticles = mistGo.AddComponent<ParticleSystem>();
        mistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = mistParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.84f, 0.96f, 0.99f, 0.30f),
            new Color(0.55f, 0.88f, 0.96f, 0.24f));
        main.maxParticles = 24;
        var em = mistParticles.emission;
        em.rateOverTime = 7f;
        var shape = mistParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 0.68f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var col = mistParticles.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.82f, 0.96f, 1f), 0f), new GradientColorKey(new Color(0.75f, 0.92f, 0.98f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.28f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        Shader pShader = Shader.Find("Zenith/URP/SoftParticle") ?? Shader.Find("Sprites/Default");
        if (pShader != null)
        {
            mistMat = new Material(pShader);
            Texture2D swirlTex = Resources.Load<Texture2D>("SunburnVFX/T_VFX_CoolMistSwirl");
            if (swirlTex != null && mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", swirlTex);
            if (mistMat.HasProperty("_BaseColor")) mistMat.SetColor("_BaseColor", Color.white);
            if (mistMat.HasProperty("_EdgeFeather")) mistMat.SetFloat("_EdgeFeather", 0.75f);
            if (mistMat.HasProperty("_SrcBlend")) mistMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mistMat.HasProperty("_DstBlend")) mistMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            var mr = mistGo.GetComponent<ParticleSystemRenderer>();
            mr.sharedMaterial = mistMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        mistParticles.Play();
    }

    private void UpdateVisualFade()
    {
        if (discVisual == null) return;
        float popIn = Mathf.Clamp01(elapsed / 0.22f);
        float remNorm = Mathf.Clamp01(RemainingLifetime / Mathf.Min(2.0f, lifetime));
        float scaleFactor = Mathf.Lerp(0.55f, 1.0f, popIn) * Mathf.Lerp(0.82f, 1.0f, remNorm);
        discVisual.localScale = new Vector3(radius * 1.95f * scaleFactor, radius * 1.95f * scaleFactor, 1f);
        if (discMat != null)
        {
            if (discMat.HasProperty(FadeId))
            {
                discMat.SetFloat(FadeId, remNorm);
            }
            else
            {
                Color c = discMat.color;
                c.a = 0.35f * remNorm;
                discMat.color = c;
            }
        }
    }
}
