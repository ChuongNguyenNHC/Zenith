using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Permanent 3D realtime cutscene director for ZENITH:
/// 1. Seamless 3D Opening Intro in Stage1_MountainForest (high unobstructed aerial landmark flythrough ->
///    smooth tilt up to open Zenith sky with calligraphic ZENITH title drop -> slow tilt & curved descent
///    directly into the live ThirdPersonCamera behind the player).
/// 2. 3D Realtime Post-Boss Epilogue in LavaBossArena (low-angle orbit across defeated Titan's ashes & MC ->
///    upward tilt toward the unmoving blazing Zenith sun -> calligraphic ZENITH + To Be Continued -> fade out).
/// Zero .unity scene edits required; integrates with IntroCutscenePlayer.IsPlaying and SkipAutoPlayForTests.
/// </summary>
public sealed class ZenithRealtimeCutsceneDirector : MonoBehaviour
{
    public static ZenithRealtimeCutsceneDirector ActiveInstance { get; private set; }
    public static bool IsPlaying { get; private set; }
    public static string CurrentOverlayText { get; private set; } = string.Empty;

    private static bool queuedOpeningIntro;

    // Stage 1 fallback coordinates (verified against Stage1_MountainForest.unity)
    private static readonly Vector3 FallbackHermitagePos = new Vector3(-12f, 3f, -150f);
    private static readonly Vector3 FallbackBrookBridgePos = new Vector3(-4.5f, 2.48f, -112f);
    private static readonly Vector3 FallbackJadePondPos = new Vector3(-5f, 1.85f, -94.21f);
    private static readonly Vector3 FallbackMoonGatePos = new Vector3(18f, 11.5f, 68f);

    private const float IntroTotalDuration = 16.0f;
    private const float IntroFlythroughEnd = 8.2f;
    private const float IntroSkyTitleEnd = 11.8f;
    private const float EpilogueTotalDuration = 13.0f;
    private const float LetterboxHeight1080p = 138f; // Exact 2.39:1 cinema matte on 1920x1080

    private static readonly Color ObsidianInk = new Color(0.030f, 0.027f, 0.036f, 1f);
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color CinderWhite = ZenithInkTheme.CinderWhite;

    public int CurrentBeatIndex { get; private set; }
    public bool IsOpeningIntro { get; private set; }
    public bool IsPostBossEpilogue { get; private set; }
    public bool IsTitleBeatActive { get; private set; }

    public Canvas GetRootCanvas() => rootCanvas;
    public void SkipForTest() => skipRequested = true;
    public void JumpToTimeForTest(float elapsedSeconds) => sequenceElapsed = Mathf.Max(0f, elapsedSeconds);

    // Runtime UI
    private Canvas rootCanvas;
    private RectTransform topBarRect;
    private RectTransform bottomBarRect;
    private Image topBarRim;
    private Image bottomBarRim;
    private Image inkFadeOverlay;
    private TMP_Text captionText;
    private CanvasGroup captionGroup;
    private CanvasGroup skipHintGroup;
    private TMP_Text skipHintText;

    private CanvasGroup titleGroup;
    private TMP_Text titleMainText;
    private TMP_Text titleSubText;
    private RectTransform titleBrushBar;
    private Image titleSealImage;

    // Scene & Actor State
    private PlayerController player;
    private PlayerInput playerInput;
    private PlayerHealth playerHealth;
    private PlayerSunburnController playerSunburn;
    private ThirdPersonCamera thirdPersonCamera;
    private Camera mainCamera;

    private Vector3 playerStartPos;
    private Quaternion playerStartRot;
    private bool playerPoseCaptured;
    private bool priorPlayerEnabled;
    private bool priorSunburnEnabled;
    private bool priorCameraEnabled;
    private bool priorCursorVisible;
    private CursorLockMode priorCursorLock;

    private readonly List<(DesertEnemyController enemy, bool wasEnabled, string prevTag)> pausedDesertEnemies =
        new List<(DesertEnemyController, bool, string)>();
    private readonly List<(SparringEnemy enemy, bool wasEnabled)> pausedSparringEnemies =
        new List<(SparringEnemy, bool)>();

    // Epilogue Lighting / Atmosphere Snapshot
    private bool capturedAtmosphere;
    private bool priorFog;
    private Color priorFogColor;
    private float priorFogDensity;
    private Color priorAmbientLight;
    private Light sceneDirectionalSun;
    private float priorSunIntensity;
    private Color priorSunColor;
    private Quaternion priorSunRotation;
    private GameObject epilogueSolarDisc;
    private Material epilogueSolarDiscMat;
    private AudioSource epilogueRumbleSource;

