using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Universal Sekiro-inspired Ink & Ember Death / Defeat overlay for all non-boss stages
/// (ZenithUnity, Stage1_MountainForest).
/// Automatically defers to BossOutcomeOverlay inside LavaBossArena so there is never a duplicate modal.
/// </summary>
public sealed class PlayerDeathOverlayUI : MonoBehaviour
{
    public static PlayerDeathOverlayUI Instance { get; private set; }

    public bool IsTriggered => triggered;
    public bool IsModalVisible => modalShown && panelGroup != null && panelGroup.alpha > 0.05f;

    private PlayerHealth health;
    private Canvas rootCanvas;
    private CanvasGroup panelGroup;
    private CanvasGroup crimsonVignetteGroup;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private Button retryButton;
    private Button dojoButton;
    private Button menuButton;

    private bool triggered;
    private bool modalShown;
    private bool leavingScene;
    private float revealDelay;
    private bool changedTimeScale;

    private static readonly Color InkBackdrop = BonfireInkTheme.InkBackdrop;
    private static readonly Color CrimsonBand = new Color(0.76f, 0.11f, 0.08f, 0.90f);
    private static readonly Color BoneIvory = BonfireInkTheme.BoneIvory;
    private static readonly Color SoftAsh = BonfireInkTheme.AshMuted;
    private static readonly Color VermilionAccent = BonfireInkTheme.Vermilion;
    private static readonly Color ButtonFill = new Color(0.08f, 0.075f, 0.09f, 0.94f);
    private static readonly Color SubtleBorder = BonfireInkTheme.InkBorderSubtle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryAttachForActiveScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttachForActiveScene();
    }

    public static void TryAttachForActiveScene()
    {
        // BossOutcomeOverlay owns Victory/Defeat inside LavaBossArena
        if (FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<PlayerHealth>() == null) return;
        if (Instance != null) return;

        var go = new GameObject("ZenithPlayerDeathOverlay");
        go.AddComponent<PlayerDeathOverlayUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BindPlayerHealth();
        BuildCanvas();
        if (rootCanvas != null) rootCanvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        BindPlayerHealth();
        LocalizationService.OnLanguageChanged += RefreshLocalizedLabels;
        GameSettingsService.OnSettingsChanged += RefreshLocalizedLabels;
    }

    private void OnDisable()
    {
        UnbindPlayerHealth();
        LocalizationService.OnLanguageChanged -= RefreshLocalizedLabels;
        GameSettingsService.OnSettingsChanged -= RefreshLocalizedLabels;
    }

    private void OnDestroy()
    {
        UnbindPlayerHealth();
        if (changedTimeScale) Time.timeScale = 1f;
        if (Instance == this) Instance = null;
    }

    private void BindPlayerHealth()
    {
        if (health != null) return;
        health = FindAnyObjectByType<PlayerHealth>();
        if (health != null)
        {
            health.OnDied -= HandlePlayerDied;
            health.OnDied += HandlePlayerDied;
        }
    }

    private void UnbindPlayerHealth()
    {
        if (health != null)
        {
            health.OnDied -= HandlePlayerDied;
            health = null;
        }
    }

    private void HandlePlayerDied()
    {
        if (triggered) return;
        if (FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include) != null) return;

        triggered = true;
        modalShown = false;
        leavingScene = false;
        revealDelay = 0.58f;

        if (PauseMenuController.Instance != null) PauseMenuController.Instance.enabled = false;
        if (PlayerController.IsInventoryOpenAny) PlayerController.CloseActiveInventory();

        var cam = FindAnyObjectByType<ThirdPersonCamera>();
        if (cam != null) cam.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Time.timeScale = 0.30f;
        changedTimeScale = true;

        RefreshLocalizedLabels();
        if (rootCanvas != null) rootCanvas.gameObject.SetActive(true);
        if (panelGroup != null)
        {
            panelGroup.alpha = 0f;
            panelGroup.interactable = false;
            panelGroup.blocksRaycasts = false;
        }
        if (crimsonVignetteGroup != null) crimsonVignetteGroup.alpha = 0f;

        UIAudioHooks.Play(UISound.Error);
    }

    private void Update()
    {
        if (!triggered)
        {
            if (health == null) BindPlayerHealth();
            else if (health.IsDead) HandlePlayerDied();
            return;
        }

        float udt = Time.unscaledDeltaTime;

        if (crimsonVignetteGroup != null)
        {
            crimsonVignetteGroup.alpha = Mathf.MoveTowards(crimsonVignetteGroup.alpha, 1f, udt * 2.2f);
        }

        if (!modalShown)
        {
            revealDelay -= udt;
            if (revealDelay > 0f) return;

            modalShown = true;
            Time.timeScale = 0f;
            changedTimeScale = true;
            if (panelGroup != null)
            {
                panelGroup.interactable = true;
                panelGroup.blocksRaycasts = true;
            }
            return;
        }

        if (panelGroup != null)
        {
            panelGroup.alpha = Mathf.MoveTowards(panelGroup.alpha, 1f, udt / 0.35f);
        }

        if (Keyboard.current != null && panelGroup != null && panelGroup.alpha > 0.6f)
        {
            if (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
            {
                RetryCurrentStage();
            }
        }
    }

    public void RetryCurrentStage()
    {
        ReviveAtNearestBonfire();
    }

    public void ReviveAtNearestBonfire()
    {
        if (leavingScene) return;
        if (BonfireCheckpointService.TryRespawnAtNearestBonfireInScene())
        {
            triggered = false;
            modalShown = false;
            leavingScene = false;
            revealDelay = 0f;
            if (panelGroup != null)
            {
                panelGroup.alpha = 0f;
                panelGroup.interactable = false;
                panelGroup.blocksRaycasts = false;
            }
            if (crimsonVignetteGroup != null) crimsonVignetteGroup.alpha = 0f;
            if (rootCanvas != null) rootCanvas.gameObject.SetActive(false);

            Time.timeScale = 1f;
            changedTimeScale = false;
            if (PauseMenuController.Instance != null) PauseMenuController.Instance.enabled = true;
            var cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (cam != null) cam.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            UIAudioHooks.Play(UISound.Confirm);
            return;
        }

        LoadSceneClean(SceneManager.GetActiveScene().name);
    }

    public void ReturnToDojo()
    {
        if (leavingScene) return;
        ZenithSaveService.PrepareTrainingSession();
        LoadSceneClean("ZenithUnity");
    }

    public void ReturnToMainMenu()
    {
        if (leavingScene) return;
        LoadSceneClean("MainMenu");
    }

    private void LoadSceneClean(string sceneName)
    {
        if (leavingScene) return;
        leavingScene = true;
        if (retryButton != null) retryButton.interactable = false;
        if (dojoButton != null) dojoButton.interactable = false;
        if (menuButton != null) menuButton.interactable = false;
        if (panelGroup != null) panelGroup.interactable = false;
        UIAudioHooks.Play(UISound.Confirm);
        Time.timeScale = 1f;
        changedTimeScale = false;
        if (sceneName != "MainMenu")
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        SceneLoadingScreen.LoadScene(sceneName);
    }

    private void RefreshLocalizedLabels()
    {
        if (titleText != null) titleText.text = LocalizationService.Get("deathTitle");
        if (subtitleText != null) subtitleText.text = LocalizationService.Get("deathSubtitle");
        string retryLabel = BonfireWaystoneInteractable.ActiveBonfires.Count > 0
            ? BonfireLocalization.Get("reviveAtBonfire")
            : LocalizationService.Get("deathRetryStage");
        SetButtonLabel(retryButton, retryLabel);
        SetButtonLabel(dojoButton, LocalizationService.Get("deathReturnDojo"));
        SetButtonLabel(menuButton, LocalizationService.Get("menu"));

        if (dojoButton != null)
        {
            bool inDojo = string.Equals(SceneManager.GetActiveScene().name, "ZenithUnity", System.StringComparison.OrdinalIgnoreCase);
            dojoButton.gameObject.SetActive(!inDojo);
        }
    }

    private static void SetButtonLabel(Button btn, string text)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.text = text;
    }

    private void BuildCanvas()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("DeathOverlayEventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        var cGo = new GameObject("PlayerDeathCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 160;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootRt = cGo.GetComponent<RectTransform>();

        // 1. Slow-motion crimson-ink wash layer
        var vigGo = new GameObject("CrimsonWash", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        vigGo.transform.SetParent(rootRt, false);
        crimsonVignetteGroup = vigGo.GetComponent<CanvasGroup>();
        crimsonVignetteGroup.interactable = false;
        crimsonVignetteGroup.blocksRaycasts = false;
        var vigImg = vigGo.GetComponent<Image>();
        vigImg.color = new Color(0.24f, 0.02f, 0.02f, 0.42f);
        vigImg.raycastTarget = false;
        Stretch(vigImg.rectTransform);

        TMP_FontAsset headerFont = BonfireInkTheme.GetHeaderFont();
        TMP_FontAsset bodyFont = BonfireInkTheme.GetBodyFont();
        Sprite inkBgSprite = BonfireInkTheme.GetInkBrushBackdropSprite();
        Sprite skewSprite = ZenithInkTheme.GetSkewFrameSprite();
        Sprite dividerSprite = BonfireInkTheme.GetBrushDividerSprite();

        // 2. Main modal container
        var modalGo = new GameObject("ModalPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        modalGo.transform.SetParent(rootRt, false);
        panelGroup = modalGo.GetComponent<CanvasGroup>();
        panelGroup.alpha = 0f;
        var modalImg = modalGo.GetComponent<Image>();
        modalImg.sprite = inkBgSprite;
        modalImg.color = InkBackdrop;
        Stretch(modalImg.rectTransform);

        // Center calligraphic torn-paper band
        var band = new GameObject("DefeatBand", typeof(RectTransform), typeof(Image));
        band.transform.SetParent(modalImg.rectTransform, false);
        var bandImg = band.GetComponent<Image>();
        ZenithInkTheme.ApplyTornPaperCard(bandImg, new Color(0.045f, 0.032f, 0.038f, 0.92f));
        var bRt = bandImg.rectTransform;
        bRt.anchorMin = new Vector2(0f, 0.5f);
        bRt.anchorMax = new Vector2(1f, 0.5f);
        bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = new Vector2(0f, 58f);
        bRt.sizeDelta = new Vector2(36f, 228f);

        // Top & bottom thin crimson brush strokes (zero gold/orange borders)
        AddRule(bRt, "TopRule", 1f, CrimsonBand, 6f, dividerSprite);
        AddRule(bRt, "BottomRule", 0f, CrimsonBand, 6f, dividerSprite);

        // Main calligraphic title: TỬ TRẬN / DEFEATED
        var tGo = new GameObject("DeathTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        tGo.transform.SetParent(bRt, false);
        titleText = tGo.GetComponent<TextMeshProUGUI>();
        titleText.font = headerFont;
        titleText.fontSize = 86f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 12f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = new Color(0.92f, 0.20f, 0.14f, 1f);
        titleText.text = LocalizationService.Get("deathTitle");
        var tRt = titleText.rectTransform;
        tRt.anchorMin = new Vector2(0.1f, 0.36f);
        tRt.anchorMax = new Vector2(0.9f, 0.92f);
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;

        // Subtitle
        var sGo = new GameObject("DeathSubtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        sGo.transform.SetParent(bRt, false);
        subtitleText = sGo.GetComponent<TextMeshProUGUI>();
        subtitleText.font = bodyFont;
        subtitleText.fontSize = 22f;
        subtitleText.characterSpacing = 2f;
        subtitleText.alignment = TextAlignmentOptions.Center;
        subtitleText.color = SoftAsh;
        subtitleText.text = LocalizationService.Get("deathSubtitle");
        var sRt = subtitleText.rectTransform;
        sRt.anchorMin = new Vector2(0.15f, 0.08f);
        sRt.anchorMax = new Vector2(0.85f, 0.36f);
        sRt.offsetMin = Vector2.zero;
        sRt.offsetMax = Vector2.zero;

        // Horizontal button row below the defeat band
        var rowGo = new GameObject("ButtonRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGo.transform.SetParent(modalImg.rectTransform, false);
        var rowRt = rowGo.GetComponent<RectTransform>();
        rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = new Vector2(0f, -128f);
        rowRt.sizeDelta = new Vector2(1140f, 72f);
        var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        retryButton = CreateActionButton(rowRt, "BtnRetry", LocalizationService.Get("deathRetryStage"), bodyFont, skewSprite, RetryCurrentStage);
        dojoButton = CreateActionButton(rowRt, "BtnDojo", LocalizationService.Get("deathReturnDojo"), bodyFont, skewSprite, ReturnToDojo);
        menuButton = CreateActionButton(rowRt, "BtnMenu", LocalizationService.Get("menu"), bodyFont, skewSprite, ReturnToMainMenu);
        RefreshLocalizedLabels();
    }

    private static Button CreateActionButton(RectTransform parent, string name, string label,
        TMP_FontAsset bodyFont, Sprite skewSprite, UnityEngine.Events.UnityAction onClick)
    {
        var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        var bRt = btnGo.GetComponent<RectTransform>();
        bRt.sizeDelta = new Vector2(344f, 62f);

        var bgImg = btnGo.GetComponent<Image>();
        if (skewSprite != null)
        {
            bgImg.sprite = skewSprite;
            bgImg.type = skewSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bgImg.color = Color.white;
        }
        else
        {
            ZenithInkTheme.ApplyTornPaperCard(bgImg, ButtonFill);
        }

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(bRt, false);
        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.font = bodyFont;
        tmp.fontSize = 19f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
        tmp.fontSizeMax = 19.5f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 1.8f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = BoneIvory;
        tmp.text = label;
        tmp.raycastTarget = false;
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.one;
        tmp.rectTransform.offsetMin = new Vector2(36f, 4f);
        tmp.rectTransform.offsetMax = new Vector2(-20f, -4f);

        var btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = bgImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.14f, 1.14f, 1.14f, 1f);
        colors.pressedColor = new Color(0.85f, 0.82f, 0.80f, 1f);
        colors.selectedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        return btn;
    }

    private static void AddRule(RectTransform parent, string name, float anchorY, Color color, float height, Sprite dividerSprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = dividerSprite;
        img.color = color;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0.14f, anchorY);
        rt.anchorMax = new Vector2(0.86f, anchorY);
        rt.pivot = new Vector2(0.5f, anchorY);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, height);
    }

    private static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }
}
