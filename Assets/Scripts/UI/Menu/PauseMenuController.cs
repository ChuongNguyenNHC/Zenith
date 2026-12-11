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
    bool paused;
    float priorScale;
    PlayerInput player;
    InputActionMap previousMap;
    CanvasGroup menuGroup;
    RectTransform sheet;
    bool escapeRequested;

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
        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(() => { menu.SetActive(false); settings.Open(); });
        mainButton.onClick.AddListener(() => { Resume(); SceneManager.LoadScene("MainMenu"); });
        settings.Closed = () => AnimateMenu(true);
        CenterSkewLabel(resumeButton);
        CenterSkewLabel(settingsButton);
        CenterSkewLabel(mainButton);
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
        if (BossCinematicDirector.BlocksPause || MasterNpcDialogueUI.IsOpen || MasterSkillLearnUI.IsOpen || IntroCutscenePlayer.IsPlaying)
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
        else if (settings.gameObject.activeSelf) settings.Close();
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
        if (paused) Time.timeScale = priorScale;
        if (Instance == this) Instance = null;
    }
}
