using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class SettingsPanelController : MonoBehaviour
{
    public RectTransform content, sheet;
    public ScrollRect scroll;
    public Button back, reset, confirm;
    public Button[] tabs;
    public Image[] underlines;
    public ZenithSliderControl sliderPrefab;
    public ZenithToggleControl togglePrefab;
    public ZenithCycleSelector selectorPrefab;
    public ZenithKeybindRow keyPrefab;
    public Action Closed;
    int tab;
    bool closing;
    void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => { UIAudioHooks.Play(UISound.TabSwitch); ShowTab(index); });
        }
        back.onClick.AddListener(Close);
        confirm.onClick.AddListener(() => { UIAudioHooks.Play(UISound.Confirm); Close(); });
        reset.onClick.AddListener(() => { KeybindRebindService.Reset(); ShowTab(1); });
    }
    public void Open()
    {
        gameObject.SetActive(true);
        closing = false;
        StopAllCoroutines();
        ShowTab(0);
        StartCoroutine(Motion(true));
    }
    public void Close()
    {
        if (closing) return;
        closing = true;
        KeybindRebindService.Cancel();
        GameSettingsService.Save();
        UIAudioHooks.Play(UISound.Back);
        StopAllCoroutines();
        StartCoroutine(Motion(false));
    }
    IEnumerator Motion(bool open)
    {
        var group = GetComponent<CanvasGroup>();
        group.interactable = false;
        float initial = open ? 0 : group.alpha;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .22f)
        {
            float progress = Mathf.Lerp(initial, open ? 1 : 0, 1 - Mathf.Pow(1-t,4));
            group.alpha = progress;
            sheet.anchoredPosition = Vector2.left * (24 * (1-progress));
            yield return null;
        }
        group.alpha = open ? 1 : 0;
        sheet.anchoredPosition = Vector2.zero;
        group.interactable = open;
        if (!open) { gameObject.SetActive(false); Closed?.Invoke(); }
    }
    void OnDisable() => KeybindRebindService.Cancel();

    T Row<T>(T prefab, string key) where T : Component
    {
        var row = Instantiate(prefab, content);
        var label = row.GetComponentInChildren<LocalizedTMPText>(true);
        if (label) { label.key = key; label.Refresh(); }
        return row;
    }

    public void ShowTab(int index)
    {
        KeybindRebindService.Cancel();
        tab = index;
        foreach (Transform child in content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == tab;
            underlines[i].enabled = active;
            if (tabs[i].targetGraphic)
            {
                tabs[i].targetGraphic.color = active
                    ? Color.white
                    : new Color(0.68f, 0.66f, 0.64f, 0.62f);
            }
            var tabLabel = tabs[i].GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tabLabel)
            {
                tabLabel.color = active
                    ? new Color32(255, 247, 234, 255)
                    : new Color32(142, 136, 126, 255);
            }
            var iconTransform = tabs[i].transform.Find("Icon");
            if (iconTransform && iconTransform.TryGetComponent(out Image tabIcon))
            {
                tabIcon.color = active
                    ? new Color32(229, 169, 60, 255)
                    : new Color32(142, 136, 126, 210);
            }
        }
        reset.gameObject.SetActive(tab == 1);
        var d = GameSettingsService.Data;
        switch (tab)
        {
            case 0:
                Row(selectorPrefab,"language").Bind(d.languageCode == "vi" ? 0 : 1, 2,
                    i => i == 0 ? "Tiếng Việt" : "English",
                    i => d.languageCode = i == 0 ? "vi" : "en",
                    () => GameSettingsService.Data.languageCode == "vi" ? 0 : 1);
                Row(sliderPrefab,"sensX").Bind(d.mouseSensitivityX,.2f,4,false,v => d.mouseSensitivityX = v);
                Row(sliderPrefab,"sensY").Bind(d.mouseSensitivityY,.2f,4,false,v => d.mouseSensitivityY = v);
                Row(togglePrefab,"invert").Bind(d.invertY,v => d.invertY = v);
                Row(togglePrefab,"shake").Bind(d.cameraShakeEnabled,v => d.cameraShakeEnabled = v);
                break;
            case 1:
                foreach (var binding in KeybindRebindService.Bindings())
                    Row(keyPrefab,"").Bind(binding.action,binding.index);
                break;
            case 2:
                Row(sliderPrefab,"master").Bind(d.masterVolume,0,1,true,v => d.masterVolume = v);
                Row(sliderPrefab,"bgm").Bind(d.bgmVolume,0,1,true,v => d.bgmVolume = v);
                Row(sliderPrefab,"sfx").Bind(d.sfxVolume,0,1,true,v => d.sfxVolume = v);
                break;
            case 3:
                var modes = new[] { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen };
                string[] names = { "window", "borderless", "full" };
                Row(selectorPrefab,"mode").Bind(Mathf.Max(0,Array.IndexOf(modes,d.fullscreenMode)),3,
                    i => LocalizationService.Get(names[i]), i => d.fullscreenMode = modes[i]);
                var current = new Vector2Int(d.resolutionWidth,d.resolutionHeight);
                var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width,r.height)).Append(current).Distinct().OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
                Row(selectorPrefab,"resolution").Bind(Array.IndexOf(sizes,current),sizes.Length,
                    i => sizes[i].x + " × " + sizes[i].y, i => { d.resolutionWidth = sizes[i].x; d.resolutionHeight = sizes[i].y; });
                var levels = QualitySettings.names;
                Row(selectorPrefab,"quality").Bind(d.qualityLevel,levels.Length,i => levels[i],i => d.qualityLevel = i);
                Row(togglePrefab,"vsync").Bind(d.vSyncEnabled,v => d.vSyncEnabled = v);
                break;
        }
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1;
    }
}
