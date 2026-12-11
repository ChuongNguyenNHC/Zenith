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

    private void BuildVisuals()
    {
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "WaterPuddleDisc";
        disc.transform.SetParent(transform, false);
        disc.transform.localScale = new Vector3(radius * 2f, 0.015f, radius * 2f);
        Destroy(disc.GetComponent<Collider>());
        discVisual = disc.transform;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        discMat = new Material(lit);
        discMat.color = new Color(0.22f, 0.68f, 0.72f, 0.72f);
        if (discMat.HasProperty("_Smoothness")) discMat.SetFloat("_Smoothness", 0.92f);
        if (discMat.HasProperty("_Surface"))
        {
            discMat.SetFloat("_Surface", 1f);
            discMat.renderQueue = 3000;
        }
        disc.GetComponent<Renderer>().sharedMaterial = discMat;

        var mistGo = new GameObject("CoolMist");
        mistGo.transform.SetParent(transform, false);
        mistGo.transform.localPosition = Vector3.up * 0.12f;
        mistParticles = mistGo.AddComponent<ParticleSystem>();
        mistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = mistParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
        main.startColor = new Color(0.55f, 0.94f, 0.92f, 0.42f);
        main.maxParticles = 24;
        var em = mistParticles.emission;
        em.rateOverTime = 8f;
        var shape = mistParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 0.78f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        if (pShader != null)
        {
            mistMat = new Material(pShader) { color = new Color(0.55f, 0.94f, 0.92f, 0.48f) };
            mistGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mistMat;
        }
        mistParticles.Play();
    }

    private void UpdateVisualFade()
    {
        if (discVisual == null) return;
        float remNorm = Mathf.Clamp01(RemainingLifetime / Mathf.Min(2.0f, lifetime));
        float scaleFactor = Mathf.Lerp(0.65f, 1.0f, remNorm);
        discVisual.localScale = new Vector3(radius * 2f * scaleFactor, 0.015f, radius * 2f * scaleFactor);
        if (discMat != null)
        {
            Color c = discMat.color;
            c.a = 0.72f * remNorm;
            discMat.color = c;
        }
    }
}
