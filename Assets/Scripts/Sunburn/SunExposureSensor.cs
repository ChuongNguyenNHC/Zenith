using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Evaluates whether the player stands in direct sunlight or real shadow by casting rays
/// from feet/ground-shadow, waist, and chest height opposite the active Directional Light's
/// forward vector (plus direct overhead shelter). Matches real-time URP directional shadows 1:1
/// across both waist-pivot CharacterController rigs and feet-pivot test rigs while cleanly
/// ignoring the player's own colliders and trigger volumes.
/// </summary>
public sealed class SunExposureSensor : MonoBehaviour
{
    [Header("Sunlight Raycast")]
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private LayerMask shadeCasterMask = ~0;
    [SerializeField] private float sampleInterval = 0.025f;
    [SerializeField] private float feetOffsetY = 0.22f;
    [SerializeField] private float waistOffsetY = 0.90f;
    [SerializeField] private float chestOffsetY = 1.35f;
    [SerializeField] private float overheadCoverDistance = 10.5f;
    [SerializeField] private float maxRayDistance = 420f;

    [Header("Optional Local Sun Multiplier")]
    [SerializeField] private float baseExposureMultiplier = 1.0f;

    public bool IsExposedToSun { get; private set; }
    public float CurrentHotspotMultiplier => hotspotMultiplier;
    public Collider LastShadeBlocker { get; private set; }
    public Light ActiveSunLight => ResolveSunLight();
    public Vector3 LastSampleOrigin { get; private set; }
    public Vector3 LastRayDirection { get; private set; }

    public event Action<bool> OnExposureChanged;

    private Light cachedSunLight;
    private CharacterController cachedController;
    private float sampleTimer;
    private float hotspotMultiplier = 1f;
    private readonly HashSet<object> shadeOverrideTokens = new HashSet<object>();
    private readonly RaycastHit[] hitBuffer = new RaycastHit[32];
    private bool hasSampledOnce;

    public void SetSunLight(Light light)
    {
        sunLightOverride = light;
        cachedSunLight = light;
        EvaluateImmediate();
    }

    public void SetShadeCasterMask(LayerMask mask)
    {
        shadeCasterMask = mask;
    }

    public void SetHotspotMultiplier(float multiplier)
    {
        hotspotMultiplier = Mathf.Max(0f, multiplier);
    }

    public void RegisterShadeOverride(object token)
    {
        if (token == null) return;
        shadeOverrideTokens.Add(token);
        EvaluateImmediate();
    }

    public void UnregisterShadeOverride(object token)
    {
        if (token == null) return;
        shadeOverrideTokens.Remove(token);
        EvaluateImmediate();
    }

    private void Awake()
    {
        cachedController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        if (cachedController == null) cachedController = GetComponent<CharacterController>();
        sampleTimer = 0f;
        EvaluateImmediate();
    }

    private void Update()
    {
        sampleTimer -= Time.deltaTime;
        if (sampleTimer <= 0f)
        {
            sampleTimer = Mathf.Max(0.016f, sampleInterval);
            EvaluateImmediate();
        }
    }

