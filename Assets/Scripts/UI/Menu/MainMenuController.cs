using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    public Button play, options, quit;
    public Button continueButton { get; private set; }
    public Button training { get; private set; }
    public GameObject navigation;
    public CanvasGroup fade;
    public SettingsPanelController settings;
    public MainMenuBackdropFX backdrop;
#if UNITY_EDITOR
    public static System.Func<AsyncOperation> PlaytestSceneLoader;
#endif
    TMP_Text continueLabel;
    TMP_Text trainingLabel;
    AsyncOperation pendingScenePreload;
    TMP_Text loadingLabel;

    void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        bool hasSave = ZenithSaveService.HasSaveFile && ZenithSaveService.PeekSaveSummary() != null;
        if (navigation != null)
        {
            var navDivider = navigation.transform.Find("Divider")?.GetComponent<Image>();
            if (navDivider != null)
            {
                navDivider.color = new Color(ZenithInkTheme.Vermilion.r, ZenithInkTheme.Vermilion.g, ZenithInkTheme.Vermilion.b, 0.82f);
            }
        }
        CreateDynamicButtons(hasSave);
        GameSettingsService.OnSettingsChanged += RefreshDynamicLabels;
        LocalizationService.OnLanguageChanged += RefreshDynamicLabels;

        if (continueButton != null)
        {
            continueButton.onClick.AddListener(() =>
            {
                if (ZenithSaveService.LoadSavedProgress(out string targetScene))
                {
                    StartCoroutine(EnterGame(skipIntro: true, targetScene: targetScene));
                }
            });
        }

        play.onClick.AddListener(() =>
        {
            ZenithSaveService.StartNewCampaign();
            StartCoroutine(EnterGame(skipIntro: false, targetScene: "Stage1_MountainForest"));
        });
        if (training != null)
        {
            training.onClick.AddListener(() =>
            {
                ZenithSaveService.PrepareTrainingSession();
                StartCoroutine(EnterGame(skipIntro: true, targetScene: "ZenithUnity"));
            });
        }
        options.onClick.AddListener(() =>
        {
            navigation.SetActive(false);
            if (backdrop) backdrop.SetSettingsOpen(true);
            settings.Open();
        });
        settings.Closed = () =>
        {
            if (backdrop) backdrop.SetSettingsOpen(false);
            navigation.SetActive(true);
            options.Select();
        };
        quit.onClick.AddListener(Quit);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (quit != null) quit.gameObject.SetActive(false);
