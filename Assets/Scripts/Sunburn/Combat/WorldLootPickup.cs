using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum WorldLootKind
{
    GoldPouch = 0,
    StoneTier1 = 1,
    StoneTier2 = 2,
    StoneTier3 = 3,
    HerbalPoultice = 4,
    FocusTea = 5,
    IronSkinTonic = 6,
    ThrowingKunai = 7
}

/// <summary>
/// Diegetic 3D physical Ink & Ember loot pickup (dropped by slain enemies or placed as supply caches).
/// Gently bobs with a warm ground halo, magnetically pulls toward the Player within range,
/// and grants resources/consumables directly into PlayerInventoryService with zero debug text.
/// </summary>
public sealed class WorldLootPickup : MonoBehaviour
{
    [SerializeField] private WorldLootKind kind = WorldLootKind.GoldPouch;
    [SerializeField] private int amount = 100;
    [SerializeField] private float magnetRadius = 2.65f;
    [SerializeField] private float collectRadius = 0.95f;
    [SerializeField] private float magnetSpeed = 11.5f;

    public WorldLootKind Kind => kind;
    public int Amount => amount;
    public bool IsCollected { get; private set; }

    private Transform visualRoot;
    private Transform playerTransform;
    private Vector3 anchorPosition;
    private Vector3 dropVelocity;
    private float spawnAge;
    private float bobPhase;
    private bool hasBuiltVisuals;
    private readonly List<Material> runtimeMaterials = new List<Material>();

    public void Configure(WorldLootKind lootKind, int lootAmount)
    {
        kind = lootKind;
        amount = Mathf.Max(1, lootAmount);
    }

    public static WorldLootPickup SpawnDrop(WorldLootKind lootKind, int lootAmount, Vector3 origin, Vector3 scatterDir)
    {
        var go = new GameObject($"LootDrop_{lootKind}");
        go.transform.position = origin + Vector3.up * 0.42f;
        var pickup = go.AddComponent<WorldLootPickup>();
        pickup.Configure(lootKind, lootAmount);
        Vector3 flat = new Vector3(scatterDir.x, 0f, scatterDir.z);
        if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
        pickup.dropVelocity = flat.normalized * Random.Range(1.6f, 2.8f) + Vector3.up * Random.Range(2.4f, 3.6f);
        pickup.BuildRuntimeVisuals();
        return pickup;
    }

    /// <summary>
    /// Editor-safe visual build with persisted URP materials so placed world supply caches
    /// serialize cleanly with zero runtime shader surprises.
    /// </summary>
    public void BuildForEditor(Material accentMat, Material trimMat)
    {
        ClearVisuals();
        BuildPropGeometry(accentMat, trimMat, trackMaterials: false);
        hasBuiltVisuals = true;
    }

