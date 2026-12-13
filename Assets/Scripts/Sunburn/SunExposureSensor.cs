using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Evaluates whether the player stands in direct sunlight or real shadow by casting rays
/// strictly opposite the active Directional Light's live forward vector (-sun.transform.forward)
/// against real visual shadow casters (Terrain, exact triangle-accurate Layer-30 SunShadeMeshCaster
/// meshes, deployed SunShadeCanopy roofs, and shadow-casting solid Renderers).
/// Strictly ignores invisible boundary walls, non-shadow-casting colliders, and dynamic actors
/// so gameplay shade matches visible URP ground/body shadows 1:1 at every sun angle.
/// </summary>
public sealed class SunExposureSensor : MonoBehaviour
{
    [Header("Sunlight Raycast")]
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private LayerMask shadeCasterMask = ~0;
    [SerializeField] private float sampleInterval = 0.025f;
    [SerializeField] private float feetOffsetY = 0.18f;
    [SerializeField] private float waistOffsetY = 0.85f;
    [SerializeField] private float chestOffsetY = 1.42f;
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
    private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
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
        SunShadeMeshCaster.EnsureLayerCollisionsIgnored();
        cachedController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        SunShadeMeshCaster.EnsureLayerCollisionsIgnored();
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
    /// Synchronously samples sun exposure right now along the exact live URP directional light vector.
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

        Vector3 toSun = -sun.transform.forward;
        if (toSun.sqrMagnitude < 0.0001f || toSun.y <= 0.02f)
        {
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

        // Probe strictly along -sun.transform.forward (exact URP directional shadow ray — ZERO fake vertical Vector3.up probe!)
        // Player is in true visual shadow if torso (waist) is shaded OR both feet & chest are shaded.
        Collider waistHit = FindClosestShadeBlocker(waistOrigin, toSun, rayDist, minTerrainDistance: 0.25f);
        Collider closestBlocker = waistHit;
        if (closestBlocker == null)
        {
            Collider feetHit = FindClosestShadeBlocker(lowerOrigin, toSun, rayDist, minTerrainDistance: 0.45f);
            if (feetHit != null)
            {
                Collider chestHit = FindClosestShadeBlocker(chestOrigin, toSun, rayDist, minTerrainDistance: 0.25f);
                if (chestHit != null)
                {
                    closestBlocker = feetHit;
                }
            }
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
            return cachedController.bounds.min.y;
        }
        return transform.position.y;
    }

    private Collider FindClosestShadeBlocker(Vector3 origin, Vector3 dir, float distance, float minTerrainDistance)
    {
        int queryMask = shadeCasterMask | SunShadeMeshCaster.ShadeLayerMask;
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            dir,
            hitBuffer,
            distance,
            queryMask,
            QueryTriggerInteraction.Collide);

        Collider closestBlocker = null;
        float closestDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (!IsVisualShadowCaster(col)) continue;
            if (col is TerrainCollider && hitBuffer[i].distance < minTerrainDistance) continue;
            if (hitBuffer[i].distance < closestDist)
            {
                closestDist = hitBuffer[i].distance;
                closestBlocker = col;
            }
        }
        return closestBlocker;
    }

    private static bool IsVisualShadowCaster(Collider col)
    {
        // 1. Dedicated exact triangle-accurate Layer-30 SunShadeMeshCaster proxies (trees, roofs, arches, rocks)
        if (col.gameObject.layer == SunShadeMeshCaster.ShadeLayer || col.GetComponent<SunShadeMeshCaster>() != null)
        {
            return true;
        }

        // Ignore all unrelated triggers (zone triggers, pickup triggers, bonfire prompts)
        if (col.isTrigger) return false;

        // 2. Terrain cliffs/mountains cast real directional shadows
        if (col is TerrainCollider) return true;

        // 3. Deployed SunShadeCanopy roofs explicitly cast shade
        if (col.GetComponentInParent<SunShadeCanopy>() != null) return true;

        // 4. Reject invisible perimeter map boundary walls & clamp colliders (ZERO visual shadow!)
        if (col.GetComponentInParent<MapBoundaryClamp>() != null) return false;
        string n = col.gameObject.name;
        if (n.IndexOf("BoundaryWall", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("BoundaryBarrier", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("InvisibleWall", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        // 5. Reject dynamic actors & tiny interactive props (enemies, NPCs, jars, pickups, chests)
        if (col.CompareTag("Enemy") || col.CompareTag("Player")) return false;
        if (col.GetComponentInParent<DesertEnemyController>() != null ||
            col.GetComponentInParent<MasterNpcInteractable>() != null ||
            col.GetComponentInParent<WaterJarInteractable>() != null ||
            col.GetComponentInParent<WorldLootPickup>() != null ||
            col.GetComponentInParent<LootChest>() != null ||
            col.GetComponentInParent<BonfireWaystoneInteractable>() != null)
        {
            return false;
        }

        // 6. Any other solid geometry (walls, buildings, boulders, unit-test roofs) ONLY shades if it visibly casts shadows!
        Renderer r = col.GetComponent<Renderer>();
        if (r != null)
        {
            return r.enabled && r.shadowCastingMode != ShadowCastingMode.Off;
        }

        // Parent/child renderer check for composite structures whose collider sits on a structural parent
        var childRends = col.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < childRends.Length; i++)
        {
            if (childRends[i] != null && childRends[i].enabled && childRends[i].shadowCastingMode != ShadowCastingMode.Off)
            {
                return true;
            }
        }
        return false;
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
        if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional && RenderSettings.sun.enabled)
        {
            cachedSunLight = RenderSettings.sun;
            return cachedSunLight;
        }
        if (cachedSunLight != null && cachedSunLight.type == LightType.Directional && cachedSunLight.gameObject.activeInHierarchy)
        {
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
