using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Non-intrusive in-game trailer recording toolkit (gated behind Ctrl+Shift+F12):
/// - Ctrl+Shift+F12: Toggle Director Mode ON/OFF (defaults OFF)
/// - F6: Replay 6-panel Comic Intro Cutscene
/// - F7: A -&gt; B Smooth Dolly Camera Rail (Save A / Save B + 6s Glide / Clear)
/// - F8: Smooth Free-Cam (WASD + Q/E + Mouse Look, Shift fast, Alt slow, Z/X FOV, [/] speed)
/// - O : Orbit Target while in Free-Cam (Boss or Player)
/// - F9: Clean Cinema HUD Hide (hides ZenithGameplayHUD &amp; BossHUD)
/// - F10: Cinematic Slow-Motion Cycle (1.0x -&gt; 0.35x -&gt; 0.15x -&gt; 1.0x)
/// - F11: Full-screen Ink &amp; Ember ZENITH Trailer Outro Title Card
/// Automatically resets time scale, HUD visibility, and camera overrides on scene unload.
/// </summary>
[DefaultExecutionOrder(45)]
public sealed class TrailerCinemaDirector : MonoBehaviour
{
    public static TrailerCinemaDirector Instance { get; private set; }
    public static bool IsHudHidden { get; private set; }
    public static bool IsDirectorModeEnabled { get; private set; }

    public static void EnableDirectorMode(bool enabled)
    {
        IsDirectorModeEnabled = enabled;
        if (!enabled && Instance != null)
            Instance.ResetAll();
    }

    private static readonly Color InkObsidian = new Color(0.030f, 0.027f, 0.036f, 1f);
    private static readonly Color Gold = new Color(0.898f, 0.663f, 0.235f, 1f);
    private static readonly Color GoldHot = new Color(1.00f, 0.88f, 0.50f, 1f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1f);
    private static readonly Color Bone = new Color(0.937f, 0.914f, 0.867f, 1f);

    public bool IsFreeCamActive { get; private set; }
    public bool IsOrbitActive { get; private set; }
    public bool IsDollyPlaying { get; private set; }
    public bool IsTitleCardVisible { get; private set; }
    public float CurrentSlowMoScale { get; private set; } = 1f;

    private const float DollyDurationSeconds = 6.0f;
    private const float OrbitAngularSpeedDeg = 22f;

    private Canvas overlayCanvas;
    private CanvasGroup titleCardGroup;
    private RectTransform titleTextRt;
    private RectTransform titleBrushRt;
    private TMP_Text titleSubText;

    private CanvasGroup toastGroup;
    private TMP_Text toastText;
    private float toastTimer;

    private ThirdPersonCamera followCam;
    private Camera fallbackCam;
    private PlayerController cachedLockedPlayer;
    private bool appliedDirectorPlayerLock;

    // Free-cam state
    private Vector3 camPos;
    private float camYaw;
    private float camPitch;
    private float camFov = 58f;
    private float freeCamSpeed = 7.5f;

    // Dolly A -> B state
    private int dollyStage; // 0 = empty, 1 = A recorded, 2 = playing A->B
    private Vector3 dollyPosA, dollyPosB;
    private Quaternion dollyRotA, dollyRotB;
    private float dollyFovA, dollyFovB;
    private float dollyElapsed;

    // Orbit state
    private float orbitRadius = 4.6f;
    private float orbitHeight = 1.65f;
    private float orbitAngleDeg;

    // Track disabled BossHUD canvases during Cinema Mode
    private readonly List<Canvas> hiddenBossCanvases = new List<Canvas>();