    private void Awake()
    {
        anchorPosition = transform.position;
        bobPhase = (transform.position.x * 0.7f + transform.position.z * 0.5f);
        if (transform.Find("LootVisualRoot") != null)
        {
            visualRoot = transform.Find("LootVisualRoot");
            hasBuiltVisuals = true;
        }
        else if (!hasBuiltVisuals)
        {
            BuildRuntimeVisuals();
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }

    private void BuildRuntimeVisuals()
    {
        if (hasBuiltVisuals) return;
        ClearVisuals();

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
        Color primary = GetAccentColor(kind);
        Color trim = new Color(0.898f, 0.663f, 0.235f, 1f);

        var accentMat = new Material(lit);
        ApplyUrpColor(accentMat, primary, metallic: kind == WorldLootKind.GoldPouch ? 0.85f : 0.25f, smoothness: 0.72f, emission: primary * 1.15f);
        runtimeMaterials.Add(accentMat);

        var trimMat = new Material(lit);
        ApplyUrpColor(trimMat, trim, metallic: 0.78f, smoothness: 0.68f, emission: trim * 0.45f);
        runtimeMaterials.Add(trimMat);

        BuildPropGeometry(accentMat, trimMat, trackMaterials: true);
        hasBuiltVisuals = true;
    }

    private void Update()
    {
        if (IsCollected) return;

        float dt = Time.deltaTime;
        spawnAge += dt;

        // Short ballistic hop-out for enemy drops before resting at ground height
        if (dropVelocity.sqrMagnitude > 0.01f)
        {
            transform.position += dropVelocity * dt;
            dropVelocity.y -= 11.5f * dt;
            if (transform.position.y <= anchorPosition.y)
            {
                Vector3 p = transform.position;
                p.y = anchorPosition.y;
                transform.position = p;
                dropVelocity = Vector3.zero;
                anchorPosition = p;
            }
        }

        if (visualRoot != null)
        {
            float bob = Mathf.Sin(Time.time * 2.8f + bobPhase) * 0.08f;
            visualRoot.localPosition = new Vector3(0f, 0.34f + bob, 0f);
            visualRoot.Rotate(0f, 72f * dt, 0f, Space.World);
        }

        if (playerTransform == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
            else
            {
                var go = GameObject.FindGameObjectWithTag("Player");
                if (go != null) playerTransform = go.transform;
            }
        }

        if (playerTransform == null || spawnAge < 0.22f) return;

        Vector3 targetPos = playerTransform.position + Vector3.up * 0.75f;
        Vector3 delta = targetPos - transform.position;
        float dist = delta.magnitude;

        if (dist <= collectRadius)
        {
            Collect();
            return;
        }

        if (dist <= magnetRadius)
        {
            float pullFactor = 1f + (1f - dist / magnetRadius) * 1.4f;
            transform.position = Vector3.MoveTowards(transform.position, targetPos, magnetSpeed * pullFactor * dt);
        }
    }

    public bool Collect()
    {
        if (IsCollected) return false;
        IsCollected = true;

        switch (kind)
        {
            case WorldLootKind.GoldPouch:
                PlayerInventoryService.AddResources(amount);
                break;
            case WorldLootKind.StoneTier1:
                PlayerInventoryService.AddResources(0, addT1: amount);
                break;
            case WorldLootKind.StoneTier2:
                PlayerInventoryService.AddResources(0, addT2: amount);
                break;
            case WorldLootKind.StoneTier3:
                PlayerInventoryService.AddResources(0, addT3: amount);
                break;
            case WorldLootKind.HerbalPoultice:
                GrantConsumableOrGold(0, amount);
                break;
            case WorldLootKind.FocusTea:
                GrantConsumableOrGold(1, amount);
                break;
            case WorldLootKind.IronSkinTonic:
                GrantConsumableOrGold(2, amount);
                break;
            case WorldLootKind.ThrowingKunai:
                GrantConsumableOrGold(3, amount);
                break;
        }

        UIAudioHooks.PlayItemPickup();
        SpawnCollectBurst();
        Destroy(gameObject);
        return true;
    }

    private static void GrantConsumableOrGold(int slotIndex, int qty)
    {
        int added = PlayerInventoryService.AddConsumable(slotIndex, qty, out int overflow);
        if (overflow > 0)
        {
            PlayerInventoryService.AddResources(overflow * 40);
        }
        else if (added > 0)
        {
            // Trigger HUD/Inventory count refresh cleanly
            PlayerInventoryService.AddResources(0);
        }
    }

    private void SpawnCollectBurst()
    {
        var fxGo = new GameObject("LootCollectBurst");
        fxGo.transform.position = transform.position + Vector3.up * 0.25f;
        var ps = fxGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
        main.startColor = GetAccentColor(kind);
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;
        var rend = fxGo.GetComponent<ParticleSystemRenderer>();
        Shader sh = Shader.Find("Zenith/URP/SoftParticle")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh != null)
        {
            var m = new Material(sh);
            Color tint = GetAccentColor(kind);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            else m.color = tint;
            if (m.HasProperty("_GlowBoost")) m.SetFloat("_GlowBoost", 1.8f);
            if (m.HasProperty("_EdgeFeather")) m.SetFloat("_EdgeFeather", 1.0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            rend.sharedMaterial = m;
        }
        ps.Play();
        Destroy(fxGo, 1.0f);
    }

    private void ClearVisuals()
    {
        Transform old = transform.Find("LootVisualRoot");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }
        Transform oldHalo = transform.Find("GroundHalo");
        if (oldHalo != null)
        {
            if (Application.isPlaying) Destroy(oldHalo.gameObject);
            else DestroyImmediate(oldHalo.gameObject);
        }
    }

