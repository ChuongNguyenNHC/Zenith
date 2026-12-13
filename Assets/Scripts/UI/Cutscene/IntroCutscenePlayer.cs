using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen 2.5D Ink &amp; Ember motion-comic cutscene player featuring bilingual comic panels,
/// smooth Ken Burns camera drift, ink-flash transitions, VI/EN subtitles, progress pips,
/// skip/advance controls, and a dramatic ZENITH title reveal finale.
/// Supports both the 6-panel opening intro and the 3-panel post-boss epilogue interlude.
/// </summary>
public sealed class IntroCutscenePlayer : MonoBehaviour
{
    public static IntroCutscenePlayer ActiveInstance { get; private set; }
    public static bool IsPlaying => (ActiveInstance != null && ActiveInstance.isPlayingInternal) || ZenithRealtimeCutsceneDirector.IsPlaying;
    public static bool SkipAutoPlayForTests { get; set; }

    public static bool ShouldAutoPlayFromMainMenu() => !SkipAutoPlayForTests;

    private struct ComicBeat
    {
        public string ResourcePath;
        public string TagVi;
        public string TagEn;
        public string CaptionVi;
        public string CaptionEn;
        public float StartScale;
        public float EndScale;
        public Vector2 StartPan;
        public Vector2 EndPan;
    }

    private struct SequenceConfig
    {
        public ComicBeat[] Beats;
        public string FinaleSubVi;
        public string FinaleSubEn;
    }