#endif
    }

    void OnDestroy()
    {
        GameSettingsService.OnSettingsChanged -= RefreshDynamicLabels;
        LocalizationService.OnLanguageChanged -= RefreshDynamicLabels;
        if (pendingScenePreload != null && !pendingScenePreload.isDone)
        {
            pendingScenePreload.allowSceneActivation = true;
        }
    }

    void Start()
    {
        if (continueButton != null) continueButton.Select();
        else if (play != null) play.Select();
    }

    void CreateDynamicButtons(bool hasSave)
    {
        if (play == null || navigation == null) return;

        int insertIdx = play.transform.GetSiblingIndex();

        if (hasSave)
        {
            var contGo = Instantiate(play.gameObject, navigation.transform, false);
            contGo.name = "continue";
            contGo.transform.SetSiblingIndex(insertIdx);
            continueButton = contGo.GetComponent<Button>();
            continueLabel = ExtractButtonLabel(contGo, stripLocalized: true);

            var playLoc = play.GetComponentInChildren<LocalizedTMPText>(true);
            if (playLoc != null)
            {
                playLoc.key = "menuNewGame";
            }
        }

        var trainingGo = Instantiate(play.gameObject, navigation.transform, false);
        trainingGo.name = "training";
        trainingGo.transform.SetSiblingIndex(play.transform.GetSiblingIndex() + 1);
        training = trainingGo.GetComponent<Button>();
        trainingLabel = ExtractButtonLabel(trainingGo, stripLocalized: true);

        if (navigation.GetComponent<LayoutGroup>() == null)
        {
            var playRt = play.transform as RectTransform;
            var trainingRt = trainingGo.transform as RectTransform;
            var optionsRt = options != null ? options.transform as RectTransform : null;
            var quitRt = quit != null ? quit.transform as RectTransform : null;

            if (hasSave && continueButton != null && playRt != null)
            {
                var contRt = continueButton.transform as RectTransform;
                float x = playRt.anchoredPosition.x;
                float w = playRt.sizeDelta.x > 1f ? playRt.sizeDelta.x : 460f;
                const float btnH = 68f;
                const float step = 86f;
                float startY = playRt.anchoredPosition.y + 8f;

                PlaceMenuRect(contRt, x, startY, w, btnH);
                PlaceMenuRect(playRt, x, startY - step, w, btnH);
                PlaceMenuRect(trainingRt, x, startY - step * 2f, w, btnH);
                PlaceMenuRect(optionsRt, x, startY - step * 3f, w, btnH);
                PlaceMenuRect(quitRt, x, startY - step * 4f, w, btnH);
            }
            else if (playRt != null && trainingRt != null)
            {
                float height = playRt.rect.height > 1f ? playRt.rect.height : playRt.sizeDelta.y;
                float existingStep = optionsRt != null
                    ? playRt.anchoredPosition.y - optionsRt.anchoredPosition.y
                    : height + 18f;
                float step = Mathf.Max(height + 16f, existingStep);

                trainingRt.anchorMin = playRt.anchorMin;
                trainingRt.anchorMax = playRt.anchorMax;
                trainingRt.pivot = playRt.pivot;
                trainingRt.sizeDelta = playRt.sizeDelta;
                trainingRt.anchoredPosition = new Vector2(playRt.anchoredPosition.x, playRt.anchoredPosition.y - step);

                float thresholdY = playRt.anchoredPosition.y - 1f;
                for (int i = 0; i < navigation.transform.childCount; i++)
                {
                    var childRt = navigation.transform.GetChild(i) as RectTransform;
                    if (childRt == null || childRt == playRt || childRt == trainingRt) continue;
                    if (childRt.anchoredPosition.y < thresholdY)
                    {
                        childRt.anchoredPosition = new Vector2(childRt.anchoredPosition.x, childRt.anchoredPosition.y - step);
                    }
                }
            }
        }
        else
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(navigation.transform as RectTransform);
        }

        RefreshDynamicLabels();
    }

    static TMP_Text ExtractButtonLabel(GameObject buttonGo, bool stripLocalized)
    {
        var menuBtn = buttonGo.GetComponent<ZenithMenuButton>();
        var label = menuBtn != null && menuBtn.label != null
            ? menuBtn.label
            : buttonGo.GetComponentInChildren<TMP_Text>(true);

        if (stripLocalized && label != null)
        {
            var localized = label.GetComponent<LocalizedTMPText>();
            if (localized != null)
            {
                localized.key = string.Empty;
                Destroy(localized);
            }
        }
        return label;
    }

    static void PlaceMenuRect(RectTransform rt, float x, float y, float w, float h)
    {
        if (rt == null) return;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    void RefreshDynamicLabels()
    {
        if (navigation != null)
        {
            foreach (var loc in navigation.GetComponentsInChildren<LocalizedTMPText>(true))
            {
                if (loc != null) loc.Refresh();
            }
        }

        bool isEn = GameSettingsService.Data?.languageCode == "en";
        if (continueLabel != null)
        {
            continueLabel.text = LocalizationService.TryGet("menuContinue", out string c) ? c : (isEn ? "CONTINUE" : "TIẾP TỤC");
        }
        if (trainingLabel != null)
        {
            trainingLabel.text = isEn ? "TRAINING" : "LUYỆN TẬP";
        }
        if (continueButton != null && play != null)
        {
            var playTmp = ExtractButtonLabel(play.gameObject, stripLocalized: false);
            if (playTmp != null)
            {
                playTmp.text = LocalizationService.TryGet("menuNewGame", out string ng) ? ng : (isEn ? "NEW GAME" : "TRÒ CHƠI MỚI");
            }
        }
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Update()
    {
        if (settings.gameObject.activeSelf && !KeybindRebindService.Listening && KeybindRebindService.EndFrame != Time.frameCount &&
            Keyboard.current?.escapeKey.wasPressedThisFrame == true) settings.Close();
    }

    void EnsureLoadingLabel()
    {
        if (fade == null) return;
        if (loadingLabel == null)
        {
            var go = new GameObject("LoadingLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(fade.transform, false);
            loadingLabel = go.GetComponent<TextMeshProUGUI>();
            ZenithInkTheme.ApplyFont(loadingLabel, heading: false);
            loadingLabel.fontSize = 18f;
            loadingLabel.fontStyle = FontStyles.Bold;
            loadingLabel.characterSpacing = 3.5f;
            loadingLabel.alignment = TextAlignmentOptions.BottomRight;
            loadingLabel.color = ZenithInkTheme.CinderWhite;
            loadingLabel.raycastTarget = false;
            var rt = loadingLabel.rectTransform;
            rt.anchorMin = new Vector2(0.55f, 0.04f);
            rt.anchorMax = new Vector2(0.96f, 0.12f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        bool isEn = GameSettingsService.Data?.languageCode == "en";
        loadingLabel.text = isEn ? "ENTERING WORLD..." : "ĐANG VÀO THẾ GIỚI...";
        loadingLabel.gameObject.SetActive(true);
    }

    IEnumerator EnterGame(bool skipIntro, string targetScene)
    {
        if (fade.blocksRaycasts) yield break;
        UIAudioHooks.Play(UISound.Confirm);
        fade.blocksRaycasts = true;
        navigation.GetComponent<CanvasGroup>().interactable = false;
        for (float t=0; t<1; t+=Time.unscaledDeltaTime/.35f) { fade.alpha=t; yield return null; }
        fade.alpha=1;
#if UNITY_EDITOR
        if (PlaytestSceneLoader != null)
        {
            var loader = PlaytestSceneLoader;
            PlaytestSceneLoader = null;
            yield return loader();
            yield break;
        }
#endif
        if (!skipIntro && IntroCutscenePlayer.ShouldAutoPlayFromMainMenu())
        {
            bool introDone = false;
            IEnumerator RunIntro()
            {
                yield return IntroCutscenePlayer.PlayBlocking(this);
                introDone = true;
            }
            StartCoroutine(RunIntro());

            // Let IntroCutscenePlayer finish loading panel sprites cleanly before streaming the gameplay scene in background.
            yield return null;
            yield return null;
            if (!introDone)
            {
                pendingScenePreload = SceneManager.LoadSceneAsync(targetScene);
                if (pendingScenePreload != null)
                {
                    pendingScenePreload.allowSceneActivation = false;
                }
            }

            while (!introDone)
            {
                yield return null;
            }
        }

        EnsureLoadingLabel();
        if (pendingScenePreload != null)
        {
            pendingScenePreload.allowSceneActivation = true;
            yield return pendingScenePreload;
            pendingScenePreload = null;
        }
        else
        {
            yield return SceneManager.LoadSceneAsync(targetScene);
        }
    }
}