    private void BuildPropGeometry(Material accentMat, Material trimMat, bool trackMaterials)
    {
        var rootGo = new GameObject("LootVisualRoot");
        rootGo.transform.SetParent(transform, false);
        rootGo.transform.localPosition = new Vector3(0f, 0.34f, 0f);
        visualRoot = rootGo.transform;

        switch (kind)
        {
            case WorldLootKind.GoldPouch:
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, -0.04f, 0f), new Vector3(0.30f, 0.05f, 0.30f), Vector3.zero, accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0.06f, 0.04f, 0.02f), new Vector3(0.24f, 0.05f, 0.24f), new Vector3(12f, 0f, -10f), trimMat);
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(-0.04f, 0.11f, -0.02f), new Vector3(0.22f, 0.045f, 0.22f), new Vector3(-8f, 0f, 14f), accentMat);
                break;

            case WorldLootKind.StoneTier1:
            case WorldLootKind.StoneTier2:
            case WorldLootKind.StoneTier3:
                AddMeshPart(visualRoot, PrimitiveType.Cube, Vector3.zero, new Vector3(0.20f, 0.34f, 0.20f), new Vector3(24f, 35f, 20f), accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cube, new Vector3(0.11f, -0.05f, 0.05f), new Vector3(0.12f, 0.22f, 0.12f), new Vector3(-18f, 15f, -25f), trimMat);
                break;

            case WorldLootKind.HerbalPoultice:
                AddMeshPart(visualRoot, PrimitiveType.Sphere, new Vector3(0f, -0.06f, 0f), new Vector3(0.28f, 0.26f, 0.28f), Vector3.zero, accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f), new Vector3(0.18f, 0.18f, 0.18f), Vector3.zero, accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.09f, 0.06f, 0.09f), Vector3.zero, trimMat);
                break;

            case WorldLootKind.FocusTea:
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.26f, 0.12f, 0.26f), Vector3.zero, accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, 0.10f, 0f), new Vector3(0.29f, 0.03f, 0.29f), Vector3.zero, trimMat);
                break;

            case WorldLootKind.IronSkinTonic:
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, -0.02f, 0f), new Vector3(0.22f, 0.19f, 0.22f), Vector3.zero, accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(0.11f, 0.07f, 0.11f), Vector3.zero, trimMat);
                break;

            case WorldLootKind.ThrowingKunai:
                AddMeshPart(visualRoot, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.06f, 0.42f, 0.03f), new Vector3(0f, 0f, 28f), accentMat);
                AddMeshPart(visualRoot, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.06f, 0.42f, 0.03f), new Vector3(0f, 0f, -28f), trimMat);
                break;
        }

        // Subtle diegetic glowing ground disc (zero floating text!)
        var halo = AddMeshPart(transform, PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.74f, 0.012f, 0.74f), Vector3.zero, trimMat);
        halo.name = "GroundHalo";
    }

    private static GameObject AddMeshPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale, Vector3 euler, Material mat)
    {
        var part = GameObject.CreatePrimitive(type);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = localScale;
        var col = part.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        var rend = part.GetComponent<Renderer>();
        if (rend != null)
        {
            if (mat != null) rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        return part;
    }

    public static Color GetAccentColor(WorldLootKind lootKind)
    {
        switch (lootKind)
        {
            case WorldLootKind.GoldPouch: return new Color(0.95f, 0.72f, 0.24f, 1f);
            case WorldLootKind.StoneTier1: return new Color(0.76f, 0.80f, 0.84f, 1f);
            case WorldLootKind.StoneTier2: return new Color(0.92f, 0.34f, 0.18f, 1f);
            case WorldLootKind.StoneTier3: return new Color(0.96f, 0.76f, 0.28f, 1f);
            case WorldLootKind.HerbalPoultice: return new Color(0.36f, 0.84f, 0.56f, 1f);
            case WorldLootKind.FocusTea: return new Color(0.34f, 0.82f, 0.94f, 1f);
            case WorldLootKind.IronSkinTonic: return new Color(0.90f, 0.68f, 0.26f, 1f);
            case WorldLootKind.ThrowingKunai: return new Color(0.88f, 0.28f, 0.22f, 1f);
            default: return new Color(0.90f, 0.66f, 0.24f, 1f);
        }
    }

    private static void ApplyUrpColor(Material mat, Color color, float metallic, float smoothness, Color emission)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
    }
}
