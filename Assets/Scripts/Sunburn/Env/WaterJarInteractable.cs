using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Breakable ancient glazed clay water jar / urn (Lu Nuoc Co) implementing IDamageable.
/// Shatters on melee punches/kicks, martial art skills, or ThrowingKunaiProjectile [4],
/// bursting with ceramic shards & water spray and spawning a CooledPuddle that immediately
/// cools Sunburn (-50 heat + 4.0s Cooled buff). Works cleanly on both procedural jars and
/// existing 3D environmental jar/urn props in Stage 1.
/// </summary>
public sealed class WaterJarInteractable : MonoBehaviour, IDamageable
{
    [Header("Puddle & Respawn")]
    [SerializeField] private float puddleRadius = 2.8f;
    [SerializeField] private float puddleDuration = 8.0f;
    [SerializeField] private float respawnDelay = 25.0f;

    public bool IsBroken { get; private set; }
    public CooledPuddle LastSpawnedPuddle { get; private set; }

    public event Action<WaterJarInteractable, CooledPuddle> OnShattered;

    private GameObject visualRoot;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;
    private float respawnTimer;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void BuildForEditor(Material clayMat, Material glazeBandMat, GameObject jarModelPrefab = null)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        if (jarModelPrefab != null)
        {
            visualRoot = new GameObject("WaterJarVisual");
            visualRoot.transform.SetParent(transform, false);
            var inst = Instantiate(jarModelPrefab, visualRoot.transform);
            inst.name = "CeramicJarModel";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            // Normalize authentic Chinese ceramic water jar to ~0.95m waist height using local mesh bounds (EditMode-safe!)
            var filters = inst.GetComponentsInChildren<MeshFilter>(true);
            bool hasB = false;
            Bounds localB = default;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = inst.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3 c = toRoot.MultiplyPoint3x4(mb.center);
                Vector3 e = mb.extents;
                Vector3 sx = toRoot.MultiplyVector(new Vector3(e.x, 0, 0));
                Vector3 sy = toRoot.MultiplyVector(new Vector3(0, e.y, 0));
                Vector3 sz = toRoot.MultiplyVector(new Vector3(0, 0, e.z));
                Vector3 ext = new Vector3(
                    Mathf.Abs(sx.x) + Mathf.Abs(sy.x) + Mathf.Abs(sz.x),
                    Mathf.Abs(sx.y) + Mathf.Abs(sy.y) + Mathf.Abs(sz.y),
                    Mathf.Abs(sx.z) + Mathf.Abs(sy.z) + Mathf.Abs(sz.z));
                var tb = new Bounds(c, ext * 2f);
                if (!hasB) { localB = tb; hasB = true; }
                else localB.Encapsulate(tb);
            }
            if (hasB)
            {
                float h = Mathf.Max(0.05f, localB.size.y);
                float scale = Mathf.Clamp(0.95f / h, 0.08f, 6.0f);
                inst.transform.localScale = Vector3.one * scale;
                inst.transform.localPosition = new Vector3(0f, -localB.min.y * scale, 0f);
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);