    // Execution state
    private bool skipRequested;
    private bool cleanedUp;
    private float sequenceElapsed;
    private int startFrameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        queuedOpeningIntro = false;
        IsPlaying = false;
        CurrentOverlayText = string.Empty;
        ActiveInstance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryConsumeQueuedIntro(SceneManager.GetActiveScene());
    }

    /// <summary>
    /// Queues the 3D Seamless Opening Intro to auto-play as soon as Stage1_MountainForest loads.
    /// </summary>
    public static void QueueOpeningIntro()
    {
        queuedOpeningIntro = true;
    }

    /// <summary>
    /// Plays the 3D Seamless Opening Intro in the currently loaded Stage1_MountainForest scene.
    /// </summary>
    public static IEnumerator PlayOpeningIntroBlocking(MonoBehaviour host)
    {
        var director = CreateDirector("ZenithRealtimeCutsceneDirector_Intro");
        yield return director.RunOpeningIntroRoutine();
    }

    /// <summary>
    /// Launches the 3D Seamless Opening Intro standalone without blocking the caller coroutine.
    /// </summary>
    public static void PlayOpeningIntroStandalone(Action onFinished = null)
    {
        if (IsPlaying) return;
        var director = CreateDirector("ZenithRealtimeCutsceneDirector_Intro");
        director.StartCoroutine(director.RunStandaloneWrapper(director.RunOpeningIntroRoutine(), onFinished));
    }

    /// <summary>
    /// Plays the 3D Realtime Post-Boss Epilogue in LavaBossArena (~13s, spoiler-free, skippable).
    /// </summary>
    public static IEnumerator PlayPostBossEpilogueBlocking(MonoBehaviour host)
    {
        var director = CreateDirector("ZenithRealtimeCutsceneDirector_Epilogue");
        yield return director.RunPostBossEpilogueRoutine();
    }

    /// <summary>
    /// Launches the 3D Realtime Post-Boss Epilogue standalone.
    /// </summary>
    public static void PlayPostBossEpilogueStandalone(Action onFinished = null)
    {
        if (IsPlaying) return;
        var director = CreateDirector("ZenithRealtimeCutsceneDirector_Epilogue");
        director.StartCoroutine(director.RunStandaloneWrapper(director.RunPostBossEpilogueRoutine(), onFinished));
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryConsumeQueuedIntro(scene);
    }

    private static void TryConsumeQueuedIntro(Scene scene)
    {
        if (!Application.isPlaying || !queuedOpeningIntro) return;
        if (!scene.IsValid() || !string.Equals(scene.name, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        queuedOpeningIntro = false;
        if (IntroCutscenePlayer.SkipAutoPlayForTests) return;
        if (IsPlaying) return;

        PlayOpeningIntroStandalone();
    }

    private static ZenithRealtimeCutsceneDirector CreateDirector(string objectName)
    {
        if (ActiveInstance != null)
        {
            Destroy(ActiveInstance.gameObject);
            ActiveInstance = null;
        }

        var go = new GameObject(objectName);
        return go.AddComponent<ZenithRealtimeCutsceneDirector>();
    }

    private IEnumerator RunStandaloneWrapper(IEnumerator routine, Action onFinished)
    {
        yield return routine;
        onFinished?.Invoke();
    }

    private void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            Destroy(gameObject);
            return;
        }

        ActiveInstance = this;
        startFrameCount = Time.frameCount;
        BuildCanvas();
    }

    private void OnDestroy()
    {
        CleanupAndRestore();
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void Update()
    {
        if (!IsPlaying) return;

        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
        {
            skipRequested = true;
            return;
        }

        if (Time.frameCount > startFrameCount && sequenceElapsed >= 0.25f)
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                skipRequested = true;
            }
        }
    }

    // =========================================================================
    // 1. 3D SEAMLESS OPENING INTRO (Stage1_MountainForest)
    // =========================================================================

    private IEnumerator RunOpeningIntroRoutine()
    {
        IsPlaying = true;
        IsOpeningIntro = true;
        IsPostBossEpilogue = false;
        IsTitleBeatActive = false;
        CurrentBeatIndex = 0;
        skipRequested = false;
        cleanedUp = false;
        CurrentOverlayText = string.Empty;

        try
        {
            // Allow scene Start() hooks (e.g. Bonfire, ThirdPersonCamera) one frame to initialize cleanly
            yield return null;

            CacheSceneActors();
            DisablePlayerAndPauseEnemiesForIntro();

            // Suppress ZoneTitleBannerUI overlap if it auto-fired on Stage1 load
            if (ZoneTitleBannerUI.Instance != null && ZoneTitleBannerUI.Instance.gameObject != null)
            {
                ZoneTitleBannerUI.Instance.gameObject.SetActive(false);
            }

            // Capture & ground-probe NewMC starting pose (player remains cleanly idle — no skill showcase)
            CaptureAndGroundPlayerStartPose();
            SetPlayerIdleAtStartPose();

            // Resolve Stage 1 landmarks dynamically with safe fallbacks
            Vector3 hermitagePos = ResolveLandmarkPosition("Zone1_MasterHermitage", FallbackHermitagePos);
            Vector3 brookPos = ResolveLandmarkPosition("Zone1_BrookBridge", FallbackBrookBridgePos);
            Vector3 pondPos = ResolveLandmarkPosition("Zone1_JadePondWater", FallbackJadePondPos);
            Vector3 moonGatePos = ResolveMoonGatePosition();

            Vector3 mcForward = playerStartRot * Vector3.forward;
            mcForward.y = 0f;
            if (mcForward.sqrMagnitude < 0.001f) mcForward = Vector3.forward;
            mcForward.Normalize();
            Vector3 mcRight = Vector3.Cross(Vector3.up, mcForward).normalized;

            // Live ThirdPersonCamera Sifu explore target pose behind player's right shoulder
            float targetYaw = Quaternion.LookRotation(mcForward, Vector3.up).eulerAngles.y;
            Quaternion gameplayRot = Quaternion.Euler(13.0f, targetYaw, 0f);
            Vector3 gameplayPivot = playerStartPos + Vector3.up * 0.58f + mcRight * 0.46f;
            Vector3 gameplayCamPos = gameplayPivot - (gameplayRot * Vector3.forward * 1.82f);
            Vector3 gameplayLook = gameplayPivot + (gameplayRot * Vector3.forward * 10.0f);

            // Sky vantage point positioned cleanly high above/behind the courtyard (zero tree/roof occlusion)
            Vector3 skyAnchorPos = EnsureClearAerialPosition(
                playerStartPos - mcForward * 15.0f + mcRight * 3.2f + Vector3.up * 23.0f,
                minAboveTerrain: 22.0f,
                minAboveObstacle: 11.0f);
            Vector3 skyPeakPos = EnsureClearAerialPosition(
                skyAnchorPos - mcForward * 2.2f + Vector3.up * 3.8f,
                minAboveTerrain: 25.0f,
                minAboveObstacle: 13.0f);

            // Gentle, slow wide-vista Catmull-Rom glide for Beat 0 (0.0s -> 8.2s):
            // ~95m total arc (~11.5 m/s serene drone pace) well above every tree crown & roof
            Vector3 valleyCenter = Vector3.Lerp(brookPos, pondPos, 0.55f);
            Vector3[] flyCamWaypoints =
            {
                EnsureClearAerialPosition(pondPos + new Vector3(24f, 28f, 16f), 26f, 12f),
                EnsureClearAerialPosition(valleyCenter + new Vector3(14f, 27f, -6f), 25f, 12f),
                EnsureClearAerialPosition(brookPos + new Vector3(-14f, 26f, -14f), 24f, 12f),
                EnsureClearAerialPosition(Vector3.Lerp(brookPos, hermitagePos, 0.65f) + new Vector3(-10f, 25f, -10f), 24f, 11f),
                skyAnchorPos,
            };

            Vector3[] flyLookWaypoints =
            {
                Vector3.Lerp(pondPos, moonGatePos, 0.25f) + Vector3.up * 3.0f,
                pondPos + Vector3.up * 2.5f,
                brookPos + Vector3.up * 2.0f,
                hermitagePos + Vector3.up * 5.0f,
                playerStartPos + mcForward * 18.0f + Vector3.up * 9.0f,
            };

            // Open-sky look point (tilted cleanly upward into open sky above all silhouettes)
            Vector3 skyLookStart = flyLookWaypoints[flyLookWaypoints.Length - 1];
            Vector3 skyLookUp = skyPeakPos + mcForward * 34.0f + Vector3.up * 26.0f;

            // Smooth curved descent control points from high sky down behind player's shoulder
            Vector3 descentCtrl1 = EnsureClearAerialPosition(
                Vector3.Lerp(skyPeakPos, gameplayCamPos, 0.36f) - mcForward * 3.0f + mcRight * 1.4f + Vector3.up * 4.5f,
                minAboveTerrain: 12.0f,
                minAboveObstacle: 5.5f);
            Vector3 descentCtrl2 = playerStartPos - mcForward * 4.4f + mcRight * 0.95f + Vector3.up * 2.75f;
            descentCtrl2 = ResolveDescentClearance(gameplayPivot, descentCtrl2);

            bool titleSoundPlayed = false;
            float smoothedClearY = flyCamWaypoints[0].y;

            // Start immediately with smooth Ink Veil fade-in into high aerial vista
            SetLetterboxAmount(1f);
            SetSkipHintAlpha(1f);
            SetInkFadeAlpha(1f);
            TryPlayCue("SFX_PortalEnter", 0.42f, 0.72f, UISound.Confirm);

            sequenceElapsed = 0f;
            while (sequenceElapsed < IntroTotalDuration && !skipRequested)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
                sequenceElapsed += dt;
                float t = sequenceElapsed;
                bool isEn = IsEnglish();

                // -------------------------------------------------------------
                // Beat 0 (0.0s - 8.2s): High Unobstructed Panoramic Aerial Flythrough
                // -------------------------------------------------------------
                if (t < IntroFlythroughEnd)
                {
                    CurrentBeatIndex = 0;
                    IsTitleBeatActive = false;
                    SetTitleOverlay(false, string.Empty, string.Empty, 0f, 0f, 1f);
                    SetInkFadeAlpha(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.15f)));

                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / IntroFlythroughEnd));
                    Vector3 camPos = EvaluateCatmullRomChain(flyCamWaypoints, u);
                    float safeY = ComputeMinimumClearY(camPos, minAboveTerrain: 20.0f, minAboveObstacle: 8.5f);
                    float targetY = Mathf.Max(camPos.y, safeY);
                    smoothedClearY = Mathf.Lerp(smoothedClearY, targetY, 1f - Mathf.Exp(-6.0f * dt));
                    camPos.y = Mathf.Max(targetY, smoothedClearY);

                    Vector3 lookAt = EvaluateCatmullRomChain(flyLookWaypoints, u);
                    float fov = Mathf.Lerp(56f, 52f, u);
                    ApplyCinematicCamera(camPos, lookAt, fov);

                    if (t < 3.2f)
                    {
                        string b0Line = isEn
                            ? "WHEN THE SUN STOOD STILL AT ZENITH..."
                            : "KHI MẶT TRỜI NGỪNG LẶN GIỮA THIÊN ĐỈNH...";
                        float capAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.20f) / 0.55f))
                                       * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((3.15f - t) / 0.50f));
                        SetCaption(b0Line, capAlpha);
                        CurrentOverlayText = capAlpha > 0.05f ? b0Line : string.Empty;
                    }
                    else
                    {
                        SetCaption(string.Empty, 0f);
                        CurrentOverlayText = string.Empty;
                    }
                }
                // -------------------------------------------------------------
                // Beat 1 (8.2s - 11.8s): Smooth Tilt Up to Open Sky + ZENITH Title Drop
                // -------------------------------------------------------------
                else if (t < IntroSkyTitleEnd)
                {
                    CurrentBeatIndex = 1;
                    SetInkFadeAlpha(0f);
                    SetCaption(string.Empty, 0f);

                    float bt = t - IntroFlythroughEnd; // 0.0 -> 3.6s
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / (IntroSkyTitleEnd - IntroFlythroughEnd)));
                    float tiltU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / 1.15f));

                    Vector3 camPos = Vector3.Lerp(skyAnchorPos, skyPeakPos, u);
                    Vector3 lookAt = Vector3.Lerp(skyLookStart, skyLookUp, tiltU);
                    ApplyCinematicCamera(camPos, lookAt, Mathf.Lerp(52f, 50f, u));

                    if (!titleSoundPlayed && bt >= 0.25f)
                    {
                        titleSoundPlayed = true;
                        TryPlayCue(null, 1f, 1f, UISound.Confirm);
                    }

                    IsTitleBeatActive = true;
                    string sub = isEn
                        ? "WHEN THE SUN STOOD STILL AT ZENITH"
                        : "KHI MẶT TRỜI NGỪNG LẶN Ở THIÊN ĐỈNH";
                    float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((bt - 0.25f) / 0.60f));
                    float fadeOut = bt > 2.65f
                        ? Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((bt - 2.65f) / 0.95f))
                        : 1f;
                    float titleAlpha = fadeIn * fadeOut;
                    float barWidth = Mathf.Lerp(40f, 380f, Mathf.Clamp01((bt - 0.25f) / 0.60f));
                    float scale = Mathf.Lerp(0.96f, 1.03f, u);
                    SetTitleOverlay(true, "ZENITH", sub, titleAlpha, barWidth, scale);
                    CurrentOverlayText = titleAlpha > 0.05f ? $"ZENITH\n{sub}" : string.Empty;
                }
                // -------------------------------------------------------------
                // Beat 2 (11.8s - 16.0s): Slow Tilt Down from Sky & Curved Descent to Player Camera
                // -------------------------------------------------------------
                else
                {
                    CurrentBeatIndex = 2;
                    IsTitleBeatActive = false;
                    SetInkFadeAlpha(0f);
                    SetCaption(string.Empty, 0f);
                    SetTitleOverlay(false, string.Empty, string.Empty, 0f, 0f, 1f);
                    CurrentOverlayText = string.Empty;

                    float bt = t - IntroSkyTitleEnd; // 0.0 -> 4.2s
                    float duration = IntroTotalDuration - IntroSkyTitleEnd;
                    float rawU = Mathf.Clamp01(bt / duration);
                    // Smootherstep (C2 continuous) for ultra-gentle sky tilt & seamless landing behind shoulder
                    float u = rawU * rawU * rawU * (rawU * (rawU * 6f - 15f) + 10f);

                    Vector3 camPos = EvaluateCubicBezier(skyPeakPos, descentCtrl1, descentCtrl2, gameplayCamPos, u);
                    if (rawU > 0.45f)
                    {
                        Vector3 safeDesc = ResolveDescentClearance(gameplayPivot, camPos);
                        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rawU - 0.45f) / 0.25f));
                        camPos = Vector3.Lerp(camPos, safeDesc, blend);
                    }

                    // Tilt down gently from open sky -> player silhouette -> live gameplay forward look
                    Vector3 midPlayerLook = playerStartPos + Vector3.up * 1.45f;
                    Vector3 lookAt = EvaluateQuadraticBezier(skyLookUp, midPlayerLook, gameplayLook, u);
                    float fov = Mathf.Lerp(50f, 62f, u);
                    ApplyCinematicCamera(camPos, lookAt, fov);

                    // Open cinema letterbox bars & fade skip hint cleanly into live gameplay (ZERO black cut!)
                    if (bt >= duration - 1.05f)
                    {
                        float openU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((bt - (duration - 1.05f)) / 1.05f));
                        SetLetterboxAmount(1f - openU);
                        SetSkipHintAlpha(1f - openU);
                    }
                }

                yield return null;
            }

            if (skipRequested)
            {
                SetPlayerIdleAtStartPose();
            }
        }
        finally
        {
            CleanupAndRestore();
            if (this != null && gameObject != null)
            {
                Destroy(gameObject);
            }
        }
    }

    // =========================================================================
    // 2. 3D REALTIME POST-BOSS EPILOGUE (LavaBossArena)
    // =========================================================================

    private IEnumerator RunPostBossEpilogueRoutine()
    {
        IsPlaying = true;
        IsOpeningIntro = false;
        IsPostBossEpilogue = true;
        IsTitleBeatActive = false;
        CurrentBeatIndex = 0;
        skipRequested = false;
        cleanedUp = false;
        CurrentOverlayText = string.Empty;

        try
        {
            yield return null;

            CacheSceneActors();
            var boss = FindAnyObjectByType<LavaBossController>();

            // BossOutcomeOverlay disables PlayerController/Camera before invoking ContinueJourneyRoutine.
            // Keep player input locked while enabling ThirdPersonCamera cinematic override cleanly.
            if (playerInput != null) playerInput.DeactivateInput();
            if (player != null)
            {
                priorPlayerEnabled = player.enabled;
                player.SetTestInputs(Vector2.zero, false, false);
            }

            if (thirdPersonCamera != null)
            {
                priorCameraEnabled = thirdPersonCamera.enabled;
                thirdPersonCamera.enabled = true;
            }

            CaptureArenaAtmosphere();
            SpawnEpilogueSolarDiscAndRumble();

            Vector3 mcPos = player != null ? player.transform.position : Vector3.zero;
            Vector3 bossPos = boss != null ? boss.transform.position : (mcPos + Vector3.forward * 5f);

            // Orient MC cleanly toward the fallen Titan / Zenith sky horizon
            if (player != null)
            {
                Vector3 toBoss = bossPos - mcPos;
                toBoss.y = 0f;
                if (toBoss.sqrMagnitude > 0.01f)
                {
                    player.transform.rotation = Quaternion.LookRotation(toBoss.normalized, Vector3.up);
                }
                var anim = player.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.speed = 1f;
                    int locoHash = Animator.StringToHash("Locomotion");
                    if (anim.HasState(0, locoHash))
                    {
                        anim.CrossFadeInFixedTime(locoHash, 0.1f, 0);
                    }
                    anim.SetFloat("Speed", 0f);
                }
            }

            Vector3 forwardDir = player != null ? player.transform.forward : Vector3.forward;
            Vector3 rightDir = Vector3.Cross(Vector3.up, forwardDir).normalized;

            SetLetterboxAmount(1f);
            SetSkipHintAlpha(1f);
            SetInkFadeAlpha(0f);

            bool rumbleStarted = false;
            bool titleCuePlayed = false;

            sequenceElapsed = 0f;
            while (sequenceElapsed < EpilogueTotalDuration && !skipRequested)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
                sequenceElapsed += dt;
                float t = sequenceElapsed;
                bool isEn = IsEnglish();

                // -------------------------------------------------------------
                // Beat 0 (0.0s - 4.8s): Low-angle orbit across defeated Titan's ashes & standing NewMC
                // -------------------------------------------------------------
                if (t < 4.8f)
                {
                    CurrentBeatIndex = 0;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 4.8f));
                    SetInkFadeAlpha(Mathf.Clamp01(1f - t / 0.45f) * 0.65f);

                    float orbitDeg = Mathf.Lerp(-42f, 28f, u);
                    Vector3 radial = Quaternion.AngleAxis(orbitDeg, Vector3.up) * (-forwardDir);
                    Vector3 camPos = mcPos + radial * Mathf.Lerp(4.8f, 3.9f, u) + Vector3.up * Mathf.Lerp(0.55f, 1.05f, u);
                    Vector3 midPoint = Vector3.Lerp(bossPos, mcPos, 0.62f);
                    Vector3 lookAt = Vector3.Lerp(midPoint + Vector3.up * 0.9f, mcPos + Vector3.up * 1.45f, u);
                    ApplyCinematicCamera(camPos, lookAt, Mathf.Lerp(44f, 42f, u));

                    string b0Line = isEn
                        ? "THE GUARDIAN HAS FALLEN TO ASH..."
                        : "KẺ CANH GIỮ ĐÃ GỤC TRONG TÀN TRO...";
                    float capAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.55f))
                                   * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((4.75f - t) / 0.45f));
                    SetCaption(b0Line, capAlpha);
                    CurrentOverlayText = capAlpha > 0.05f ? b0Line : string.Empty;
                }
                // -------------------------------------------------------------
                // Beat 1 (4.8s - 9.2s): Slow upward tilt toward the unmoving blazing Zenith sun
                // -------------------------------------------------------------
                else if (t < 9.2f)
                {
                    CurrentBeatIndex = 1;
                    SetInkFadeAlpha(0f);
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 4.8f) / 4.4f));

                    if (!rumbleStarted)
                    {
                        rumbleStarted = true;
                        StartEpilogueRumble();
                    }

                    // Amplify warm solar light + ember fog toward blazing Zenith sun
                    EscalateZenithSunAtmosphere(u);

                    Vector3 startPos = mcPos + Quaternion.AngleAxis(28f, Vector3.up) * (-forwardDir) * 3.9f + Vector3.up * 1.05f;
                    Vector3 endPos = mcPos - forwardDir * 2.7f + rightDir * 0.85f + Vector3.up * 0.72f;
                    Vector3 camPos = Vector3.Lerp(startPos, endPos, u);

                    Vector3 startLook = mcPos + Vector3.up * 1.45f;
                    Vector3 sunLook = mcPos + forwardDir * 24f + Vector3.up * 38f;
                    Vector3 lookAt = Vector3.Lerp(startLook, sunLook, u);
                    ApplyCinematicCamera(camPos, lookAt, Mathf.Lerp(42f, 52f, u));

                    string b1Line = isEn
                        ? "YET THE SUN AT ZENITH REFUSED TO DESCEND."
                        : "NHƯNG VẦNG THÁI DƯƠNG TRÊN THIÊN ĐỈNH CHẲNG HỀ LẶN XUỐNG.";
                    float capAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 5.05f) / 0.55f))
                                   * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((9.15f - t) / 0.45f));
                    SetCaption(b1Line, capAlpha);
                    CurrentOverlayText = capAlpha > 0.05f ? b1Line : string.Empty;
                }
                // -------------------------------------------------------------
                // Beat 2 (9.2s - 13.0s): Calligraphic ZENITH + To Be Continued + Clean Fade Out
                // -------------------------------------------------------------
                else
                {
                    CurrentBeatIndex = 2;
                    SetCaption(string.Empty, 0f);
                    EscalateZenithSunAtmosphere(1f);

                    float bt = t - 9.2f; // 0.0 -> 3.8s
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / 3.8f));

                    Vector3 baseCam = mcPos - forwardDir * 2.7f + rightDir * 0.85f + Vector3.up * 0.72f;
                    Vector3 camPos = baseCam + Vector3.up * (0.25f * u) - forwardDir * (0.45f * u);
                    Vector3 sunLook = mcPos + forwardDir * 24f + Vector3.up * (38f + 6f * u);
                    ApplyCinematicCamera(camPos, sunLook, Mathf.Lerp(52f, 55f, u));

                    if (!titleCuePlayed)
                    {
                        titleCuePlayed = true;
                        TryPlayCue(null, 1f, 1f, UISound.Confirm);
                    }

                    IsTitleBeatActive = true;
                    string sub = isEn
                        ? "THE SUN BURNS FIERCER  ·  TO BE CONTINUED..."
                        : "MẶT TRỜI VẪN CHÁY RỰC  ·  CÒN TIẾP...";
                    float titleFadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / 0.55f));
                    float barW = Mathf.Lerp(40f, 400f, Mathf.Clamp01(bt / 0.55f));
                    float scale = Mathf.Lerp(0.96f, 1.03f, u);
                    SetTitleOverlay(true, "ZENITH", sub, titleFadeIn, barW, scale);
                    CurrentOverlayText = $"ZENITH\n{sub}";

                    // Clean fade out over the final 0.65s (12.35s -> 13.0s)
                    if (t >= 12.35f)
                    {
                        float outU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 12.35f) / 0.65f));
                        SetInkFadeAlpha(outU);
                        if (epilogueRumbleSource != null)
                        {
                            epilogueRumbleSource.volume = Mathf.Lerp(0.32f, 0f, outU);
                        }
                    }
                }

                yield return null;
            }
        }
        finally
        {
            CleanupAndRestore();
            if (this != null && gameObject != null)
            {
                Destroy(gameObject);
            }
        }
    }

    // =========================================================================
    // Actor, Camera, Grounding & Cleanup Helpers
    // =========================================================================

    private void CacheSceneActors()
    {
        player = FindAnyObjectByType<PlayerController>();
        playerInput = player != null ? player.GetComponent<PlayerInput>() : null;
        playerHealth = player != null ? (player.Health ?? player.GetComponent<PlayerHealth>()) : null;
        playerSunburn = player != null ? (player.Sunburn ?? player.GetComponent<PlayerSunburnController>()) : null;
        thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
        mainCamera = thirdPersonCamera != null ? thirdPersonCamera.GetComponent<Camera>() : Camera.main;
        if (mainCamera == null) mainCamera = Camera.main;

        priorCursorLock = Cursor.lockState;
        priorCursorVisible = Cursor.visible;
    }

    private void DisablePlayerAndPauseEnemiesForIntro()
    {
        if (playerInput != null)
        {
            playerInput.DeactivateInput();
        }
        if (player != null)
        {
            priorPlayerEnabled = player.enabled;
            player.SetTestInputs(Vector2.zero, false, false);
        }
        if (playerHealth != null)
        {
            playerHealth.CinematicInvulnerable = true;
        }
        if (playerSunburn != null)
        {
            priorSunburnEnabled = playerSunburn.enabled;
            playerSunburn.ResetHeat();
            playerSunburn.enabled = false;
        }

        pausedDesertEnemies.Clear();
        var desertEnemies = FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include);
        for (int i = 0; i < desertEnemies.Length; i++)
        {
            var e = desertEnemies[i];
            if (e == null) continue;
            bool wasEnabled = e.enabled;
            string prevTag = e.gameObject.tag;
            if (!e.IsDead)
            {
                e.ResetToHomeState();
            }
            e.enabled = false;
            // Temporarily untag enemies so Beat 1's martial showcase cannot target or damage any enemy
            if (string.Equals(prevTag, "Enemy", StringComparison.Ordinal))
            {
                e.gameObject.tag = "Untagged";
            }
            pausedDesertEnemies.Add((e, wasEnabled, prevTag));
        }

        pausedSparringEnemies.Clear();
        var sparring = FindObjectsByType<SparringEnemy>(FindObjectsInactive.Include);
        for (int i = 0; i < sparring.Length; i++)
        {
            var s = sparring[i];
            if (s == null) continue;
            pausedSparringEnemies.Add((s, s.enabled));
            s.enabled = false;
        }
    }

    private void CaptureAndGroundPlayerStartPose()
    {
        if (player == null)
        {
            playerStartPos = new Vector3(0f, 3.97f, -162f);
            playerStartRot = Quaternion.identity;
            playerPoseCaptured = true;
            return;
        }

        Vector3 rawPos = player.transform.position;
        playerStartRot = player.transform.rotation;
        playerStartPos = ResolveGroundedPosition(rawPos, player.GetComponent<CharacterController>());
        WarpPlayerSafely(playerStartPos, playerStartRot);
        playerPoseCaptured = true;
    }

    private void SetPlayerIdleAtStartPose()
    {
        if (player == null || !playerPoseCaptured) return;

        player.ResetBonfireState(playerStartPos, playerStartRot);
        // Re-apply test input zero so user keys stay blocked until CleanupAndRestore
        player.SetTestInputs(Vector2.zero, false, false);
        if (playerInput != null)
        {
            playerInput.DeactivateInput();
        }
    }

    private void WarpPlayerSafely(Vector3 worldPos, Quaternion rot)
    {
        if (player == null) return;
        var cc = player.GetComponent<CharacterController>();
        bool wasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(worldPos, rot);
        if (cc != null) cc.enabled = wasEnabled;
        Physics.SyncTransforms();
    }

    private static Vector3 ResolveGroundedPosition(Vector3 targetXZ, CharacterController cc)
    {
        float footLift = 1.05f;
        if (cc != null)
        {
            float bottomLocalY = cc.center.y - cc.height * 0.5f - cc.skinWidth;
            footLift = Mathf.Max(0.18f, -bottomLocalY + 0.12f);
        }

        float groundY = targetXZ.y;
        bool foundGround = TryFindWalkableGroundY(targetXZ, targetXZ.y, out groundY);

        if (foundGround && !HasCapsuleClearance(new Vector3(targetXZ.x, groundY, targetXZ.z)))
        {
            // Probe short spiral offsets around courtyard start for clean capsule clearance
            float[] radii = { 0.9f, 1.6f };
            float[] angles = { 0f, 90f, -90f, 180f, 45f, -45f };
            for (int r = 0; r < radii.Length; r++)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 offset = Quaternion.Euler(0f, angles[a], 0f) * Vector3.forward * radii[r];
                    Vector3 probe = targetXZ + offset;
                    if (TryFindWalkableGroundY(probe, targetXZ.y, out float altY) &&
                        HasCapsuleClearance(new Vector3(probe.x, altY, probe.z)))
                    {
                        return new Vector3(probe.x, altY + footLift, probe.z);
                    }
                }
            }
        }

        return foundGround
            ? new Vector3(targetXZ.x, groundY + footLift, targetXZ.z)
            : targetXZ;
    }

    private static bool TryFindWalkableGroundY(Vector3 worldXZ, float referenceY, out float groundY)
    {
        Ray ray = new Ray(new Vector3(worldXZ.x, referenceY + 6.0f, worldXZ.z), Vector3.down);
        RaycastHit[] hits = Physics.RaycastAll(ray, 20f, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore);
        float bestDiff = float.MaxValue;
        float bestY = referenceY;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.CompareTag("Player") || c.CompareTag("Enemy")) continue;
            if (hits[i].normal.y < 0.60f) continue;

            float diff = Mathf.Abs(hits[i].point.y - referenceY);
            if (!found || diff < bestDiff)
            {
                bestDiff = diff;
                bestY = hits[i].point.y;
                found = true;
            }
        }

        if (found)
        {
            groundY = bestY;
            return true;
        }

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            if (worldXZ.x >= tPos.x && worldXZ.x <= tPos.x + tSize.x &&
                worldXZ.z >= tPos.z && worldXZ.z <= tPos.z + tSize.z)
            {
                groundY = terrain.SampleHeight(worldXZ) + tPos.y;
                return true;
            }
        }

        groundY = referenceY;
        return false;
    }

    private static bool HasCapsuleClearance(Vector3 groundPoint)
    {
        Vector3 p0 = groundPoint + Vector3.up * 0.45f;
        Vector3 p1 = groundPoint + Vector3.up * 1.75f;
        Collider[] hits = Physics.OverlapCapsule(p0, p1, 0.30f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null || c is TerrainCollider) continue;
            if (c.CompareTag("Player") || c.CompareTag("Enemy")) continue;
            return false;
        }
        return true;
    }

    private static Vector3 EnsureClearAerialPosition(Vector3 desiredPos, float minAboveTerrain, float minAboveObstacle)
    {
        float safeY = ComputeMinimumClearY(desiredPos, minAboveTerrain, minAboveObstacle);
        return new Vector3(desiredPos.x, Mathf.Max(desiredPos.y, safeY), desiredPos.z);
    }

    private static float ComputeMinimumClearY(Vector3 worldPos, float minAboveTerrain, float minAboveObstacle)
    {
        float minY = worldPos.y;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            if (worldPos.x >= tPos.x && worldPos.x <= tPos.x + tSize.x &&
                worldPos.z >= tPos.z && worldPos.z <= tPos.z + tSize.z)
            {
                float terrainY = terrain.SampleHeight(worldPos) + tPos.y;
                minY = Mathf.Max(minY, terrainY + minAboveTerrain);
            }
        }

        // Probe downward across center + 4 surrounding points (radius 3m) on ALL layers
        // (including Layer 30 SunShadeMeshCaster tree canopies & roofs) so no nearby branch clips the lens.
        float probeTopY = Mathf.Max(worldPos.y, minY) + 85f;
        Vector2[] offsets =
        {
            Vector2.zero,
            new Vector2(3.0f, 0f),
            new Vector2(-3.0f, 0f),
            new Vector2(0f, 3.0f),
            new Vector2(0f, -3.0f),
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 castOrigin = new Vector3(worldPos.x + offsets[i].x, probeTopY, worldPos.z + offsets[i].y);
            if (Physics.SphereCast(castOrigin, 1.8f, Vector3.down, out RaycastHit hit, 170f, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.collider != null && !hit.collider.CompareTag("Player") && !hit.collider.CompareTag("Enemy"))
                {
                    minY = Mathf.Max(minY, hit.point.y + minAboveObstacle);
                }
            }
        }

        return minY;
    }

    private static Vector3 ResolveDescentClearance(Vector3 playerPivot, Vector3 desiredCamPos)
    {
        Vector3 offset = desiredCamPos - playerPivot;
        float dist = offset.magnitude;
        if (dist < 0.25f) return desiredCamPos;

        Vector3 dir = offset / dist;
        if (Physics.SphereCast(playerPivot, 0.32f, dir, out RaycastHit hit, dist, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && !hit.collider.CompareTag("Player") && !hit.collider.CompareTag("Enemy"))
            {
                float safeDist = Mathf.Max(1.05f, hit.distance - 0.35f);
                return playerPivot + dir * safeDist;
            }
        }

        return desiredCamPos;
    }

    private static Vector3 EvaluateCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float c = Mathf.Clamp01(t);
        float u = 1f - c;
        return u * u * u * p0
             + 3f * u * u * c * p1
             + 3f * u * c * c * p2
             + c * c * c * p3;
    }

    private void ApplyCinematicCamera(Vector3 worldPos, Vector3 lookAt, float fov, float dutchRollDeg = 0f)
    {
        Vector3 dir = lookAt - worldPos;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.SetCinematicOverride(true, worldPos, rot, fov, dutchRollDeg);
        }
        else if (mainCamera != null)
        {
            mainCamera.transform.SetPositionAndRotation(worldPos, rot * Quaternion.Euler(0f, 0f, dutchRollDeg));
            mainCamera.fieldOfView = fov;
        }
    }

    private static Vector3 ResolveLandmarkPosition(string objectName, Vector3 fallback)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null) return fallback;
        if (go.transform.position.sqrMagnitude > 0.25f) return go.transform.position;

        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) combined.Encapsulate(renderers[i].bounds);
            }
            if (combined.center.sqrMagnitude > 0.25f) return combined.center;
        }

        return fallback;
    }

    private static Vector3 ResolveMoonGatePosition()
    {
        GameObject gate = GameObject.Find("TempleMoonGate") ?? GameObject.Find("Z4_Camp2_MoonGatePlaza");
        if (gate != null && gate.transform.position.sqrMagnitude > 0.25f)
        {
            return gate.transform.position;
        }
        return ResolveLandmarkPosition("Zone4_MoonGateSanctuary", FallbackMoonGatePos);
    }

    private static Vector3 EvaluateCatmullRomChain(Vector3[] points, float t)
    {
        if (points == null || points.Length == 0) return Vector3.zero;
        if (points.Length == 1) return points[0];

        float clamped = Mathf.Clamp01(t);
        int segCount = points.Length - 1;
        float scaled = clamped * segCount;
        int i1 = Mathf.Min(segCount - 1, Mathf.FloorToInt(scaled));
        float u = scaled - i1;

        Vector3 p0 = points[Mathf.Max(0, i1 - 1)];
        Vector3 p1 = points[i1];
        Vector3 p2 = points[Mathf.Min(points.Length - 1, i1 + 1)];
        Vector3 p3 = points[Mathf.Min(points.Length - 1, i1 + 2)];

        float u2 = u * u;
        float u3 = u2 * u;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * u +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
    }

    private static Vector3 EvaluateQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        float u = 1f - Mathf.Clamp01(t);
        return u * u * p0 + 2f * u * Mathf.Clamp01(t) * p1 + Mathf.Clamp01(t) * Mathf.Clamp01(t) * p2;
    }

    private void CaptureArenaAtmosphere()
    {
        capturedAtmosphere = true;
        priorFog = RenderSettings.fog;
        priorFogColor = RenderSettings.fogColor;
        priorFogDensity = RenderSettings.fogDensity;
        priorAmbientLight = RenderSettings.ambientLight;

        sceneDirectionalSun = RenderSettings.sun;
        if (sceneDirectionalSun == null)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    sceneDirectionalSun = lights[i];
                    break;
                }
            }
        }
        if (sceneDirectionalSun != null)
        {
            priorSunIntensity = sceneDirectionalSun.intensity;
            priorSunColor = sceneDirectionalSun.color;
            priorSunRotation = sceneDirectionalSun.transform.rotation;
        }
    }

    private void EscalateZenithSunAtmosphere(float blend01)
    {
        float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend01));
        RenderSettings.fog = true;
        RenderSettings.fogColor = Color.Lerp(priorFogColor, new Color(0.56f, 0.22f, 0.10f, 1f), b * 0.85f);
        RenderSettings.fogDensity = Mathf.Lerp(Mathf.Max(0.004f, priorFogDensity), 0.015f, b);
        RenderSettings.ambientLight = Color.Lerp(priorAmbientLight, new Color(0.42f, 0.18f, 0.10f, 1f), b * 0.55f);

        if (sceneDirectionalSun != null)
        {
            sceneDirectionalSun.intensity = Mathf.Lerp(priorSunIntensity, Mathf.Max(2.35f, priorSunIntensity * 1.65f), b);
            sceneDirectionalSun.color = Color.Lerp(priorSunColor, new Color(1.0f, 0.62f, 0.34f, 1f), b);
        }

        if (epilogueSolarDisc != null)
        {
            Vector3 anchor = player != null ? player.transform.position : Vector3.zero;
            Vector3 fwd = player != null ? player.transform.forward : Vector3.forward;
            epilogueSolarDisc.transform.position = anchor + fwd * 85f + Vector3.up * 135f;
            if (mainCamera != null)
            {
                epilogueSolarDisc.transform.LookAt(mainCamera.transform.position);
            }
            float discScale = Mathf.Lerp(18f, 28f, b);
            epilogueSolarDisc.transform.localScale = Vector3.one * discScale;
            if (epilogueSolarDiscMat != null)
            {
                Color ember = Color.Lerp(new Color(1.6f, 0.45f, 0.14f, 1f), new Color(2.6f, 0.82f, 0.28f, 1f), b);
                epilogueSolarDiscMat.color = ember;
                if (epilogueSolarDiscMat.HasProperty("_EmissionColor"))
                {
                    epilogueSolarDiscMat.SetColor("_EmissionColor", ember * 1.8f);
                }
            }
        }
    }

    private void SpawnEpilogueSolarDiscAndRumble()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (shader != null)
        {
            epilogueSolarDisc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            epilogueSolarDisc.name = "ZenithEpilogueSolarSun";
            var col = epilogueSolarDisc.GetComponent<Collider>();
            if (col != null) Destroy(col);

            epilogueSolarDiscMat = new Material(shader);
            epilogueSolarDiscMat.color = new Color(1.8f, 0.52f, 0.16f, 1f);
            var rend = epilogueSolarDisc.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = epilogueSolarDiscMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        AudioClip rumble = Resources.Load<AudioClip>("SunburnAudio/Sunburn_SolarPressure_Loop");
        if (rumble != null)
        {
            epilogueRumbleSource = gameObject.AddComponent<AudioSource>();
            epilogueRumbleSource.clip = rumble;
            epilogueRumbleSource.loop = true;
            epilogueRumbleSource.spatialBlend = 0f;
            epilogueRumbleSource.ignoreListenerPause = true;
            float sfxVol = Mathf.Clamp01(GameSettingsService.Data?.sfxVolume ?? 1f);
            epilogueRumbleSource.volume = 0.28f * sfxVol;
            epilogueRumbleSource.pitch = 0.78f;
        }
    }

    private void StartEpilogueRumble()
    {
        if (epilogueRumbleSource != null && !epilogueRumbleSource.isPlaying)
        {
            epilogueRumbleSource.Play();
        }
        TryPlayCue("SFX_PortalEnter", 0.55f, 0.65f, UISound.Confirm);
    }

    private void CleanupAndRestore()
    {
        if (cleanedUp) return;
        cleanedUp = true;

        Time.timeScale = 1f;
        CurrentOverlayText = string.Empty;
        IsTitleBeatActive = false;

        if (IsOpeningIntro)
        {
            if (player != null)
            {
                player.ClearTestInputOverride();
                player.enabled = priorPlayerEnabled;
            }
            if (playerInput != null)
            {
                playerInput.ActivateInput();
            }
            if (playerHealth != null)
            {
                playerHealth.CinematicInvulnerable = false;
            }
            if (playerSunburn != null)
            {
                playerSunburn.ResetHeat();
                playerSunburn.enabled = priorSunburnEnabled;
            }

            for (int i = 0; i < pausedDesertEnemies.Count; i++)
            {
                var entry = pausedDesertEnemies[i];
                if (entry.enemy == null) continue;
                entry.enemy.gameObject.tag = entry.prevTag;
                entry.enemy.enabled = entry.wasEnabled;
            }
            pausedDesertEnemies.Clear();

            for (int i = 0; i < pausedSparringEnemies.Count; i++)
            {
                var entry = pausedSparringEnemies[i];
                if (entry.enemy == null) continue;
                entry.enemy.enabled = entry.wasEnabled;
            }
            pausedSparringEnemies.Clear();

            if (thirdPersonCamera != null)
            {
                thirdPersonCamera.SetCinematicOverride(false, Vector3.zero, Quaternion.identity, 62f);
            }
        }
        else if (IsPostBossEpilogue)
        {
            if (player != null)
            {
                player.ClearTestInputOverride();
            }
            if (thirdPersonCamera != null)
            {
                thirdPersonCamera.SetCinematicOverride(false, Vector3.zero, Quaternion.identity, 60f);
                thirdPersonCamera.enabled = priorCameraEnabled;
            }
            if (capturedAtmosphere)
            {
                RenderSettings.fog = priorFog;
                RenderSettings.fogColor = priorFogColor;
                RenderSettings.fogDensity = priorFogDensity;
                RenderSettings.ambientLight = priorAmbientLight;
                if (sceneDirectionalSun != null)
                {
                    sceneDirectionalSun.intensity = priorSunIntensity;
                    sceneDirectionalSun.color = priorSunColor;
                    sceneDirectionalSun.transform.rotation = priorSunRotation;
                }
            }
            if (epilogueSolarDisc != null) Destroy(epilogueSolarDisc);
            if (epilogueSolarDiscMat != null) Destroy(epilogueSolarDiscMat);
            if (epilogueRumbleSource != null) epilogueRumbleSource.Stop();
        }

        Cursor.lockState = priorCursorLock;
        Cursor.visible = priorCursorVisible;

        IsPlaying = false;
        IsOpeningIntro = false;
        IsPostBossEpilogue = false;
    }

    // =========================================================================
    // Ink & Ember 2.39:1 Letterbox + Calligraphic Overlay UI
    // =========================================================================

    private void BuildCanvas()
    {
        TMP_FontAsset headerFont = null;
        TMP_FontAsset bodyFont = null;
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);

        var cGo = new GameObject("RealtimeCutsceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 125;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var rootRt = cGo.GetComponent<RectTransform>();

        // 2.39:1 Obsidian Letterbox Bars
        var topBar = MakeImg(rootRt, "LetterboxTop", ObsidianInk);
        topBarRect = topBar.rectTransform;
        topBarRect.anchorMin = new Vector2(0f, 1f);
        topBarRect.anchorMax = Vector2.one;
        topBarRect.pivot = new Vector2(0.5f, 1f);
        topBarRect.sizeDelta = new Vector2(0f, LetterboxHeight1080p);

        topBarRim = MakeImg(topBarRect, "TopRim", ZenithInkTheme.InkRimSubtle);
        topBarRim.rectTransform.anchorMin = new Vector2(0f, 0f);
        topBarRim.rectTransform.anchorMax = new Vector2(1f, 0f);
        topBarRim.rectTransform.pivot = new Vector2(0.5f, 0f);
        topBarRim.rectTransform.sizeDelta = new Vector2(0f, 1.5f);

        var bottomBar = MakeImg(rootRt, "LetterboxBottom", ObsidianInk);
        bottomBarRect = bottomBar.rectTransform;
        bottomBarRect.anchorMin = Vector2.zero;
        bottomBarRect.anchorMax = new Vector2(1f, 0f);
        bottomBarRect.pivot = new Vector2(0.5f, 0f);
        bottomBarRect.sizeDelta = new Vector2(0f, LetterboxHeight1080p);

        bottomBarRim = MakeImg(bottomBarRect, "BottomRim", ZenithInkTheme.InkRimSubtle);
        bottomBarRim.rectTransform.anchorMin = new Vector2(0f, 1f);
        bottomBarRim.rectTransform.anchorMax = new Vector2(1f, 1f);
        bottomBarRim.rectTransform.pivot = new Vector2(0.5f, 1f);
        bottomBarRim.rectTransform.sizeDelta = new Vector2(0f, 1.5f);

        // Centered Narrative Caption inside bottom letterbox bar
        var capGo = new GameObject("CaptionGroup", typeof(RectTransform), typeof(CanvasGroup));
        capGo.transform.SetParent(bottomBarRect, false);
        captionGroup = capGo.GetComponent<CanvasGroup>();
        captionGroup.alpha = 0f;
        captionGroup.blocksRaycasts = false;
        var capRt = capGo.GetComponent<RectTransform>();
        capRt.anchorMin = new Vector2(0.10f, 0.14f);
        capRt.anchorMax = new Vector2(0.78f, 0.88f);
        capRt.offsetMin = Vector2.zero;
        capRt.offsetMax = Vector2.zero;

        captionText = MakeTxt(capRt, "CaptionText", bodyFont, 24f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        captionText.characterSpacing = 1.6f;
        Stretch(captionText.rectTransform);

        // Skip Hint (Bottom-Right inside letterbox bar)
        var skGo = new GameObject("SkipHintGroup", typeof(RectTransform), typeof(CanvasGroup));
        skGo.transform.SetParent(bottomBarRect, false);
        skipHintGroup = skGo.GetComponent<CanvasGroup>();
        skipHintGroup.alpha = 1f;
        var skRt = skGo.GetComponent<RectTransform>();
        skRt.anchorMin = new Vector2(0.79f, 0.20f);
        skRt.anchorMax = new Vector2(0.965f, 0.80f);
        skRt.offsetMin = Vector2.zero;
        skRt.offsetMax = Vector2.zero;

        skipHintText = MakeTxt(skRt, "SkipHint", bodyFont, 17f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        skipHintText.text = "[Space / Esc] Bỏ qua · Skip";
        Stretch(skipHintText.rectTransform);

        // Calligraphic ZENITH Title Drop Group (centered over live 3D sky)
        var titleGo = new GameObject("ZenithTitleDropGroup", typeof(RectTransform), typeof(CanvasGroup));
        titleGo.transform.SetParent(rootRt, false);
        titleGroup = titleGo.GetComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        titleGroup.blocksRaycasts = false;
        var tfRt = titleGo.GetComponent<RectTransform>();
        Stretch(tfRt);

        titleSealImage = MakeImg(tfRt, "VermilionSeal", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.34f));
        Sprite sealSp = ZenithInkTheme.GetSealVermilionSprite();
        if (sealSp != null)
        {
            titleSealImage.sprite = sealSp;
            titleSealImage.preserveAspect = true;
        }
        else
        {
            titleSealImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        titleSealImage.rectTransform.anchorMin = titleSealImage.rectTransform.anchorMax = new Vector2(0.5f, 0.56f);
        titleSealImage.rectTransform.sizeDelta = new Vector2(180f, 180f);

        titleMainText = MakeTxt(tfRt, "TitleZenith", headerFont, 98f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        titleMainText.characterSpacing = 18f;
        titleMainText.text = "ZENITH";
        titleMainText.rectTransform.anchorMin = titleMainText.rectTransform.anchorMax = new Vector2(0.5f, 0.56f);
        titleMainText.rectTransform.sizeDelta = new Vector2(860f, 124f);
        AddShadow(titleMainText);

        var brushImg = MakeImg(tfRt, "BrushBar", Vermilion);
        titleBrushBar = brushImg.rectTransform;
        titleBrushBar.anchorMin = titleBrushBar.anchorMax = new Vector2(0.5f, 0.46f);
        titleBrushBar.sizeDelta = new Vector2(360f, 4f);

        titleSubText = MakeTxt(tfRt, "TitleSubtitle", bodyFont, 22f, CinderWhite, TextAlignmentOptions.Center, FontStyles.Bold);
        titleSubText.characterSpacing = 3.8f;
        titleSubText.rectTransform.anchorMin = titleSubText.rectTransform.anchorMax = new Vector2(0.5f, 0.39f);
        titleSubText.rectTransform.sizeDelta = new Vector2(1320f, 58f);
        AddShadow(titleSubText);

        titleGo.SetActive(false);

        // Full-screen Obsidian Ink Fade Veil (Beat 0 fade-in & Epilogue fade-out)
        inkFadeOverlay = MakeImg(rootRt, "InkFadeVeil", new Color(ObsidianInk.r, ObsidianInk.g, ObsidianInk.b, 0f));
        Stretch(inkFadeOverlay.rectTransform);
    }

    private void SetLetterboxAmount(float amount01)
    {
        float a = Mathf.Clamp01(amount01);
        float h = LetterboxHeight1080p * a;
        if (topBarRect != null) topBarRect.sizeDelta = new Vector2(0f, h);
        if (bottomBarRect != null) bottomBarRect.sizeDelta = new Vector2(0f, h);
        bool showRims = a > 0.05f;
        if (topBarRim != null) topBarRim.enabled = showRims;
        if (bottomBarRim != null) bottomBarRim.enabled = showRims;
    }

    private void SetInkFadeAlpha(float alpha)
    {
        if (inkFadeOverlay != null)
        {
            inkFadeOverlay.color = new Color(ObsidianInk.r, ObsidianInk.g, ObsidianInk.b, Mathf.Clamp01(alpha));
        }
    }

    private void SetSkipHintAlpha(float alpha)
    {
        if (skipHintGroup != null)
        {
            skipHintGroup.alpha = Mathf.Clamp01(alpha);
        }
    }

    private void SetCaption(string text, float alpha)
    {
        if (captionText != null) captionText.text = text ?? string.Empty;
        if (captionGroup != null) captionGroup.alpha = Mathf.Clamp01(alpha);
    }

    private void SetTitleOverlay(bool active, string title, string subtitle, float alpha, float barWidth, float scale)
    {
        if (titleGroup == null) return;
        if (titleGroup.gameObject.activeSelf != active)
        {
            titleGroup.gameObject.SetActive(active);
        }
        if (!active)
        {
            titleGroup.alpha = 0f;
            return;
        }

        titleGroup.alpha = Mathf.Clamp01(alpha);
        if (titleMainText != null)
        {
            titleMainText.text = title;
            titleMainText.rectTransform.localScale = Vector3.one * scale;
        }
        if (titleSubText != null) titleSubText.text = subtitle;
        if (titleBrushBar != null) titleBrushBar.sizeDelta = new Vector2(barWidth, 4f);
    }

    private static bool IsEnglish()
        => GameSettingsService.Data != null && string.Equals(GameSettingsService.Data.languageCode, "en", StringComparison.OrdinalIgnoreCase);

    private static void TryPlayCue(string clipName, float gain, float pitch, UISound fallback)
    {
        try
        {
            if (!string.IsNullOrEmpty(clipName))
            {
                UIAudioHooks.PlayGameplaySfx(clipName, gain, pitch, pitch, fallback);
            }
            else
            {
                UIAudioHooks.Play(fallback);
            }
        }
        catch
        {
            // Ignore in test scenes without an active UIAudioHooks receiver
        }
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
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    private static void AddShadow(TMP_Text txt)
    {
        if (txt == null) return;
        var sh = txt.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(2f, -2f);
    }

    private static void Stretch(RectTransform rt, float px = 0f, float py = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, py);
        rt.offsetMax = new Vector2(-px, -py);
    }
}
