using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Calligraphic Ink & Ember stage/zone discovery banner (Sekiro / Black Myth: Wukong style).
/// Auto-announces stage entry cleanly without blocking input or cluttering the HUD.
/// </summary>
public sealed class ZoneTitleBannerUI : MonoBehaviour
{
    public static ZoneTitleBannerUI Instance { get; private set; }

    private Canvas canvas;
    private CanvasGroup group;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private Image dividerImg;
    private Coroutine displayRoutine;

    private static readonly Color BoneIvory = new Color(0.95f, 0.92f, 0.86f, 1f);
    private static readonly Color ForgedGold = new Color(0.92f, 0.69f, 0.25f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneBannerHook()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindAnyObjectByType<PlayerController>() == null) return;

        string sceneName = scene.name;
        if (sceneName == "Stage1_MountainForest")
        {
            ShowToast(LocalizationService.Get("zoneS1IntroTitle"), LocalizationService.Get("zoneS1IntroSub"));
        }
        else if (sceneName == "Stage2_SunburnRidge")
        {
            ShowToast(LocalizationService.Get("zoneS2Z1Title"), LocalizationService.Get("zoneS2Z1Sub"));
        }
        else if (sceneName == "ZenithUnity")
        {
            ShowToast(LocalizationService.Get("zoneDojoTitle"), LocalizationService.Get("zoneDojoSub"));
        }
    }

    public static void ShowToast(string title, string subtitle)
    {
        if (string.IsNullOrEmpty(title)) return;
        EnsureInstance().PlayBanner(title, subtitle);
    }

    private static ZoneTitleBannerUI EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<ZoneTitleBannerUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }
        var go = new GameObject("ZenithZoneTitleBannerUI");
        return go.AddComponent<ZoneTitleBannerUI>();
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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayBanner(string title, string subtitle)
    {
        if (canvas == null) BuildCanvas();
        if (titleText != null) titleText.text = title;
        if (subtitleText != null)
        {
            subtitleText.text = subtitle ?? string.Empty;
            subtitleText.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
        }

        if (displayRoutine != null) StopCoroutine(displayRoutine);
        if (isActiveAndEnabled && gameObject.activeInHierarchy)
        {
            displayRoutine = StartCoroutine(AnimateRoutine());
        }
    }

    private IEnumerator AnimateRoutine()
    {
        group.alpha = 0f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
        {
            group.alpha = Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        group.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.15f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.70f)
        {
            group.alpha = Mathf.SmoothStep(1f, 0f, t);
            yield return null;
        }
        group.alpha = 0f;
    }

    private void BuildCanvas()
    {
        var go = new GameObject("ZoneBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 42;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var holder = new GameObject("BannerHolder", typeof(RectTransform));
        holder.transform.SetParent(go.transform, false);
        var hRt = holder.GetComponent<RectTransform>();
        hRt.anchorMin = hRt.anchorMax = hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -124f);
        hRt.sizeDelta = new Vector2(820f, 108f);

        // Subtle smoky backdrop band
        var bgGo = new GameObject("SmokeBand", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(hRt, false);
        var bgImg = bgGo.GetComponent<Image>();
        bgImg.color = new Color(0.03f, 0.028f, 0.036f, 0.58f);
        bgImg.raycastTarget = false;
        var bgRt = bgImg.rectTransform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        // Title
        var tGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        tGo.transform.SetParent(hRt, false);
        titleText = tGo.GetComponent<TextMeshProUGUI>();
        titleText.fontSize = 36f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 5f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = ForgedGold;
        titleText.raycastTarget = false;
        var tRt = titleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 0.42f);
        tRt.anchorMax = new Vector2(1f, 0.96f);
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;

        // Hairline gold divider
        var dGo = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        dGo.transform.SetParent(hRt, false);
        dividerImg = dGo.GetComponent<Image>();
        dividerImg.color = new Color(ForgedGold.r, ForgedGold.g, ForgedGold.b, 0.72f);
        dividerImg.raycastTarget = false;
        var dRt = dividerImg.rectTransform;
        dRt.anchorMin = new Vector2(0.24f, 0.41f);
        dRt.anchorMax = new Vector2(0.76f, 0.41f);
        dRt.sizeDelta = new Vector2(0f, 2f);

        // Subtitle
        var sGo = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        sGo.transform.SetParent(hRt, false);
        subtitleText = sGo.GetComponent<TextMeshProUGUI>();
        subtitleText.fontSize = 19f;
        subtitleText.characterSpacing = 2f;
        subtitleText.alignment = TextAlignmentOptions.Center;
        subtitleText.color = BoneIvory;
        subtitleText.raycastTarget = false;
        var sRt = subtitleText.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0.06f);
        sRt.anchorMax = new Vector2(1f, 0.40f);
        sRt.offsetMin = Vector2.zero;
        sRt.offsetMax = Vector2.zero;
    }
}