    private static readonly ComicBeat[] IntroBeats =
    {
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_01_Valley",
            TagVi = "HỒI I  ·  HOÀNG HÔN BẤT ĐỘNG",
            TagEn = "CHAPTER I  ·  THE STALLED DUSK",
            CaptionVi = "Chiều hôm ấy trên Thung Lũng Rừng Núi, mặt trời bỗng ngừng lặn giữa Thiên Đỉnh — nhuộm đỏ cả màn sương.",
            CaptionEn = "At twilight above the mountain forest valley, the sun halted at its zenith—staining the mist in bruised crimson.",
            StartScale = 1.00f, EndScale = 1.08f, StartPan = new Vector2(0f, 0f), EndPan = new Vector2(-26f, -10f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_02_Cataclysm",
            TagVi = "HỒI II  ·  LIỆT NHẬT NGOÀI RỪNG THẲM",
            TagEn = "CHAPTER II  ·  BEYOND THE CANOPY",
            CaptionVi = "Dù dưới tán rừng sâu vẫn còn bóng râm che chở, hễ bước ra khoảng trống là hơi nóng Liệt Nhật đã thiêu đốt đất đá.",
            CaptionEn = "Though deep forest canopies still offer fleeting shade, open clearings already blister beneath the unblinking Sunburn.",
            StartScale = 1.07f, EndScale = 1.00f, StartPan = new Vector2(14f, -10f), EndPan = new Vector2(-8f, 6f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_03_Sunburn",
            TagVi = "HỒI III  ·  TÀN TRO THỨC TỈNH",
            TagEn = "CHAPTER III  ·  STIRRING IN THE ASH",
            CaptionVi = "Sâu dưới những trụ đá hắc diện nứt vỡ, mạch lửa âm ỉ bừng lên — và một bóng hình vô danh khẽ cựa mình.",
            CaptionEn = "Deep beneath split obsidian pillars, molten veins split the dark—and something unnamed stirred within the ember ash.",
            StartScale = 1.00f, EndScale = 1.08f, StartPan = new Vector2(-18f, 6f), EndPan = new Vector2(18f, -6f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_04_Master",
            TagVi = "HỒI IV  ·  TRÀ THẤT DƯỚI ĐÈN LỒNG",
            TagEn = "CHAPTER IV  ·  SCROLLS BY LANTERN LIGHT",
            CaptionVi = "Trong trà thất le lói ánh đèn, Sư Phụ trao lại cuộn trúc cổ cùng những di vật đồng cho người đệ tử trẻ.",
            CaptionEn = "Inside a lantern-lit teahouse, the white-bearded Master passed down woven bamboo scrolls and bronze relics to his young disciple.",
            StartScale = 1.05f, EndScale = 1.00f, StartPan = new Vector2(12f, 0f), EndPan = new Vector2(-12f, 4f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_05_Vow",
            TagVi = "HỒI V  ·  TÂM TĨNH HÓA HỎA",
            TagEn = "CHAPTER V  ·  FIRE IN THE STANCE",
            CaptionVi = "Siết chặt băng vải quanh cổ tay, người võ giả giữ tâm bất động để thu lấy tàn hỏa vào từng thế thủ.",
            CaptionEn = "Tightening the white wraps around his wrists, the young fighter turned stillness, sharp deflect, and stance into ember-lit knuckles.",
            StartScale = 1.00f, EndScale = 1.07f, StartPan = new Vector2(-12f, 8f), EndPan = new Vector2(10f, -6f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Intro_Panel_06_Clash",
            TagVi = "HỒI VI  ·  CON ĐƯỜNG LÊN ĐỈNH",
            TagEn = "CHAPTER VI  ·  THE ASCENT BEGINS",
            CaptionVi = "Vì sao mặt trời ngừng lại ở Thiên Đỉnh? Câu trả lời chỉ chờ phía sau những đỉnh núi mù sương kia.",
            CaptionEn = "Why did the sun stop at Zenith? Every answer waits beyond the distant jagged peaks beneath the crimson sky.",
            StartScale = 1.01f, EndScale = 1.08f, StartPan = new Vector2(0f, 12f), EndPan = new Vector2(0f, -12f),
        },
    };

    private static readonly ComicBeat[] PostBossBeats =
    {
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Interlude_01_Seal",
            TagVi = "VĨ THANH I  ·  DẤU TÍCH TRONG TRO TÀN",
            TagEn = "EPILOGUE I  ·  EMBERS OF A BROKEN SEAL",
            CaptionVi = "Kẻ canh giữ gục ngã trong tro tàn — mảnh nhật quỹ đồng nứt vỡ hé lộ, người võ giả ngước lên chờ mặt trời lặn xuống.",
            CaptionEn = "As the guardian fell to ash and a cracked bronze sundial emerged, the warrior looked skyward expecting the sun to descend.",
            StartScale = 1.00f, EndScale = 1.07f, StartPan = new Vector2(-12f, -6f), EndPan = new Vector2(12f, 6f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Interlude_02_Horizon",
            TagVi = "VĨ THANH II  ·  LIỆT NHẬT BẤT ĐỘNG",
            TagEn = "EPILOGUE II  ·  THE UNBLINKING ZENITH",
            CaptionVi = "Thế nhưng trên Thiên Đỉnh, vầng thái dương chẳng hề nhúc nhích — trái lại càng bốc cháy dữ dội và chói lòa hơn trước.",
            CaptionEn = "Yet the sun at Zenith did not move—instead it burned even brighter and fiercer overhead.",
            StartScale = 1.06f, EndScale = 1.00f, StartPan = new Vector2(14f, 6f), EndPan = new Vector2(-14f, -6f),
        },
        new ComicBeat
        {
            ResourcePath = "UI/Intro/Interlude_03_Threshold",
            TagVi = "VĨ THANH III  ·  BÍ ẨN CHƯA LỜI GIẢI",
            TagEn = "EPILOGUE III  ·  AN UNANSWERED HORIZON",
            CaptionVi = "Đứng dưới ánh Liệt Nhật thiêu đốt không nguôi, câu trả lời vẫn ẩn khuất phía chân trời... Còn tiếp...",
            CaptionEn = "Standing beneath the unyielding sun, the true mystery remains veiled beyond the horizon... To be continued...",
            StartScale = 1.00f, EndScale = 1.08f, StartPan = new Vector2(0f, 10f), EndPan = new Vector2(0f, -10f),
        },
    };

    private static readonly SequenceConfig IntroSequence = new SequenceConfig
    {
        Beats = IntroBeats,
        FinaleSubVi = "KHI MẶT TRỜI NGỪNG LẶN Ở THIÊN ĐỈNH",
        FinaleSubEn = "WHEN THE SUN STOOD STILL AT ZENITH",
    };

    private static readonly SequenceConfig PostBossSequence = new SequenceConfig
    {
        Beats = PostBossBeats,
        FinaleSubVi = "MẶT TRỜI VẪN CHÁY RỰC  ·  CÒN TIẾP...",
        FinaleSubEn = "THE SUN BURNS FIERCER  ·  TO BE CONTINUED...",
    };

    private static SequenceConfig? pendingSequenceConfig;

    private const float PanelDuration = 4.6f;
    private const float TitleDuration = 2.6f;
    private const float CrossfadeDuration = 0.42f;

    private static readonly Color InkObsidian = ZenithInkTheme.ObsidianPanel;
    private static readonly Color FullscreenBackdropInk = new Color(0.030f, 0.027f, 0.036f, 1f);
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color CinderWhite = ZenithInkTheme.CinderWhite;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;

    private SequenceConfig activeConfig;
    private Sprite[] sprites;
    private Image[] progressPips;

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private Image activeArtImage;
    private Image outgoingArtImage;
    private RectTransform activeArtRt;
    private RectTransform outgoingArtRt;
    private Image flashOverlay;
    private CanvasGroup comicLayerGroup;
    private CanvasGroup titleGroup;
    private RectTransform titleBrushBar;

    private TMP_Text tagText;
    private TMP_Text captionText;
    private TMP_Text hintText;
    private TMP_Text skipLabel;
    private TMP_Text titleMainText;
    private TMP_Text titleSubText;

    private bool isPlayingInternal;
    private bool skipRequested;
    private bool advanceRequested;
    private int currentBeatIndex;
    private float beatElapsed;
    private float flashAlpha;

    public int CurrentPanelIndex => currentBeatIndex;
    public bool IsTitleBeatActive => isPlayingInternal && activeConfig.Beats != null && currentBeatIndex >= activeConfig.Beats.Length;
    public string CurrentCaptionText => captionText != null ? captionText.text : string.Empty;

    public void AdvancePanelForTest() => advanceRequested = true;
    public void SkipForTest() => skipRequested = true;

    public Canvas GetRootCanvas() => rootCanvas;

    /// <summary>Plays the full 6-panel comic intro + title reveal and yields until finished or skipped.</summary>
    public static IEnumerator PlayBlocking(MonoBehaviour host)
        => PlaySequenceBlocking(IntroSequence, "IntroCutscenePlayer");

    /// <summary>Replays the intro cutscene standalone (e.g., via F6 cinema director hotkey).</summary>
    public static void PlayStandalone(Action onFinished = null)
        => PlaySequenceStandalone(IntroSequence, "IntroCutscenePlayer_Replay", onFinished);

    /// <summary>Plays the 3-panel post-boss mystery epilogue interlude + title reveal and yields until finished or skipped.</summary>
    public static IEnumerator PlayPostBossInterludeBlocking(MonoBehaviour host)
        => PlaySequenceBlocking(PostBossSequence, "IntroCutscenePlayer_PostBoss");

    /// <summary>Plays the 3-panel post-boss mystery epilogue interlude standalone.</summary>
    public static void PlayPostBossInterludeStandalone(Action onFinished = null)
        => PlaySequenceStandalone(PostBossSequence, "IntroCutscenePlayer_PostBossStandalone", onFinished);

    private static IEnumerator PlaySequenceBlocking(SequenceConfig config, string objectName)
    {
        if (ActiveInstance != null)
        {
            Destroy(ActiveInstance.gameObject);
            ActiveInstance = null;
        }

        var player = CreateConfiguredPlayer(config, objectName);
        yield return player.RunSequence(destroyOnFinish: true);
    }

    private static void PlaySequenceStandalone(SequenceConfig config, string objectName, Action onFinished)
    {
        if (IsPlaying) return;
        var player = CreateConfiguredPlayer(config, objectName);
        player.StartCoroutine(player.RunStandaloneWrapper(onFinished));
    }

    private static IntroCutscenePlayer CreateConfiguredPlayer(SequenceConfig config, string objectName)
    {
        pendingSequenceConfig = config;
        try
        {
            var go = new GameObject(objectName);
            return go.AddComponent<IntroCutscenePlayer>();
        }
        finally
        {
            pendingSequenceConfig = null;
        }
    }

    private IEnumerator RunStandaloneWrapper(Action onFinished)
    {
        yield return RunSequence(destroyOnFinish: true);
        onFinished?.Invoke();
    }

    private void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            if (ActiveInstance.isPlayingInternal)
            {
                Destroy(gameObject);
                return;
            }
            Destroy(ActiveInstance.gameObject);
        }
        ActiveInstance = this;
        activeConfig = pendingSequenceConfig ?? IntroSequence;
        pendingSequenceConfig = null;
        int beatCount = activeConfig.Beats.Length;
        sprites = new Sprite[beatCount];
        progressPips = new Image[beatCount];
        LoadSprites();
        BuildCanvas();
    }

    private void OnDestroy()
    {
        isPlayingInternal = false;
        if (ActiveInstance == this) ActiveInstance = null;
    }

    private void LoadSprites()
    {
        var beats = activeConfig.Beats;
        for (int i = 0; i < beats.Length; i++)
            sprites[i] = Resources.Load<Sprite>(beats[i].ResourcePath);
    }

    private void Update()
    {
        if (!isPlayingInternal) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
                skipRequested = true;
            else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                advanceRequested = true;
        }
    }

    private IEnumerator RunSequence(bool destroyOnFinish)
    {
        if (this == null || rootGroup == null) yield break;
        isPlayingInternal = true;
        skipRequested = false;
        advanceRequested = false;

        // Fade canvas cleanly in
        rootGroup.alpha = 0f;
        for (float t = 0f; t < 0.25f && !skipRequested && !advanceRequested; t += Time.unscaledDeltaTime)
        {
            if (this == null || rootGroup == null) yield break;
            rootGroup.alpha = Mathf.Clamp01(t / 0.25f);
            yield return null;
        }
        if (this == null || rootGroup == null) yield break;
        rootGroup.alpha = 1f;

        var beats = activeConfig.Beats;
        for (int i = 0; i < beats.Length && !skipRequested; i++)
        {
            if (this == null || rootGroup == null) yield break;
            BeginPanelBeat(i);
            advanceRequested = false;
            beatElapsed = 0f;

            while (beatElapsed < PanelDuration && !skipRequested && !advanceRequested)
            {
                if (this == null || rootGroup == null) yield break;
                float dt = Time.unscaledDeltaTime;
                beatElapsed += dt;
                UpdatePanelAnimation(beats[i], beatElapsed, dt);
                RefreshLocalizedTextForBeat(i);
                yield return null;
            }
        }

        if (!skipRequested && this != null && titleGroup != null)
        {
            // Finale: Dramatic ZENITH title card reveal
            currentBeatIndex = beats.Length;
            titleGroup.gameObject.SetActive(true);
            RefreshLocalizedTextForTitle();
            TryPlaySound(UISound.Confirm);

            float elapsed = 0f;
            advanceRequested = false;
            while (elapsed < TitleDuration && !skipRequested && !advanceRequested)
            {
                if (this == null || rootGroup == null) yield break;
                elapsed += Time.unscaledDeltaTime;
                float n = Mathf.Clamp01(elapsed / TitleDuration);
                if (comicLayerGroup != null) comicLayerGroup.alpha = Mathf.Clamp01(1f - elapsed / 0.45f);
                titleGroup.alpha = Mathf.Clamp01(elapsed / 0.55f);
                float sc = Mathf.Lerp(0.95f, 1.03f, n);
                if (titleMainText != null) titleMainText.rectTransform.localScale = Vector3.one * sc;
                if (titleBrushBar != null)
                {
                    float w = Mathf.Lerp(40f, 380f, Mathf.Clamp01(elapsed / 0.50f));
                    titleBrushBar.sizeDelta = new Vector2(w, 4f);
                }
                yield return null;
            }
        }

        // Smooth fade out to black
        for (float t = 0f; t < 0.28f; t += Time.unscaledDeltaTime)
        {
            if (this == null || rootGroup == null) yield break;
            rootGroup.alpha = Mathf.Clamp01(1f - t / 0.28f);
            yield return null;
        }
        if (this == null || rootGroup == null) yield break;
        rootGroup.alpha = 0f;
        isPlayingInternal = false;
        if (ActiveInstance == this) ActiveInstance = null;

        if (destroyOnFinish && this != null && gameObject != null)
            Destroy(gameObject);
    }

    private void BeginPanelBeat(int index)
    {
        currentBeatIndex = index;
        var beat = activeConfig.Beats[index];

        if (index > 0 && activeArtImage.sprite != null)
        {
            outgoingArtImage.sprite = activeArtImage.sprite;
            outgoingArtImage.color = Color.white;
            outgoingArtRt.localScale = activeArtRt.localScale;
            outgoingArtRt.anchoredPosition = activeArtRt.anchoredPosition;
        }
        else
        {
            outgoingArtImage.color = new Color(1f, 1f, 1f, 0f);
        }

        activeArtImage.sprite = sprites[index];
        activeArtImage.color = new Color(1f, 1f, 1f, index == 0 ? 1f : 0f);
        activeArtRt.localScale = Vector3.one * beat.StartScale;
        activeArtRt.anchoredPosition = beat.StartPan;
        flashAlpha = index == 0 ? 0f : 0.22f;

        for (int p = 0; p < progressPips.Length; p++)
        {
            if (progressPips[p] == null) continue;
            progressPips[p].color = p < index
                ? new Color(Bone.r, Bone.g, Bone.b, 0.72f)
                : (p == index ? Vermilion : new Color(1f, 1f, 1f, 0.22f));
            progressPips[p].rectTransform.localScale = Vector3.one * (p == index ? 1.32f : 1.0f);
        }

        RefreshLocalizedTextForBeat(index);
        if (index > 0) TryPlaySound(UISound.Click);
    }

    private void UpdatePanelAnimation(ComicBeat beat, float elapsed, float dt)
    {
        float t = Mathf.Clamp01(elapsed / PanelDuration);
        float smoothT = t * t * (3f - 2f * t);
        activeArtRt.localScale = Vector3.one * Mathf.Lerp(beat.StartScale, beat.EndScale, smoothT);
        activeArtRt.anchoredPosition = Vector2.Lerp(beat.StartPan, beat.EndPan, smoothT);

        float fade = Mathf.Clamp01(elapsed / CrossfadeDuration);
        activeArtImage.color = new Color(1f, 1f, 1f, fade);
        if (outgoingArtImage.color.a > 0.001f)
            outgoingArtImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - fade));

