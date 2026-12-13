using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

[DefaultExecutionOrder(-80)]
public class PauseMenuController : MonoBehaviour
{
    public static PauseMenuController Instance { get; private set; }
    public static bool IsPaused => Instance && Instance.paused;
    public GameObject menu;
    public SettingsPanelController settings;
    public Button resumeButton, settingsButton, mainButton;
    public Button saveButton { get; private set; }
    bool paused;
    float priorScale;
    PlayerInput player;
    InputActionMap previousMap;
    CanvasGroup menuGroup;
    RectTransform sheet;
    bool escapeRequested;
    TMPro.TextMeshProUGUI saveLabel;
    float savedFeedbackUntil;
    bool leavingScene;

    void OnEnable() => InputSystem.onEvent += ReadEscape;
    void OnDisable()
    {
        InputSystem.onEvent -= ReadEscape;
        escapeRequested = false;
    }

    void ReadEscape(InputEventPtr input, InputDevice device)
    {
        if (device is not Keyboard keyboard || (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>())) return;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;
        // Capture the press before a release or device reset can arrive in the same frame.
        if (!keyboard.escapeKey.isPressed && keyboard.escapeKey.ReadValueFromEvent(input, out float value) && value >= .5f)
            escapeRequested = true;
    }

    void Awake()
    {
        Instance = this;
        if (!menu.TryGetComponent(out menuGroup)) menuGroup = menu.AddComponent<CanvasGroup>();
        sheet = (RectTransform)menu.transform.GetChild(0);
        resumeButton.onClick.AddListener(() => { if (!leavingScene) Resume(); });
        CreateSaveButton();
        settingsButton.onClick.AddListener(() => { if (leavingScene) return; menu.SetActive(false); settings.Open(); });
        mainButton.onClick.AddListener(() =>
        {
            if (leavingScene) return;
            leavingScene = true;
            if (mainButton != null) mainButton.interactable = false;
            if (resumeButton != null) resumeButton.interactable = false;
            if (settingsButton != null) settingsButton.interactable = false;
            if (saveButton != null) saveButton.interactable = false;
            Resume();
            SceneLoadingScreen.LoadScene("MainMenu");
        });
        settings.Closed = () => AnimateMenu(true);
        CenterSkewLabel(resumeButton);
        CenterSkewLabel(saveButton);
        CenterSkewLabel(settingsButton);
        CenterSkewLabel(mainButton);
        GameSettingsService.OnSettingsChanged += RefreshSaveLabel;
    }

