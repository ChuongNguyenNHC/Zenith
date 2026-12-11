using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Breakable ancient glazed clay water jar (Lu Nuoc Co) implementing IDamageable.
/// Shatters on melee hit, martial art skill, or ThrowingKunaiProjectile [4], spawning a CooledPuddle.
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
    private Collider jarCollider;
    private float respawnTimer;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void BuildForEditor(Material clayMat, Material glazeBandMat)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        BuildGeometryInternal(clayMat, glazeBandMat, isEditorBuild: true);
    }

    private void Awake()
    {
        EnsureGeometry();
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
        if (IsBroken) return;
        Shatter();
    }

    public CooledPuddle Shatter()
    {
        if (IsBroken) return LastSpawnedPuddle;
        IsBroken = true;
        respawnTimer = respawnDelay;

        if (visualRoot != null) visualRoot.SetActive(false);
        if (jarCollider != null) jarCollider.enabled = false;

        Vector3 puddlePos = transform.position;
        if (Physics.Raycast(transform.position + Vector3.up * 0.6f, Vector3.down, out RaycastHit groundHit, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            puddlePos = groundHit.point;
        }

        LastSpawnedPuddle = CooledPuddle.Spawn(puddlePos, puddleRadius, puddleDuration);
        UIAudioHooks.Play(UISound.Confirm);
        OnShattered?.Invoke(this, LastSpawnedPuddle);
        return LastSpawnedPuddle;
    }

    public void RestoreJar()
    {
        IsBroken = false;
        if (visualRoot != null) visualRoot.SetActive(true);
        if (jarCollider != null) jarCollider.enabled = true;
    }

    private void EnsureGeometry()
    {
        jarCollider = GetComponent<Collider>();
        if (jarCollider == null)
        {
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.45f;
            cap.height = 1.15f;
            cap.center = new Vector3(0f, 0.58f, 0f);
            jarCollider = cap;
        }

        if (transform.childCount > 0)
        {
            visualRoot = transform.GetChild(0).gameObject;
            return;
        }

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
    }

    private void BuildGeometryInternal(Material clayMat, Material glazeBandMat, bool isEditorBuild)
    {
        jarCollider = GetComponent<Collider>();
        if (jarCollider == null)
        {
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.45f;
            cap.height = 1.15f;
            cap.center = new Vector3(0f, 0.58f, 0f);
            jarCollider = cap;
        }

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