    public Canvas GetOverlayCanvas() => overlayCanvas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoSpawn()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryAutoSpawnForActiveScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null)
            Instance.ResetAll();
        TryAutoSpawnForActiveScene();
    }

    private static void TryAutoSpawnForActiveScene()
    {
        if (Instance != null) return;
        if (FindAnyObjectByType<TrailerCinemaDirector>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<PlayerController>() == null) return;

        var go = new GameObject("TrailerCinemaDirector_Auto");
        go.AddComponent<TrailerCinemaDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildOverlayCanvas();
    }

    private void OnDestroy()
    {
        ResetAll();
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (PauseMenuController.IsPaused || KeybindRebindService.Listening || IntroCutscenePlayer.IsPlaying)
            return;

        HandleHotkeys();

        float dt = Time.unscaledDeltaTime;
        if (IsDollyPlaying)
            UpdateDolly(dt);
        else if (IsFreeCamActive)
            UpdateFreeCam(dt);

        UpdateTitleCardVisual(dt);
        UpdateToast(dt);
    }

    private void HandleHotkeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        if (ctrlHeld && shiftHeld && kb.f12Key.wasPressedThisFrame)
        {
            bool next = !IsDirectorModeEnabled;
            EnableDirectorMode(next);
            ShowToast(
                next ? "Director Mode: BẬT (F6-F11)" : "Director Mode: TẮT",
                next ? "Director Mode: ON (F6-F11)" : "Director Mode: OFF");
            return;
        }

        if (!IsDirectorModeEnabled)
            return;

        if (kb.f6Key.wasPressedThisFrame) ReplayIntroCutscene();
        if (kb.f7Key.wasPressedThisFrame) HandleDollyKey();
        if (kb.f8Key.wasPressedThisFrame) ToggleFreeCam();
        if (kb.f9Key.wasPressedThisFrame) ToggleHud();
        if (kb.f10Key.wasPressedThisFrame) CycleSlowMotion();
        if (kb.f11Key.wasPressedThisFrame) ToggleTitleCard();

        if (IsFreeCamActive && kb.oKey.wasPressedThisFrame)
            ToggleOrbit();
    }

    public void ToggleHud() => SetHudHidden(!IsHudHidden);

    public void SetHudHidden(bool hidden)
    {
        IsHudHidden = hidden;
        if (hidden)
        {
            toastTimer = 0f;
            if (toastGroup != null) toastGroup.alpha = 0f;
            HideBossHudCanvases();
        }
        else
        {
            RestoreBossHudCanvases();
        }
    }

    public void CycleSlowMotion()
    {
        float next = CurrentSlowMoScale > 0.75f ? 0.35f : (CurrentSlowMoScale > 0.22f ? 0.15f : 1.0f);
        SetSlowMotion(next);
        ShowToast($"Slow-Mo: {next:0.00}x", $"Slow-Mo: {next:0.00}x");
    }

    public void SetSlowMotion(float scale)
    {
        CurrentSlowMoScale = Mathf.Clamp(scale, 0.05f, 1.5f);
        Time.timeScale = CurrentSlowMoScale;
        Time.fixedDeltaTime = 0.02f * CurrentSlowMoScale;
    }

    public void ToggleFreeCam()
    {
        ResolveSceneCameras();
        if (IsFreeCamActive)
        {
            ReleaseCameraControl();
            ShowToast("Camera Gameplay", "Gameplay Camera");
            return;
        }

        IsDollyPlaying = false;
        dollyStage = 0;
        IsOrbitActive = false;

        Transform activeCamTf = GetActiveCameraTransform();
        if (activeCamTf != null)
        {
            camPos = activeCamTf.position;
            Vector3 e = activeCamTf.eulerAngles;
            camYaw = e.y;
            camPitch = e.x > 180f ? e.x - 360f : e.x;
            camFov = followCam != null ? followCam.CurrentFov : (fallbackCam != null ? fallbackCam.fieldOfView : 60f);
        }

        DisablePlayerInputForCam();
        IsFreeCamActive = true;
        ApplyCameraPose(camPos, Quaternion.Euler(camPitch, camYaw, 0f), camFov);
        ShowToast("Free-Cam BẬT (WASD / Q-E / O Xoay / Z-X Zoom)", "Free-Cam ON (WASD / Q-E / O Orbit / Z-X Zoom)");
    }

    public void ToggleOrbit()
    {
        if (!IsFreeCamActive)
            ToggleFreeCam();

        IsOrbitActive = !IsOrbitActive;
        if (IsOrbitActive)
        {
            Transform target = ResolveOrbitTarget();
            if (target != null)
            {
                Vector3 delta = camPos - target.position;
                Vector2 flat = new Vector2(delta.x, delta.z);
                orbitRadius = Mathf.Clamp(flat.magnitude, 2.2f, 16f);
                orbitHeight = Mathf.Clamp(delta.y, 0.4f, 8f);
                orbitAngleDeg = Mathf.Atan2(delta.z, delta.x) * Mathf.Rad2Deg;
            }
            ShowToast("Tự động xoay quanh mục tiêu", "Auto-Orbit ON");
        }
        else
        {
            ShowToast("Tắt xoay quanh mục tiêu", "Auto-Orbit OFF");
        }
    }

    public void HandleDollyKey()
    {
        ResolveSceneCameras();
        Transform activeCamTf = GetActiveCameraTransform();
        if (activeCamTf == null) return;

        if (dollyStage == 0)
        {
            dollyPosA = activeCamTf.position;
            dollyRotA = activeCamTf.rotation;
            dollyFovA = followCam != null ? followCam.CurrentFov : (fallbackCam != null ? fallbackCam.fieldOfView : 60f);
            dollyStage = 1;
            ShowToast("Dolly: Đã lưu Điểm A (bấm F7 lần nữa để lướt)", "Dolly Point A Saved (F7 again for B)");
        }
        else if (dollyStage == 1)
        {
            dollyPosB = activeCamTf.position;
            dollyRotB = activeCamTf.rotation;
            dollyFovB = followCam != null ? followCam.CurrentFov : (fallbackCam != null ? fallbackCam.fieldOfView : 60f);
            if (Vector3.Distance(dollyPosA, dollyPosB) < 0.1f)
            {
                dollyPosB = dollyPosA + activeCamTf.forward * 3.5f + activeCamTf.right * 1.2f;
            }
            dollyStage = 2;
            dollyElapsed = 0f;
            IsDollyPlaying = true;
            IsFreeCamActive = false;
            IsOrbitActive = false;
            DisablePlayerInputForCam();
            ApplyCameraPose(dollyPosA, dollyRotA, dollyFovA);
            ShowToast("Dolly: Đang lướt A -> B", "Dolly A -> B Playing");
        }
        else
        {
            dollyStage = 0;
            IsDollyPlaying = false;
            ReleaseCameraControl();
            ShowToast("Dolly: Đã xóa", "Dolly Cleared");
        }
    }

    public void ToggleTitleCard(bool? explicitState = null)
    {
        bool next = explicitState ?? !IsTitleCardVisible;
        IsTitleCardVisible = next;
        if (titleCardGroup != null)
        {
            titleCardGroup.gameObject.SetActive(next);
            titleCardGroup.alpha = next ? 1f : 0f;
        }
        RefreshTitleLocalization();
        if (next)
            SetHudHidden(true);
    }

    public void ReplayIntroCutscene()
    {
        IntroCutscenePlayer.PlayStandalone();
    }

    public void ResetAll()
    {
        IsHudHidden = false;
        RestoreBossHudCanvases();
        SetSlowMotion(1.0f);
        IsTitleCardVisible = false;
        if (titleCardGroup != null)
        {
            titleCardGroup.alpha = 0f;
            titleCardGroup.gameObject.SetActive(false);
        }
        dollyStage = 0;
        IsDollyPlaying = false;
        ReleaseCameraControl();
    }

    private void UpdateFreeCam(float dt)
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.leftBracketKey.wasPressedThisFrame) freeCamSpeed = Mathf.Max(1.5f, freeCamSpeed - 1.5f);
        if (kb.rightBracketKey.wasPressedThisFrame) freeCamSpeed = Mathf.Min(28f, freeCamSpeed + 1.5f);

        if (kb.zKey.isPressed) camFov = Mathf.Max(26f, camFov - 22f * dt);
        if (kb.xKey.isPressed) camFov = Mathf.Min(78f, camFov + 22f * dt);

        if (IsOrbitActive)
        {
            Transform target = ResolveOrbitTarget();
            if (target != null)
            {
                orbitAngleDeg += OrbitAngularSpeedDeg * dt;
                float rad = orbitAngleDeg * Mathf.Deg2Rad;
                Vector3 focus = target.position + Vector3.up * 1.15f;
                camPos = target.position + new Vector3(Mathf.Cos(rad) * orbitRadius, orbitHeight, Mathf.Sin(rad) * orbitRadius);
                Quaternion look = Quaternion.LookRotation((focus - camPos).normalized, Vector3.up);
                Vector3 e = look.eulerAngles;
                camYaw = e.y;
                camPitch = e.x > 180f ? e.x - 360f : e.x;
                ApplyCameraPose(camPos, look, camFov);
                return;
            }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue();
            camYaw += delta.x * 0.14f;
            camPitch = Mathf.Clamp(camPitch - delta.y * 0.14f, -80f, 80f);
        }

        Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0f);
        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += rot * Vector3.forward;
        if (kb.sKey.isPressed) move -= rot * Vector3.forward;
        if (kb.dKey.isPressed) move += rot * Vector3.right;
        if (kb.aKey.isPressed) move -= rot * Vector3.right;
        if (kb.eKey.isPressed) move += Vector3.up;
        if (kb.qKey.isPressed) move -= Vector3.up;

        float mul = (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) ? 2.6f : (kb.leftAltKey.isPressed ? 0.35f : 1.0f);
        if (move.sqrMagnitude > 0.0001f)
            camPos += move.normalized * (freeCamSpeed * mul * dt);

        ApplyCameraPose(camPos, rot, camFov);
    }

    private void UpdateDolly(float dt)
    {
        dollyElapsed += dt;
        float t = Mathf.Clamp01(dollyElapsed / DollyDurationSeconds);
        float smooth = t * t * (3f - 2f * t);
        Vector3 pos = Vector3.Lerp(dollyPosA, dollyPosB, smooth);
        Quaternion rot = Quaternion.Slerp(dollyRotA, dollyRotB, smooth);
        float fov = Mathf.Lerp(dollyFovA, dollyFovB, smooth);
        ApplyCameraPose(pos, rot, fov);

        if (t >= 1f)
        {
            IsDollyPlaying = false;
            dollyStage = 0;
            ReleaseCameraControl();
        }
    }

    private void UpdateTitleCardVisual(float dt)
    {
        if (!IsTitleCardVisible || titleCardGroup == null) return;
        float pulse = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 1.6f);
        if (titleTextRt != null) titleTextRt.localScale = Vector3.one * pulse;
        if (titleBrushRt != null)
        {
            float w = Mathf.MoveTowards(titleBrushRt.sizeDelta.x, 420f, dt * 620f);
            titleBrushRt.sizeDelta = new Vector2(w, 4.5f);
        }
    }

    private void UpdateToast(float dt)
    {
        if (toastGroup == null) return;
        if (toastTimer > 0f && !IsHudHidden)
        {
            toastTimer = Mathf.Max(0f, toastTimer - dt);
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 1f, dt * 10f);
        }
        else if (toastGroup.alpha > 0f)
        {
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, 0f, dt * 6f);
        }
    }

    private void ShowToast(string vi, string en)
    {
        if (IsHudHidden || toastText == null) return;
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        toastText.text = isEn ? en : vi;
        toastTimer = 2.2f;
    }

    private void RefreshTitleLocalization()
    {
        if (titleSubText == null) return;
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        titleSubText.text = isEn ? "WHERE THE SUN STANDS STILL" : "NƠI MẶT TRỜI NGỪNG TRÔI";
    }

    private void ResolveSceneCameras()
    {
        if (followCam == null) followCam = FindAnyObjectByType<ThirdPersonCamera>();
        if (fallbackCam == null) fallbackCam = Camera.main;
    }

    private Transform GetActiveCameraTransform()
    {
        if (followCam != null) return followCam.transform;
        if (fallbackCam != null) return fallbackCam.transform;
        return null;
    }

    private void ApplyCameraPose(Vector3 pos, Quaternion rot, float fov)
    {
        if (followCam != null)
        {
            followCam.SetCinematicOverride(true, pos, rot, fov);
        }
        else if (fallbackCam != null)
        {
            fallbackCam.transform.SetPositionAndRotation(pos, rot);
            fallbackCam.fieldOfView = fov;
        }
    }

    private void ReleaseCameraControl()
    {
        IsFreeCamActive = false;
        IsOrbitActive = false;
        if (followCam != null && followCam.CinematicOverrideActive)
            followCam.SetCinematicOverride(false, followCam.transform.position, followCam.transform.rotation, followCam.CurrentFov);
        RestorePlayerInputAfterCam();
    }

    private void DisablePlayerInputForCam()
    {
        if (appliedDirectorPlayerLock) return;
        if (cachedLockedPlayer == null)
            cachedLockedPlayer = FindAnyObjectByType<PlayerController>();
        if (cachedLockedPlayer != null && !cachedLockedPlayer.IsCinematicLocked)
        {
            cachedLockedPlayer.SetCinematicLock(true);
            appliedDirectorPlayerLock = true;
        }
    }

    private void RestorePlayerInputAfterCam()
    {
        if (appliedDirectorPlayerLock && cachedLockedPlayer != null)
        {
            cachedLockedPlayer.SetCinematicLock(false);
        }
        cachedLockedPlayer = null;
        appliedDirectorPlayerLock = false;
    }

    private Transform ResolveOrbitTarget()
    {
        var boss = FindAnyObjectByType<LavaBossController>();
        if (boss != null) return boss.transform;
        var player = FindAnyObjectByType<PlayerController>();
        return player != null ? player.transform : null;
    }

    private void HideBossHudCanvases()
    {
        hiddenBossCanvases.Clear();
        var bossHud = FindAnyObjectByType<BossHUDController>();
        if (bossHud == null) return;
        var canvas = bossHud.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.enabled)
        {
            canvas.enabled = false;
            hiddenBossCanvases.Add(canvas);
        }
    }

    private void RestoreBossHudCanvases()
    {
        for (int i = 0; i < hiddenBossCanvases.Count; i++)
        {
            if (hiddenBossCanvases[i] != null)
                hiddenBossCanvases[i].enabled = true;
        }
        hiddenBossCanvases.Clear();
    }

    private static void ResolveFonts(out TMP_FontAsset header, out TMP_FontAsset body)
    {
        header = null;
        body = null;
        var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < fonts.Length; i++)
        {
            var f = fonts[i];
            if (f == null) continue;
            if (header == null && f.name.Contains("CormorantGaramond")) header = f;
            if (body == null && f.name.Contains("BeVietnamPro")) body = f;
        }
        if (body == null) body = TMP_Settings.defaultFontAsset;
        if (header == null) header = body;
    }

    private void BuildOverlayCanvas()
    {
        ResolveFonts(out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

        var cGo = new GameObject("TrailerDirectorCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cGo.transform.SetParent(transform, false);
        overlayCanvas = cGo.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 115;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootRt = cGo.GetComponent<RectTransform>();

        // 1. Full-screen ZENITH Trailer Outro Title Card (F11)
        var cardGo = new GameObject("TrailerOutroTitleCard", typeof(RectTransform), typeof(CanvasGroup));
        cardGo.transform.SetParent(rootRt, false);
        titleCardGroup = cardGo.GetComponent<CanvasGroup>();
        titleCardGroup.alpha = 0f;
        titleCardGroup.blocksRaycasts = false;
        var cardRt = cardGo.GetComponent<RectTransform>();
        Stretch(cardRt);

        var bg = MakeImg(cardRt, "ObsidianBackdrop", InkObsidian);
        Stretch(bg.rectTransform);

        var crimsonGlow = MakeImg(cardRt, "CrimsonSunDisk", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.22f));
        crimsonGlow.rectTransform.anchorMin = crimsonGlow.rectTransform.anchorMax = new Vector2(0.5f, 0.53f);
        crimsonGlow.rectTransform.sizeDelta = new Vector2(360f, 360f);
        crimsonGlow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var innerDark = MakeImg(cardRt, "ObsidianCore", new Color(0.03f, 0.025f, 0.035f, 0.72f));
        innerDark.rectTransform.anchorMin = innerDark.rectTransform.anchorMax = new Vector2(0.5f, 0.53f);
        innerDark.rectTransform.sizeDelta = new Vector2(880f, 240f);

        var mainTitle = MakeTxt(cardRt, "MainTitle", headerFont, 108f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        mainTitle.characterSpacing = 22f;
        mainTitle.text = "ZENITH";
        titleTextRt = mainTitle.rectTransform;
        titleTextRt.anchorMin = titleTextRt.anchorMax = new Vector2(0.5f, 0.56f);
        titleTextRt.sizeDelta = new Vector2(920f, 130f);

        var brush = MakeImg(cardRt, "VermilionSlash", Vermilion);
        titleBrushRt = brush.rectTransform;
        titleBrushRt.anchorMin = titleBrushRt.anchorMax = new Vector2(0.5f, 0.45f);
        titleBrushRt.sizeDelta = new Vector2(60f, 4.5f);

        titleSubText = MakeTxt(cardRt, "SubTitle", bodyFont, 22f, GoldHot, TextAlignmentOptions.Center, FontStyles.Bold);
        titleSubText.characterSpacing = 6f;
        titleSubText.rectTransform.anchorMin = titleSubText.rectTransform.anchorMax = new Vector2(0.5f, 0.37f);
        titleSubText.rectTransform.sizeDelta = new Vector2(860f, 42f);

        cardGo.SetActive(false);

        // 2. Subtle temporary feedback pill (bottom-center; never visible in F9 Clean Cinema Mode)
        var toastBg = MakeImg(rootRt, "CinemaToast", new Color(0.035f, 0.032f, 0.044f, 0.88f));
        toastGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        var tRt = toastBg.rectTransform;
        tRt.anchorMin = tRt.anchorMax = new Vector2(0.5f, 0f);
        tRt.pivot = new Vector2(0.5f, 0f);
        tRt.anchoredPosition = new Vector2(0f, 128f);
        tRt.sizeDelta = new Vector2(560f, 36f);

        toastText = MakeTxt(tRt, "Label", bodyFont, 15f, GoldHot, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(toastText.rectTransform, 14f, 0f);
    }

    private static Image MakeImg(Transform parent, string name, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI MakeTxt(Transform parent, string name, TMP_FontAsset font, float size, Color col, TextAlignmentOptions align, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = col;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rt, float px, float py)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, py);
        rt.offsetMax = new Vector2(-px, -py);
    }
}
