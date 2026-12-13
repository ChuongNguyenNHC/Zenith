using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Reusable Ink & Ember multi-stage expedition/return portal connecting:
///   ZenithUnity (Dojo Hub) <-> Stage1_MountainForest -> Stage2_SunburnRidge -> LavaBossArena.
/// Intentionally separate from BossArenaPortalInteractable so existing Boss Portal assertions
/// in Phase1IntegrationPolishTests remain 100% untouched.
/// </summary>
public sealed class StageTransitionPortal : MonoBehaviour
{
    private static readonly List<StageTransitionPortal> ActivePortals = new List<StageTransitionPortal>();

    [Header("Destination & Lock")]
    [SerializeField] private string targetSceneName = "Stage1_MountainForest";
    [SerializeField] private string titleLocKey = "portalStage1Title";
    [SerializeField] private string subtitleLocKey = "portalStage1Sub";
    [SerializeField] private string actionLocKey = "portalStage1Act";
    [SerializeField] private string lockedLocKey = "portalSummitLocked";
    [SerializeField] private bool isLocked;
    [SerializeField] private Color accentColor = new Color(0.898f, 0.663f, 0.235f, 1f);

    [Header("Proximity & World UI")]
    [SerializeField] private float interactRadius = 3.4f;
    [SerializeField] private float maxVerticalDistance = 3.2f;
    [SerializeField] private float nameplateVisibleRadius = 28f;
    [SerializeField] private float nameplateHeight = 4.65f;
    [SerializeField] private float promptHeight = 1.90f;
    [SerializeField] private float promptCameraOffset = 0.55f;
    [SerializeField] private float nameplateWorldScale = 0.0060f;
    [SerializeField] private float promptWorldScale = 0.0046f;

    [Header("Visual Refs")]
    [SerializeField] private Light portalLight;
    [SerializeField] private Renderer veilRenderer;