    void CreateSaveButton()
    {
        if (resumeButton == null) return;

        var parent = resumeButton.transform.parent;
        var saveGo = Instantiate(resumeButton.gameObject, parent, false);
        saveGo.name = "save";
        saveGo.transform.SetSiblingIndex(resumeButton.transform.GetSiblingIndex() + 1);
        saveButton = saveGo.GetComponent<Button>();

        saveLabel = saveGo.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (saveLabel != null)
        {
            var loc = saveLabel.GetComponent<LocalizedTMPText>();
            if (loc != null)
            {
                loc.key = string.Empty;
                Destroy(loc);
            }
        }

        if (parent.GetComponent<LayoutGroup>() == null)
        {
            PlacePauseButton(resumeButton, 66f);
            PlacePauseButton(saveButton, -16f);
            PlacePauseButton(settingsButton, -98f);
            PlacePauseButton(mainButton, -180f);
        }
        else
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent as RectTransform);
        }

        if (saveButton != null)
        {
            saveButton.onClick.RemoveAllListeners();
            saveButton.onClick.AddListener(OnSaveClicked);
        }
        RefreshSaveLabel();
    }

    static void PlacePauseButton(Button btn, float y)
    {
        if (btn == null || !(btn.transform is RectTransform rt)) return;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        float w = rt.sizeDelta.x > 1f ? rt.sizeDelta.x : 350f;
        rt.sizeDelta = new Vector2(w, 66f);
    }

    void OnSaveClicked()
    {
        if (leavingScene) return;
        bool ok = ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true);
        UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
        if (ok)
        {
            savedFeedbackUntil = Time.unscaledTime + 1.8f;
            if (saveLabel != null)
            {
                saveLabel.text = LocalizationService.Get("pauseSaved");
            }
        }
    }

    void RefreshSaveLabel()
    {
        if (saveLabel == null) return;
        saveLabel.text = Time.unscaledTime < savedFeedbackUntil
            ? LocalizationService.Get("pauseSaved")
            : LocalizationService.Get("pauseSave");
    }

    static void CenterSkewLabel(Button btn)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (tmp == null) return;
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.one;
        tmp.rectTransform.offsetMin = new Vector2(28f, 4f);
        tmp.rectTransform.offsetMax = new Vector2(-18f, -4f);
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 15f;
        tmp.fontSizeMax = 22f;
    }
    void Start()
    {
        player = FindAnyObjectByType<PlayerInput>();
        if (player)
        {
            if (player.currentActionMap == null) player.SwitchCurrentActionMap("Player");
            KeybindRebindService.ApplyTo(player.actions);
        }
        SetCursor(false);
    }
    static void SetCursor(bool visible)
    {
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = visible;
    }
    void Update()
    {
        if (paused && savedFeedbackUntil > 0f && Time.unscaledTime >= savedFeedbackUntil)
        {
            savedFeedbackUntil = 0f;
            RefreshSaveLabel();
        }
        if (leavingScene || BossCinematicDirector.BlocksPause || MasterNpcDialogueUI.IsOpen || MasterSkillLearnUI.IsOpen || AccessoryUpgradeUI.IsOpen || WaystoneTeleportUI.IsOpen || IntroCutscenePlayer.IsPlaying)
        {
            escapeRequested = false;
            return;
        }
        if (!escapeRequested) return;
        escapeRequested = false;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;
        if (!paused && PlayerController.IsInventoryOpenAny)
        {
            PlayerController.CloseActiveInventory();
            return;
        }
        if (!paused) Pause();
        else if (settings.gameObject.activeSelf) settings.CancelAndClose();
        else Resume();
    }
    public void Pause()
    {
        if (paused || BossCinematicDirector.BlocksPause) return;
        if (PlayerController.IsInventoryOpenAny) PlayerController.CloseActiveInventory();
        priorScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
        paused = true;
        previousMap = player ? player.currentActionMap : null;
        previousMap?.Disable();
        Time.timeScale = 0;
        SetCursor(true);
        AnimateMenu(true);
        UIAudioHooks.Play(UISound.PauseOpen);
    }
    public void Resume()
    {
        if (!paused) return;
        settings.gameObject.SetActive(false);
        AnimateMenu(false);
        previousMap?.Enable();
        Time.timeScale = priorScale;
        paused = false;
        SetCursor(false);
        UIAudioHooks.Play(UISound.PauseClose);
    }
    void AnimateMenu(bool open)
    {
        StopAllCoroutines();
        if (open) menu.SetActive(true);
        menuGroup.interactable = open;
        menuGroup.blocksRaycasts = open;
        StartCoroutine(FadeMenu(open));
    }
    IEnumerator FadeMenu(bool open)
    {
        float from = open ? 0 : menuGroup.alpha;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .22f)
        {
            menuGroup.alpha = Mathf.Lerp(from, open ? 1 : 0, 1 - Mathf.Pow(1-t,4));
            sheet.anchoredPosition = Vector2.left * (24 * (1-menuGroup.alpha));
            yield return null;
        }
        menuGroup.alpha = open ? 1 : 0;
        sheet.anchoredPosition = Vector2.zero;
        if (!open) menu.SetActive(false);
    }
    void OnDestroy()
    {
        GameSettingsService.OnSettingsChanged -= RefreshSaveLabel;
        if (paused) Time.timeScale = priorScale;
        if (Instance == this) Instance = null;
    }
}
