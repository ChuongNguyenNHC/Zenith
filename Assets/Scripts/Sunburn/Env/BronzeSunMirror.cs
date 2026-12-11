using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// [E]-rotatable Ancient Bronze Sun Mirror (Guong Dong Co).
/// When the mirror itself is in direct sunlight, it reflects a focused golden sunbeam along its forward axis.
/// Holding the beam on a SunSealGate for 1.2s burns away the solar seal and opens shortcuts/treasure alcoves.
/// </summary>
public sealed class BronzeSunMirror : MonoBehaviour
{
    [Header("Mirror Optics")]
    [SerializeField] private float rotationStepDeg = 45f;
    [SerializeField] private float beamMaxDistance = 38f;
    [SerializeField] private float interactRadius = 2.8f;
    [SerializeField] private float initialYawDeg = 0f;
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private LayerMask beamBlockingMask = ~0;

    public float TargetYawDeg { get; private set; }
    public bool IsSunlit { get; private set; }
    public bool IsBeamActive => IsSunlit && beamRenderer != null && beamRenderer.enabled;
    public SunSealGate CurrentHitGate { get; private set; }

    public event Action<float> OnRotated;

    [SerializeField] private Transform mirrorHead;
    [SerializeField] private LineRenderer beamRenderer;
    [SerializeField] private Light beamTipLight;
    private Transform cachedPlayer;
    private float currentYawDeg;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void Configure(float startYawDeg, float stepDeg = 45f, float maxDist = 38f)
    {
        initialYawDeg = startYawDeg;
        rotationStepDeg = stepDeg;
        beamMaxDistance = maxDist;
        TargetYawDeg = startYawDeg;
        currentYawDeg = startYawDeg;
        if (mirrorHead != null)
        {
            mirrorHead.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        }
    }

    public void SetSunLight(Light light)
    {
        sunLightOverride = light;
    }