    [Header("Ink & Ember UI Assets")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite skewMaskSprite;
    [SerializeField] private Sprite brushDividerSprite;

    private static readonly Color InkObsidian = ZenithInkTheme.ObsidianPanel;
    private static readonly Color SlateSurface = ZenithInkTheme.ObsidianSurface;
    private static readonly Color BoneIvory = ZenithInkTheme.BoneIvory;
    private static readonly Color VermilionEmber = ZenithInkTheme.Vermilion;

    public string TargetSceneName => targetSceneName;
    public bool IsLocked => isLocked;
    public bool IsPlayerInRange { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;
    public string CurrentTitleDisplay => nameplateTitle != null ? nameplateTitle.text : LocalizationService.Get(titleLocKey);
    public string CurrentActionDisplay => promptActionLabel != null ? promptActionLabel.text : LocalizationService.Get(isLocked ? lockedLocKey : actionLocKey);

    private Transform playerTransform;
    private Camera cachedCamera;
    private Canvas nameplateCanvas;
    private CanvasGroup nameplateGroup;
    private TMP_Text nameplateTitle;
    private TMP_Text nameplateSubtitle;
    private Image nameplateDivider;
    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;
    private Image promptFrameImg;
    private float promptBlend;
    private float nameplateBlend = 1f;
    private bool isTransitioning;

    public void Configure(
        string destinationScene,
        string titleKey,
        string subtitleKey,
        string actionKey,
        Color portalAccent,
        bool locked = false,
        string lockedKey = "portalSummitLocked")
    {
        targetSceneName = destinationScene;
        titleLocKey = titleKey;
        subtitleLocKey = subtitleKey;
        actionLocKey = actionKey;
        lockedLocKey = lockedKey;
        accentColor = portalAccent;
        isLocked = locked;

        if (Application.isPlaying)
        {
            RefreshLabels();
            UpdateVisualLockState();
        }
    }

    public void ConfigureAssets(
        TMP_FontAsset header,
        TMP_FontAsset body,
        Sprite keycap,
        Sprite skewFrame,
        Sprite skewMask,
        Sprite brushDivider)
    {
        headerFont = header;
        bodyFont = body;
        keycapSprite = keycap;
        skewFrameSprite = skewFrame;
        skewMaskSprite = skewMask;
        brushDividerSprite = brushDivider;

        if (Application.isPlaying)
        {
            ApplyVisualAssets();
            RefreshLabels();
        }
    }

    public void Unlock()
    {
        if (!isLocked) return;
        isLocked = false;
        RefreshLabels();
        UpdateVisualLockState();
    }

    /// <summary>
    /// Editor-safe 3D archway builder using persisted URP materials so portals look like
    /// monumental martial-arts stone gates with glowing veil & braziers.
    /// </summary>
    public void BuildArchwayForEditor(Material stoneMat, Material trimMat, Material veilMat)
    {
        Transform old = transform.Find("PortalArchVisuals");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        var root = new GameObject("PortalArchVisuals");
        root.transform.SetParent(transform, false);

        CreatePart(root.transform, "SteppedBase", new Vector3(0f, 0.10f, 0f), new Vector3(4.8f, 0.20f, 2.2f), stoneMat, collider: true);
        CreatePart(root.transform, "Pillar_L", new Vector3(-1.85f, 2.0f, 0f), new Vector3(0.68f, 3.8f, 0.85f), stoneMat, collider: true);
        CreatePart(root.transform, "Pillar_R", new Vector3( 1.85f, 2.0f, 0f), new Vector3(0.68f, 3.8f, 0.85f), stoneMat, collider: true);
        CreatePart(root.transform, "PillarTrim_L", new Vector3(-1.85f, 3.85f, 0f), new Vector3(0.86f, 0.24f, 1.02f), trimMat, collider: false);
        CreatePart(root.transform, "PillarTrim_R", new Vector3( 1.85f, 3.85f, 0f), new Vector3(0.86f, 0.24f, 1.02f), trimMat, collider: false);
        CreatePart(root.transform, "Lintel", new Vector3(0f, 4.10f, 0f), new Vector3(4.95f, 0.56f, 1.08f), stoneMat, collider: true);
        CreatePart(root.transform, "EaveCap", new Vector3(0f, 4.52f, 0f), new Vector3(5.50f, 0.28f, 1.48f), trimMat, collider: false);

        var veil = CreatePart(root.transform, "PortalVeil", new Vector3(0f, 2.02f, 0f), new Vector3(3.05f, 3.60f, 0.08f), veilMat, collider: false);
        veilRenderer = veil.GetComponent<Renderer>();
        veilRenderer.shadowCastingMode = ShadowCastingMode.Off;
        veilRenderer.receiveShadows = false;

        var lightGo = new GameObject("PortalAccentLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.35f, 0.85f);
        portalLight = lightGo.AddComponent<Light>();
        portalLight.type = LightType.Point;
        portalLight.color = accentColor;
        portalLight.range = 9.5f;
        portalLight.intensity = isLocked ? 0.6f : 3.4f;
        portalLight.shadows = LightShadows.None;
    }

    private static GameObject CreatePart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (!collider)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return go;
    }

    private void Awake()
    {
        ResolvePlayer();
        cachedCamera = Camera.main;
        EnsureNameplateUI();
        EnsurePromptUI();
        ApplyVisualAssets();
        RefreshLabels();
        UpdateVisualLockState();

        if (promptGroup != null) promptGroup.alpha = 0f;
        promptBlend = 0f;
    }

    private void OnEnable()
    {
        if (!ActivePortals.Contains(this)) ActivePortals.Add(this);
        GameSettingsService.OnSettingsChanged += RefreshLabels;
        LocalizationService.OnLanguageChanged += RefreshLabels;
        RefreshLabels();
    }

    private void OnDisable()
    {
        ActivePortals.Remove(this);
        GameSettingsService.OnSettingsChanged -= RefreshLabels;
        LocalizationService.OnLanguageChanged -= RefreshLabels;
    }

    private void Update()
    {
        if (isTransitioning) return;
        if (playerTransform == null) ResolvePlayer();

        UpdateProximity();
        UpdatePromptVisuals();
        UpdatePortalPulse();
        PollInteractInput();
    }

    private void LateUpdate()
    {
        UpdateBillboardTransforms();
    }

    private void ResolvePlayer()
    {
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            return;
        }
        var go = GameObject.FindGameObjectWithTag("Player");
        if (go != null) playerTransform = go.transform;
    }

    private void UpdateProximity()
    {
        if (playerTransform == null)
        {
            IsPlayerInRange = false;
            return;
        }
        Vector3 d = playerTransform.position - transform.position;
        IsPlayerInRange = (d.x * d.x + d.z * d.z) <= interactRadius * interactRadius && Mathf.Abs(d.y) <= maxVerticalDistance;
    }

    private bool IsClosestPortal()
    {
        if (!IsPlayerInRange || playerTransform == null) return false;
        Vector3 myD = playerTransform.position - transform.position;
        float mySq = myD.x * myD.x + myD.z * myD.z;
        for (int i = 0; i < ActivePortals.Count; i++)
        {
            var other = ActivePortals[i];
            if (other == null || other == this || !other.IsPlayerInRange) continue;
            Vector3 d = playerTransform.position - other.transform.position;
            if (d.x * d.x + d.z * d.z < mySq - 0.001f) return false;
        }
        return true;
    }

    private bool IsBlockedByOverlay()
    {
        return PauseMenuController.IsPaused
            || PlayerController.IsInventoryOpenAny
            || MasterNpcDialogueUI.IsOpen
            || MasterSkillLearnUI.IsOpen
            || AccessoryUpgradeUI.IsOpen
            || BossCinematicDirector.BlocksPause;
    }

    private void UpdatePromptVisuals()
    {
        if (promptGroup == null) return;
        bool shouldShow = IsPlayerInRange && !IsBlockedByOverlay() && IsClosestPortal();
        promptBlend = Mathf.MoveTowards(promptBlend, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
        promptGroup.alpha = eased;
        if (promptRootRect != null)
        {
            promptRootRect.localScale = Vector3.one * (promptWorldScale * Mathf.Lerp(0.88f, 1f, eased));
        }
    }

    private void UpdatePortalPulse()
    {
        if (portalLight == null) return;
        float baseInt = isLocked ? 0.55f : 3.2f;
        portalLight.intensity = baseInt * (0.86f + 0.14f * Mathf.Sin(Time.time * 2.6f + transform.position.x));
    }

    private void UpdateVisualLockState()
    {
        if (portalLight != null)
        {
            portalLight.color = isLocked ? new Color(0.55f, 0.25f, 0.22f, 1f) : accentColor;
            portalLight.intensity = isLocked ? 0.55f : 3.2f;
        }
        if (veilRenderer != null)
        {
            veilRenderer.enabled = !isLocked;
        }
        if (promptFrameImg != null)
        {
            promptFrameImg.color = isLocked ? VermilionEmber : ZenithInkTheme.InkRimSubtle;
        }
    }

    private void PollInteractInput()
    {
        if (!IsPlayerInRange || IsBlockedByOverlay() || !IsClosestPortal()) return;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;

        var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
        bool pressed = interactAction != null
            ? interactAction.WasPressedThisFrame()
            : (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

        if (pressed)
        {
            TryTriggerTransition();
        }
    }

    public bool TryTriggerTransition(bool instant = false)
    {
        if (isTransitioning || string.IsNullOrEmpty(targetSceneName)) return false;

        if (isLocked)
        {
            UIAudioHooks.Play(UISound.Error);
            ZoneTitleBannerUI.ShowToast(LocalizationService.Get(lockedLocKey), string.Empty);
            return false;
        }

        isTransitioning = true;
        UIAudioHooks.PlayGameplaySfx("SFX_PortalEnter", 0.88f, 0.97f, 1.03f, UISound.Confirm);
        if (PlayerController.IsInventoryOpenAny) PlayerController.CloseActiveInventory();
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null) PauseMenuController.Instance.Resume();

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (instant || !isActiveAndEnabled)
        {
            SceneManager.LoadScene(targetSceneName);
        }
        else
        {
            StartCoroutine(FadeAndLoadRoutine());
        }
        return true;
    }

    private IEnumerator FadeAndLoadRoutine()
    {
        var fadeGo = new GameObject("StageTransitionFade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        var c = fadeGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 200;
        var cg = fadeGo.GetComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = true;
        var img = fadeGo.AddComponent<Image>();
        img.color = new Color(0.02f, 0.02f, 0.025f, 1f);
        var rt = fadeGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.28f)
        {
            cg.alpha = Mathf.Clamp01(t);
            yield return null;
        }
        cg.alpha = 1f;
        SceneManager.LoadScene(targetSceneName);
    }

    public void RefreshLabels()
    {
        if (nameplateTitle != null) nameplateTitle.text = LocalizationService.Get(titleLocKey);
        if (nameplateSubtitle != null) nameplateSubtitle.text = LocalizationService.Get(subtitleLocKey);
        if (promptKeyLabel != null) promptKeyLabel.text = KeybindRebindService.GetDisplayLabel("Interact", "E");
        if (promptActionLabel != null)
        {
            promptActionLabel.text = LocalizationService.Get(isLocked ? lockedLocKey : actionLocKey);
            promptActionLabel.color = isLocked ? new Color(0.86f, 0.56f, 0.52f, 1f) : BoneIvory;
        }
        if (nameplateDivider != null) nameplateDivider.color = ZenithInkTheme.Vermilion;
    }

    private void UpdateBillboardTransforms()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;

        if (nameplateCanvas != null)
        {
            nameplateCanvas.transform.position = transform.position + Vector3.up * nameplateHeight;
            if (cachedCamera != null) nameplateCanvas.transform.rotation = cachedCamera.transform.rotation;

            float targetAlpha = 1f;
            if (IsBlockedByOverlay()) targetAlpha = 0f;
            else if (playerTransform != null && nameplateVisibleRadius > 0f)
            {
                float dist = Vector3.Distance(playerTransform.position, transform.position);
                targetAlpha = 1f - Mathf.Clamp01((dist - nameplateVisibleRadius * 0.72f) / (nameplateVisibleRadius * 0.28f));
            }
            nameplateBlend = Mathf.MoveTowards(nameplateBlend, targetAlpha, Time.unscaledDeltaTime * 8f);
            if (nameplateGroup != null) nameplateGroup.alpha = nameplateBlend;
        }

        if (promptCanvas != null)
        {
            Vector3 anchor = transform.position + Vector3.up * promptHeight;
            if (cachedCamera != null)
            {
                Vector3 toCam = cachedCamera.transform.position - anchor;
                toCam.y = 0f;
                Vector3 offset = toCam.sqrMagnitude > 0.0001f ? toCam.normalized * promptCameraOffset : Vector3.zero;
                promptCanvas.transform.position = anchor + offset;
                promptCanvas.transform.rotation = cachedCamera.transform.rotation;
            }
            else
            {
                promptCanvas.transform.position = anchor;
            }
        }
    }

    private void EnsureNameplateUI()
    {
        Transform existing = transform.Find("StagePortalNameplate");
        if (existing != null)
        {
            nameplateCanvas = existing.GetComponent<Canvas>();
            nameplateGroup = existing.GetComponent<CanvasGroup>();
            nameplateTitle = existing.Find("TitleText")?.GetComponent<TMP_Text>();
            nameplateSubtitle = existing.Find("SubText")?.GetComponent<TMP_Text>();
            nameplateDivider = existing.Find("Divider")?.GetComponent<Image>();
            return;
        }

        var go = new GameObject("StagePortalNameplate", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * nameplateHeight;
        nameplateCanvas = go.GetComponent<Canvas>();
        nameplateCanvas.renderMode = RenderMode.WorldSpace;
        nameplateCanvas.sortingOrder = 10;

        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(640f, 122f);
        rect.localScale = Vector3.one * nameplateWorldScale;

        nameplateGroup = go.GetComponent<CanvasGroup>();
        nameplateGroup.interactable = false;
        nameplateGroup.blocksRaycasts = false;

        var titleRt = CreateRect("TitleText", rect);
        titleRt.anchorMin = new Vector2(0f, 0.36f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.offsetMin = Vector2.zero;
        titleRt.offsetMax = Vector2.zero;
        var titleTmp = titleRt.gameObject.AddComponent<TextMeshProUGUI>();
        titleTmp.fontSize = 40f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.characterSpacing = 3.5f;
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.color = ZenithInkTheme.CinderWhite;
        titleTmp.raycastTarget = false;
        nameplateTitle = titleTmp;

        var divRt = CreateRect("Divider", rect);
        divRt.anchorMin = new Vector2(0.14f, 0.35f);
        divRt.anchorMax = new Vector2(0.86f, 0.35f);
        divRt.sizeDelta = new Vector2(0f, 5f);
        nameplateDivider = divRt.gameObject.AddComponent<Image>();
        nameplateDivider.color = ZenithInkTheme.Vermilion;
        nameplateDivider.raycastTarget = false;
        if (brushDividerSprite != null) nameplateDivider.sprite = brushDividerSprite;

        var subRt = CreateRect("SubText", rect);
        subRt.anchorMin = new Vector2(0f, 0f);
        subRt.anchorMax = new Vector2(1f, 0.34f);
        subRt.offsetMin = Vector2.zero;
        subRt.offsetMax = Vector2.zero;
        var subTmp = subRt.gameObject.AddComponent<TextMeshProUGUI>();
        subTmp.fontSize = 22f;
        subTmp.alignment = TextAlignmentOptions.Center;
        subTmp.color = BoneIvory;
        subTmp.raycastTarget = false;
        nameplateSubtitle = subTmp;
    }

    private void EnsurePromptUI()
    {
        Transform existing = transform.Find("StagePortalPrompt");
        if (existing != null)
        {
            promptCanvas = existing.GetComponent<Canvas>();
            promptGroup = existing.GetComponent<CanvasGroup>();
            promptRootRect = existing.GetComponent<RectTransform>();
            promptKeyLabel = existing.Find("PromptCard/Keycap/KeyText")?.GetComponent<TMP_Text>();
            promptActionLabel = existing.Find("PromptCard/ActionText")?.GetComponent<TMP_Text>();
            promptFrameImg = existing.Find("PromptCard/Frame")?.GetComponent<Image>();
            return;
        }

        var go = new GameObject("StagePortalPrompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * promptHeight;
        promptCanvas = go.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 16;

        promptRootRect = go.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(600f, 76f);
        promptRootRect.localScale = Vector3.one * promptWorldScale;

        promptGroup = go.GetComponent<CanvasGroup>();
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;
        promptGroup.alpha = 0f;

        var cardRt = CreateRect("PromptCard", promptRootRect);
        Stretch(cardRt, 0f, 0f);
        var cardBg = cardRt.gameObject.AddComponent<Image>();
        ZenithInkTheme.ApplyInkCard(cardBg, InkObsidian);
        cardBg.raycastTarget = false;

        var frameRt = CreateRect("Frame", cardRt);
        Stretch(frameRt, 0f, 0f);
        promptFrameImg = frameRt.gameObject.AddComponent<Image>();
        promptFrameImg.color = ZenithInkTheme.InkRimSubtle;
        promptFrameImg.raycastTarget = false;
        if (skewFrameSprite != null) { promptFrameImg.sprite = skewFrameSprite; promptFrameImg.type = Image.Type.Sliced; }
        else promptFrameImg.enabled = false;

        var keyRt = CreateRect("Keycap", cardRt);
        keyRt.anchorMin = keyRt.anchorMax = keyRt.pivot = new Vector2(0f, 0.5f);
        keyRt.anchoredPosition = new Vector2(36f, 0f);
        keyRt.sizeDelta = new Vector2(48f, 48f);
        var keyBg = keyRt.gameObject.AddComponent<Image>();
        keyBg.color = SlateSurface;
        keyBg.raycastTarget = false;
        if (keycapSprite != null) { keyBg.sprite = keycapSprite; keyBg.type = Image.Type.Sliced; }

        var keyTxtRt = CreateRect("KeyText", keyRt);
        Stretch(keyTxtRt, 2f, 2f);
        var keyTmp = keyTxtRt.gameObject.AddComponent<TextMeshProUGUI>();
        keyTmp.fontSize = 26f;
        keyTmp.fontStyle = FontStyles.Bold;
        keyTmp.alignment = TextAlignmentOptions.Center;
        keyTmp.color = ZenithInkTheme.CinderWhite;
        keyTmp.raycastTarget = false;
        promptKeyLabel = keyTmp;

        var actRt = CreateRect("ActionText", cardRt);
        actRt.anchorMin = Vector2.zero;
        actRt.anchorMax = Vector2.one;
        actRt.offsetMin = new Vector2(100f, 4f);
        actRt.offsetMax = new Vector2(-34f, -4f);
        var actTmp = actRt.gameObject.AddComponent<TextMeshProUGUI>();
        actTmp.fontSize = 24f;
        actTmp.fontStyle = FontStyles.Bold;
        actTmp.alignment = TextAlignmentOptions.MidlineLeft;
        actTmp.color = BoneIvory;
        actTmp.textWrappingMode = TextWrappingModes.NoWrap;
        actTmp.overflowMode = TextOverflowModes.Ellipsis;
        actTmp.raycastTarget = false;
        promptActionLabel = actTmp;
    }

    private void ApplyVisualAssets()
    {
        if (nameplateTitle != null)
        {
            if (headerFont != null) nameplateTitle.font = headerFont;
            else ZenithInkTheme.ApplyFont(nameplateTitle, heading: true);
        }
        if (nameplateSubtitle != null)
        {
            if (bodyFont != null) nameplateSubtitle.font = bodyFont;
            else ZenithInkTheme.ApplyFont(nameplateSubtitle, heading: false);
        }
        if (promptKeyLabel != null)
        {
            if (bodyFont != null) promptKeyLabel.font = bodyFont;
            else ZenithInkTheme.ApplyFont(promptKeyLabel, heading: false);
        }
        if (promptActionLabel != null)
        {
            if (bodyFont != null) promptActionLabel.font = bodyFont;
            else ZenithInkTheme.ApplyFont(promptActionLabel, heading: false);
        }
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }
}
