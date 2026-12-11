using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Solar-sealed stone barrier unlocked when focused sunlight from a BronzeSunMirror holds on it for 1.2s.
/// </summary>
public sealed class SunSealGate : MonoBehaviour
{
    [SerializeField] private float requiredChargeSeconds = 1.2f;
    [SerializeField] private Vector3 gateSize = new Vector3(3.4f, 3.6f, 0.65f);
    [SerializeField] private float openSlideHeight = 4.2f;
    [SerializeField] private Transform doorVisual;
    [SerializeField] private Collider blockerCollider;
    [SerializeField] private Vector3 closedLocalPos;

    public bool IsUnlocked { get; private set; }
    public float ChargeProgress => Mathf.Clamp01(chargeSeconds / Mathf.Max(0.1f, requiredChargeSeconds));

    public event Action<SunSealGate> OnUnlocked;

    private float chargeSeconds;
    private float openProgress;
    private Material sealMat;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void Configure(Vector3 size, float chargeDuration = 1.2f)
    {
        gateSize = size;
        requiredChargeSeconds = Mathf.Max(0.1f, chargeDuration);
        if (doorVisual != null)
        {
            closedLocalPos = new Vector3(0f, gateSize.y * 0.5f, 0f);
            if (!IsUnlocked) doorVisual.localPosition = closedLocalPos;
            doorVisual.localScale = gateSize;
        }
    }

    public void BuildForEditor(Material stoneMat, Material sealMatAsset)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        doorVisual = null;
        blockerCollider = null;
        BuildGateGeometryInternal(stoneMat, sealMatAsset, isEditorBuild: true);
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

    public void ReceiveSunbeamCharge(float dt)
    {
        if (IsUnlocked || dt <= 0f) return;
        chargeSeconds += dt;
        if (sealMat != null && sealMat.HasProperty("_EmissionColor"))
        {
            sealMat.SetColor("_EmissionColor", new Color(1.0f, 0.62f, 0.14f) * (0.6f + ChargeProgress * 3.0f));
        }

        if (chargeSeconds >= requiredChargeSeconds)
        {
            Unlock();
        }
    }

    public void Unlock()
    {
        if (IsUnlocked) return;
        IsUnlocked = true;
        if (blockerCollider != null) blockerCollider.enabled = false;
        UIAudioHooks.Play(UISound.RebindComplete);
        OnUnlocked?.Invoke(this);
    }

    private void Update()
    {
        if (!IsUnlocked || doorVisual == null || openProgress >= 1f) return;
        openProgress = Mathf.MoveTowards(openProgress, 1f, Time.deltaTime * 1.4f);
        doorVisual.localPosition = closedLocalPos + Vector3.up * (openSlideHeight * openProgress);
    }

    private void EnsureGeometry()
    {
        if (doorVisual != null && blockerCollider != null)
        {
            if (closedLocalPos.sqrMagnitude < 0.001f) closedLocalPos = doorVisual.localPosition;
            return;
        }

        if (transform.childCount > 0)
        {
            doorVisual = transform.GetChild(0);
            blockerCollider = GetComponentInChildren<Collider>();
            closedLocalPos = doorVisual.localPosition;
            return;
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material stoneMat = new Material(lit) { color = new Color(0.42f, 0.30f, 0.22f, 1f) };
        sealMat = new Material(lit) { color = new Color(0.88f, 0.42f, 0.14f, 1f) };
        if (sealMat.HasProperty("_EmissionColor"))
        {
            sealMat.EnableKeyword("_EMISSION");
            sealMat.SetColor("_EmissionColor", new Color(0.85f, 0.35f, 0.08f) * 0.6f);
        }
        ownedRuntimeAssets.Add(stoneMat);
        ownedRuntimeAssets.Add(sealMat);
        BuildGateGeometryInternal(stoneMat, sealMat, isEditorBuild: false);
    }

    private void BuildGateGeometryInternal(Material stoneMat, Material sealMatAsset, bool isEditorBuild)
    {
        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.name = "SolarSealDoor";
        door.transform.SetParent(transform, false);
        closedLocalPos = new Vector3(0f, gateSize.y * 0.5f, 0f);
        door.transform.localPosition = closedLocalPos;
        door.transform.localScale = gateSize;
        door.GetComponent<Renderer>().sharedMaterial = stoneMat;
        doorVisual = door.transform;
        blockerCollider = door.GetComponent<Collider>();

        var crest = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        crest.name = "SolarSealCrest";
        crest.transform.SetParent(doorVisual, false);
        crest.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        crest.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        crest.transform.localScale = new Vector3(0.32f, 0.65f, 0.32f);
        if (isEditorBuild) DestroyImmediate(crest.GetComponent<Collider>()); else Destroy(crest.GetComponent<Collider>());
        crest.GetComponent<Renderer>().sharedMaterial = sealMatAsset;
    }
}