    public void BuildForEditor(Material stoneMat, Material bronzeMat, Material mirrorFaceMat, Material beamMat)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        mirrorHead = null;
        beamRenderer = null;
        beamTipLight = null;
        BuildGeometryInternal(stoneMat, bronzeMat, mirrorFaceMat, beamMat, isEditorBuild: true);
    }

    private void Awake()
    {
        TargetYawDeg = initialYawDeg;
        currentYawDeg = initialYawDeg;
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

    public void RotateStep()
    {
        TargetYawDeg = Mathf.Repeat(TargetYawDeg + rotationStepDeg, 360f);
        UIAudioHooks.Play(UISound.Hover);
        OnRotated?.Invoke(TargetYawDeg);
    }

    public void SetYawImmediate(float yawDeg)
    {
        TargetYawDeg = Mathf.Repeat(yawDeg, 360f);
        currentYawDeg = TargetYawDeg;
        if (mirrorHead != null)
        {
            mirrorHead.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        }
        UpdateBeam(0.016f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        HandlePlayerInteractInput();

        if (mirrorHead != null)
        {
            currentYawDeg = Mathf.MoveTowardsAngle(currentYawDeg, TargetYawDeg, 220f * dt);
            mirrorHead.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        }

        UpdateBeam(dt);
    }

    private void HandlePlayerInteractInput()
    {
        if (PauseMenuController.IsPaused || PlayerController.IsInventoryOpenAny) return;
        if (cachedPlayer == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) cachedPlayer = pc.transform;
        }
        if (cachedPlayer == null) return;

        float dist = Vector3.Distance(cachedPlayer.position, transform.position);
        if (dist > interactRadius) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame)
        {
            RotateStep();
        }
    }

    public void UpdateBeam(float dt)
    {
        CurrentHitGate = null;
        IsSunlit = CheckMirrorInSunlight();

        if (beamRenderer == null || mirrorHead == null) return;
        if (!IsSunlit)
        {
            beamRenderer.enabled = false;
            if (beamTipLight != null) beamTipLight.enabled = false;
            return;
        }

        Vector3 origin = mirrorHead.position;
        Vector3 dir = mirrorHead.forward;
        Vector3 endPos = origin + dir * beamMaxDistance;

        RaycastHit[] hits = Physics.RaycastAll(origin, dir, beamMaxDistance, beamBlockingMask, QueryTriggerInteraction.Collide);
        float bestDist = float.MaxValue;
        RaycastHit? closest = null;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                closest = hits[i];
            }
        }

        if (closest.HasValue)
        {
            endPos = closest.Value.point;
            var gate = closest.Value.collider.GetComponentInParent<SunSealGate>();
            if (gate != null && !gate.IsUnlocked)
            {
                CurrentHitGate = gate;
                gate.ReceiveSunbeamCharge(dt);
            }
        }

        beamRenderer.enabled = true;
        beamRenderer.SetPosition(0, origin);
        beamRenderer.SetPosition(1, endPos);

        if (beamTipLight != null)
        {
            beamTipLight.enabled = true;
            beamTipLight.transform.position = endPos - dir * 0.25f;
        }
    }

    private bool CheckMirrorInSunlight()
    {
        Light sun = sunLightOverride != null ? sunLightOverride : RenderSettings.sun;
        if (sun == null)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional && lights[i].enabled)
                {
                    sun = lights[i];
                    break;
                }
            }
        }

        if (sun == null || !sun.enabled) return false;
        Vector3 toSun = -sun.transform.forward;
        if (toSun.y <= 0.02f) return false;

        Vector3 checkPos = mirrorHead != null ? mirrorHead.position : (transform.position + Vector3.up * 1.4f);
        RaycastHit[] hits = Physics.RaycastAll(checkPos, toSun.normalized, 120f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    private void EnsureGeometry()
    {
        if (mirrorHead != null && beamRenderer != null) return;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material stoneMat = new Material(lit) { color = new Color(0.54f, 0.43f, 0.32f, 1f) };
        Material bronzeMat = new Material(lit) { color = new Color(0.76f, 0.56f, 0.22f, 1f) };
        if (bronzeMat.HasProperty("_Metallic")) bronzeMat.SetFloat("_Metallic", 0.82f);
        if (bronzeMat.HasProperty("_Smoothness")) bronzeMat.SetFloat("_Smoothness", 0.78f);
        Material mirrorFaceMat = new Material(lit) { color = new Color(1.0f, 0.90f, 0.58f, 1f) };
        if (mirrorFaceMat.HasProperty("_EmissionColor"))
        {
            mirrorFaceMat.EnableKeyword("_EMISSION");
            mirrorFaceMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.25f) * 1.1f);
        }
        Shader beamShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        Material beamMat = new Material(beamShader) { color = new Color(1.0f, 0.84f, 0.34f, 0.92f) };
        ownedRuntimeAssets.Add(stoneMat);
        ownedRuntimeAssets.Add(bronzeMat);
        ownedRuntimeAssets.Add(mirrorFaceMat);
        ownedRuntimeAssets.Add(beamMat);
        BuildGeometryInternal(stoneMat, bronzeMat, mirrorFaceMat, beamMat, isEditorBuild: false);
    }

    private void BuildGeometryInternal(Material stoneMat, Material bronzeMat, Material mirrorFaceMat, Material beamMat, bool isEditorBuild)
    {
        var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedestal.name = "MirrorPedestal";
        pedestal.transform.SetParent(transform, false);
        pedestal.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        pedestal.transform.localScale = new Vector3(0.9f, 0.55f, 0.9f);
        pedestal.GetComponent<Renderer>().sharedMaterial = stoneMat;

        var headObj = new GameObject("MirrorHead");
        headObj.transform.SetParent(transform, false);
        headObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        headObj.transform.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        mirrorHead = headObj.transform;

        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = "BronzeFrame";
        frame.transform.SetParent(mirrorHead, false);
        frame.transform.localScale = new Vector3(0.95f, 0.95f, 0.14f);
        if (isEditorBuild) DestroyImmediate(frame.GetComponent<Collider>()); else Destroy(frame.GetComponent<Collider>());
        frame.GetComponent<Renderer>().sharedMaterial = bronzeMat;

        var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "MirrorFace";
        face.transform.SetParent(mirrorHead, false);
        face.transform.localPosition = new Vector3(0f, 0f, 0.08f);
        face.transform.localScale = new Vector3(0.76f, 0.76f, 0.03f);
        if (isEditorBuild) DestroyImmediate(face.GetComponent<Collider>()); else Destroy(face.GetComponent<Collider>());
        face.GetComponent<Renderer>().sharedMaterial = mirrorFaceMat;

        var beamGo = new GameObject("SunbeamLine");
        beamGo.transform.SetParent(transform, false);
        beamRenderer = beamGo.AddComponent<LineRenderer>();
        beamRenderer.positionCount = 2;
        beamRenderer.startWidth = 0.22f;
        beamRenderer.endWidth = 0.16f;
        beamRenderer.useWorldSpace = true;
        beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
        beamRenderer.sharedMaterial = beamMat;
        beamRenderer.enabled = false;

        var tipGo = new GameObject("BeamTipLight");
        tipGo.transform.SetParent(transform, false);
        beamTipLight = tipGo.AddComponent<Light>();
        beamTipLight.type = LightType.Point;
        beamTipLight.color = new Color(1.0f, 0.80f, 0.30f);
        beamTipLight.range = 6f;
        beamTipLight.intensity = 2.8f;
        beamTipLight.enabled = false;
    }
}
