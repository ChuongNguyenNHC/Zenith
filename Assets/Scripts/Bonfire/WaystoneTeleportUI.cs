using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Minecraft-style Waystone fast-travel & rest UI styled in Ink & Ember
/// (transparent obsidian black, ink splash backing, CormorantGaramond/BeVietnamPro SDF, zero gold/orange borders).
/// </summary>
public sealed class WaystoneTeleportUI : MonoBehaviour
{
    public static WaystoneTeleportUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    private sealed class RowEntry
    {
        public BonfireDefinition Def;
        public Button Button;
        public Image CardBg;
        public Image BorderImg;
        public Image SealImg;
        public TMP_Text TitleText;
        public TMP_Text SubtitleText;
        public TMP_Text BadgeText;
    }

    private BonfireWaystoneInteractable currentBonfire;
    private string selectedBonfireId = string.Empty;
    private bool isOpen;
    private bool teleportInFlight;
    private bool changedTimeScale;
    private bool hadPauseControllerState;
    private bool pauseControllerWasEnabled;
    private ThirdPersonCamera cachedThirdPersonCamera;
    private bool thirdPersonCameraWasEnabled;

    private Canvas rootCanvas;
    private Image backdropImage;
    private Image inkFrameImage;
    private Image headerSealImage;
    private Image dividerImage;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private TMP_Text summaryText;
    private TMP_Text statusBannerText;
    private RectTransform listContent;
    private Button restButton;
    private Button teleportButton;
    private Button closeButton;

    private readonly List<RowEntry> rows = new List<RowEntry>();
    private readonly List<GameObject> sectionHeaders = new List<GameObject>();
    private readonly List<BonfireRegion> sectionHeaderRegions = new List<BonfireRegion>();

    public TMP_Text TitleText => titleText;
    public TMP_Text SubtitleText => subtitleText;
    public TMP_Text StatusBannerText => statusBannerText;
    public Button RestButton => restButton;
    public Button TeleportButton => teleportButton;
    public Button CloseButton => closeButton;
    public int RowCount => rows.Count;
    public string SelectedBonfireId => selectedBonfireId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticInstance()
    {
        Instance = null;
    }

