using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
    bool skewLayoutsInitialized;
    string openedDataSnapshot;
    string openedRebindsSnapshot;
    RectTransform[] tabContentRows;
    Image[] tabIcons;
    TextMeshProUGUI[] tabLabels;

    void Awake()
    {
        EnsureCenteredSkewLayouts();
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => { UIAudioHooks.Play(UISound.TabSwitch); ShowTab(index); });
        }
        back.onClick.AddListener(CancelAndClose);
        confirm.onClick.AddListener(ConfirmAndClose);
        reset.onClick.AddListener(() => { KeybindRebindService.Reset(); ShowTab(1); });
    }

    void OnEnable()
    {
        EnsureCenteredSkewLayouts();
        LocalizationService.OnLanguageChanged += RebuildTabLayouts;
        RebuildTabLayouts();
    }

    public void Open()
    {
        openedDataSnapshot = GameSettingsService.Data != null ? JsonUtility.ToJson(GameSettingsService.Data) : null;
        openedRebindsSnapshot = KeybindRebindService.Actions != null ? KeybindRebindService.Actions.SaveBindingOverridesAsJson() : null;
        gameObject.SetActive(true);
        closing = false;
        StopAllCoroutines();
        ShowTab(0);
        RebuildTabLayouts();
        StartCoroutine(Motion(true));
    }

    public void Close() => CloseInternal(save: true, sound: UISound.PauseOpen);

    public void ConfirmAndClose() => CloseInternal(save: true, sound: UISound.Confirm);

    public void CancelAndClose()
    {
        if (closing) return;
        KeybindRebindService.Cancel();
        if (GameSettingsService.Data != null && !string.IsNullOrEmpty(openedDataSnapshot))
        {
            JsonUtility.FromJsonOverwrite(openedDataSnapshot, GameSettingsService.Data);
            GameSettingsService.Data.inputRebindsJson = openedRebindsSnapshot ?? GameSettingsService.Data.inputRebindsJson;
            GameSettingsService.Data.Validate();
            if (KeybindRebindService.Actions != null && openedRebindsSnapshot != null)
            {
                KeybindRebindService.Actions.LoadBindingOverridesFromJson(openedRebindsSnapshot);
            }
            GameSettingsService.Apply();
        }
        CloseInternal(save: false, sound: UISound.PauseOpen);
    }

    void CloseInternal(bool save, UISound sound)
    {
        if (closing) return;
        closing = true;
        KeybindRebindService.Cancel();
        if (save) GameSettingsService.Save();
        UIAudioHooks.Play(sound);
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
    void OnDisable()
    {
        LocalizationService.OnLanguageChanged -= RebuildTabLayouts;
        KeybindRebindService.Cancel();
    }

    void EnsureCenteredSkewLayouts()
    {
        if (skewLayoutsInitialized) return;
        skewLayoutsInitialized = true;

        if (tabs != null)
        {
            tabContentRows = new RectTransform[tabs.Length];
            tabIcons = new Image[tabs.Length];
            tabLabels = new TextMeshProUGUI[tabs.Length];

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                Transform tabTr = tabs[i].transform;

                Transform existingRow = tabTr.Find("ContentRow");
                RectTransform rowRect;
                if (existingRow != null)
                {
                    rowRect = (RectTransform)existingRow;
                }
                else
                {
                    var rowGo = new GameObject("ContentRow", typeof(RectTransform));
                    rowGo.transform.SetParent(tabTr, false);
                    rowRect = (RectTransform)rowGo.transform;
                }

                rowRect.anchorMin = Vector2.zero;
                rowRect.anchorMax = Vector2.one;
                rowRect.offsetMin = new Vector2(28f, 4f);
                rowRect.offsetMax = new Vector2(-16f, -4f);

                if (!rowRect.TryGetComponent(out HorizontalLayoutGroup hlg))
                {
                    hlg = rowRect.gameObject.AddComponent<HorizontalLayoutGroup>();
                }
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 8f;
                hlg.childControlWidth = true;
                hlg.childForceExpandWidth = false;
                hlg.childControlHeight = true;
                hlg.childForceExpandHeight = false;

                Transform iconTr = tabTr.Find("Icon") ?? rowRect.Find("Icon");
                if (iconTr != null)
                {
                    if (iconTr.parent != rowRect) iconTr.SetParent(rowRect, false);
                    iconTr.SetSiblingIndex(0);
                    var iconRect = (RectTransform)iconTr;
                    iconRect.anchoredPosition = Vector2.zero;
                    iconRect.sizeDelta = new Vector2(20f, 20f);
                    if (!iconTr.TryGetComponent(out LayoutElement iconLe))
                        iconLe = iconTr.gameObject.AddComponent<LayoutElement>();
                    iconLe.preferredWidth = 20f;
                    iconLe.preferredHeight = 20f;
                    iconLe.minWidth = 20f;
                    iconLe.minHeight = 20f;
                    iconLe.flexibleWidth = 0f;
                    if (iconTr.TryGetComponent(out Image iconImg))
                    {
                        iconImg.preserveAspect = true;
                        iconImg.raycastTarget = false;
                        tabIcons[i] = iconImg;
                    }
                }

                var tmp = tabTr.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null)
                {
                    if (tmp.transform.parent != rowRect) tmp.transform.SetParent(rowRect, false);
                    tmp.transform.SetAsLastSibling();
                    tmp.rectTransform.anchoredPosition = Vector2.zero;
                    tmp.alignment = TextAlignmentOptions.MidlineLeft;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 13f;
                    tmp.fontSizeMax = 17.5f;
                    if (!tmp.TryGetComponent(out LayoutElement labelLe))
                        labelLe = tmp.gameObject.AddComponent<LayoutElement>();
                    labelLe.flexibleWidth = 0f;
                    labelLe.preferredHeight = 36f;
                    tabLabels[i] = tmp;
                }

                if (underlines != null && i < underlines.Length && underlines[i] != null)
                {
                    Vector2 uPos = underlines[i].rectTransform.anchoredPosition;
                    underlines[i].rectTransform.anchoredPosition = new Vector2(5f, uPos.y);
                }

                tabContentRows[i] = rowRect;
            }
        }

        CenterSlantedButtonLabel(back);
        CenterSlantedButtonLabel(reset);
        CenterSlantedButtonLabel(confirm);
        RebuildTabLayouts();
    }

    static void CenterSlantedButtonLabel(Button btn)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp == null) return;
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.one;
        tmp.rectTransform.offsetMin = new Vector2(26f, 4f);
        tmp.rectTransform.offsetMax = new Vector2(-16f, -4f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
        tmp.fontSizeMax = 20f;
    }

    void RebuildTabLayouts()
    {
        if (tabContentRows == null) return;
        for (int i = 0; i < tabContentRows.Length; i++)
        {
            if (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null &&
                tabLabels[i].TryGetComponent(out LocalizedTMPText loc))
            {
                loc.Refresh();
            }
            if (tabContentRows[i] != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(tabContentRows[i]);
            }
        }
    }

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
            var tabLabel = (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null)
                ? tabLabels[i]
                : tabs[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (tabLabel)
            {
                tabLabel.color = active
                    ? new Color32(255, 247, 234, 255)
                    : new Color32(142, 136, 126, 255);
            }
            Image tabIcon = (tabIcons != null && i < tabIcons.Length) ? tabIcons[i] : null;
            if (!tabIcon)
            {
                var iconTransform = tabs[i].transform.Find("ContentRow/Icon") ?? tabs[i].transform.Find("Icon");
                if (iconTransform) iconTransform.TryGetComponent(out tabIcon);
            }
            if (tabIcon)
            {
                tabIcon.color = active
                    ? ZenithInkTheme.Vermilion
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
                    i => LocalizationService.Get(names[i]), i =>
                    {
                        d.fullscreenMode = modes[i];
                        if (d.fullscreenMode == FullScreenMode.Windowed && Display.main != null)
                        {
                            int sysW = Display.main.systemWidth;
                            int sysH = Display.main.systemHeight;
                            if (sysW >= 1280 && sysH >= 720 && (d.resolutionWidth >= sysW || d.resolutionHeight >= sysH))
                            {
                                d.resolutionWidth = 1280;
                                d.resolutionHeight = 720;
                            }
                        }
                    });
                var current = new Vector2Int(d.resolutionWidth,d.resolutionHeight);
                var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width,r.height)).Append(current).Distinct().OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
                Row(selectorPrefab,"resolution").Bind(Array.IndexOf(sizes,current),sizes.Length,
                    i => sizes[i].x + " × " + sizes[i].y, i => { d.resolutionWidth = sizes[i].x; d.resolutionHeight = sizes[i].y; });
                var levels = QualitySettings.names;
                Row(selectorPrefab,"quality").Bind(d.qualityLevel,levels.Length,i => levels[i],i => d.qualityLevel = i);
                Row(togglePrefab,"vsync").Bind(d.vSyncEnabled,v => d.vSyncEnabled = v);
                Row(sliderPrefab,"hudScale").Bind(d.hudScale,0.7f,1.35f,true,v => d.hudScale = v);
                break;
        }
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1;
    }
}
