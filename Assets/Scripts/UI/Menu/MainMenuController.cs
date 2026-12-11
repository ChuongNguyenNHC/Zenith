using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    public Button play, options, quit;
    public GameObject navigation;
    public CanvasGroup fade;
    public SettingsPanelController settings;
    public MainMenuBackdropFX backdrop;
#if UNITY_EDITOR
    public static System.Func<AsyncOperation> PlaytestSceneLoader;
#endif
    void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        play.onClick.AddListener(() => StartCoroutine(EnterGame()));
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
    }
    void Start() => play.Select();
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
    IEnumerator EnterGame()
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
            yield return PlaytestSceneLoader();
            yield break;
        }
#endif
        if (IntroCutscenePlayer.ShouldAutoPlayFromMainMenu())
            yield return IntroCutscenePlayer.PlayBlocking(this);

        yield return SceneManager.LoadSceneAsync("ZenithUnity");
    }
}
