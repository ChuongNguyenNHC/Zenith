using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zero-GC runtime proximity optimizer for large open stages (e.g., Stage1_MountainForest).
/// Eliminates frame-rate lag from 130+ simultaneous realtime point lights and 50+ ambient
/// particle systems by keeping only the closest nearby lights and particles active.
/// Strictly ignores Directional lights, Player/Enemy/Boss/Sunburn VFX, and Portal VFX.
/// </summary>
public sealed class StagePerformanceOptimizer : MonoBehaviour
{
    [Header("Light Culling")]
    [SerializeField] private int maxActivePointLights = 6;
    [SerializeField] private float lightCullDistance = 28f;
    [SerializeField] private float lightFadeStartDistance = 20f;

    [Header("Particle Culling")]
    [SerializeField] private float particleCullDistance = 38f;
    [SerializeField] private float particleResumeDistance = 34f;

    [Header("Camera & Tick")]
    [SerializeField] private float cameraFarClipPlane = 195f;
    [SerializeField] private float updateInterval = 0.15f;

    [Header("Enemy & Foliage Culling")]
    [SerializeField] private float enemyAnimatorCullDistance = 62f;
    [SerializeField] private float enemyAnimatorResumeDistance = 55f;
    [SerializeField] private float smallFoliageCullDistance = 68f;
    [SerializeField] private float smallFoliageResumeDistance = 62f;

    public int TotalManagedLights => managedLights.Count;
    public int ActiveManagedLights { get; private set; }
    public int TotalManagedParticles => managedParticles.Count;
    public int ActiveManagedParticles { get; private set; }
    public int TotalManagedEnemies => managedEnemies.Count;
    public int ActiveManagedEnemies { get; private set; }
    public int TotalManagedFoliage => managedFoliage.Count;
    public int ActiveManagedFoliage { get; private set; }
    public int MaxActivePointLights => maxActivePointLights;

    private struct ManagedLight
    {
        public Light Light;
        public Vector3 Position;
        public float BaseIntensity;
    }

    private struct ManagedParticle
    {
        public ParticleSystem System;
        public Renderer Renderer;
        public Vector3 Position;
        public bool WasActive;
    }

    private struct ManagedEnemy
    {
        public DesertEnemyController Enemy;
        public Animator Animator;
        public bool WasActive;
    }

    private struct ManagedFoliage
    {
        public Renderer Renderer;
        public Vector3 Position;
        public bool WasActive;
    }

    private readonly List<ManagedLight> managedLights = new List<ManagedLight>(160);
    private readonly List<ManagedParticle> managedParticles = new List<ManagedParticle>(64);
    private readonly List<ManagedEnemy> managedEnemies = new List<ManagedEnemy>(32);
    private readonly List<ManagedFoliage> managedFoliage = new List<ManagedFoliage>(512);
    private int[] topIndices;
    private float[] topDistsSq;
    private Transform focusTarget;
    private Camera cachedCamera;
    private float nextTickTime;
    private bool performedLateCollect;

    private void Awake()
    {
        int cap = Mathf.Max(1, maxActivePointLights);
        topIndices = new int[cap];
        topDistsSq = new float[cap];
    }