    /// <summary>
    /// Synchronously samples sun exposure right now (useful on spawn, teleport, or PlayMode tests).
    /// </summary>
    public bool EvaluateImmediate()
    {
        bool previous = IsExposedToSun;
        LastShadeBlocker = null;

        if (shadeOverrideTokens.Count > 0)
        {
            SetExposed(false, previous);
            return false;
        }

        Light sun = ResolveSunLight();
        if (sun == null || !sun.enabled || !sun.gameObject.activeInHierarchy)
        {
            SetExposed(false, previous);
            return false;
        }

        // Light shines along sun.transform.forward, so rays toward the sun travel along -sun.transform.forward.
        Vector3 toSun = -sun.transform.forward;
        if (toSun.sqrMagnitude < 0.0001f || toSun.y <= 0.02f)
        {
            // Sun is below horizon -> no direct overhead exposure.
            SetExposed(false, previous);
            return false;
        }

        toSun.Normalize();

        float feetY = ResolveFeetWorldY();
        Vector3 feetBase = new Vector3(transform.position.x, feetY, transform.position.z);
        Vector3 lowerOrigin = feetBase + Vector3.up * Mathf.Max(0.12f, feetOffsetY);
        Vector3 waistOrigin = feetBase + Vector3.up * Mathf.Max(0.45f, waistOffsetY);
        Vector3 chestOrigin = feetBase + Vector3.up * Mathf.Max(0.85f, chestOffsetY);
        float rayDist = Mathf.Max(240f, maxRayDistance);

        LastSampleOrigin = waistOrigin;
        LastRayDirection = toSun;

        // 1. Feet/ground-shadow probe (matches dark visual shadows cast onto sand 1:1; ignores micro-slope hits < 0.45m)
        Collider closestBlocker = FindClosestShadeBlocker(lowerOrigin, toSun, rayDist, minTerrainDistance: 0.45f);

        // 2. Waist/torso directional sun probe
        if (closestBlocker == null)
        {
            closestBlocker = FindClosestShadeBlocker(waistOrigin, toSun, rayDist, minTerrainDistance: 0.25f);
        }

        // 3. Chest/shoulder directional sun probe
        if (closestBlocker == null)
        {
            closestBlocker = FindClosestShadeBlocker(chestOrigin, toSun, rayDist, minTerrainDistance: 0.25f);
        }

        // 4. Direct overhead shelter probe (pergola roof, pavilion eave, arch ceiling)
        if (closestBlocker == null)
        {
            closestBlocker = FindClosestShadeBlocker(waistOrigin, Vector3.up, Mathf.Max(8.5f, overheadCoverDistance), minTerrainDistance: 0.25f);
        }

        LastShadeBlocker = closestBlocker;
        bool exposed = closestBlocker == null && baseExposureMultiplier > 0f;
        SetExposed(exposed, previous);
        return exposed;
    }

    private float ResolveFeetWorldY()
    {
        if (cachedController == null) cachedController = GetComponent<CharacterController>();
        if (cachedController != null && cachedController.enabled)
        {
            // Accounts for waist-centered Player rigs (e.g. ZenithUnity CC center.y=0.05, height=2.0 -> feet = pos.y - 0.95).
            return cachedController.bounds.min.y;
        }
        return transform.position.y;
    }

    private Collider FindClosestShadeBlocker(Vector3 origin, Vector3 dir, float distance, float minTerrainDistance)
    {
        // QueryTriggerInteraction.Collide lets us hit exact 1:1 non-blocking SunShadeMeshCaster trigger
        // MeshColliders (tree crowns, roof eaves, arches) while ignoring unrelated gameplay triggers!
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            dir,
            hitBuffer,
            distance,
            shadeCasterMask,
            QueryTriggerInteraction.Collide);

        Collider closestBlocker = null;
        float closestDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (col.isTrigger && col.GetComponent<SunShadeMeshCaster>() == null) continue;
            if (col is TerrainCollider && hitBuffer[i].distance < minTerrainDistance) continue;
            if (hitBuffer[i].distance < closestDist)
            {
                closestDist = hitBuffer[i].distance;
                closestBlocker = col;
            }
        }
        return closestBlocker;
    }

    private void SetExposed(bool exposed, bool previous)
    {
        IsExposedToSun = exposed;
        if (!hasSampledOnce || exposed != previous)
        {
            hasSampledOnce = true;
            OnExposureChanged?.Invoke(exposed);
        }
    }

    private Light ResolveSunLight()
    {
        if (sunLightOverride != null) return sunLightOverride;
        if (cachedSunLight != null && cachedSunLight.type == LightType.Directional && cachedSunLight.gameObject.activeInHierarchy)
        {
            return cachedSunLight;
        }

        if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
        {
            cachedSunLight = RenderSettings.sun;
            return cachedSunLight;
        }

        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        float bestIntensity = -1f;
        Light best = null;
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l != null && l.type == LightType.Directional && l.enabled && l.intensity > bestIntensity)
            {
                bestIntensity = l.intensity;
                best = l;
            }
        }

        cachedSunLight = best;
        return cachedSunLight;
    }
}
