using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Interactable volcanic archway in the Training Dojo (ZenithUnity) that transitions
/// the player cleanly into LavaBossArena when they approach and press Interact.
/// </summary>
public sealed class BossArenaPortalInteractable : MonoBehaviour
{
    [Header("Transition")]
    [SerializeField] private string targetSceneName = "LavaBossArena";

    [Header("Proximity & World UI")]
    [SerializeField] private float interactRadius = 3.2f;
    [SerializeField] private float maxVerticalDistance = 3.0f;
    [SerializeField] private float nameplateVisibleRadius = 24f;
    [SerializeField] private float nameplateHeight = 4.45f;
    [SerializeField] private float promptHeight = 1.85f;
    [SerializeField] private float promptCameraOffset = 0.55f;
    [SerializeField] private float nameplateWorldScale = 0.0062f;
    [SerializeField] private float promptWorldScale = 0.0046f;

    [Header("Ink & Ember UI Assets")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite skewMaskSprite;
    [SerializeField] private Sprite brushDividerSprite;

    // Ink & Ember Design Tokens
    private static readonly Color InkObsidian = new Color(0.043f, 0.043f, 0.055f, 0.92f);
    private static readonly Color SlateSurface = new Color(0.086f, 0.086f, 0.110f, 0.94f);
    private static readonly Color BoneIvory = new Color(0.937f, 0.914f, 0.867f, 1.00f);
    private static readonly Color AshMuted = new Color(0.557f, 0.533f, 0.494f, 1.00f);
    private static readonly Color VermilionEmber = new Color(0.878f, 0.227f, 0.141f, 1.00f);
    private static readonly Color ForgedGold = new Color(0.898f, 0.663f, 0.235f, 1.00f);

    private Transform playerTransform;
    private Camera cachedCamera;

    private Canvas nameplateCanvas;
    private CanvasGroup nameplateGroup;
    private TMP_Text nameplateTitle;
    private TMP_Text nameplateSubtitle;

    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;

    private float promptBlend;
    private float nameplateBlend = 1f;
    private bool isTransitioning;

    public string TargetSceneName => targetSceneName;
    public float InteractRadius => interactRadius;
    public bool IsPlayerInRange { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;
    public string CurrentKeyDisplay => promptKeyLabel != null ? promptKeyLabel.text : KeybindRebindService.GetDisplayLabel("Interact", "E");
    public string CurrentActionDisplay => promptActionLabel != null ? promptActionLabel.text : LocalizationService.Get("portalChallenge");

    public void ConfigureAssets(
        TMP_FontAsset headerFontAsset,
        TMP_FontAsset bodyFontAsset,
        Sprite keycap,
        Sprite skewFrame,
        Sprite skewMask,
        Sprite brushDivider)
    {
        headerFont = headerFontAsset;
        bodyFont = bodyFontAsset;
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

    private void Awake()
    {
        ResolvePlayer();
        cachedCamera = Camera.main;
        EnsureNameplateUI();
        EnsurePromptUI();
        ApplyVisualAssets();
        RefreshLabels();

        if (promptGroup != null) promptGroup.alpha = 0f;
        promptBlend = 0f;
    }

    private void OnEnable()
    {
        GameSettingsService.OnSettingsChanged += RefreshLabels;
        LocalizationService.OnLanguageChanged += RefreshLabels;
        RefreshLabels();
    }

    private void OnDisable()
    {
        GameSettingsService.OnSettingsChanged -= RefreshLabels;
        LocalizationService.OnLanguageChanged -= RefreshLabels;
    }

    private void Update()
    {
        if (isTransitioning) return;

        if (playerTransform == null)
        {
            ResolvePlayer();
        }

        UpdateProximity();
        UpdatePromptVisuals();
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

        Vector3 delta = playerTransform.position - transform.position;
        float planarDistSq = delta.x * delta.x + delta.z * delta.z;
        float vertDist = Mathf.Abs(delta.y);
        IsPlayerInRange = planarDistSq <= interactRadius * interactRadius && vertDist <= maxVerticalDistance;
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

        bool shouldShow = IsPlayerInRange && !IsBlockedByOverlay();
        promptBlend = Mathf.MoveTowards(promptBlend, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
        promptGroup.alpha = eased;

        if (promptRootRect != null)
        {
            float scaleMul = Mathf.Lerp(0.88f, 1f, eased);
            promptRootRect.localScale = Vector3.one * (promptWorldScale * scaleMul);
        }
    }

    private void PollInteractInput()
    {
        if (!IsPlayerInRange || IsBlockedByOverlay()) return;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;

        var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
        bool pressed = interactAction != null
            ? interactAction.WasPressedThisFrame()
            : (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

        if (pressed)
        {
            TriggerPortalTransition();
        }
    }

    public void TriggerPortalTransition()
    {
        if (isTransitioning || string.IsNullOrEmpty(targetSceneName)) return;
        isTransitioning = true;

        UIAudioHooks.PlayGameplaySfx("SFX_PortalEnter", 0.88f, 0.97f, 1.03f, UISound.Confirm);
        if (PlayerController.IsInventoryOpenAny) PlayerController.CloseActiveInventory();
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null) PauseMenuController.Instance.Resume();

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        SceneLoadingScreen.LoadScene(targetSceneName);
    }

    private void UpdateBillboardTransforms()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
        }

        if (nameplateCanvas != null)
        {
            nameplateCanvas.transform.position = transform.position + Vector3.up * nameplateHeight;
            if (cachedCamera != null) nameplateCanvas.transform.rotation = cachedCamera.transform.rotation;

            float targetAlpha = 1f;
            if (IsBlockedByOverlay())
            {
                targetAlpha = 0f;
            }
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
                Vector3 offset = toCam.sqrMagnitude > 0.0001f
                    ? toCam.normalized * promptCameraOffset
                    : -cachedCamera.transform.forward * promptCameraOffset;
                promptCanvas.transform.position = anchor + offset;
                promptCanvas.transform.rotation = cachedCamera.transform.rotation;
            }
            else
            {
                promptCanvas.transform.position = anchor + transform.forward * promptCameraOffset;
            }
        }
    }

    public void RefreshLabels()
    {
        if (nameplateTitle != null) nameplateTitle.text = LocalizationService.Get("portalName");
        if (nameplateSubtitle != null) nameplateSubtitle.text = LocalizationService.Get("portalSubtitle");
        if (promptKeyLabel != null) promptKeyLabel.text = KeybindRebindService.GetDisplayLabel("Interact", "E");
        if (promptActionLabel != null) promptActionLabel.text = LocalizationService.Get("portalChallenge");
    }

    private void EnsureNameplateUI()
    {
        Transform existing = transform.Find("PortalNameplateCanvas");
        if (existing != null)
        {
            nameplateCanvas = existing.GetComponent<Canvas>();
            nameplateGroup = existing.GetComponent<CanvasGroup>();
            nameplateTitle = existing.Find("TitleText")?.GetComponent<TMP_Text>();
            nameplateSubtitle = existing.Find("SubText")?.GetComponent<TMP_Text>();
            return;
        }

        var canvasObj = new GameObject("PortalNameplateCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = Vector3.up * nameplateHeight;

        nameplateCanvas = canvasObj.AddComponent<Canvas>();
        nameplateCanvas.renderMode = RenderMode.WorldSpace;
        nameplateCanvas.sortingOrder = 10;

        var rect = canvasObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(520f, 118f);
        rect.localScale = Vector3.one * nameplateWorldScale;

        nameplateGroup = canvasObj.AddComponent<CanvasGroup>();
        nameplateGroup.interactable = false;
        nameplateGroup.blocksRaycasts = false;

        var titleRect = CreateRect("TitleText", rect);
        titleRect.anchorMin = new Vector2(0f, 0.36f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = Vector2.zero;
        titleRect.offsetMax = Vector2.zero;
        var titleTmp = titleRect.gameObject.AddComponent<TextMeshProUGUI>();
        titleTmp.fontSize = 46f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.characterSpacing = 5f;
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.color = ForgedGold;
        titleTmp.raycastTarget = false;
        nameplateTitle = titleTmp;

        var divRect = CreateRect("Divider", rect);
        divRect.anchorMin = new Vector2(0.15f, 0.36f);
        divRect.anchorMax = new Vector2(0.85f, 0.36f);
        divRect.sizeDelta = new Vector2(0f, 6f);
        var divImg = divRect.gameObject.AddComponent<Image>();
        divImg.color = new Color(VermilionEmber.r, VermilionEmber.g, VermilionEmber.b, 0.85f);
        divImg.raycastTarget = false;
        if (brushDividerSprite != null) divImg.sprite = brushDividerSprite;

        var subRect = CreateRect("SubText", rect);
        subRect.anchorMin = new Vector2(0f, 0f);
        subRect.anchorMax = new Vector2(1f, 0.34f);
        subRect.offsetMin = Vector2.zero;
        subRect.offsetMax = Vector2.zero;
        var subTmp = subRect.gameObject.AddComponent<TextMeshProUGUI>();
        subTmp.fontSize = 24f;
        subTmp.fontStyle = FontStyles.Normal;
        subTmp.alignment = TextAlignmentOptions.Center;
        subTmp.color = BoneIvory;
        subTmp.raycastTarget = false;
        nameplateSubtitle = subTmp;
    }

    private void EnsurePromptUI()
    {
        Transform existing = transform.Find("PortalInteractPromptCanvas");
        if (existing != null)
        {
            promptCanvas = existing.GetComponent<Canvas>();
            promptGroup = existing.GetComponent<CanvasGroup>();
            promptRootRect = existing.GetComponent<RectTransform>();
            promptKeyLabel = existing.Find("PromptCard/Keycap/KeyText")?.GetComponent<TMP_Text>();
            promptActionLabel = existing.Find("PromptCard/ActionText")?.GetComponent<TMP_Text>();
            return;
        }

        var canvasObj = new GameObject("PortalInteractPromptCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = Vector3.up * promptHeight;

        promptCanvas = canvasObj.AddComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 16;

        promptRootRect = canvasObj.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(548f, 76f);
        promptRootRect.localScale = Vector3.one * promptWorldScale;

        promptGroup = canvasObj.AddComponent<CanvasGroup>();
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;
        promptGroup.alpha = 0f;

        // Slanted Ink & Ember card
        var cardRect = CreateRect("PromptCard", promptRootRect);
        Stretch(cardRect, 0f, 0f);
        var cardBg = cardRect.gameObject.AddComponent<Image>();
        cardBg.color = InkObsidian;
        cardBg.raycastTarget = false;
        if (skewMaskSprite != null)
        {
            cardBg.sprite = skewMaskSprite;
            cardBg.type = Image.Type.Sliced;
        }

        var frameRect = CreateRect("Frame", cardRect);
        Stretch(frameRect, 0f, 0f);
        var frameImg = frameRect.gameObject.AddComponent<Image>();
        frameImg.color = VermilionEmber;
        frameImg.raycastTarget = false;
        if (skewFrameSprite != null)
        {
            frameImg.sprite = skewFrameSprite;
            frameImg.type = Image.Type.Sliced;
        }
        else
        {
            frameImg.enabled = false;
        }

        var keyRect = CreateRect("Keycap", cardRect);
        keyRect.anchorMin = new Vector2(0f, 0.5f);
        keyRect.anchorMax = new Vector2(0f, 0.5f);
        keyRect.pivot = new Vector2(0f, 0.5f);
        keyRect.anchoredPosition = new Vector2(36f, 0f);
        keyRect.sizeDelta = new Vector2(48f, 48f);
        var keyBg = keyRect.gameObject.AddComponent<Image>();
        keyBg.color = SlateSurface;
        keyBg.raycastTarget = false;
        if (keycapSprite != null)
        {
            keyBg.sprite = keycapSprite;
            keyBg.type = Image.Type.Sliced;
        }

        var keyTextRect = CreateRect("KeyText", keyRect);
        Stretch(keyTextRect, 2f, 2f);
        var keyTmp = keyTextRect.gameObject.AddComponent<TextMeshProUGUI>();
        keyTmp.fontSize = 26f;
        keyTmp.fontStyle = FontStyles.Bold;
        keyTmp.alignment = TextAlignmentOptions.Center;
        keyTmp.color = ForgedGold;
        keyTmp.raycastTarget = false;
        promptKeyLabel = keyTmp;

        var actionRect = CreateRect("ActionText", cardRect);
        actionRect.anchorMin = Vector2.zero;
        actionRect.anchorMax = Vector2.one;
        actionRect.offsetMin = new Vector2(100f, 4f);
        actionRect.offsetMax = new Vector2(-36f, -4f);
        var actionTmp = actionRect.gameObject.AddComponent<TextMeshProUGUI>();
        actionTmp.fontSize = 26f;
        actionTmp.fontStyle = FontStyles.Bold;
        actionTmp.alignment = TextAlignmentOptions.MidlineLeft;
        actionTmp.color = BoneIvory;
        actionTmp.textWrappingMode = TextWrappingModes.NoWrap;
        actionTmp.overflowMode = TextOverflowModes.Ellipsis;
        actionTmp.raycastTarget = false;
        promptActionLabel = actionTmp;
    }

    private void ApplyVisualAssets()
    {
        if (nameplateTitle != null && headerFont != null) nameplateTitle.font = headerFont;
        if (nameplateSubtitle != null && bodyFont != null) nameplateSubtitle.font = bodyFont;
        if (promptKeyLabel != null && bodyFont != null) promptKeyLabel.font = bodyFont;
        if (promptActionLabel != null && bodyFont != null) promptActionLabel.font = bodyFont;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }
}