        if (flashAlpha > 0f)
        {
            flashAlpha = Mathf.Max(0f, flashAlpha - dt * 1.4f);
            flashOverlay.color = new Color(0.98f, 0.90f, 0.76f, flashAlpha);
        }
    }

    private void RefreshLocalizedTextForBeat(int index)
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        var beat = activeConfig.Beats[index];
        tagText.text = isEn ? beat.TagEn : beat.TagVi;
        captionText.text = isEn ? beat.CaptionEn : beat.CaptionVi;
        hintText.text = isEn ? "[Space / Click] Next" : "[Space / Click] Tiếp";
        skipLabel.text = isEn ? "Skip  [Esc]" : "Bỏ qua  [Esc]";
    }

    private void RefreshLocalizedTextForTitle()
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        titleSubText.text = isEn ? activeConfig.FinaleSubEn : activeConfig.FinaleSubVi;
        skipLabel.text = isEn ? "Skip  [Esc]" : "Bỏ qua  [Esc]";
    }

    private static void TryPlaySound(UISound sound)
    {
        try { UIAudioHooks.Play(sound); }
        catch { /* Ignore if AudioSource bank is not active in test scene */ }
    }

    private static void ResolveFonts(out TMP_FontAsset header, out TMP_FontAsset body)
    {
        header = null;
        body = null;
        ZenithInkTheme.ResolveFonts(ref header, ref body);
    }

    private void BuildCanvas()
    {
        ResolveFonts(out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

        var cGo = new GameObject("IntroCutsceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 120;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = cGo.GetComponent<CanvasGroup>();
        var rootRt = cGo.GetComponent<RectTransform>();

        // Full opaque obsidian backdrop + click-to-advance trigger
        var backdrop = MakeImg(rootRt, "Backdrop", FullscreenBackdropInk);
        backdrop.raycastTarget = true;
        Stretch(backdrop.rectTransform);
        var bgBtn = backdrop.gameObject.AddComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        bgBtn.onClick.AddListener(() => advanceRequested = true);

        // Comic Layer container
        var comicGo = new GameObject("ComicLayer", typeof(RectTransform), typeof(CanvasGroup));
        comicGo.transform.SetParent(rootRt, false);
        comicLayerGroup = comicGo.GetComponent<CanvasGroup>();
        comicLayerGroup.blocksRaycasts = false;
        var comicRt = comicGo.GetComponent<RectTransform>();
        Stretch(comicRt);

        // Framed 16:9 Art Viewport nestled between 2.39:1 letterbox bars
        var stageFrame = MakeImg(comicRt, "ComicPanelFrame", ZenithInkTheme.InkRimSubtle);
        var sfRt = stageFrame.rectTransform;
        sfRt.anchorMin = new Vector2(0.055f, 0.145f);
        sfRt.anchorMax = new Vector2(0.945f, 0.915f);
        sfRt.offsetMin = Vector2.zero;
        sfRt.offsetMax = Vector2.zero;

        var maskBg = MakeImg(sfRt, "MaskClip", new Color(0.02f, 0.02f, 0.025f, 1f));
        Stretch(maskBg.rectTransform, 2f, 2f);
        maskBg.gameObject.AddComponent<RectMask2D>();

        outgoingArtImage = MakeImg(maskBg.rectTransform, "ArtOutgoing", new Color(1f, 1f, 1f, 0f));
        outgoingArtImage.preserveAspect = false;
        outgoingArtRt = outgoingArtImage.rectTransform;
        Stretch(outgoingArtRt);

        activeArtImage = MakeImg(maskBg.rectTransform, "ArtActive", Color.white);
        activeArtImage.preserveAspect = false;
        activeArtRt = activeArtImage.rectTransform;
        Stretch(activeArtRt);

        flashOverlay = MakeImg(maskBg.rectTransform, "InkFlash", new Color(1f, 0.9f, 0.78f, 0f));
        Stretch(flashOverlay.rectTransform);

        // Top-left Chapter Tag pill
        var tagBg = MakeImg(comicRt, "ChapterTagBg", InkObsidian);
        ZenithInkTheme.ApplyInkCard(tagBg, InkObsidian);
        var tRt = tagBg.rectTransform;
        tRt.anchorMin = new Vector2(0.055f, 0.915f);
        tRt.anchorMax = new Vector2(0.055f, 0.915f);
        tRt.pivot = new Vector2(0f, 0f);
        tRt.anchoredPosition = new Vector2(0f, 12f);
        tRt.sizeDelta = new Vector2(640f, 38f);

        var accent = MakeImg(tRt, "Accent", Vermilion);
        accent.rectTransform.anchorMin = new Vector2(0f, 0.14f);
        accent.rectTransform.anchorMax = new Vector2(0f, 0.86f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);
        accent.rectTransform.sizeDelta = new Vector2(4f, 0f);

        tagText = MakeTxt(tRt, "Tag", headerFont, 21f, CinderWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        tagText.characterSpacing = 2.4f;
        Stretch(tagText.rectTransform, 16f, 0f);

        // Bottom Subtitle Bar
        var capBg = MakeImg(comicRt, "CaptionBar", InkObsidian);
        ZenithInkTheme.ApplyInkCard(capBg, InkObsidian);
        var cbRt = capBg.rectTransform;
        cbRt.anchorMin = new Vector2(0.055f, 0.022f);
        cbRt.anchorMax = new Vector2(0.945f, 0.135f);
        cbRt.offsetMin = Vector2.zero;
        cbRt.offsetMax = Vector2.zero;

        captionText = MakeTxt(cbRt, "Caption", bodyFont, 25f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(captionText.rectTransform, 34f, 8f);

        // Progress Pips (bottom-center inside top edge of caption bar)
        var pipRow = new GameObject("ProgressPips", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        pipRow.transform.SetParent(comicRt, false);
        var prRt = pipRow.GetComponent<RectTransform>();
        prRt.anchorMin = new Vector2(0.5f, 0.145f);
        prRt.anchorMax = new Vector2(0.5f, 0.145f);
        prRt.pivot = new Vector2(0.5f, 0.5f);
        prRt.anchoredPosition = new Vector2(0f, -1f);
        prRt.sizeDelta = new Vector2(180f, 16f);
        var hlg = pipRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        for (int i = 0; i < activeConfig.Beats.Length; i++)
        {
            var pip = MakeImg(prRt, $"Pip_{i}", new Color(1f, 1f, 1f, 0.25f));
            pip.rectTransform.sizeDelta = new Vector2(10f, 10f);
            pip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            progressPips[i] = pip;
        }

        // Next Hint (bottom-left above border)
        hintText = MakeTxt(comicRt, "NextHint", bodyFont, 16f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        hintText.rectTransform.anchorMin = new Vector2(0.055f, 0.915f);
        hintText.rectTransform.anchorMax = new Vector2(0.945f, 0.985f);
        hintText.rectTransform.offsetMin = Vector2.zero;
        hintText.rectTransform.offsetMax = new Vector2(-190f, 0f);
        hintText.alignment = TextAlignmentOptions.MidlineRight;

        // Top-right Skip Button (interactive above backdrop)
        var skipBorder = MakeImg(rootRt, "SkipButton", ZenithInkTheme.InkRimSubtle);
        skipBorder.raycastTarget = true;
        var skRt = skipBorder.rectTransform;
        skRt.anchorMin = new Vector2(0.945f, 0.950f);
        skRt.anchorMax = new Vector2(0.945f, 0.950f);
        skRt.pivot = new Vector2(1f, 0.5f);
        skRt.anchoredPosition = Vector2.zero;
        skRt.sizeDelta = new Vector2(168f, 38f);

        var skipFill = MakeImg(skRt, "Fill", InkObsidian);
        ZenithInkTheme.ApplyInkCard(skipFill, InkObsidian);
        Stretch(skipFill.rectTransform, 1.5f, 1.5f);
        skipLabel = MakeTxt(skipFill.rectTransform, "Text", bodyFont, 15.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(skipLabel.rectTransform);
        var skipBtn = skipBorder.gameObject.AddComponent<Button>();
        skipBtn.onClick.AddListener(() => skipRequested = true);

        // Beat 7: Finale ZENITH Title Reveal Group
        var titleGo = new GameObject("TitleFinaleGroup", typeof(RectTransform), typeof(CanvasGroup));
        titleGo.transform.SetParent(rootRt, false);
        titleGroup = titleGo.GetComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        titleGroup.blocksRaycasts = false;
        var tfRt = titleGo.GetComponent<RectTransform>();
        Stretch(tfRt);

        var titleHalo = MakeImg(tfRt, "CrimsonSunAura", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.20f));
        titleHalo.rectTransform.anchorMin = titleHalo.rectTransform.anchorMax = new Vector2(0.5f, 0.53f);
        titleHalo.rectTransform.sizeDelta = new Vector2(320f, 320f);
        titleHalo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var titleCore = MakeImg(tfRt, "ObsidianCore", new Color(0.03f, 0.025f, 0.035f, 0.72f));
        titleCore.rectTransform.anchorMin = titleCore.rectTransform.anchorMax = new Vector2(0.5f, 0.53f);
        titleCore.rectTransform.sizeDelta = new Vector2(780f, 180f);

        titleMainText = MakeTxt(tfRt, "TitleZenith", headerFont, 96f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        titleMainText.characterSpacing = 18f;
        titleMainText.text = "ZENITH";
        titleMainText.rectTransform.anchorMin = titleMainText.rectTransform.anchorMax = new Vector2(0.5f, 0.56f);
        titleMainText.rectTransform.sizeDelta = new Vector2(820f, 120f);

        var brushImg = MakeImg(tfRt, "BrushBar", Vermilion);
        titleBrushBar = brushImg.rectTransform;
        titleBrushBar.anchorMin = titleBrushBar.anchorMax = new Vector2(0.5f, 0.46f);
        titleBrushBar.sizeDelta = new Vector2(360f, 4f);

        titleSubText = MakeTxt(tfRt, "Subtitle", bodyFont, 21f, CinderWhite, TextAlignmentOptions.Center, FontStyles.Bold);
        titleSubText.characterSpacing = 4.0f;
        titleSubText.rectTransform.anchorMin = titleSubText.rectTransform.anchorMax = new Vector2(0.5f, 0.39f);
        titleSubText.rectTransform.sizeDelta = new Vector2(1200f, 56f);

        titleGo.SetActive(false);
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

    private static void Stretch(RectTransform rt, float px = 0f, float py = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, py);
        rt.offsetMax = new Vector2(-px, -py);
    }
}
