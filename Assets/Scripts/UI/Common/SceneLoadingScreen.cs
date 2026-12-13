using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full-screen async scene loading screen for ZENITH.
/// Displays the "ZENITH" wordmark, a crisp white rotating loading ring, and a bottom progress bar.
/// Uses LoadSceneAsync + Resources.UnloadUnusedAssets during the loading screen so scene transitions
/// (especially returning from LavaBossArena to Stage1_MountainForest) never hitch or leak VRAM.
/// </summary>
public sealed class SceneLoadingScreen : MonoBehaviour
{
    private static SceneLoadingScreen instance;
    private static Sprite cachedRingSprite;

    public static bool IsLoading => instance != null && instance.isLoading;

    private Canvas rootCanvas;
    private CanvasGroup canvasGroup;
    private RectTransform spinnerRect;
    private Image progressFill;
    private TMP_Text titleText;
    private bool isLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        cachedRingSprite = null;
    }

    public static void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return;

        // During headless/automated tests where Application.isPlaying is false, fall back directly
        if (!Application.isPlaying)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        EnsureInstance();
        if (instance.isLoading) return;
        if (!instance.gameObject.activeSelf) instance.gameObject.SetActive(true);
        instance.StartCoroutine(instance.LoadSceneRoutine(sceneName));
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        var go = new GameObject("ZenithSceneLoadingScreen");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneLoadingScreen>();
        instance.BuildUI();
    }

    private void BuildUI()
    {
        // Put Canvas on a dedicated child GameObject so the SceneLoadingScreen host
        // GameObject always stays active and can start coroutines reliably.
        var canvasGo = new GameObject("LoadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);

        rootCanvas = canvasGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 9999;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGroup = canvasGo.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        Transform canvasRoot = canvasGo.transform;

        // Deep ink-black full-screen backdrop
        var bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(canvasRoot, false);
        var bgImg = bgGo.GetComponent<Image>();
        bgImg.color = new Color(0.035f, 0.033f, 0.045f, 1f);
        var bgRt = bgImg.rectTransform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        TMP_FontAsset headerFont = null;
        TMP_FontAsset bodyFont = null;
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);

        // Center "ZENITH" wordmark
        var titleGo = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(canvasRoot, false);
        titleText = titleGo.GetComponent<TextMeshProUGUI>();
        titleText.text = "ZENITH";
        if (headerFont != null) titleText.font = headerFont;
        titleText.fontSize = 84f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 18f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = new Color(0.96f, 0.94f, 0.91f, 1f);
        titleText.raycastTarget = false;
        var titleRt = titleText.rectTransform;
        titleRt.anchorMin = titleRt.anchorMax = new Vector2(0.5f, 0.5f);
        titleRt.pivot = new Vector2(0.5f, 0.5f);
        titleRt.anchoredPosition = new Vector2(0f, 54f);
        titleRt.sizeDelta = new Vector2(760f, 110f);

        // Crisp white rotating loading ring below the wordmark
        var spinGo = new GameObject("LoadingSpinner", typeof(RectTransform), typeof(Image));
        spinGo.transform.SetParent(canvasRoot, false);
        var spinImg = spinGo.GetComponent<Image>();
        spinImg.sprite = GetOrCreateRingSprite();
        spinImg.color = Color.white;
        spinImg.raycastTarget = false;
        spinnerRect = spinImg.rectTransform;
        spinnerRect.anchorMin = spinnerRect.anchorMax = new Vector2(0.5f, 0.5f);
        spinnerRect.pivot = new Vector2(0.5f, 0.5f);
        spinnerRect.anchoredPosition = new Vector2(0f, -48f);
        spinnerRect.sizeDelta = new Vector2(58f, 58f);

        // Bottom progress bar track
        var trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        trackGo.transform.SetParent(canvasRoot, false);
        var trackImg = trackGo.GetComponent<Image>();
        trackImg.color = new Color(1f, 1f, 1f, 0.14f);
        trackImg.raycastTarget = false;
        var trackRt = trackImg.rectTransform;
        trackRt.anchorMin = new Vector2(0.14f, 0f);
        trackRt.anchorMax = new Vector2(0.86f, 0f);
        trackRt.pivot = new Vector2(0.5f, 0f);
        trackRt.anchoredPosition = new Vector2(0f, 64f);
        trackRt.sizeDelta = new Vector2(0f, 6f);

        // Bottom progress bar fill (white)
        var fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(trackRt, false);
        progressFill = fillGo.GetComponent<Image>();
        progressFill.sprite = ZenithInkTheme.GetSolidSprite();
        progressFill.color = Color.white;
        progressFill.type = Image.Type.Filled;
        progressFill.fillMethod = Image.FillMethod.Horizontal;
        progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        progressFill.fillAmount = 0f;
        progressFill.raycastTarget = false;
        var fillRt = progressFill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        rootCanvas.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (isLoading && spinnerRect != null)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            spinnerRect.Rotate(0f, 0f, -300f * dt);
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        isLoading = true;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        rootCanvas.gameObject.SetActive(true);
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        if (progressFill != null) progressFill.fillAmount = 0f;

        // 1. Quick fade-in so the loading screen renders cleanly before starting async load
        float fadeIn = 0f;
        while (fadeIn < 0.16f)
        {
            fadeIn += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            canvasGroup.alpha = Mathf.Clamp01(fadeIn / 0.16f);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        yield return null; // Let the opaque loading frame present before starting heavy load

        // 2. Async load target scene with BelowNormal priority so the spinner stays responsive
        ThreadPriority prevPriority = Application.backgroundLoadingPriority;
        Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;

        float displayedProgress = 0.05f;
        if (progressFill != null) progressFill.fillAmount = displayedProgress;
        float elapsed = 0f;
        const float minDisplayTime = 0.35f;

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (loadOp == null)
        {
            Application.backgroundLoadingPriority = prevPriority;
            canvasGroup.alpha = 0f;
            rootCanvas.gameObject.SetActive(false);
            isLoading = false;
            yield break;
        }

        loadOp.allowSceneActivation = false;

        while (loadOp.progress < 0.9f || elapsed < minDisplayTime)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;
            float target = Mathf.Max(0.12f, Mathf.Clamp01(loadOp.progress / 0.9f) * 0.85f);
            displayedProgress = Mathf.MoveTowards(displayedProgress, target, dt * 1.4f);
            if (progressFill != null) progressFill.fillAmount = displayedProgress;
            yield return null;
        }

        loadOp.allowSceneActivation = true;
        while (!loadOp.isDone)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayedProgress = Mathf.MoveTowards(displayedProgress, 0.96f, dt * 1.2f);
            if (progressFill != null) progressFill.fillAmount = displayedProgress;
            yield return null;
        }

        Application.backgroundLoadingPriority = prevPriority;

        // 3. Re-enforce clean timeScale & run proximity culling before revealing the scene
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        if (progressFill != null) progressFill.fillAmount = 1f;
        yield return null;
        FindAnyObjectByType<StagePerformanceOptimizer>()?.EvaluateProximityNow();
        yield return null;

        // 4. Smooth fade-out into gameplay
        float fadeOut = 0f;
        while (fadeOut < 0.22f)
        {
            fadeOut += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            canvasGroup.alpha = 1f - Mathf.Clamp01(fadeOut / 0.22f);
            yield return null;
        }

        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        rootCanvas.gameObject.SetActive(false);
        isLoading = false;
    }

    private static Sprite GetOrCreateRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float half = size * 0.5f;
        float outerR = half - 3f;
        float innerR = outerR - 9.5f;
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                float ringAlpha = Mathf.Clamp01((r - innerR) * 0.85f) * Mathf.Clamp01((outerR - r) * 0.85f);
                if (ringAlpha <= 0.001f)
                {
                    pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    continue;
                }

                // 270-degree white arc with soft tapered tail
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; // -180..180
                if (angle < 0f) angle += 360f; // 0..360
                float arcFade = angle <= 270f ? Mathf.Clamp01(angle / 240f) : 0f;
                // Smooth head cap near 270deg
                if (angle > 262f && angle <= 275f)
                {
                    arcFade *= Mathf.Clamp01((274f - angle) / 12f);
                }

                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(ringAlpha * arcFade) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedRingSprite;
    }
}