    public static WaystoneTeleportUI EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<WaystoneTeleportUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }
        var go = new GameObject("ZenithWaystoneTeleportUI");
        return go.AddComponent<WaystoneTeleportUI>();
    }

    public static void OpenForBonfire(BonfireWaystoneInteractable bonfire)
    {
        var ui = EnsureInstance();
        ui.Open(bonfire);
    }

    public Button GetDestinationButton(string bonfireId)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.Equals(rows[i].Def.Id, bonfireId, StringComparison.OrdinalIgnoreCase))
            {
                return rows[i].Button;
            }
        }
        return null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildCanvas();
        if (rootCanvas != null) rootCanvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshUI;
        GameSettingsService.OnSettingsChanged += RefreshUI;
        BonfireCheckpointService.OnBonfireStateChanged += RefreshUI;
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshUI;
        GameSettingsService.OnSettingsChanged -= RefreshUI;
        BonfireCheckpointService.OnBonfireStateChanged -= RefreshUI;
    }

    private void OnDestroy()
    {
        if (isOpen) RestoreModalIsolation();
        if (Instance == this) Instance = null;
    }

    public void Open(BonfireWaystoneInteractable bonfire)
    {
        if (rootCanvas == null) BuildCanvas();

        teleportInFlight = false;
        currentBonfire = bonfire;
        selectedBonfireId = bonfire != null ? bonfire.BonfireId : BonfireCheckpointService.ActiveBonfireId;

        if (!isOpen)
        {
            ApplyModalIsolation();
            isOpen = true;
        }

        rootCanvas.gameObject.SetActive(true);
        RefreshUI();
        UIAudioHooks.Play(UISound.PauseOpen);
    }

    public void Close()
    {
        if (!isOpen) return;
        teleportInFlight = false;
        isOpen = false;
        if (rootCanvas != null) rootCanvas.gameObject.SetActive(false);
        RestoreModalIsolation();
        UIAudioHooks.Play(UISound.PauseClose);
    }

    public void RefreshUI()
    {
        if (rootCanvas == null) return;

        bool isEn = BonfireLocalization.IsEnglish;
        if (titleText != null) titleText.text = BonfireLocalization.Get("uiTitle");
        if (subtitleText != null) subtitleText.text = BonfireLocalization.Get("uiSubtitle");
        if (summaryText != null)
        {
            summaryText.text = BonfireLocalization.Format("summaryUnlocked",
                BonfireCheckpointService.UnlockedCount, BonfireCatalog.All.Length);
        }

        SetButtonLabel(restButton, BonfireLocalization.Get("btnRest"));
        SetButtonLabel(teleportButton, BonfireLocalization.Get("btnTeleport"));
        SetButtonLabel(closeButton, BonfireLocalization.Get("btnClose"));

        for (int i = 0; i < sectionHeaders.Count && i < sectionHeaderRegions.Count; i++)
        {
            var txt = sectionHeaders[i].GetComponentInChildren<TMP_Text>(true);
            if (txt != null) txt.text = GetRegionLabel(sectionHeaderRegions[i]);
        }

        bool blocked = BonfireCheckpointService.IsInteractionBlocked(out string blockKey);
        if (statusBannerText != null)
        {
            if (blocked)
            {
                statusBannerText.text = BonfireLocalization.Get(blockKey);
                statusBannerText.color = BonfireInkTheme.Vermilion;
                statusBannerText.gameObject.SetActive(true);
            }
            else if (!ZenithProgressionState.IsCampaignSession)
            {
                statusBannerText.text = BonfireLocalization.Get("trainingNotice");
                statusBannerText.color = BonfireInkTheme.AshMuted;
                statusBannerText.gameObject.SetActive(true);
            }
            else
            {
                statusBannerText.gameObject.SetActive(false);
            }
        }

        string currentId = currentBonfire != null ? currentBonfire.BonfireId : string.Empty;
        string activeCheckpointId = BonfireCheckpointService.ActiveBonfireId;

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool unlocked = BonfireCheckpointService.IsUnlocked(row.Def.Id);
            bool isCurrent = !string.IsNullOrEmpty(currentId) &&
                string.Equals(row.Def.Id, currentId, StringComparison.OrdinalIgnoreCase);
            bool isCheckpoint = string.Equals(row.Def.Id, activeCheckpointId, StringComparison.OrdinalIgnoreCase);
            bool isSelected = string.Equals(row.Def.Id, selectedBonfireId, StringComparison.OrdinalIgnoreCase);
            bool campaignRestricted = !ZenithProgressionState.IsCampaignSession &&
                !string.Equals(row.Def.SceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase);
            bool selectable = unlocked && !campaignRestricted;

            row.TitleText.text = row.Def.GetDisplayName(isEn);
            row.SubtitleText.text = row.Def.GetSubtitle(isEn);
            row.Button.interactable = selectable;

            if (isCurrent)
            {
                row.BadgeText.text = BonfireLocalization.Get("badgeCurrent");
                row.BadgeText.color = BonfireInkTheme.Vermilion;
            }
            else if (campaignRestricted)
            {
                row.BadgeText.text = BonfireLocalization.Get("badgeTrainingLocked");
                row.BadgeText.color = BonfireInkTheme.AshMuted;
            }
            else if (isCheckpoint)
            {
                row.BadgeText.text = BonfireLocalization.Get("badgeCheckpoint");
                row.BadgeText.color = BonfireInkTheme.JadeActive;
            }
            else if (unlocked)
            {
                row.BadgeText.text = BonfireLocalization.Get("badgeUnlocked");
                row.BadgeText.color = BonfireInkTheme.BoneIvory;
            }
            else
            {
                row.BadgeText.text = BonfireLocalization.Get("badgeLocked");
                row.BadgeText.color = BonfireInkTheme.AshMuted;
            }

            row.TitleText.color = selectable ? BonfireInkTheme.BoneIvory : BonfireInkTheme.AshMuted;
            row.SubtitleText.color = selectable
                ? new Color(0.75f, 0.72f, 0.67f, 0.92f)
                : new Color(0.45f, 0.43f, 0.40f, 0.70f);
            row.CardBg.color = isSelected
                ? BonfireInkTheme.InkCardSelected
                : (selectable ? BonfireInkTheme.InkCard : new Color(0.04f, 0.04f, 0.05f, 0.65f));
            row.BorderImg.color = isSelected
                ? BonfireInkTheme.Vermilion
                : (isCurrent ? BonfireInkTheme.Vermilion : BonfireInkTheme.InkBorderSubtle);
            row.SealImg.color = unlocked ? BonfireInkTheme.Vermilion : new Color(0.26f, 0.24f, 0.24f, 0.55f);
        }

        bool canRest = currentBonfire != null && !blocked;
        if (restButton != null) restButton.interactable = canRest;

        bool isSelectedCurrent = !string.IsNullOrEmpty(currentId)
            && string.Equals(selectedBonfireId, currentId, StringComparison.OrdinalIgnoreCase);
        bool canTeleport = !blocked && !isSelectedCurrent && BonfireCatalog.TryGet(selectedBonfireId, out BonfireDefinition selDef)
            && BonfireCheckpointService.IsUnlocked(selDef.Id)
            && (ZenithProgressionState.IsCampaignSession || string.Equals(selDef.SceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase));
        if (teleportButton != null) teleportButton.interactable = canTeleport;
    }

    private void Update()
    {
        if (!isOpen || Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame)
        {
            MoveSelection(1);
        }
        else if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame)
        {
            MoveSelection(-1);
        }
        else if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
        {
            HandleTeleportClicked();
        }
    }

    private void MoveSelection(int dir)
    {
        if (rows.Count == 0) return;
        int idx = rows.FindIndex(r => string.Equals(r.Def.Id, selectedBonfireId, StringComparison.OrdinalIgnoreCase));
        for (int step = 1; step <= rows.Count; step++)
        {
            int next = ((idx < 0 ? 0 : idx) + dir * step + rows.Count * 2) % rows.Count;
            if (rows[next].Button.interactable)
            {
                selectedBonfireId = rows[next].Def.Id;
                RefreshUI();
                UIAudioHooks.Play(UISound.Hover);
                return;
            }
        }
    }

    private void HandleRestClicked()
    {
        if (currentBonfire == null) return;
        BonfireCheckpointService.ActivateAndRest(currentBonfire, showToast: true);
        RefreshUI();
    }

    private void HandleTeleportClicked()
    {
        if (teleportInFlight) return;
        if (teleportButton != null && !teleportButton.interactable) return;
        if (string.IsNullOrEmpty(selectedBonfireId)) return;
        teleportInFlight = true;
        if (!BonfireCheckpointService.TryTeleportTo(selectedBonfireId))
        {
            teleportInFlight = false;
            RefreshUI();
        }
    }

    private void ApplyModalIsolation()
    {
        if (PauseMenuController.Instance != null)
        {
            hadPauseControllerState = true;
            pauseControllerWasEnabled = PauseMenuController.Instance.enabled;
            PauseMenuController.Instance.enabled = false;
        }
        else
        {
            hadPauseControllerState = false;
        }

        if (PlayerController.IsInventoryOpenAny) PlayerController.CloseActiveInventory();

        cachedThirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (cachedThirdPersonCamera != null)
        {
            thirdPersonCameraWasEnabled = cachedThirdPersonCamera.enabled;
            cachedThirdPersonCamera.enabled = false;
        }

        Time.timeScale = 0f;
        changedTimeScale = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreModalIsolation()
    {
        if (changedTimeScale)
        {
            Time.timeScale = 1f;
            changedTimeScale = false;
        }

        if (hadPauseControllerState && PauseMenuController.Instance != null)
        {
            PauseMenuController.Instance.enabled = pauseControllerWasEnabled;
            hadPauseControllerState = false;
        }

        if (cachedThirdPersonCamera != null)
        {
            cachedThirdPersonCamera.enabled = thirdPersonCameraWasEnabled;
            cachedThirdPersonCamera = null;
        }

        if (!PauseMenuController.IsPaused && !MasterNpcDialogueUI.IsOpen &&
            !MasterSkillLearnUI.IsOpen && !AccessoryUpgradeUI.IsOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void BuildCanvas()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("WaystoneEventSystem", typeof(EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        TMP_FontAsset headerFont = BonfireInkTheme.GetHeaderFont();
        TMP_FontAsset bodyFont = BonfireInkTheme.GetBodyFont();
        Sprite inkBgSprite = BonfireInkTheme.GetInkBrushBackdropSprite();
        Sprite inkCardSprite = BonfireInkTheme.GetInkCardSprite();
        Sprite dividerSprite = BonfireInkTheme.GetBrushDividerSprite();
        Sprite sealSprite = BonfireInkTheme.GetVermilionSealSprite();

        var cGo = new GameObject("WaystoneTeleportCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 140;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootRt = cGo.GetComponent<RectTransform>();

        // 1. Transparent Obsidian Backdrop
        var bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(rootRt, false);
        backdropImage = bgGo.GetComponent<Image>();
        backdropImage.color = BonfireInkTheme.InkBackdrop;
        Stretch(backdropImage.rectTransform);

        // 2. Central Ink-Splash Container
        var frameBorderGo = new GameObject("WaystonePanelBorder", typeof(RectTransform), typeof(Image));
        frameBorderGo.transform.SetParent(rootRt, false);
        var frameBorderImg = frameBorderGo.GetComponent<Image>();
        frameBorderImg.sprite = inkCardSprite;
        frameBorderImg.type = Image.Type.Sliced;
        frameBorderImg.color = BonfireInkTheme.InkBorderSubtle;
        var fbRt = frameBorderImg.rectTransform;
        fbRt.anchorMin = fbRt.anchorMax = fbRt.pivot = new Vector2(0.5f, 0.5f);
        fbRt.sizeDelta = new Vector2(1140f, 820f);

        var frameGo = new GameObject("WaystoneInkPanel", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(fbRt, false);
        inkFrameImage = frameGo.GetComponent<Image>();
        inkFrameImage.sprite = inkBgSprite;
        inkFrameImage.type = Image.Type.Simple;
        inkFrameImage.color = new Color(0.045f, 0.045f, 0.055f, 0.92f);
        var frameRt = inkFrameImage.rectTransform;
        Stretch(frameRt, 2f, 2f);

        // 3. Header (Vermilion Seal + Title + Unlocked Summary + Subtitle + Ink Brush Divider)
        var sealGo = new GameObject("VermilionSeal", typeof(RectTransform), typeof(Image));
        sealGo.transform.SetParent(frameRt, false);
        headerSealImage = sealGo.GetComponent<Image>();
        headerSealImage.sprite = sealSprite;
        headerSealImage.color = BonfireInkTheme.Vermilion;
        headerSealImage.raycastTarget = false;
        var sealRt = headerSealImage.rectTransform;
        sealRt.anchorMin = sealRt.anchorMax = new Vector2(0f, 1f);
        sealRt.pivot = new Vector2(0f, 1f);
        sealRt.anchoredPosition = new Vector2(44f, -34f);
        sealRt.sizeDelta = new Vector2(48f, 48f);

        var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(frameRt, false);
        titleText = titleGo.GetComponent<TextMeshProUGUI>();
        titleText.font = headerFont;
        titleText.fontSize = 40f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 4f;
        titleText.alignment = TextAlignmentOptions.MidlineLeft;
        titleText.color = BonfireInkTheme.BoneIvory;
        var tRt = titleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(0.7f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.anchoredPosition = new Vector2(108f, -26f);
        tRt.sizeDelta = new Vector2(0f, 52f);

        var sumGo = new GameObject("Summary", typeof(RectTransform), typeof(TextMeshProUGUI));
        sumGo.transform.SetParent(frameRt, false);
        summaryText = sumGo.GetComponent<TextMeshProUGUI>();
        summaryText.font = bodyFont;
        summaryText.fontSize = 20f;
        summaryText.fontStyle = FontStyles.Bold;
        summaryText.alignment = TextAlignmentOptions.MidlineRight;
        summaryText.color = BonfireInkTheme.AshMuted;
        var sumRt = summaryText.rectTransform;
        sumRt.anchorMin = new Vector2(0.65f, 1f);
        sumRt.anchorMax = new Vector2(1f, 1f);
        sumRt.pivot = new Vector2(1f, 1f);
        sumRt.anchoredPosition = new Vector2(-46f, -32f);
        sumRt.sizeDelta = new Vector2(0f, 42f);

        var subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(frameRt, false);
        subtitleText = subGo.GetComponent<TextMeshProUGUI>();
        subtitleText.font = bodyFont;
        subtitleText.fontSize = 18f;
        subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        subtitleText.color = BonfireInkTheme.AshMuted;
        var subRt = subtitleText.rectTransform;
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -84f);
        subRt.offsetMin = new Vector2(46f, subRt.offsetMin.y);
        subRt.offsetMax = new Vector2(-46f, subRt.offsetMax.y);
        subRt.sizeDelta = new Vector2(subRt.sizeDelta.x, 30f);

        var divGo = new GameObject("InkDivider", typeof(RectTransform), typeof(Image));
        divGo.transform.SetParent(frameRt, false);
        dividerImage = divGo.GetComponent<Image>();
        dividerImage.sprite = dividerSprite;
        dividerImage.color = BonfireInkTheme.Vermilion;
        dividerImage.raycastTarget = false;
        var divRt = dividerImage.rectTransform;
        divRt.anchorMin = new Vector2(0f, 1f);
        divRt.anchorMax = new Vector2(1f, 1f);
        divRt.pivot = new Vector2(0.5f, 1f);
        divRt.anchoredPosition = new Vector2(0f, -122f);
        divRt.offsetMin = new Vector2(40f, divRt.offsetMin.y);
        divRt.offsetMax = new Vector2(-40f, divRt.offsetMax.y);
        divRt.sizeDelta = new Vector2(divRt.sizeDelta.x, 8f);

        // Status banner (combat lockout / training notice)
        var statusGo = new GameObject("StatusBanner", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusGo.transform.SetParent(frameRt, false);
        statusBannerText = statusGo.GetComponent<TextMeshProUGUI>();
        statusBannerText.font = bodyFont;
        statusBannerText.fontSize = 18f;
        statusBannerText.fontStyle = FontStyles.Bold;
        statusBannerText.alignment = TextAlignmentOptions.Center;
        statusBannerText.color = BonfireInkTheme.Vermilion;
        var stRt = statusBannerText.rectTransform;
        stRt.anchorMin = new Vector2(0f, 0f);
        stRt.anchorMax = new Vector2(1f, 0f);
        stRt.pivot = new Vector2(0.5f, 0f);
        stRt.anchoredPosition = new Vector2(0f, 94f);
        stRt.sizeDelta = new Vector2(-80f, 28f);

        // 4. ScrollRect Waystone List
        var scrollGo = new GameObject("WaystoneScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
        scrollGo.transform.SetParent(frameRt, false);
        var scrollImg = scrollGo.GetComponent<Image>();
        scrollImg.color = new Color(0.02f, 0.02f, 0.03f, 0.45f);
        var mask = scrollGo.GetComponent<Mask>();
        mask.showMaskGraphic = true;
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(40f, 132f);
        scrollRt.offsetMax = new Vector2(-40f, -142f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollRt, false);
        listContent = contentGo.GetComponent<RectTransform>();
        listContent.anchorMin = new Vector2(0f, 1f);
        listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.offsetMin = Vector2.zero;
        listContent.offsetMax = Vector2.zero;

        var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.padding = new RectOffset(14, 14, 12, 16);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = scrollGo.GetComponent<ScrollRect>();
        sr.viewport = scrollRt;
        sr.content = listContent;
        sr.horizontal = false;
        sr.vertical = true;
        sr.scrollSensitivity = 28f;

        PopulateWaystoneRows(headerFont, bodyFont, inkCardSprite, sealSprite);

        // 5. Footer Action Buttons
        var footerGo = new GameObject("FooterActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        footerGo.transform.SetParent(frameRt, false);
        var footRt = footerGo.GetComponent<RectTransform>();
        footRt.anchorMin = new Vector2(0f, 0f);
        footRt.anchorMax = new Vector2(1f, 0f);
        footRt.pivot = new Vector2(0.5f, 0f);
        footRt.anchoredPosition = new Vector2(0f, 24f);
        footRt.sizeDelta = new Vector2(-80f, 58f);

        var hlg = footerGo.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        restButton = CreateActionButton(footRt, "BtnRest", BonfireInkTheme.BoneIvory, bodyFont, inkCardSprite, HandleRestClicked);
        teleportButton = CreateActionButton(footRt, "BtnTeleport", BonfireInkTheme.Vermilion, bodyFont, inkCardSprite, HandleTeleportClicked);
        closeButton = CreateActionButton(footRt, "BtnClose", BonfireInkTheme.InkBorderSubtle, bodyFont, inkCardSprite, Close);
    }

    private void PopulateWaystoneRows(TMP_FontAsset headerFont, TMP_FontAsset bodyFont, Sprite cardSprite, Sprite sealSprite)
    {
        rows.Clear();
        sectionHeaders.Clear();
        sectionHeaderRegions.Clear();

        BonfireRegion[] regionOrder =
        {
            BonfireRegion.MasterSanctum,
            BonfireRegion.MountainForest,
        };

        for (int r = 0; r < regionOrder.Length; r++)
        {
            BonfireRegion region = regionOrder[r];
            CreateRegionHeader(region, headerFont);

            for (int i = 0; i < BonfireCatalog.All.Length; i++)
            {
                var def = BonfireCatalog.All[i];
                if (def.Region != region) continue;
                CreateRow(def, bodyFont, cardSprite, sealSprite);
            }
        }
    }

    private void CreateRegionHeader(BonfireRegion region, TMP_FontAsset headerFont)
    {
        var go = new GameObject($"Header_{region}", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(listContent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 34f);

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = headerFont;
        tmp.fontSize = 21f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 3f;
        tmp.alignment = TextAlignmentOptions.BottomLeft;
        tmp.color = BonfireInkTheme.Vermilion;
        tmp.text = GetRegionLabel(region);

        sectionHeaders.Add(go);
        sectionHeaderRegions.Add(region);
    }

    private void CreateRow(BonfireDefinition def, TMP_FontAsset bodyFont, Sprite cardSprite, Sprite sealSprite)
    {
        var borderGo = new GameObject($"WaystoneRow_{def.Id}", typeof(RectTransform), typeof(Image), typeof(Button));
        borderGo.transform.SetParent(listContent, false);
        var borderRt = borderGo.GetComponent<RectTransform>();
        borderRt.sizeDelta = new Vector2(0f, 68f);

        var borderImg = borderGo.GetComponent<Image>();
        borderImg.sprite = cardSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = BonfireInkTheme.InkBorderSubtle;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(borderRt, false);
        var fillImg = fillGo.GetComponent<Image>();
        fillImg.sprite = cardSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = BonfireInkTheme.InkCard;
        Stretch(fillImg.rectTransform, 2f, 2f);

        var sealGo = new GameObject("SealDot", typeof(RectTransform), typeof(Image));
        sealGo.transform.SetParent(fillImg.rectTransform, false);
        var sealImg = sealGo.GetComponent<Image>();
        sealImg.sprite = sealSprite;
        sealImg.color = BonfireInkTheme.Vermilion;
        sealImg.raycastTarget = false;
        var sealRt = sealImg.rectTransform;
        sealRt.anchorMin = sealRt.anchorMax = new Vector2(0f, 0.5f);
        sealRt.pivot = new Vector2(0f, 0.5f);
        sealRt.anchoredPosition = new Vector2(18f, 0f);
        sealRt.sizeDelta = new Vector2(22f, 22f);

        var titleGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(fillImg.rectTransform, false);
        var titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
        titleTmp.font = bodyFont;
        titleTmp.fontSize = 22f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
        titleTmp.color = BonfireInkTheme.BoneIvory;
        titleTmp.raycastTarget = false;
        var tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 0.46f);
        tRt.anchorMax = new Vector2(0.72f, 0.94f);
        tRt.offsetMin = new Vector2(54f, 0f);
        tRt.offsetMax = Vector2.zero;

        var subGo = new GameObject("Sub", typeof(RectTransform), typeof(TextMeshProUGUI));
        subGo.transform.SetParent(fillImg.rectTransform, false);
        var subTmp = subGo.GetComponent<TextMeshProUGUI>();
        subTmp.font = bodyFont;
        subTmp.fontSize = 15f;
        subTmp.alignment = TextAlignmentOptions.MidlineLeft;
        subTmp.color = BonfireInkTheme.AshMuted;
        subTmp.raycastTarget = false;
        var sRt = subTmp.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0.06f);
        sRt.anchorMax = new Vector2(0.72f, 0.48f);
        sRt.offsetMin = new Vector2(54f, 0f);
        sRt.offsetMax = Vector2.zero;

        var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(TextMeshProUGUI));
        badgeGo.transform.SetParent(fillImg.rectTransform, false);
        var badgeTmp = badgeGo.GetComponent<TextMeshProUGUI>();
        badgeTmp.font = bodyFont;
        badgeTmp.fontSize = 16f;
        badgeTmp.fontStyle = FontStyles.Bold;
        badgeTmp.characterSpacing = 1.5f;
        badgeTmp.alignment = TextAlignmentOptions.MidlineRight;
        badgeTmp.color = BonfireInkTheme.BoneIvory;
        badgeTmp.raycastTarget = false;
        var bRt = badgeTmp.rectTransform;
        bRt.anchorMin = new Vector2(0.70f, 0f);
        bRt.anchorMax = new Vector2(1f, 1f);
        bRt.offsetMin = Vector2.zero;
        bRt.offsetMax = new Vector2(-22f, 0f);

        var btn = borderGo.GetComponent<Button>();
        btn.targetGraphic = fillImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.05f, 1.05f, 1f);
        colors.pressedColor = new Color(0.88f, 0.72f, 0.72f, 1f);
        colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.65f);
        btn.colors = colors;

        string id = def.Id;
        btn.onClick.AddListener(() =>
        {
            selectedBonfireId = id;
            RefreshUI();
            UIAudioHooks.Play(UISound.Hover);
        });

        rows.Add(new RowEntry
        {
            Def = def,
            Button = btn,
            CardBg = fillImg,
            BorderImg = borderImg,
            SealImg = sealImg,
            TitleText = titleTmp,
            SubtitleText = subTmp,
            BadgeText = badgeTmp
        });
    }

    private static Button CreateActionButton(RectTransform parent, string name, Color borderAccent,
        TMP_FontAsset bodyFont, Sprite cardSprite, UnityEngine.Events.UnityAction onClick)
    {
        var borderGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        borderGo.transform.SetParent(parent, false);
        var bRt = borderGo.GetComponent<RectTransform>();
        bRt.sizeDelta = new Vector2(290f, 54f);
        var borderImg = borderGo.GetComponent<Image>();
        borderImg.sprite = cardSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = borderAccent;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(bRt, false);
        var fillImg = fillGo.GetComponent<Image>();
        fillImg.sprite = cardSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = new Color(0.08f, 0.08f, 0.10f, 0.96f);
        Stretch(fillImg.rectTransform, 2f, 2f);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(fillImg.rectTransform, false);
        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.font = bodyFont;
        tmp.fontSize = 19f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 1.8f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = BonfireInkTheme.BoneIvory;
        Stretch(tmp.rectTransform, 10f, 4f);

        var btn = borderGo.GetComponent<Button>();
        btn.targetGraphic = fillImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.22f, 1.06f, 1.06f, 1f);
        colors.pressedColor = new Color(0.85f, 0.65f, 0.65f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        return btn;
    }

    private static string GetRegionLabel(BonfireRegion region)
    {
        return region switch
        {
            BonfireRegion.MasterSanctum => BonfireLocalization.Get("regionMaster"),
            _ => BonfireLocalization.Get("regionForest")
        };
    }

    private static void SetButtonLabel(Button btn, string text)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.text = text;
    }

    private static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }
}