            var hitCol = GetComponent<CapsuleCollider>();
            if (hitCol == null) hitCol = gameObject.AddComponent<CapsuleCollider>();
            hitCol.center = new Vector3(0f, 0.50f, 0f);
            hitCol.radius = 0.48f;
            hitCol.height = 1.05f;
            hitCol.isTrigger = false;
            cachedRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            cachedColliders = new Collider[] { hitCol };
            return;
        }
        BuildGeometryInternal(clayMat, glazeBandMat, isEditorBuild: true);
    }

    private void Awake()
    {
        // Guard 1: Duplicate nested WaterJarInteractable on a visual child mesh whose parent
        // already owns both WaterJarInteractable and a Collider (e.g. D05_Wooden_Bucket_Model
        // with localScale=100 under Courtyard_WellBucket/Teahouse_Bucket/Temple_Bucket).
        if (IsDuplicateVisualChildJar())
        {
            enabled = false;
            return;
        }
        // Guard 2: Container folder accidentally tagged with WaterJarInteractable
        // (e.g. 03_CoolingWaterJars holding multiple WaterJarInteractable children).
        if (IsContainerFolder())
        {
            enabled = false;
            return;
        }
        EnsureGeometry();
    }

    private bool IsDuplicateVisualChildJar()
    {
        if (transform.parent == null) return false;
        return transform.parent.GetComponent<WaterJarInteractable>() != null
            && transform.parent.GetComponent<Collider>() != null;
    }

    private bool IsContainerFolder()
    {
        if (GetComponent<Renderer>() != null || GetComponent<Collider>() != null) return false;
        int childJars = 0;
        for (int i = 0; i < transform.childCount; i++)
        {
            if (transform.GetChild(i).GetComponent<WaterJarInteractable>() != null)
            {
                childJars++;
                if (childJars >= 2) return true;
            }
        }
        return false;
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
        if (!IsBroken || respawnDelay <= 0f) return;
        respawnTimer -= Time.deltaTime;
        if (respawnTimer <= 0f)
        {
            RestoreJar();
        }
    }

    public void TakeHit(Vector3 hitDirection, float knockbackForce)
    {
        if (!enabled || IsBroken) return;
        Shatter(hitDirection);
    }

    public CooledPuddle Shatter() => Shatter(Vector3.up);

    public CooledPuddle Shatter(Vector3 hitDirection)
    {
        if (IsBroken) return LastSpawnedPuddle;
        IsBroken = true;
        respawnTimer = respawnDelay;

        SetJarVisibleAndSolid(false);

        Vector3 puddlePos = transform.position;
        if (Physics.Raycast(transform.position + Vector3.up * 0.75f, Vector3.down, out RaycastHit groundHit, 4.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            puddlePos = groundHit.point;
        }

        LastSpawnedPuddle = CooledPuddle.Spawn(puddlePos, puddleRadius, puddleDuration);
        // Immediately splash & cool player on the shatter frame if standing within melee splash reach!
        LastSpawnedPuddle?.CheckPlayerContact();
        ApplyImmediateMeleeSplashCooling(puddlePos);

        WaterSlashVfxFactory.SpawnJarWaterSlashBurst(transform.position + Vector3.up * 0.42f, hitDirection);
        PlayPhysicalShatterAudio();

        OnShattered?.Invoke(this, LastSpawnedPuddle);
        return LastSpawnedPuddle;
    }

    public void RestoreJar()
    {
        IsBroken = false;
        SetJarVisibleAndSolid(true);
    }

    private void SetJarVisibleAndSolid(bool active)
    {
        if (visualRoot != null)
        {
            visualRoot.SetActive(active);
        }
        else if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = active;
            }
        }

        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null) cachedColliders[i].enabled = active;
            }
        }
    }

    private void ApplyImmediateMeleeSplashCooling(Vector3 puddlePos)
    {
        float splashRadius = puddleRadius + 0.85f;
        var controllers = FindObjectsByType<PlayerSunburnController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            var sb = controllers[i];
            if (sb == null || !sb.IsActive || sb.IsCooled) continue;
            Vector3 d = sb.transform.position - puddlePos;
            if ((d.x * d.x + d.z * d.z) <= splashRadius * splashRadius && Mathf.Abs(d.y) <= 3.0f)
            {
                sb.ApplyCooling(50.0f, 4.0f);
            }
        }
    }

    private void PlayPhysicalShatterAudio()
    {
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            var sunburnAudio = player.GetComponent<ZenithSunburnAudioDriver>();
            if (sunburnAudio != null)
            {
                sunburnAudio.PlayWaterJarShatter();
                return;
            }
            var combatAudio = player.GetComponent<CombatAudioController>();
            if (combatAudio != null)
            {
                combatAudio.PlayPropShatter();
                return;
            }
        }
        UIAudioHooks.Play(UISound.Click);
    }

    private static void SpawnShatterSplashVfx(Vector3 origin, Vector3 hitDir)
    {
        var fxRoot = new GameObject("WaterJarShatterVFX");
        fxRoot.transform.position = origin;

        Shader particleShader = Shader.Find("Zenith/URP/SoftParticle")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Unlit");
        Texture2D mistTex = Resources.Load<Texture2D>("SunburnVFX/T_VFX_CoolMistSwirl");

        // 1. Crisp radial turquoise/white water splash spray (feathered organic droplets, zero square quads!)
        var splashPs = fxRoot.AddComponent<ParticleSystem>();
        splashPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = splashPs.main;
        main.loop = false;
        main.duration = 0.55f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.40f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.25f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.96f, 0.98f, 0.88f),
            new Color(0.24f, 0.78f, 0.86f, 0.80f));
        main.maxParticles = 36;

        var em = splashPs.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });

        var shape = splashPs.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.32f;

        var colLife = splashPs.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.78f, 0.99f, 1.0f), 0f), new GradientColorKey(new Color(0.26f, 0.76f, 0.82f), 1f) },
            new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var splashRend = fxRoot.GetComponent<ParticleSystemRenderer>();
        var splashMat = new Material(particleShader);
        if (mistTex != null && splashMat.HasProperty("_BaseMap")) splashMat.SetTexture("_BaseMap", mistTex);
        if (splashMat.HasProperty("_BaseColor")) splashMat.SetColor("_BaseColor", Color.white);
        else if (splashMat.HasProperty("_Color")) splashMat.SetColor("_Color", Color.white);
        if (splashMat.HasProperty("_SrcBlend")) splashMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (splashMat.HasProperty("_DstBlend")) splashMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        splashRend.sharedMaterial = splashMat;
        splashRend.shadowCastingMode = ShadowCastingMode.Off;
        splashPs.Play();

        // 2. Terracotta ceramic shards flying outward
        var shardGo = new GameObject("ClayShards");
        shardGo.transform.SetParent(fxRoot.transform, false);
        var shardPs = shardGo.AddComponent<ParticleSystem>();
        shardPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sm = shardPs.main;
        sm.loop = false;
        sm.duration = 0.65f;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.62f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        sm.gravityModifier = 1.9f;
        sm.startColor = new Color(0.58f, 0.32f, 0.18f, 1f);
        sm.maxParticles = 16;

        var sem = shardPs.emission;
        sem.rateOverTime = 0f;
        sem.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        var sShape = shardPs.shape;
        sShape.shapeType = ParticleSystemShapeType.Sphere;
        sShape.radius = 0.28f;

        var shardRend = shardGo.GetComponent<ParticleSystemRenderer>();
        var shardMat = new Material(particleShader);
        if (shardMat.HasProperty("_BaseColor")) shardMat.SetColor("_BaseColor", Color.white);
        else if (shardMat.HasProperty("_Color")) shardMat.SetColor("_Color", Color.white);
        if (shardMat.HasProperty("_EdgeFeather")) shardMat.SetFloat("_EdgeFeather", 0.35f);
        if (shardMat.HasProperty("_SrcBlend")) shardMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (shardMat.HasProperty("_DstBlend")) shardMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        shardRend.sharedMaterial = shardMat;
        shardRend.shadowCastingMode = ShadowCastingMode.Off;
        shardPs.Play();

        var cleaner = fxRoot.AddComponent<VfxMaterialCleanup>();
        cleaner.Track(splashMat);
        cleaner.Track(shardMat);
        Destroy(fxRoot, 1.35f);
    }

    private sealed class VfxMaterialCleanup : MonoBehaviour
    {
        private readonly List<Material> mats = new List<Material>(2);
        public void Track(Material m) { if (m != null) mats.Add(m); }
        private void OnDestroy()
        {
            for (int i = 0; i < mats.Count; i++) if (mats[i] != null) Destroy(mats[i]);
        }
    }

    private void EnsureGeometry()
    {
        // Preserve existing 3D mesh props (e.g., Stage 1 D04_Water_Jar / WineUrn) cleanly!
        var existingRends = GetComponentsInChildren<Renderer>(true);
        if (existingRends != null && existingRends.Length > 0)
        {
            Transform namedVisual = transform.Find("WaterJarVisual");
            if (namedVisual != null)
            {
                visualRoot = namedVisual.gameObject;
                // If user moved the child WaterJarVisual in Scene view instead of the parent root,
                // pull the root (and its collider/puddle spawn point) onto the visual automatically.
                if (namedVisual.localPosition.sqrMagnitude > 0.01f)
                {
                    Vector3 worldVisPos = namedVisual.position;
                    transform.position = worldVisPos;
                    namedVisual.localPosition = Vector3.zero;
                }
            }
            cachedRenderers = existingRends;

            EnsureColliderExists();
            FitCapsuleColliderToVisuals(existingRends);
            cachedColliders = GetComponentsInChildren<Collider>(true);
            return;
        }

        EnsureColliderExists();

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material clayMat = new Material(lit) { color = new Color(0.56f, 0.30f, 0.18f, 1f) };
        Material glazeBandMat = new Material(lit) { color = new Color(0.24f, 0.74f, 0.74f, 1f) };
        if (glazeBandMat.HasProperty("_EmissionColor"))
        {
            glazeBandMat.EnableKeyword("_EMISSION");
            glazeBandMat.SetColor("_EmissionColor", new Color(0.14f, 0.52f, 0.56f) * 0.7f);
        }
        ownedRuntimeAssets.Add(clayMat);
        ownedRuntimeAssets.Add(glazeBandMat);
        BuildGeometryInternal(clayMat, glazeBandMat, isEditorBuild: false);
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedColliders = GetComponentsInChildren<Collider>(true);
    }

    private void EnsureColliderExists()
    {
        if (GetComponentInChildren<Collider>(true) != null) return;
        if (IsDuplicateVisualChildJar() || IsContainerFolder()) return;

        // Normalize fallback CapsuleCollider dimensions by lossyScale so 100x FBX meshes
        // never spawn gigantic invisible walls.
        Vector3 s = transform.lossyScale;
        float maxScale = Mathf.Max(0.01f, Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        float inv = 1f / maxScale;

        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.radius = 0.45f * inv;
        cap.height = 1.15f * inv;
        cap.center = new Vector3(0f, 0.58f * inv, 0f);
    }

    private void FitCapsuleColliderToVisuals(Renderer[] rends)
    {
        var cap = GetComponent<CapsuleCollider>();
        if (cap == null || rends == null || rends.Length == 0) return;

        bool hasB = false;
        Bounds wb = default;
        for (int i = 0; i < rends.Length; i++)
        {
            var r = rends[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            if (!hasB) { wb = r.bounds; hasB = true; }
            else wb.Encapsulate(r.bounds);
        }
        if (!hasB || wb.size.sqrMagnitude < 0.0001f) return;

        Vector3 localCenter = transform.InverseTransformPoint(wb.center);
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Max(0.01f, Mathf.Abs(s.x));
        float sy = Mathf.Max(0.01f, Mathf.Abs(s.y));
        float sz = Mathf.Max(0.01f, Mathf.Abs(s.z));
        float horizScale = Mathf.Max(sx, sz);

        cap.center = localCenter;
        cap.radius = Mathf.Clamp(Mathf.Max(wb.extents.x, wb.extents.z) / horizScale, 0.15f / horizScale, 1.5f / horizScale);
        cap.height = Mathf.Clamp(wb.size.y / sy, cap.radius * 2f, 2.5f / sy);
    }

    private void BuildGeometryInternal(Material clayMat, Material glazeBandMat, bool isEditorBuild)
    {
        EnsureColliderExists();

        visualRoot = new GameObject("WaterJarVisual");
        visualRoot.transform.SetParent(transform, false);

        // Amphora silhouette: wide belly + tapered neck + jade aqua water-seal ring for clear 20m read
        var belly = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        belly.name = "JarBelly";
        belly.transform.SetParent(visualRoot.transform, false);
        belly.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        belly.transform.localScale = new Vector3(0.82f, 0.88f, 0.82f);
        if (isEditorBuild) DestroyImmediate(belly.GetComponent<Collider>()); else Destroy(belly.GetComponent<Collider>());
        belly.GetComponent<Renderer>().sharedMaterial = clayMat;
        belly.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;

        var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        band.name = "JadeWaterBand";
        band.transform.SetParent(visualRoot.transform, false);
        band.transform.localPosition = new Vector3(0f, 0.54f, 0f);
        band.transform.localScale = new Vector3(0.84f, 0.09f, 0.84f);
        if (isEditorBuild) DestroyImmediate(band.GetComponent<Collider>()); else Destroy(band.GetComponent<Collider>());
        band.GetComponent<Renderer>().sharedMaterial = glazeBandMat;

        var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        neck.name = "JarNeck";
        neck.transform.SetParent(visualRoot.transform, false);
        neck.transform.localPosition = new Vector3(0f, 0.94f, 0f);
        neck.transform.localScale = new Vector3(0.42f, 0.18f, 0.42f);
        if (isEditorBuild) DestroyImmediate(neck.GetComponent<Collider>()); else Destroy(neck.GetComponent<Collider>());
        neck.GetComponent<Renderer>().sharedMaterial = clayMat;
    }
}
