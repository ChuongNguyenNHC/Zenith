using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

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
    [SerializeField] private float interactRadius = 3.2f;
    [SerializeField] private float initialYawDeg = 0f;
    [SerializeField] private Light sunLightOverride;
    [SerializeField] private LayerMask beamBlockingMask = ~0;

    [Header("World Prompt UI (Ink & Ember)")]
    [SerializeField] private float promptHeight = 2.45f;
    [SerializeField] private float promptWorldScale = 0.0042f;
    [SerializeField] private TMP_FontAsset promptBodyFont;
    [SerializeField] private Sprite promptKeycapSprite;
    [SerializeField] private Sprite promptSkewFrameSprite;
    [SerializeField] private Sprite promptSkewMaskSprite;

    public float TargetYawDeg { get; private set; }
    public bool IsSunlit { get; private set; }
    public bool IsLockedInRitual { get; private set; }
    public bool IsBeamActive => (IsSunlit || IsLockedInRitual) && beamRenderer != null && beamRenderer.enabled;
    public SunSealGate CurrentHitGate { get; private set; }
    public SolarAlignmentAltar CurrentHitAltar { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;

    public event Action<float> OnRotated;

    [SerializeField] private Transform mirrorHead;
    [SerializeField] private LineRenderer beamRenderer;
    [SerializeField] private Light beamTipLight;
    private Transform cachedPlayer;
    private Camera cachedCamera;
    private float currentYawDeg;
    private SolarAlignmentAltar lockedAltar;
    private Vector3 lockedTargetWorldPoint;
    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;
    private float promptBlend;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    private static readonly Color InkObsidian = new Color(0.043f, 0.043f, 0.055f, 0.92f);
    private static readonly Color SlateSurface = new Color(0.086f, 0.086f, 0.110f, 0.94f);
    private static readonly Color BoneIvory = new Color(0.937f, 0.914f, 0.867f, 1.00f);
    private static readonly Color ForgedGold = new Color(0.898f, 0.663f, 0.235f, 1.00f);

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

    public void ConfigurePromptAssets(TMP_FontAsset bodyFont, Sprite keycap, Sprite skewFrame, Sprite skewMask)
    {
        promptBodyFont = bodyFont;
        promptKeycapSprite = keycap;
        promptSkewFrameSprite = skewFrame;
        promptSkewMaskSprite = skewMask;
        if (Application.isPlaying)
        {
            ApplyPromptAssets();
            RefreshPromptLabels();
        }
    }

    /// <summary>
    /// Called by SolarAlignmentAltar once this mirror's reflected sunbeam finishes charging its Obelisk receptor.
    /// Locks the mirror cleanly at its converged yaw and amplifies its golden sunbeam into the Solar Core.
    /// </summary>
    public void LockInRitual(SolarAlignmentAltar altar, Vector3 targetWorldPoint)
    {
        IsLockedInRitual = true;
        lockedAltar = altar;
        lockedTargetWorldPoint = targetWorldPoint;
        if (beamRenderer != null)
        {
            beamRenderer.startWidth = 0.34f;
            beamRenderer.endWidth = 0.26f;
        }
        if (beamTipLight != null)
        {
            beamTipLight.intensity = 4.5f;
            beamTipLight.range = 8.5f;
        }
        RefreshPromptLabels();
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
        EnsurePromptUI();
        ApplyPromptAssets();
        RefreshPromptLabels();
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshPromptLabels;
        GameSettingsService.OnSettingsChanged += RefreshPromptLabels;
        RefreshPromptLabels();
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshPromptLabels;
        GameSettingsService.OnSettingsChanged -= RefreshPromptLabels;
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
        if (IsLockedInRitual) return;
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

        bool inRange = HandlePlayerInteractInput();
        UpdatePromptVisuals(inRange);

        if (mirrorHead != null)
        {
            currentYawDeg = Mathf.MoveTowardsAngle(currentYawDeg, TargetYawDeg, 220f * dt);
            mirrorHead.localRotation = Quaternion.Euler(0f, currentYawDeg, 0f);
        }

        UpdateBeam(dt);
    }

    private void LateUpdate()
    {
        if (promptCanvas == null) return;
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
        Vector3 anchor = transform.position + Vector3.up * promptHeight;
        promptCanvas.transform.position = anchor;
        if (cachedCamera != null)
        {
            promptCanvas.transform.rotation = cachedCamera.transform.rotation;
        }
    }

    private bool HandlePlayerInteractInput()
    {
        if (PauseMenuController.IsPaused
            || PlayerController.IsInventoryOpenAny
            || MasterNpcDialogueUI.IsOpen
            || MasterSkillLearnUI.IsOpen
            || AccessoryUpgradeUI.IsOpen)
        {
            return false;
        }

        if (cachedPlayer == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) cachedPlayer = pc.transform;
        }
        if (cachedPlayer == null) return false;

        Vector3 delta = cachedPlayer.position - transform.position;
        float horizDist = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
        if (horizDist > interactRadius || Mathf.Abs(delta.y) > 3.0f) return false;

        if (!IsLockedInRitual && !KeybindRebindService.Listening && KeybindRebindService.EndFrame != Time.frameCount)
        {
            var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
            bool pressed = interactAction != null
                ? interactAction.WasPressedThisFrame()
                : (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

            if (pressed)
            {
                RotateStep();
            }
        }
        return true;
    }

    public void UpdateBeam(float dt)
    {
        CurrentHitGate = null;
        CurrentHitAltar = null;
        IsSunlit = CheckMirrorInSunlight();

        if (beamRenderer == null || mirrorHead == null) return;

        // Locked ritual mirrors hold a continuous converged golden sunbeam straight into the Obelisk receptor
        if (IsLockedInRitual && lockedAltar != null)
        {
            CurrentHitAltar = lockedAltar;
            Vector3 lockedOrigin = mirrorHead.position;
            Vector3 lockedEnd = lockedTargetWorldPoint;
            beamRenderer.enabled = true;
            beamRenderer.SetPosition(0, lockedOrigin);
            beamRenderer.SetPosition(1, lockedEnd);
            if (beamTipLight != null)
            {
                beamTipLight.enabled = true;
                Vector3 lockedDir = (lockedEnd - lockedOrigin).normalized;
                beamTipLight.transform.position = lockedEnd - lockedDir * 0.25f;
            }
            return;
        }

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
            if (c.GetComponentInParent<DesertEnemyController>() != null) continue;
            // Ignore non-optical trigger volumes (ZoneBannerTrigger, CooledPuddle, WorldLootPickup, etc.)
            if (c.isTrigger
                && c.GetComponentInParent<SolarAlignmentAltar>() == null
                && c.GetComponentInParent<SunSealGate>() == null)
            {
                continue;
            }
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

            var altar = closest.Value.collider.GetComponentInParent<SolarAlignmentAltar>();
            if (altar != null)
            {
                CurrentHitAltar = altar;
                altar.ReceiveMirrorBeam(this, dt);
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
            if (c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<DesertEnemyController>() != null) continue;
            return false;
        }
        return true;
    }

    private void UpdatePromptVisuals(bool inRange)
    {
        if (promptGroup == null) return;
        bool shouldShow = inRange && !IsLockedInRitual;
        promptBlend = Mathf.MoveTowards(promptBlend, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
        promptGroup.alpha = eased;
        if (promptRootRect != null)
        {
            promptRootRect.localScale = Vector3.one * (promptWorldScale * Mathf.Lerp(0.88f, 1f, eased));
        }
    }

    private void RefreshPromptLabels()
    {
        if (promptKeyLabel != null)
        {
            promptKeyLabel.text = KeybindRebindService.GetDisplayLabel("Interact", "E");
        }
        if (promptActionLabel != null)
        {
            promptActionLabel.text = LocalizationService.Get(IsLockedInRitual ? "mirrorAlignedStatus" : "mirrorRotatePrompt");
        }
    }

    private void ApplyPromptAssets()
    {
        if (promptKeyLabel != null && promptBodyFont != null) promptKeyLabel.font = promptBodyFont;
        if (promptActionLabel != null && promptBodyFont != null) promptActionLabel.font = promptBodyFont;
    }

    private void EnsurePromptUI()
    {
        if (promptCanvas != null) return;
        var go = new GameObject("MirrorInteractPrompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * promptHeight;
        promptCanvas = go.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 15;

        promptRootRect = go.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(460f, 68f);
        promptRootRect.localScale = Vector3.one * promptWorldScale;

        promptGroup = go.GetComponent<CanvasGroup>();
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;
        promptGroup.alpha = 0f;

        var cardGo = new GameObject("PromptCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(promptRootRect, false);
        var cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = Vector2.zero;
        cardRt.anchorMax = Vector2.one;
        cardRt.offsetMin = Vector2.zero;
        cardRt.offsetMax = Vector2.zero;
        var cardBg = cardGo.GetComponent<Image>();
        cardBg.color = InkObsidian;
        cardBg.raycastTarget = false;
        if (promptSkewMaskSprite != null) { cardBg.sprite = promptSkewMaskSprite; cardBg.type = Image.Type.Sliced; }

        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(cardRt, false);
        var frameRt = frameGo.GetComponent<RectTransform>();
        frameRt.anchorMin = Vector2.zero;
        frameRt.anchorMax = Vector2.one;
        frameRt.offsetMin = Vector2.zero;
        frameRt.offsetMax = Vector2.zero;
        var frameImg = frameGo.GetComponent<Image>();
        frameImg.color = ForgedGold;
        frameImg.raycastTarget = false;
        if (promptSkewFrameSprite != null) { frameImg.sprite = promptSkewFrameSprite; frameImg.type = Image.Type.Sliced; }
        else frameImg.enabled = false;

        var keyGo = new GameObject("Keycap", typeof(RectTransform), typeof(Image));
        keyGo.transform.SetParent(cardRt, false);
        var keyRt = keyGo.GetComponent<RectTransform>();
        keyRt.anchorMin = keyRt.anchorMax = keyRt.pivot = new Vector2(0f, 0.5f);
        keyRt.anchoredPosition = new Vector2(28f, 0f);
        keyRt.sizeDelta = new Vector2(44f, 44f);
        var keyBg = keyGo.GetComponent<Image>();
        keyBg.color = SlateSurface;
        keyBg.raycastTarget = false;
        if (promptKeycapSprite != null) { keyBg.sprite = promptKeycapSprite; keyBg.type = Image.Type.Sliced; }

        var keyTxtGo = new GameObject("KeyText", typeof(RectTransform), typeof(TextMeshProUGUI));
        keyTxtGo.transform.SetParent(keyRt, false);
        var keyTxtRt = keyTxtGo.GetComponent<RectTransform>();
        keyTxtRt.anchorMin = Vector2.zero;
        keyTxtRt.anchorMax = Vector2.one;
        keyTxtRt.offsetMin = new Vector2(2f, 2f);
        keyTxtRt.offsetMax = new Vector2(-2f, -2f);
        promptKeyLabel = keyTxtGo.GetComponent<TextMeshProUGUI>();
        promptKeyLabel.fontSize = 24f;
        promptKeyLabel.fontStyle = FontStyles.Bold;
        promptKeyLabel.alignment = TextAlignmentOptions.Center;
        promptKeyLabel.color = ForgedGold;
        promptKeyLabel.raycastTarget = false;

        var actGo = new GameObject("ActionText", typeof(RectTransform), typeof(TextMeshProUGUI));
        actGo.transform.SetParent(cardRt, false);
        var actRt = actGo.GetComponent<RectTransform>();
        actRt.anchorMin = Vector2.zero;
        actRt.anchorMax = Vector2.one;
        actRt.offsetMin = new Vector2(88f, 4f);
        actRt.offsetMax = new Vector2(-24f, -4f);
        promptActionLabel = actGo.GetComponent<TextMeshProUGUI>();
        promptActionLabel.fontSize = 22f;
        promptActionLabel.fontStyle = FontStyles.Bold;
        promptActionLabel.alignment = TextAlignmentOptions.MidlineLeft;
        promptActionLabel.color = BoneIvory;
        promptActionLabel.textWrappingMode = TextWrappingModes.NoWrap;
        promptActionLabel.overflowMode = TextOverflowModes.Ellipsis;
        promptActionLabel.raycastTarget = false;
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