    private void Start()
    {
        CollectSceneObjects();
        performedLateCollect = true;
        ResolveFocus();
        ApplyCameraOptimization();
        EvaluateProximityNow();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextTickTime) return;
        nextTickTime = Time.unscaledTime + Mathf.Max(0.05f, updateInterval);
        EvaluateProximityNow();
    }

    public void EvaluateProximityNow()
    {
        if (!performedLateCollect && Time.frameCount > 1)
        {
            performedLateCollect = true;
            CollectSceneObjects();
        }
        if (focusTarget == null) ResolveFocus();
        if (focusTarget == null) return;

        Vector3 focusPos = focusTarget.position;
        UpdateManagedLights(focusPos);
        UpdateManagedParticles(focusPos);
        UpdateManagedEnemies(focusPos);
        UpdateManagedFoliage(focusPos);
    }

    private readonly HashSet<Light> trackedLights = new HashSet<Light>();
    private readonly HashSet<ParticleSystem> trackedParticles = new HashSet<ParticleSystem>();
    private readonly HashSet<DesertEnemyController> trackedEnemies = new HashSet<DesertEnemyController>();
    private readonly HashSet<Renderer> trackedFoliage = new HashSet<Renderer>();

    private void CollectSceneObjects()
    {
        var allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allLights.Length; i++)
        {
            Light l = allLights[i];
            if (l == null || l.type == LightType.Directional) continue;
            if (IsDynamicCharacterOrProtected(l.transform)) continue;
            if (!trackedLights.Add(l)) continue;

            managedLights.Add(new ManagedLight
            {
                Light = l,
                Position = l.transform.position,
                BaseIntensity = l.intensity
            });
            // Disable shadow casting on decorative point lights for crisp URP performance
            if (l.shadows != LightShadows.None) l.shadows = LightShadows.None;
        }

        var allPs = FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allPs.Length; i++)
        {
            ParticleSystem ps = allPs[i];
            if (ps == null) continue;
            if (IsDynamicCharacterOrProtected(ps.transform)) continue;
            if (!trackedParticles.Add(ps)) continue;

            managedParticles.Add(new ManagedParticle
            {
                System = ps,
                Renderer = ps.GetComponent<Renderer>(),
                Position = ps.transform.position,
                WasActive = true
            });
        }

        var allEnemies = FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allEnemies.Length; i++)
        {
            DesertEnemyController enemy = allEnemies[i];
            if (enemy == null || !trackedEnemies.Add(enemy)) continue;

            var anim = enemy.GetComponentInChildren<Animator>(true);
            if (anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var smrs = enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int s = 0; s < smrs.Length; s++)
            {
                if (smrs[s] != null) smrs[s].updateWhenOffscreen = false;
            }

            managedEnemies.Add(new ManagedEnemy
            {
                Enemy = enemy,
                Animator = anim,
                WasActive = true
            });
        }

        var allRenderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            MeshRenderer mr = allRenderers[i];
            if (mr == null || !mr.enabled || !trackedFoliage.Add(mr)) continue;
            if (mr.gameObject.layer == SunShadeMeshCaster.ShadeLayer) continue;
            if (IsDynamicCharacterOrProtected(mr.transform)) continue;
            if (mr.GetComponentInParent<SunShadeCanopy>() != null ||
                mr.GetComponentInParent<LootChest>() != null ||
                mr.GetComponentInParent<WaterJarInteractable>() != null ||
                mr.GetComponentInParent<MasterNpcInteractable>() != null)
            {
                continue;
            }

            string n = mr.gameObject.name;
            bool isSmallFoliageName =
                n.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Fern", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Flower", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Weed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Shrub", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pebble", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isSmallFoliageName) continue;
            Vector3 size = mr.bounds.size;
            if (size.x > 3.2f || size.y > 2.6f || size.z > 3.2f) continue;

            // Tiny ground foliage doesn't need expensive shadow-caster pass
            if (mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            managedFoliage.Add(new ManagedFoliage
            {
                Renderer = mr,
                Position = mr.bounds.center,
                WasActive = true
            });
        }
    }

    private static bool IsDynamicCharacterOrProtected(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            if (cur.GetComponent<PlayerController>() != null ||
                cur.GetComponent<PlayerSunburnController>() != null ||
                cur.GetComponent<DesertEnemyController>() != null ||
                cur.GetComponent<LavaBossController>() != null ||
                cur.GetComponent<BonfireWaystoneInteractable>() != null)
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private void ResolveFocus()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            focusTarget = player.transform;
        }
        else if (cachedCamera != null)
        {
            focusTarget = cachedCamera.transform;
        }
    }

    private void ApplyCameraOptimization()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;
        if (cachedCamera != null && cameraFarClipPlane >= 120f)
        {
            cachedCamera.farClipPlane = Mathf.Min(cachedCamera.farClipPlane, cameraFarClipPlane);
            cachedCamera.layerCullSpherical = true;
            cachedCamera.useOcclusionCulling = false;
        }
    }

    private void UpdateManagedLights(Vector3 focusPos)
    {
        int cap = topIndices.Length;
        for (int k = 0; k < cap; k++)
        {
            topIndices[k] = -1;
            topDistsSq[k] = float.MaxValue;
        }

        float maxDistSq = lightCullDistance * lightCullDistance;

        // Track up to N closest point lights without allocating
        for (int i = 0; i < managedLights.Count; i++)
        {
            var entry = managedLights[i];
            if (entry.Light == null) continue;

            Vector3 diff = entry.Position - focusPos;
            float dSq = diff.sqrMagnitude;
            if (dSq > maxDistSq) continue;

            // Find currently farthest slot in top array
            int worstSlot = 0;
            float worstDist = topDistsSq[0];
            for (int k = 1; k < cap; k++)
            {
                if (topDistsSq[k] > worstDist)
                {
                    worstDist = topDistsSq[k];
                    worstSlot = k;
                }
            }

            if (dSq < worstDist)
            {
                topDistsSq[worstSlot] = dSq;
                topIndices[worstSlot] = i;
            }
        }

        int activeCount = 0;
        float fadeSpan = Mathf.Max(1f, lightCullDistance - lightFadeStartDistance);
        for (int i = 0; i < managedLights.Count; i++)
        {
            var entry = managedLights[i];
            if (entry.Light == null) continue;

            bool keep = false;
            float dSq = 0f;
            for (int k = 0; k < cap; k++)
            {
                if (topIndices[k] == i)
                {
                    keep = true;
                    dSq = topDistsSq[k];
                    break;
                }
            }

            if (keep)
            {
                float d = Mathf.Sqrt(dSq);
                float t = Mathf.Clamp01((lightCullDistance - d) / fadeSpan);
                entry.Light.intensity = entry.BaseIntensity * t;
                if (!entry.Light.enabled) entry.Light.enabled = true;
                activeCount++;
            }
            else if (entry.Light.enabled)
            {
                entry.Light.enabled = false;
            }
        }

        ActiveManagedLights = activeCount;
    }

    private void UpdateManagedParticles(Vector3 focusPos)
    {
        float cullSq = particleCullDistance * particleCullDistance;
        float resumeSq = particleResumeDistance * particleResumeDistance;
        int activeCount = 0;

        for (int i = 0; i < managedParticles.Count; i++)
        {
            var entry = managedParticles[i];
            if (entry.System == null) continue;

            float dSq = (entry.Position - focusPos).sqrMagnitude;
            bool shouldBeActive = entry.WasActive ? (dSq <= cullSq) : (dSq <= resumeSq);

            if (shouldBeActive)
            {
                if (!entry.WasActive)
                {
                    if (entry.Renderer != null) entry.Renderer.enabled = true;
                    entry.System.Play(true);
                    entry.WasActive = true;
                    managedParticles[i] = entry;
                }
                activeCount++;
            }
            else if (entry.WasActive)
            {
                entry.System.Pause(true);
                if (entry.Renderer != null) entry.Renderer.enabled = false;
                entry.WasActive = false;
                managedParticles[i] = entry;
            }
        }

        ActiveManagedParticles = activeCount;
    }

    private void UpdateManagedEnemies(Vector3 focusPos)
    {
        float cullSq = enemyAnimatorCullDistance * enemyAnimatorCullDistance;
        float resumeSq = enemyAnimatorResumeDistance * enemyAnimatorResumeDistance;
        int activeCount = 0;

        for (int i = 0; i < managedEnemies.Count; i++)
        {
            var entry = managedEnemies[i];
            if (entry.Enemy == null || entry.Animator == null) continue;
            if (entry.Enemy.IsDead)
            {
                if (!entry.Animator.enabled) entry.Animator.enabled = true;
                continue;
            }

            float dSq = (entry.Enemy.transform.position - focusPos).sqrMagnitude;
            bool shouldBeActive = entry.WasActive ? (dSq <= cullSq) : (dSq <= resumeSq);
            if (shouldBeActive)
            {
                if (!entry.Animator.enabled) entry.Animator.enabled = true;
                entry.WasActive = true;
                activeCount++;
            }
            else
            {
                if (entry.Animator.enabled) entry.Animator.enabled = false;
                entry.WasActive = false;
            }
            managedEnemies[i] = entry;
        }

        ActiveManagedEnemies = activeCount;
    }

    private void UpdateManagedFoliage(Vector3 focusPos)
    {
        float cullSq = smallFoliageCullDistance * smallFoliageCullDistance;
        float resumeSq = smallFoliageResumeDistance * smallFoliageResumeDistance;
        int activeCount = 0;

        for (int i = 0; i < managedFoliage.Count; i++)
        {
            var entry = managedFoliage[i];
            if (entry.Renderer == null) continue;

            float dSq = (entry.Position - focusPos).sqrMagnitude;
            bool shouldBeActive = entry.WasActive ? (dSq <= cullSq) : (dSq <= resumeSq);
            if (shouldBeActive)
            {
                if (!entry.Renderer.enabled) entry.Renderer.enabled = true;
                entry.WasActive = true;
                activeCount++;
            }
            else
            {
                if (entry.Renderer.enabled) entry.Renderer.enabled = false;
                entry.WasActive = false;
            }
            managedFoliage[i] = entry;
        }

        ActiveManagedFoliage = activeCount;
    }
}
