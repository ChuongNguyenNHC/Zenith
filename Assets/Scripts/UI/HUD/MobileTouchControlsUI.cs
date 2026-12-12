using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Auto-spawning Ink & Ember mobile touch HUD (Android / iOS).
/// Stays 100% disabled on PC/Linux/macOS/WebGL desktop so desktop builds have zero extra UI or overhead.
/// Provides virtual left movement stick, right-half drag camera orbit, Attack/Heavy/Parry-Guard/Dodge/Jump/
/// Lock-On/Interact/Inventory/Pause and Quick-Item [1-4] buttons.
/// </summary>
public sealed class MobileTouchControlsUI : MonoBehaviour
{
    public static MobileTouchControlsUI Instance { get; private set; }
    public static bool ForceEnableForTests { get; set; }

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private PlayerController player;
    private ThirdPersonCamera thirdPersonCam;

    private Vector2 stickInput;
    private bool touchGuardHeld;
    private bool usingTouchInput;

    private static readonly Color InkPanel = new Color(0.055f, 0.055f, 0.062f, 0.74f);
    private static readonly Color InkRim = ZenithInkTheme.InkRimSubtle;
    private static readonly Color VermilionRim = ZenithInkTheme.Vermilion;
    private static readonly Color BoneIvory = ZenithInkTheme.BoneIvory;
    private TMP_Text invLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookMobileControls()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TrySpawnIfMobile();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TrySpawnIfMobile();
    }

    public static void TrySpawnIfMobile()
    {
        if (!Application.isMobilePlatform && !ForceEnableForTests) return;
        if (FindAnyObjectByType<PlayerController>() == null) return;
        if (Instance != null) return;

        var go = new GameObject("ZenithMobileTouchControls");
        go.AddComponent<MobileTouchControlsUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        BuildTouchCanvas();
    }

    private void OnEnable()
    {
        LocalizationService.OnLanguageChanged += RefreshLocalizedLabels;
        GameSettingsService.OnSettingsChanged += RefreshLocalizedLabels;
        RefreshLocalizedLabels();
    }

    private void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RefreshLocalizedLabels;
        GameSettingsService.OnSettingsChanged -= RefreshLocalizedLabels;
    }

    private void RefreshLocalizedLabels()
    {
        if (invLabel != null)
        {
            invLabel.text = LocalizationService.Get("touchBag");
        }
    }

    private void OnDestroy()
    {
        if (usingTouchInput && player != null)
        {
            player.ClearTestInputOverride();
        }
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (thirdPersonCam == null) thirdPersonCam = FindAnyObjectByType<ThirdPersonCamera>();

        bool hidden = player == null
            || PauseMenuController.IsPaused
            || PlayerController.IsInventoryOpenAny
            || MasterNpcDialogueUI.IsOpen
            || AccessoryUpgradeUI.IsOpen
            || MasterSkillLearnUI.IsOpen
            || (player.Health != null && player.Health.IsDead);

        if (rootGroup != null)
        {
            rootGroup.alpha = hidden ? 0f : 1f;
            rootGroup.interactable = !hidden;
            rootGroup.blocksRaycasts = !hidden;
        }

        if (hidden || player == null)
        {
            if (usingTouchInput && player != null)
            {
                player.ClearTestInputOverride();
                usingTouchInput = false;
            }
            return;
        }

        if (stickInput.sqrMagnitude > 0.001f || touchGuardHeld)
        {
            bool sprint = stickInput.magnitude > 0.88f;
            player.SetTestInputs(stickInput, sprint, touchGuardHeld);
            usingTouchInput = true;
        }
        else if (usingTouchInput)
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
            usingTouchInput = false;
        }
    }

    private void TriggerNearestInteractable()
    {
        // Trigger whichever interactable (Portal, Chest, Master NPC, Bronze Mirror) is currently in range!
        foreach (var portal in FindObjectsByType<StageTransitionPortal>(FindObjectsSortMode.None))
        {
            if (portal != null && portal.IsPlayerInRange) { portal.TryTriggerTransition(); return; }
        }
        foreach (var bossPortal in FindObjectsByType<BossArenaPortalInteractable>(FindObjectsSortMode.None))
        {
            if (bossPortal != null && bossPortal.IsPlayerInRange) { bossPortal.TriggerPortalTransition(); return; }
        }
        foreach (var chest in FindObjectsByType<LootChest>(FindObjectsSortMode.None))
        {
            if (chest != null && chest.IsPlayerInRange && !chest.IsOpened) { chest.TryOpen(); return; }
        }
        foreach (var mirror in FindObjectsByType<BronzeSunMirror>(FindObjectsSortMode.None))
        {
            if (mirror != null && player != null && Vector3.Distance(player.transform.position, mirror.transform.position) <= 3.6f)
            {
                mirror.RotateStep();
                return;
            }
        }
        var npc = FindAnyObjectByType<MasterNpcInteractable>();
        if (npc != null && npc.IsPlayerInRange)
        {
            npc.SendMessage("OpenDialogue", SendMessageOptions.DontRequireReceiver);
        }
    }

    private void BuildTouchCanvas()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("TouchEventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        var cGo = new GameObject("MobileTouchCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 50;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = cGo.GetComponent<CanvasGroup>();
        var rootRt = cGo.GetComponent<RectTransform>();

        // Right-half invisible camera drag surface (behind action buttons)
        var lookGo = new GameObject("CameraTouchDragPad", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
        lookGo.transform.SetParent(rootRt, false);
        var lookImg = lookGo.GetComponent<Image>();
        lookImg.color = new Color(0f, 0f, 0f, 0f);
        var lookRt = lookImg.rectTransform;
        lookRt.anchorMin = new Vector2(0.45f, 0.15f);
        lookRt.anchorMax = new Vector2(1f, 0.88f);
        lookRt.offsetMin = Vector2.zero;
        lookRt.offsetMax = Vector2.zero;
        var lookTrig = lookGo.GetComponent<EventTrigger>();
        var dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        dragEntry.callback.AddListener(ev =>
        {
            if (ev is PointerEventData ped && thirdPersonCam != null)
            {
                thirdPersonCam.AddExternalLookDelta(ped.delta);
            }
        });
        lookTrig.triggers.Add(dragEntry);

        // Left Virtual Thumbstick (bottom-left above vitals)
        BuildVirtualStick(rootRt);

        // Right Combat Action Cluster
        CreateTapButton(rootRt, "BtnAttack", "ATK", new Vector2(-150f, 195f), 132f, VermilionRim, () => player?.TriggerLightAttack());
        CreateTapButton(rootRt, "BtnHeavy", "HVY", new Vector2(-295f, 255f), 104f, BoneIvory, () => player?.TriggerHeavyAttack());
        CreateHoldButton(rootRt, "BtnGuard", "PARRY", new Vector2(-315f, 128f), 112f, VermilionRim,
            down: () => touchGuardHeld = true,
            up: () => touchGuardHeld = false);
        CreateTapButton(rootRt, "BtnDodge", "DODGE", new Vector2(-180f, 345f), 96f, BoneIvory, () => player?.TriggerDodge());
        CreateTapButton(rootRt, "BtnJump", "JUMP", new Vector2(-72f, 355f), 84f, BoneIvory, () => player?.TriggerJump());
        CreateTapButton(rootRt, "BtnLock", "LOCK", new Vector2(-425f, 235f), 80f, InkRim, () => player?.ToggleLockOn());
        CreateTapButton(rootRt, "BtnInteract", "E", new Vector2(-425f, 335f), 84f, BoneIvory, TriggerNearestInteractable);

        // Top-Right utility buttons (Tab Inventory + Pause)
        invLabel = CreateTopButton(rootRt, "BtnInv", LocalizationService.Get("touchBag"), new Vector2(-160f, -44f), () => player?.ToggleInventory());
        CreateTopButton(rootRt, "BtnPause", "II", new Vector2(-56f, -44f), () =>
        {
            if (PauseMenuController.Instance == null) return;
            if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();
            else PauseMenuController.Instance.Pause();
        });
    }

    private void BuildVirtualStick(RectTransform parent)
    {
        var padGo = new GameObject("VirtualStickBase", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
        padGo.transform.SetParent(parent, false);
        var padImg = padGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(padImg, InkPanel, sliced: true);
        var padRt = padImg.rectTransform;
        padRt.anchorMin = padRt.anchorMax = padRt.pivot = new Vector2(0f, 0f);
        padRt.anchoredPosition = new Vector2(170f, 230f);
        padRt.sizeDelta = new Vector2(210f, 210f);

        var knobGo = new GameObject("StickKnob", typeof(RectTransform), typeof(Image));
        knobGo.transform.SetParent(padRt, false);
        var knobImg = knobGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(knobImg, BoneIvory, sliced: true);
        knobImg.raycastTarget = false;
        var knobRt = knobImg.rectTransform;
        knobRt.anchorMin = knobRt.anchorMax = knobRt.pivot = new Vector2(0.5f, 0.5f);
        knobRt.sizeDelta = new Vector2(78f, 78f);

        var trig = padGo.GetComponent<EventTrigger>();
        void UpdateStick(BaseEventData ev)
        {
            if (ev is PointerEventData ped && RectTransformUtility.ScreenPointToLocalPointInRectangle(padRt, ped.position, ped.pressEventCamera, out Vector2 local))
            {
                const float maxR = 82f;
                Vector2 clamped = Vector2.ClampMagnitude(local, maxR);
                knobRt.anchoredPosition = clamped;
                stickInput = clamped / maxR;
            }
        }

        var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        down.callback.AddListener(UpdateStick);
        var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        drag.callback.AddListener(UpdateStick);
        var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        up.callback.AddListener(_ => { stickInput = Vector2.zero; knobRt.anchoredPosition = Vector2.zero; });

        trig.triggers.Add(down);
        trig.triggers.Add(drag);
        trig.triggers.Add(up);
    }

    private static void CreateTapButton(RectTransform parent, string name, string label, Vector2 offsetFromBottomRight, float size, Color rimColor, System.Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = offsetFromBottomRight;
        rt.sizeDelta = new Vector2(size, size);
        ZenithInkTheme.ApplyInkCard(go.GetComponent<Image>(), rimColor, sliced: true);

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(rt, false);
        var fillImg = fillGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(fillImg, InkPanel, sliced: true);
        var fRt = fillImg.rectTransform;
        fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
        fRt.offsetMin = new Vector2(3f, 3f); fRt.offsetMax = new Vector2(-3f, -3f);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(fRt, false);
        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(tmp);
        tmp.text = label;
        tmp.fontSize = size * 0.24f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = BoneIvory;
        tmp.raycastTarget = false;
        var tRt = tmp.rectTransform;
        tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;

        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());
    }

    private static void CreateHoldButton(RectTransform parent, string name, string label, Vector2 offsetFromBottomRight, float size, Color rimColor, System.Action down, System.Action up)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(EventTrigger));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = offsetFromBottomRight;
        rt.sizeDelta = new Vector2(size, size);
        ZenithInkTheme.ApplyInkCard(go.GetComponent<Image>(), rimColor, sliced: true);

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(rt, false);
        var fillImg = fillGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(fillImg, InkPanel, sliced: true);
        var fRt = fillImg.rectTransform;
        fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
        fRt.offsetMin = new Vector2(3f, 3f); fRt.offsetMax = new Vector2(-3f, -3f);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(fRt, false);
        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(tmp);
        tmp.text = label;
        tmp.fontSize = size * 0.22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = BoneIvory;
        tmp.raycastTarget = false;
        var tRt = tmp.rectTransform;
        tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;

        var trig = go.GetComponent<EventTrigger>();
        var dEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        dEntry.callback.AddListener(_ => down?.Invoke());
        var uEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        uEntry.callback.AddListener(_ => up?.Invoke());
        trig.triggers.Add(dEntry);
        trig.triggers.Add(uEntry);
    }

    private static TMP_Text CreateTopButton(RectTransform parent, string name, string label, Vector2 offsetFromTopRight, System.Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = offsetFromTopRight;
        rt.sizeDelta = new Vector2(82f, 54f);
        ZenithInkTheme.ApplyInkCard(go.GetComponent<Image>(), InkPanel, sliced: true);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(rt, false);
        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(tmp);
        tmp.text = label;
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = BoneIvory;
        tmp.raycastTarget = false;
        var tRt = tmp.rectTransform;
        tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;

        go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        return tmp;
    }
}
