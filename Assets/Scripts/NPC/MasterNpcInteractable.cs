using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Displays a floating world-space nameplate above the Master NPC and a proximity "[E] Nói chuyện" prompt.
/// </summary>
public class MasterNpcInteractable : MonoBehaviour
{
    [Header("NPC Identity & Prompt")]
    [SerializeField] private string npcTitle = "Sư phụ";
    [SerializeField] private string promptKeyText = "E";
    [SerializeField] private string promptActionText = "Nói chuyện";

    [Header("Proximity")]
    [SerializeField] private float interactRadius = 3.2f;
    [SerializeField] private float maxVerticalDistance = 3.0f;
    [SerializeField] private float nameplateVisibleRadius = 22f;
    [SerializeField] private float nameplateHeadOffset = 0.42f;
    [SerializeField] private float fallbackNameplateHeight = 2.45f;
    [SerializeField] private float nameplateWorldScale = 0.0055f;
    [SerializeField] private float promptCameraOffset = 0.36f;
    [SerializeField] private float fallbackPromptHeight = 1.25f;
    [SerializeField] private float promptWorldScale = 0.0043f;

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite skewMaskSprite;
    [SerializeField] private Sprite brushDividerSprite;

    public event Action OnInteractRequested;

    public bool IsPlayerInRange { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;
    public string NpcTitle => npcTitle;

    // Ink & Ember Design Tokens (UI_DESIGN_BIBLE.md)
    private static readonly Color InkObsidian = new Color(0.043f, 0.043f, 0.055f, 0.90f);
    private static readonly Color SlateSurface = new Color(0.086f, 0.086f, 0.110f, 0.95f);
    private static readonly Color BoneIvory = new Color(0.937f, 0.914f, 0.867f, 1.00f);
    private static readonly Color ForgedGold = new Color(0.898f, 0.663f, 0.235f, 1.00f);

    private Transform playerTransform;
    private Transform headBone;
    private Transform chestBone;
    private Camera cachedCamera;

    private Canvas nameplateCanvas;
    private CanvasGroup nameplateGroup;
    private TMP_Text nameplateText;
    private TMP_Text nameplateShadowText;

    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;
    private TMP_Text promptActionShadowLabel;

    private bool interactionSuppressed;
    private float promptBlend;
    private float nameplateBlend = 1f;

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
        }
    }

    public void SetInteractionSuppressed(bool suppressed)
    {
        interactionSuppressed = suppressed;
    }

    private void Awake()
    {
        ResolveReferences();
        EnsureNameplateUI();
        EnsurePromptUI();
        ApplyVisualAssets();

        if (promptGroup != null)
        {
            promptGroup.alpha = 0f;
        }
        promptBlend = 0f;
        RefreshLocalizedTexts();
    }

    private void OnEnable()
    {
        GameSettingsService.OnSettingsChanged += RefreshLocalizedTexts;
        LocalizationService.OnLanguageChanged += RefreshLocalizedTexts;
        RefreshLocalizedTexts();
    }

    private void OnDisable()
    {
        GameSettingsService.OnSettingsChanged -= RefreshLocalizedTexts;
        LocalizationService.OnLanguageChanged -= RefreshLocalizedTexts;
    }

    private void RefreshInteractKeyLabel()
    {
        string display = KeybindRebindService.GetDisplayLabel("Interact", promptKeyText);
        if (!string.IsNullOrEmpty(display) && promptKeyLabel != null)
        {
            promptKeyLabel.text = display;
        }
    }

    public void RefreshLocalizedTexts()
    {
        string masterName = LocalizationService.TryGet("npcMasterName", out string locName) ? locName : npcTitle;
        string speakAction = LocalizationService.TryGet("npcSpeak", out string locSpeak) ? locSpeak : promptActionText;

        if (nameplateText != null) nameplateText.text = masterName;
        if (nameplateShadowText != null) nameplateShadowText.text = masterName;
        if (promptActionLabel != null) promptActionLabel.text = speakAction;
        if (promptActionShadowLabel != null) promptActionShadowLabel.text = speakAction;
        RefreshInteractKeyLabel();
    }

    private void Update()
    {
        if (playerTransform == null)
        {
            ResolvePlayer();
        }

        UpdateProximityState();
        UpdatePromptVisuals();
        HandleInteractInput();
    }

    private void LateUpdate()
    {
        UpdateNameplateTransformAndFade();
        UpdatePromptBillboardTransform();
    }

    private void ResolveReferences()
    {
        ResolvePlayer();
        Animator anim = GetComponent<Animator>();
        if (anim != null && anim.isHuman)
        {
            headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            chestBone = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chestBone == null)
            {
                chestBone = anim.GetBoneTransform(HumanBodyBones.Spine);
            }
        }
        cachedCamera = Camera.main;
    }

    private void ResolvePlayer()
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            return;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void UpdateProximityState()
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

    private void UpdatePromptVisuals()
    {
        if (promptGroup == null) return;

        bool shouldShow = IsPlayerInRange && !interactionSuppressed && !PauseMenuController.IsPaused;
        float target = shouldShow ? 1f : 0f;
        promptBlend = Mathf.MoveTowards(promptBlend, target, Time.unscaledDeltaTime * 9f);

        float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
        promptGroup.alpha = eased;

        if (promptRootRect != null)
        {
            float scaleMul = Mathf.Lerp(0.88f, 1f, eased);
            promptRootRect.localScale = Vector3.one * (promptWorldScale * scaleMul);
        }
    }

    private void UpdatePromptBillboardTransform()
    {
        if (promptCanvas == null) return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
        }

        Vector3 torsoAnchor = chestBone != null
            ? new Vector3(transform.position.x, chestBone.position.y, transform.position.z)
            : transform.position + Vector3.up * fallbackPromptHeight;

        if (cachedCamera != null)
        {
            Vector3 toCam = cachedCamera.transform.position - torsoAnchor;
            toCam.y = 0f;
            Vector3 forwardOffset = toCam.sqrMagnitude > 0.0001f
                ? toCam.normalized * promptCameraOffset
                : -cachedCamera.transform.forward * promptCameraOffset;

            promptCanvas.transform.position = torsoAnchor + forwardOffset;
            promptCanvas.transform.rotation = cachedCamera.transform.rotation;
        }
        else
        {
            promptCanvas.transform.position = torsoAnchor + transform.forward * promptCameraOffset;
        }
    }

    private void HandleInteractInput()
    {
        if (!IsPlayerInRange || interactionSuppressed || PauseMenuController.IsPaused) return;
        if (PlayerController.IsInventoryOpenAny) return;

        var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
        bool pressed = interactAction != null
            ? interactAction.WasPressedThisFrame()
            : (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

        if (pressed)
        {
            UIAudioHooks.Play(UISound.Confirm);
            OnInteractRequested?.Invoke();
        }
    }

    private void UpdateNameplateTransformAndFade()
    {
        if (nameplateCanvas == null) return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
        }

        Vector3 anchorPos = headBone != null
            ? new Vector3(transform.position.x, headBone.position.y + nameplateHeadOffset, transform.position.z)
            : transform.position + Vector3.up * fallbackNameplateHeight;

        Transform npTrans = nameplateCanvas.transform;
        npTrans.position = anchorPos;

        if (cachedCamera != null)
        {
            npTrans.rotation = cachedCamera.transform.rotation;
        }

        float targetAlpha = 1f;
        if (PauseMenuController.IsPaused)
        {
            targetAlpha = 0f;
        }
        else if (playerTransform != null && nameplateVisibleRadius > 0f)
        {
            float dist = Vector3.Distance(playerTransform.position, transform.position);
            targetAlpha = 1f - Mathf.Clamp01((dist - nameplateVisibleRadius * 0.72f) / (nameplateVisibleRadius * 0.28f));
        }

        nameplateBlend = Mathf.MoveTowards(nameplateBlend, targetAlpha, Time.unscaledDeltaTime * 8f);
        if (nameplateGroup != null)
        {
            nameplateGroup.alpha = nameplateBlend;
        }
    }

    private void EnsureNameplateUI()
    {
        Transform existing = transform.Find("SuFuNameplateCanvas");
        if (existing != null)
        {
            nameplateCanvas = existing.GetComponent<Canvas>();
            nameplateGroup = existing.GetComponent<CanvasGroup>();
            nameplateText = existing.Find("NameText")?.GetComponent<TMP_Text>() ?? existing.GetComponentInChildren<TMP_Text>(true);
            nameplateShadowText = existing.Find("NameShadow")?.GetComponent<TMP_Text>();
            return;
        }

        GameObject canvasObj = new GameObject("SuFuNameplateCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = Vector3.up * fallbackNameplateHeight;

        nameplateCanvas = canvasObj.AddComponent<Canvas>();
        nameplateCanvas.renderMode = RenderMode.WorldSpace;
        nameplateCanvas.sortingOrder = 10;

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(360f, 80f);
        canvasRect.localScale = Vector3.one * nameplateWorldScale;

        nameplateGroup = canvasObj.AddComponent<CanvasGroup>();
        nameplateGroup.interactable = false;
        nameplateGroup.blocksRaycasts = false;

        // Clean floating title text: "Sư phụ" + crisp offset shadow (avoids SDF outline shader artifacts)
        GameObject shadowObj = CreateUiElement("NameShadow", canvasRect);
        RectTransform shadowRect = shadowObj.GetComponent<RectTransform>();
        StretchFull(shadowRect, 0f, 0f);
        shadowRect.localPosition = new Vector3(2f, -2f, 0.5f);

        TextMeshProUGUI shadowTmp = shadowObj.AddComponent<TextMeshProUGUI>();
        shadowTmp.text = npcTitle;
        shadowTmp.fontSize = 48f;
        shadowTmp.fontStyle = FontStyles.Bold;
        shadowTmp.alignment = TextAlignmentOptions.Center;
        shadowTmp.color = new Color(0f, 0f, 0f, 0.80f);
        shadowTmp.raycastTarget = false;
        nameplateShadowText = shadowTmp;

        GameObject textObj = CreateUiElement("NameText", canvasRect);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        StretchFull(textRect, 0f, 0f);
        textRect.localPosition = new Vector3(0f, 0f, -0.5f);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = npcTitle;
        tmp.fontSize = 48f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        nameplateText = tmp;
    }

    private void EnsurePromptUI()
    {
        Transform existing = transform.Find("SuFuInteractPromptCanvas");
        if (existing != null)
        {
            promptCanvas = existing.GetComponent<Canvas>();
            promptGroup = existing.GetComponent<CanvasGroup>();
            promptRootRect = existing.GetComponent<RectTransform>();
            Transform card = existing.Find("PromptRow");
            if (card != null)
            {
                Transform keyObj = card.Find("KeycapBorder/KeycapFill/KeyText");
                Transform actObj = card.Find("ActionText");
                Transform actShadowObj = card.Find("ActionShadow");
                if (keyObj != null) promptKeyLabel = keyObj.GetComponent<TMP_Text>();
                if (actObj != null) promptActionLabel = actObj.GetComponent<TMP_Text>();
                if (actShadowObj != null) promptActionShadowLabel = actShadowObj.GetComponent<TMP_Text>();
            }
            return;
        }

        GameObject canvasObj = new GameObject("SuFuInteractPromptCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = Vector3.up * fallbackPromptHeight + Vector3.forward * promptCameraOffset;

        promptCanvas = canvasObj.AddComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 15;

        promptRootRect = canvasObj.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(280f, 58f);
        promptRootRect.localScale = Vector3.one * promptWorldScale;

        promptGroup = canvasObj.AddComponent<CanvasGroup>();
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;
        promptGroup.alpha = 0f;

        // Clean floating row (no outer backdrop card)
        GameObject rowObj = CreateUiElement("PromptRow", promptRootRect);
        RectTransform rowRect = rowObj.GetComponent<RectTransform>();
        StretchFull(rowRect, 0f, 0f);

        // White-filled square with crisp black border
        GameObject keyBorderObj = CreateUiElement("KeycapBorder", rowRect);
        RectTransform keyBorderRect = keyBorderObj.GetComponent<RectTransform>();
        keyBorderRect.anchorMin = new Vector2(0f, 0.5f);
        keyBorderRect.anchorMax = new Vector2(0f, 0.5f);
        keyBorderRect.pivot = new Vector2(0.5f, 0.5f);
        keyBorderRect.anchoredPosition3D = new Vector3(36f, 0f, 0f);
        keyBorderRect.sizeDelta = new Vector2(44f, 44f);

        Image borderImg = keyBorderObj.AddComponent<Image>();
        borderImg.color = Color.black;
        borderImg.raycastTarget = false;

        GameObject keyFillObj = CreateUiElement("KeycapFill", keyBorderRect);
        RectTransform keyFillRect = keyFillObj.GetComponent<RectTransform>();
        StretchFull(keyFillRect, 3f, 3f);
        keyFillRect.localPosition = new Vector3(0f, 0f, -0.5f);

        Image fillImg = keyFillObj.AddComponent<Image>();
        fillImg.color = Color.white;
        fillImg.raycastTarget = false;

        GameObject keyTextObj = CreateUiElement("KeyText", keyFillRect);
        RectTransform keyTextRect = keyTextObj.GetComponent<RectTransform>();
        StretchFull(keyTextRect, 0f, 0f);
        keyTextRect.localPosition = new Vector3(0f, 0f, -0.5f);

        TextMeshProUGUI keyTmp = keyTextObj.AddComponent<TextMeshProUGUI>();
        keyTmp.text = promptKeyText;
        keyTmp.fontSize = 27f;
        keyTmp.fontStyle = FontStyles.Bold;
        keyTmp.alignment = TextAlignmentOptions.Center;
        keyTmp.color = Color.black;
        keyTmp.raycastTarget = false;
        promptKeyLabel = keyTmp;

        // Clean "Nói chuyện" text to the right of the square + offset shadow
        GameObject actionShadowObj = CreateUiElement("ActionShadow", rowRect);
        RectTransform actionShadowRect = actionShadowObj.GetComponent<RectTransform>();
        actionShadowRect.anchorMin = new Vector2(0f, 0f);
        actionShadowRect.anchorMax = new Vector2(1f, 1f);
        actionShadowRect.offsetMin = new Vector2(72f, 0f);
        actionShadowRect.offsetMax = new Vector2(-2f, -4f);
        actionShadowRect.localPosition = new Vector3(actionShadowRect.localPosition.x, actionShadowRect.localPosition.y, 0.5f);

        TextMeshProUGUI actionShadowTmp = actionShadowObj.AddComponent<TextMeshProUGUI>();
        actionShadowTmp.text = promptActionText;
        actionShadowTmp.fontSize = 31f;
        actionShadowTmp.fontStyle = FontStyles.Bold;
        actionShadowTmp.alignment = TextAlignmentOptions.MidlineLeft;
        actionShadowTmp.color = new Color(0f, 0f, 0f, 0.85f);
        actionShadowTmp.raycastTarget = false;
        promptActionShadowLabel = actionShadowTmp;

        GameObject actionObj = CreateUiElement("ActionText", rowRect);
        RectTransform actionRect = actionObj.GetComponent<RectTransform>();
        actionRect.anchorMin = new Vector2(0f, 0f);
        actionRect.anchorMax = new Vector2(1f, 1f);
        actionRect.offsetMin = new Vector2(70f, 2f);
        actionRect.offsetMax = new Vector2(-4f, -2f);
        actionRect.localPosition = new Vector3(actionRect.localPosition.x, actionRect.localPosition.y, -0.5f);

        TextMeshProUGUI actionTmp = actionObj.AddComponent<TextMeshProUGUI>();
        actionTmp.text = promptActionText;
        actionTmp.fontSize = 31f;
        actionTmp.fontStyle = FontStyles.Bold;
        actionTmp.alignment = TextAlignmentOptions.MidlineLeft;
        actionTmp.color = Color.white;
        actionTmp.raycastTarget = false;
        promptActionLabel = actionTmp;
    }

    private void ApplyVisualAssets()
    {
        string masterName = LocalizationService.TryGet("npcMasterName", out string locName) ? locName : npcTitle;
        string speakAction = LocalizationService.TryGet("npcSpeak", out string locSpeak) ? locSpeak : promptActionText;

        if (nameplateText != null)
        {
            nameplateText.text = masterName;
            if (headerFont != null) nameplateText.font = headerFont;
        }
        if (nameplateShadowText != null)
        {
            nameplateShadowText.text = masterName;
            if (headerFont != null) nameplateShadowText.font = headerFont;
        }

        if (promptKeyLabel != null)
        {
            promptKeyLabel.text = KeybindRebindService.GetDisplayLabel("Interact", promptKeyText);
            if (bodyFont != null) promptKeyLabel.font = bodyFont;
        }

        if (promptActionLabel != null)
        {
            promptActionLabel.text = speakAction;
            if (bodyFont != null) promptActionLabel.font = bodyFont;
        }
        if (promptActionShadowLabel != null)
        {
            promptActionShadowLabel.text = speakAction;
            if (bodyFont != null) promptActionShadowLabel.font = bodyFont;
        }
    }

    private static GameObject CreateUiElement(string name, RectTransform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }
}
