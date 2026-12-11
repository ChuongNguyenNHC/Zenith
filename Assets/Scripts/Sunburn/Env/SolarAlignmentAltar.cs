using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Zone 6 (Thien Dinh Dai) Summit Progression Ritual: Solar Alignment Altar (Hoi Tu 3 Guong Nhat Quy).
/// Players align 3 BronzeSunMirrors around the Sundial dais to converge sunlight into this central Obelisk core
/// while weaving through the rotating Sundial Gnomon shadow, Solar Flares, and the 3 Summit Vanguard elites.
///
/// Escalation & Reward Loop:
///   - Mirror 1/3 locked: Ignites receptor orb #1, speeds rotating Sundial Gnomon (18 -> 24 deg/s).
///   - Mirror 2/3 locked: Ignites receptor orb #2, speeds Gnomon (24 -> 30 deg/s) & triggers Solar Flare surge telegraph.
///   - Mirror 3/3 locked: Ignites receptor orb #3, fires golden Solar Conduit Beam north into Portal_S2_ToLavaBossArena,
///     and immediately unseals the Boss Portal (even if Zone 6 Vanguard elites are still alive!).
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public sealed class SolarAlignmentAltar : MonoBehaviour
{
    [Header("Ritual Links")]
    [SerializeField] private BronzeSunMirror[] requiredMirrors = Array.Empty<BronzeSunMirror>();
    [SerializeField] private StageTransitionPortal targetPortal;
    [SerializeField] private SundialGnomonRotator sundialRotator;
    [SerializeField] private SolarFlareController solarFlare;

    [Header("Ritual Tuning")]
    [SerializeField] private float chargePerMirrorSeconds = 0.45f;
    [SerializeField] private float baseGnomonDegPerSec = 18.0f;
    [SerializeField] private float gnomonEscalationPerMirror = 6.0f;
    [SerializeField] private float receptorTriggerRadius = 3.25f;

    [Header("Visual Refs")]
    [SerializeField] private Renderer[] receptorOrbRenderers = Array.Empty<Renderer>();
    [SerializeField] private Light[] receptorLights = Array.Empty<Light>();
    [SerializeField] private LineRenderer portalConduitBeam;
    [SerializeField] private Light coreGlowLight;
    [SerializeField] private Material dimSealMaterial;
    [SerializeField] private Material litSolarGoldMaterial;

    public int AlignedCount => lockedMirrorSet.Count;
    public int RequiredCount => requiredMirrors != null && requiredMirrors.Length > 0 ? requiredMirrors.Length : 3;
    public bool IsCompleted { get; private set; }
    public BronzeSunMirror[] RequiredMirrors => requiredMirrors;
    public StageTransitionPortal TargetPortal => targetPortal;
    public SundialGnomonRotator SundialRotator => sundialRotator;
    public LineRenderer PortalConduitBeam => portalConduitBeam;

    public event Action<int, int> OnMirrorLocked;
    public event Action OnRitualCompleted;

    private readonly HashSet<BronzeSunMirror> lockedMirrorSet = new HashSet<BronzeSunMirror>();
    private readonly Dictionary<BronzeSunMirror, float> mirrorChargeMap = new Dictionary<BronzeSunMirror, float>();
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public bool IsMirrorLocked(BronzeSunMirror mirror)
    {
        return mirror != null && lockedMirrorSet.Contains(mirror);
    }

    public float GetMirrorChargeProgress(BronzeSunMirror mirror)
    {
        if (mirror == null) return 0f;
        if (lockedMirrorSet.Contains(mirror)) return 1f;
        return mirrorChargeMap.TryGetValue(mirror, out float sec)
            ? Mathf.Clamp01(sec / Mathf.Max(0.05f, chargePerMirrorSeconds))
            : 0f;
    }

    public void Configure(
        BronzeSunMirror[] mirrors,
        StageTransitionPortal bossPortal,
        SundialGnomonRotator gnomon,
        SolarFlareController flare,
        float chargeSec = 0.45f,
        float baseSpeedDeg = 18.0f,
        float speedStepDeg = 6.0f)
    {
        requiredMirrors = mirrors ?? Array.Empty<BronzeSunMirror>();
        targetPortal = bossPortal;
        sundialRotator = gnomon;
        solarFlare = flare;
        chargePerMirrorSeconds = Mathf.Max(0.05f, chargeSec);
        baseGnomonDegPerSec = Mathf.Max(4f, baseSpeedDeg);
        gnomonEscalationPerMirror = Mathf.Max(0f, speedStepDeg);
        EnsureTriggerCollider();
    }

    /// <summary>
    /// Editor-safe visual monument builder creating 3 gilded Solar Receptor Orbs (pointing at West, East, SE mirrors),
    /// flush inlaid sightline channels, central resonance light, and the Northward Boss Portal Conduit Beam.
    /// Zero non-trigger colliders are added so player movement and Gate 6 collider audits stay 100% clean.
    /// </summary>
    public void BuildForEditor(
        Material bronzeMat,
        Material dimSealMat,
        Material litCoreMat,
        Material conduitBeamMat,
        Vector3[] mirrorWorldPositions)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        dimSealMaterial = dimSealMat;
        litSolarGoldMaterial = litCoreMat;
        EnsureTriggerCollider();

        int slotCount = mirrorWorldPositions != null && mirrorWorldPositions.Length > 0 ? mirrorWorldPositions.Length : 3;
        receptorOrbRenderers = new Renderer[slotCount];
        receptorLights = new Light[slotCount];

        for (int i = 0; i < slotCount; i++)
        {
            Vector3 toMirror;
            if (mirrorWorldPositions != null && i < mirrorWorldPositions.Length)
            {
                toMirror = mirrorWorldPositions[i] - transform.position;
                toMirror.y = 0f;
                if (toMirror.sqrMagnitude < 0.01f) toMirror = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.right;
            }
            else
            {
                toMirror = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.right;
            }

            float distToMirror = toMirror.magnitude;
            Vector3 dir = toMirror.normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            // Sculpted gilded lotus pedestal & receptor orb seated cleanly outside the Obelisk corner buttresses (zero overlap!)
            Vector3 pedestalLocal = dir * 2.95f + Vector3.up * 0.62f;
            CreateVisualPrimitive(PrimitiveType.Cylinder, $"SolarReceptorPedestal_{i}", transform,
                pedestalLocal, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.62f, 0.62f, 0.62f), bronzeMat, isEditorBuild: true);

            Vector3 cradleLocal = dir * 2.95f + Vector3.up * 1.32f;
            CreateVisualPrimitive(PrimitiveType.Cylinder, $"SolarReceptorCradle_{i}", transform,
                cradleLocal, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.98f, 0.18f, 0.98f), bronzeMat, isEditorBuild: true);

            // Receptor Solar Seal Orb (dim ember -> blazing solar gold on mirror alignment!)
            Vector3 orbLocal = dir * 2.95f + Vector3.up * 1.88f;
            var orb = CreateVisualPrimitive(PrimitiveType.Sphere, $"SolarReceptorOrb_{i}", transform,
                orbLocal, Quaternion.identity, Vector3.one * 0.80f, dimSealMat, isEditorBuild: true);
            receptorOrbRenderers[i] = orb.GetComponent<Renderer>();

            // Warm local point light per receptor orb (disabled until aligned)
            var lightGo = new GameObject($"ReceptorLight_{i}");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = orbLocal + dir * 0.35f;
            var rl = lightGo.AddComponent<Light>();
            rl.type = LightType.Point;
            rl.color = new Color(1.0f, 0.78f, 0.26f);
            rl.range = 8.5f;
            rl.intensity = 4.2f;
            rl.shadows = LightShadows.None;
            rl.enabled = false;
            receptorLights[i] = rl;

            // Flush gilded sightline channel split across the two Zone 6 dais tiers so zero strip ever floats across the 0.18m rim step!
            if (distToMirror > 6.5f)
            {
                float innerEnd = Mathf.Min(distToMirror - 1.1f, 12.65f);
                float innerLen = innerEnd - 3.35f;
                if (innerLen > 0.5f)
                {
                    Vector3 innerLocal = dir * (3.35f + innerLen * 0.5f) + Vector3.up * 0.022f;
                    CreateVisualPrimitive(PrimitiveType.Cube, $"MirrorSightlineInner_{i}", transform,
                        innerLocal, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.44f, 0.028f, innerLen), bronzeMat, isEditorBuild: true);
                }

                float outerStart = 13.05f;
                float outerEnd = distToMirror - 0.85f;
                float outerLen = outerEnd - outerStart;
                if (outerLen > 0.5f)
                {
                    // Outer dais surface is exactly 0.18m below inner dial top (+0.40m vs +0.58m) -> seat flush at -0.158m!
                    Vector3 outerLocal = dir * (outerStart + outerLen * 0.5f) + Vector3.up * (-0.158f);
                    CreateVisualPrimitive(PrimitiveType.Cube, $"MirrorSightlineOuter_{i}", transform,
                        outerLocal, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.44f, 0.028f, outerLen), bronzeMat, isEditorBuild: true);
                }
            }
        }

        // Central Solar Core glow light (scales up with 1/3 -> 2/3 -> 3/3)
        var coreLightGo = new GameObject("SolarAltarCoreLight");
        coreLightGo.transform.SetParent(transform, false);
        coreLightGo.transform.localPosition = new Vector3(0f, 2.55f, 0f);
        coreGlowLight = coreLightGo.AddComponent<Light>();
        coreGlowLight.type = LightType.Point;
        coreGlowLight.color = new Color(1.0f, 0.74f, 0.24f);
        coreGlowLight.range = 18f;
        coreGlowLight.intensity = 1.6f;
        coreGlowLight.shadows = LightShadows.None;

        // Golden Conduit Beam shooting straight North from Obelisk Core into Portal_S2_ToLavaBossArena on 3/3
        var conduitGo = new GameObject("PortalConduitBeam");
        conduitGo.transform.SetParent(transform, false);
        portalConduitBeam = conduitGo.AddComponent<LineRenderer>();
        portalConduitBeam.positionCount = 2;
        portalConduitBeam.startWidth = 0.52f;
        portalConduitBeam.endWidth = 0.38f;
        portalConduitBeam.useWorldSpace = true;
        portalConduitBeam.shadowCastingMode = ShadowCastingMode.Off;
        portalConduitBeam.sharedMaterial = conduitBeamMat;
        portalConduitBeam.enabled = false;
    }

    private void Awake()
    {
        EnsureTriggerCollider();
        EnsureRuntimeVisualFallbacks();
        RefreshReceptorVisuals();
        if (portalConduitBeam != null) portalConduitBeam.enabled = IsCompleted;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedRuntimeAssets.Count; i++)
        {
            if (ownedRuntimeAssets[i] != null) Destroy(ownedRuntimeAssets[i]);
        }
        ownedRuntimeAssets.Clear();
    }

    private void Update()
    {
        if (IsCompleted && portalConduitBeam != null && portalConduitBeam.enabled)
        {
            float pulse = 0.44f + 0.10f * Mathf.Sin(Time.time * 7.5f);
            portalConduitBeam.startWidth = pulse + 0.08f;
            portalConduitBeam.endWidth = pulse;
        }
    }

    /// <summary>
    /// Called by BronzeSunMirror every frame its reflected sunbeam strikes this altar's receptor sphere.
    /// </summary>
    public void ReceiveMirrorBeam(BronzeSunMirror sourceMirror, float dt)
    {
        if (sourceMirror == null || dt <= 0f) return;
        if (lockedMirrorSet.Contains(sourceMirror)) return;

        int slotIdx = FindMirrorSlotIndex(sourceMirror);
        if (requiredMirrors != null && requiredMirrors.Length > 0 && slotIdx < 0)
        {
            // Ignore unrelated mirrors (e.g. Zone 4 mirrors if somehow redirected)
            return;
        }

        mirrorChargeMap.TryGetValue(sourceMirror, out float currentSec);
        currentSec += dt;
        mirrorChargeMap[sourceMirror] = currentSec;

        // Subtle warming feedback on the receptor orb while charging
        if (slotIdx >= 0 && receptorLights != null && slotIdx < receptorLights.Length && receptorLights[slotIdx] != null)
        {
            receptorLights[slotIdx].enabled = true;
            receptorLights[slotIdx].intensity = Mathf.Lerp(1.2f, 4.2f, GetMirrorChargeProgress(sourceMirror));
        }

        if (currentSec >= chargePerMirrorSeconds)
        {
            LockMirror(sourceMirror, slotIdx);
        }
    }

    private void LockMirror(BronzeSunMirror sourceMirror, int slotIdx)
    {
        if (!lockedMirrorSet.Add(sourceMirror)) return;

        Vector3 lockTargetPoint = GetReceptorWorldPoint(slotIdx, sourceMirror.transform.position);
        sourceMirror.LockInRitual(this, lockTargetPoint);

        int aligned = AlignedCount;
        int total = RequiredCount;

        RefreshReceptorVisuals();

        // Escalate rotating Sundial Gnomon speed with each aligned mirror (18 -> 24 -> 30 deg/s)
        if (sundialRotator != null)
        {
            float escalatedSpeed = baseGnomonDegPerSec + aligned * gnomonEscalationPerMirror;
            sundialRotator.SetRotationSpeed(escalatedSpeed);
        }

        // At 2/3 mirrors (climax pressure!), trigger an incoming Solar Flare surge if currently Calm
        if (aligned == total - 1 && total >= 2 && solarFlare != null && solarFlare.isActiveAndEnabled)
        {
            solarFlare.TriggerEscalationSurge(2.5f);
        }

        OnMirrorLocked?.Invoke(aligned, total);

        if (aligned >= total)
        {
            CompleteRitual();
        }
        else
        {
            UIAudioHooks.Play(UISound.RebindComplete);
            string title = string.Format(LocalizationService.Get("solarRitualProgressTitle"), aligned, total);
            string subKey = aligned == total - 1 ? "solarRitualSubFlare" : "solarRitualSubSpeed";
            ZoneTitleBannerUI.ShowToast(title, LocalizationService.Get(subKey));
        }
    }

    private void CompleteRitual()
    {
        if (IsCompleted) return;
        IsCompleted = true;

        // Ignite blazing golden Conduit Beam straight from Obelisk Core into Summit Boss Portal
        if (portalConduitBeam != null)
        {
            Vector3 startPos = transform.position + Vector3.up * 2.55f;
            Vector3 endPos = targetPortal != null
                ? (targetPortal.transform.position + Vector3.up * 2.55f)
                : (startPos + Vector3.forward * 26f);
            portalConduitBeam.positionCount = 2;
            portalConduitBeam.SetPosition(0, startPos);
            portalConduitBeam.SetPosition(1, endPos);
            portalConduitBeam.enabled = true;
        }

        if (coreGlowLight != null)
        {
            coreGlowLight.intensity = 9.0f;
            coreGlowLight.range = 28f;
        }

        if (targetPortal != null)
        {
            targetPortal.Unlock();
        }

        UIAudioHooks.Play(UISound.Confirm);
        ZoneTitleBannerUI.ShowToast(
            LocalizationService.Get("solarRitualCompleteTitle"),
            LocalizationService.Get("solarRitualCompleteSub"));

        OnRitualCompleted?.Invoke();
    }

    private Vector3 GetReceptorWorldPoint(int slotIdx, Vector3 fallbackMirrorPos)
    {
        if (slotIdx >= 0 && receptorOrbRenderers != null && slotIdx < receptorOrbRenderers.Length && receptorOrbRenderers[slotIdx] != null)
        {
            return receptorOrbRenderers[slotIdx].transform.position;
        }
        Vector3 dir = fallbackMirrorPos - transform.position;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.right;
        return transform.position + dir * 2.55f + Vector3.up * 1.72f;
    }

    private int FindMirrorSlotIndex(BronzeSunMirror mirror)
    {
        if (requiredMirrors == null) return -1;
        for (int i = 0; i < requiredMirrors.Length; i++)
        {
            if (requiredMirrors[i] == mirror) return i;
        }
        return -1;
    }

    private void RefreshReceptorVisuals()
    {
        if (receptorOrbRenderers != null)
        {
            for (int i = 0; i < receptorOrbRenderers.Length; i++)
            {
                bool lit = i < requiredMirrors.Length
                    ? lockedMirrorSet.Contains(requiredMirrors[i])
                    : (i < lockedMirrorSet.Count);
                if (receptorOrbRenderers[i] != null)
                {
                    Material mat = lit ? litSolarGoldMaterial : dimSealMaterial;
                    if (mat != null) receptorOrbRenderers[i].sharedMaterial = mat;
                }
                if (receptorLights != null && i < receptorLights.Length && receptorLights[i] != null)
                {
                    receptorLights[i].enabled = lit;
                    if (lit) receptorLights[i].intensity = 4.6f;
                }
            }
        }

        if (coreGlowLight != null && !IsCompleted)
        {
            coreGlowLight.intensity = 1.6f + AlignedCount * 1.8f;
        }
    }

    private void EnsureTriggerCollider()
    {
        var sc = GetComponent<SphereCollider>();
        if (sc == null) sc = gameObject.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.center = new Vector3(0f, 1.45f, 0f);
        sc.radius = Mathf.Max(1.5f, receptorTriggerRadius);
    }

    private void EnsureRuntimeVisualFallbacks()
    {
        if (litSolarGoldMaterial == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            litSolarGoldMaterial = new Material(lit) { color = new Color(1.0f, 0.86f, 0.36f, 1f) };
            if (litSolarGoldMaterial.HasProperty("_EmissionColor"))
            {
                litSolarGoldMaterial.EnableKeyword("_EMISSION");
                litSolarGoldMaterial.SetColor("_EmissionColor", new Color(1.0f, 0.65f, 0.16f) * 2.5f);
            }
            ownedRuntimeAssets.Add(litSolarGoldMaterial);
        }

        if (portalConduitBeam == null)
        {
            var go = new GameObject("PortalConduitBeam");
            go.transform.SetParent(transform, false);
            portalConduitBeam = go.AddComponent<LineRenderer>();
            portalConduitBeam.positionCount = 2;
            portalConduitBeam.startWidth = 0.52f;
            portalConduitBeam.endWidth = 0.38f;
            portalConduitBeam.useWorldSpace = true;
            portalConduitBeam.shadowCastingMode = ShadowCastingMode.Off;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var beamMat = new Material(unlit) { color = new Color(1.0f, 0.84f, 0.32f, 0.96f) };
            ownedRuntimeAssets.Add(beamMat);
            portalConduitBeam.sharedMaterial = beamMat;
            portalConduitBeam.enabled = false;
        }
    }

    private static GameObject CreateVisualPrimitive(
        PrimitiveType type,
        string name,
        Transform parent,
        Vector3 localPos,
        Quaternion localRot,
        Vector3 localScale,
        Material mat,
        bool isEditorBuild)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (isEditorBuild) DestroyImmediate(col);
            else Destroy(col);
        }
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return go;
    }
}
