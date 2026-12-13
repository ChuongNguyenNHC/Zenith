using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Non-invasive additive combat payoff for "Thiên Đỉnh Quyền" (Zenith Ascension Strike).
/// Auto-attaches to PlayerController in Stage1_MountainForest, LavaBossArena, and ZenithUnity.
/// - Sunburn-active mode (Stage 1): Perfect Parry at SunburnTier.ScorchedEdge triggers Ascension Strike and vents heat.
/// - Arena / Non-Sunburn mode (Boss Arena / Dojo): Perfect Parry or Perfect Avoid builds 0->3 charges and triggers at 3.
/// </summary>
[DisallowMultipleComponent]
public sealed class ZenithAscensionStrikeController : MonoBehaviour
{
    public const int ArenaChargesRequired = 3;
    public const float AscensionEmpoweredDuration = 4.0f;
    public const float ScorchedHeatVentAmount = 50f;
    public const float ScorchedCooledDuration = 1.5f;

    private const float BannerFadeInDuration = 0.08f;
    private const float BannerHoldDuration = 0.55f;
    private const float BannerFadeOutDuration = 0.35f;
    private const float EmberBurstLifetime = 1.2f;

    private static readonly MethodInfo GrantCritCounterMethod =
        typeof(PlayerController).GetMethod("GrantCritCounter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    private static bool sceneHookRegistered;

    private PlayerController player;
    private PlayerController subscribedPlayer;
    private CombatAudioController combatAudio;
    private bool languageSubscribed;

    private float ascensionEmpoweredTimer;
    private bool bannerVisible;

    private GameObject bannerCanvasGo;
    private Canvas bannerCanvas;
    private CanvasGroup bannerGroup;
    private RectTransform bannerHolderRect;
    private TMP_Text bannerText;
    private Coroutine bannerRoutine;

    private Texture2D emberTexture;
    private Material emberMaterial;
    private readonly List<GameObject> activeBursts = new List<GameObject>(4);

    public int TriggerCount { get; private set; }
    public int ArenaChargeCount { get; private set; }
    public bool IsAscensionEmpowered => ascensionEmpoweredTimer > 0f;
    public bool IsBannerVisible => bannerVisible;
    public string LastBannerText { get; private set; } = string.Empty;

    public Canvas BannerCanvas => bannerCanvas;
    public CanvasGroup BannerCanvasGroup => bannerGroup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticRegistration()
    {
        sceneHookRegistered = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoAttach()
    {
        if (!sceneHookRegistered)
        {
            sceneHookRegistered = true;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }
        TryAttachForScene(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttachForScene(scene);
    }

    public static bool IsSupportedScene(string sceneName)
    {
        return sceneName == "Stage1_MountainForest"
            || sceneName == "LavaBossArena"
            || sceneName == "ZenithUnity";
    }

    private static void TryAttachForScene(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || !IsSupportedScene(scene.name))
        {
            return;
        }

        if (FindAnyObjectByType<ZenithAscensionStrikeController>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        var foundPlayer = FindAnyObjectByType<PlayerController>();
        if (foundPlayer == null)
        {
            return;
        }

        if (foundPlayer.GetComponent<ZenithAscensionStrikeController>() == null)
        {
            foundPlayer.gameObject.AddComponent<ZenithAscensionStrikeController>();
        }
    }

    private void Awake()
    {
        ResolvePlayer();
    }

    private void OnEnable()
    {
        ResolvePlayer();
        SubscribeEvents();
    }

    private void Start()
    {
        if (subscribedPlayer == null)
        {
            ResolvePlayer();
            SubscribeEvents();
        }
    }

    private void Update()
    {
        if (ascensionEmpoweredTimer > 0f)
        {
            ascensionEmpoweredTimer = Mathf.Max(0f, ascensionEmpoweredTimer - Time.deltaTime);
        }
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();

        if (bannerRoutine != null)
        {
            StopCoroutine(bannerRoutine);
            bannerRoutine = null;
        }
        bannerVisible = false;

        if (bannerCanvasGo != null)
        {
            Destroy(bannerCanvasGo);
            bannerCanvasGo = null;
            bannerCanvas = null;
            bannerGroup = null;
            bannerHolderRect = null;
            bannerText = null;
        }

        for (int i = 0; i < activeBursts.Count; i++)
        {
            if (activeBursts[i] != null)
            {
                Destroy(activeBursts[i]);
            }
        }
        activeBursts.Clear();

        if (emberMaterial != null)
        {
            Destroy(emberMaterial);
            emberMaterial = null;
        }
        if (emberTexture != null)
        {
            Destroy(emberTexture);
            emberTexture = null;
        }
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            player = GetComponent<PlayerController>() ?? FindAnyObjectByType<PlayerController>();
        }
        if (player != null && combatAudio == null)
        {
            combatAudio = player.GetComponent<CombatAudioController>();
        }
    }

    private void SubscribeEvents()
    {
        if (player != null && subscribedPlayer != player)
        {
            UnsubscribeFromPlayer();
            subscribedPlayer = player;
            subscribedPlayer.OnParryVisual += HandleParryVisual;
            subscribedPlayer.OnPerfectAvoidVisual += HandlePerfectAvoidVisual;
        }

        if (!languageSubscribed)
        {
            languageSubscribed = true;
            LocalizationService.OnLanguageChanged += HandleLanguageChanged;
        }
    }

    private void UnsubscribeEvents()
    {
        UnsubscribeFromPlayer();
        if (languageSubscribed)
        {
            languageSubscribed = false;
            LocalizationService.OnLanguageChanged -= HandleLanguageChanged;
        }
    }

    private void UnsubscribeFromPlayer()
    {
        if (subscribedPlayer != null)
        {
            subscribedPlayer.OnParryVisual -= HandleParryVisual;
            subscribedPlayer.OnPerfectAvoidVisual -= HandlePerfectAvoidVisual;
            subscribedPlayer = null;
        }
    }

    private void HandleLanguageChanged()
    {
        if (bannerVisible && bannerText != null)
        {
            LastBannerText = GetLocalizedBannerText();
            bannerText.text = LastBannerText;
        }
    }

    private bool IsSunburnModeActive(out PlayerSunburnController sunburn)
    {
        sunburn = player != null ? player.Sunburn : null;
        return sunburn != null && sunburn.IsActive;
    }

    private void HandleParryVisual()
    {
        if (player == null) return;

        if (IsSunburnModeActive(out PlayerSunburnController sunburn))
        {
            if (sunburn.CurrentTier == SunburnTier.ScorchedEdge)
            {
                sunburn.ApplyCooling(ScorchedHeatVentAmount, ScorchedCooledDuration);
                TriggerAscensionPayoff();
            }
            return;
        }

        IncrementArenaChargeAndMaybeTrigger();
    }

    private void HandlePerfectAvoidVisual()
    {
        if (player == null) return;

        if (IsSunburnModeActive(out _))
        {
            return;
        }

        IncrementArenaChargeAndMaybeTrigger();
    }

    private void IncrementArenaChargeAndMaybeTrigger()
    {
        ArenaChargeCount++;
        if (ArenaChargeCount >= ArenaChargesRequired)
        {
            ArenaChargeCount = 0;
            TriggerAscensionPayoff();
        }
    }

    private void TriggerAscensionPayoff()
    {
        TriggerCount++;
        ascensionEmpoweredTimer = AscensionEmpoweredDuration;

        if (player != null)
        {
            GrantCritCounterMethod?.Invoke(player, null);
        }

        if (combatAudio == null && player != null)
        {
            combatAudio = player.GetComponent<CombatAudioController>();
        }
        if (combatAudio != null && combatAudio.isActiveAndEnabled && combatAudio.bank != null)
        {
            combatAudio.PlayCritCounter();
        }

        SpawnVermilionEmberBurst();
        ShowCalligraphicBanner();
    }

    private static string GetLocalizedBannerText()
    {
        bool isEn = GameSettingsService.Data != null && GameSettingsService.Data.languageCode == "en";
        return isEn ? "ZENITH" : "THIÊN ĐỈNH";
    }

    private void ShowCalligraphicBanner()
    {
        EnsureBannerBuilt();

        LastBannerText = GetLocalizedBannerText();
        if (bannerText != null)
        {
            bannerText.text = LastBannerText;
        }

        bannerVisible = true;
        if (bannerRoutine != null)
        {
            StopCoroutine(bannerRoutine);
            bannerRoutine = null;
        }

        if (isActiveAndEnabled && gameObject.activeInHierarchy)
        {
            bannerRoutine = StartCoroutine(AnimateBannerRoutine());
        }
    }

    private IEnumerator AnimateBannerRoutine()
    {
        if (bannerGroup == null)
        {
            bannerVisible = false;
            bannerRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        bannerGroup.alpha = 0f;
        if (bannerHolderRect != null) bannerHolderRect.localScale = Vector3.one * 1.12f;

        while (elapsed < BannerFadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / BannerFadeInDuration);
            float eased = Mathf.SmoothStep(0f, 1f, u);
            bannerGroup.alpha = eased;
            if (bannerHolderRect != null)
            {
                bannerHolderRect.localScale = Vector3.one * Mathf.Lerp(1.12f, 1.0f, eased);
            }
            yield return null;
        }

        bannerGroup.alpha = 1f;
        if (bannerHolderRect != null) bannerHolderRect.localScale = Vector3.one;

        float holdElapsed = 0f;
        while (holdElapsed < BannerHoldDuration)
        {
            holdElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        float outElapsed = 0f;
        while (outElapsed < BannerFadeOutDuration)
        {
            outElapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(outElapsed / BannerFadeOutDuration);
            bannerGroup.alpha = Mathf.SmoothStep(1f, 0f, u);
            yield return null;
        }

        bannerGroup.alpha = 0f;
        bannerVisible = false;
        bannerRoutine = null;
    }

    private void EnsureBannerBuilt()
    {
        if (bannerCanvasGo != null) return;

        bannerCanvasGo = new GameObject(
            "ZenithAscensionBannerCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(CanvasGroup));
        bannerCanvasGo.transform.SetParent(transform, false);

        bannerCanvas = bannerCanvasGo.GetComponent<Canvas>();
        bannerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        bannerCanvas.sortingOrder = 45;

        var scaler = bannerCanvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        bannerGroup = bannerCanvasGo.GetComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.interactable = false;
        bannerGroup.blocksRaycasts = false;

        var holderGo = new GameObject("CalligraphicFlashHolder", typeof(RectTransform));
        holderGo.transform.SetParent(bannerCanvasGo.transform, false);
        bannerHolderRect = holderGo.GetComponent<RectTransform>();
        bannerHolderRect.anchorMin = new Vector2(0.5f, 0.74f);
        bannerHolderRect.anchorMax = new Vector2(0.5f, 0.74f);
        bannerHolderRect.pivot = new Vector2(0.5f, 0.5f);
        bannerHolderRect.anchoredPosition = Vector2.zero;
        bannerHolderRect.sizeDelta = new Vector2(540f, 112f);

        // Ink & Ember obsidian wash backing
        var bgGo = new GameObject("InkWashBackdrop", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(bannerHolderRect, false);
        var bgImg = bgGo.GetComponent<Image>();
        Sprite inkBrush = ZenithInkTheme.GetInkBrushBgSprite();
        bgImg.sprite = inkBrush != null ? inkBrush : ZenithInkTheme.GetSolidSprite();
        bgImg.type = (bgImg.sprite != null && bgImg.sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
        bgImg.color = new Color(0.035f, 0.035f, 0.045f, 0.88f);
        StretchFull(bgImg.rectTransform);

        // Crimson brush accent bar (left calligraphy stroke)
        var leftAccentGo = new GameObject("CrimsonBrushAccentLeft", typeof(RectTransform), typeof(Image));
        leftAccentGo.transform.SetParent(bannerHolderRect, false);
        var leftAccent = leftAccentGo.GetComponent<Image>();
        leftAccent.sprite = ZenithInkTheme.GetSolidSprite();
        leftAccent.color = ZenithInkTheme.Crimson;
        var leftRt = leftAccent.rectTransform;
        leftRt.anchorMin = new Vector2(0f, 0.12f);
        leftRt.anchorMax = new Vector2(0f, 0.88f);
        leftRt.pivot = new Vector2(0f, 0.5f);
        leftRt.anchoredPosition = new Vector2(10f, 0f);
        leftRt.sizeDelta = new Vector2(7f, 0f);

        // Crimson brush accent underline
        var underlineGo = new GameObject("CrimsonBrushSlash", typeof(RectTransform), typeof(Image));
        underlineGo.transform.SetParent(bannerHolderRect, false);
        var underlineImg = underlineGo.GetComponent<Image>();
        Sprite dividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        underlineImg.sprite = dividerSprite != null ? dividerSprite : ZenithInkTheme.GetSolidSprite();
        underlineImg.color = ZenithInkTheme.Vermilion;
        var underlineRt = underlineImg.rectTransform;
        underlineRt.anchorMin = new Vector2(0.10f, 0f);
        underlineRt.anchorMax = new Vector2(0.90f, 0f);
        underlineRt.pivot = new Vector2(0.5f, 0f);
        underlineRt.anchoredPosition = new Vector2(0f, 10f);
        underlineRt.sizeDelta = new Vector2(0f, 5f);

        // Calligraphic headline ("THIÊN ĐỈNH" / "ZENITH")
        var textGo = new GameObject("CalligraphicTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(bannerHolderRect, false);
        bannerText = textGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(bannerText, heading: true);
        bannerText.fontSize = 54f;
        bannerText.enableAutoSizing = true;
        bannerText.fontSizeMin = 30f;
        bannerText.fontSizeMax = 58f;
        bannerText.fontStyle = FontStyles.Bold;
        bannerText.characterSpacing = 12f;
        bannerText.alignment = TextAlignmentOptions.Center;
        bannerText.color = ZenithInkTheme.CinderWhite;
        bannerText.text = GetLocalizedBannerText();
        StretchFull(bannerText.rectTransform, 24f, 12f);

        // Enforce raycastTarget = false on ALL Graphic components
        var graphics = bannerCanvasGo.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
            {
                graphics[i].raycastTarget = false;
            }
        }
    }

    private void SpawnVermilionEmberBurst()
    {
        if (player == null) return;

        EnsureEmberAssets();

        for (int i = activeBursts.Count - 1; i >= 0; i--)
        {
            if (activeBursts[i] == null)
            {
                activeBursts.RemoveAt(i);
            }
        }

        var burstGo = new GameObject("ZenithAscensionEmberBurst");
        burstGo.transform.position = player.transform.position + Vector3.up * 1.05f;

        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.65f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.135f);
        main.startColor = ZenithInkTheme.Vermilion;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.18f;
        main.maxParticles = 40;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.42f;

        var colorLife = ps.colorOverLifetime;
        colorLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.90f, 0.60f), 0f),
                new GradientColorKey(ZenithInkTheme.Vermilion, 0.35f),
                new GradientColorKey(new Color(0.55f, 0.06f, 0.04f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(0.65f, 0.60f),
                new GradientAlphaKey(0f, 1f)
            });
        colorLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.4f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));

        var rend = burstGo.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.10f;
        rend.lengthScale = 1.45f;
        if (emberMaterial != null)
        {
            rend.sharedMaterial = emberMaterial;
        }

        ps.Play();
        activeBursts.Add(burstGo);
        Destroy(burstGo, EmberBurstLifetime);
    }

    private void EnsureEmberAssets()
    {
        if (emberMaterial != null) return;

        if (emberTexture == null)
        {
            emberTexture = CreateSoftRadialEmberTexture(64);
        }

        Shader shader = Shader.Find("Zenith/URP/SoftParticle")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Sprites/Default");

        if (shader != null)
        {
            emberMaterial = new Material(shader);
            if (emberMaterial.HasProperty("_BaseMap")) emberMaterial.SetTexture("_BaseMap", emberTexture);
            if (emberMaterial.HasProperty("_MainTex")) emberMaterial.SetTexture("_MainTex", emberTexture);
            if (emberMaterial.HasProperty("_BaseColor")) emberMaterial.SetColor("_BaseColor", Color.white);
            else emberMaterial.color = Color.white;
            if (emberMaterial.HasProperty("_GlowBoost")) emberMaterial.SetFloat("_GlowBoost", 1.8f);
            if (emberMaterial.HasProperty("_Surface")) emberMaterial.SetFloat("_Surface", 1f);
            if (emberMaterial.HasProperty("_Blend")) emberMaterial.SetFloat("_Blend", 2f);
            if (emberMaterial.HasProperty("_SrcBlend")) emberMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (emberMaterial.HasProperty("_DstBlend")) emberMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (emberMaterial.HasProperty("_ZWrite")) emberMaterial.SetFloat("_ZWrite", 0f);
            emberMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            emberMaterial.renderQueue = 3025;
        }
    }

    private static Texture2D CreateSoftRadialEmberTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        float invHalf = 2f / size;

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * invHalf - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * invHalf - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float falloff = Mathf.Pow(Mathf.Clamp01(1f - r), 2.5f);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }
}
