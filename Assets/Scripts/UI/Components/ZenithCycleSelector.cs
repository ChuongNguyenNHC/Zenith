using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ZenithCycleSelector : MonoBehaviour
{
    public Button previous, next;
    public TextMeshProUGUI value;

    private int currentIndex;
    private int itemCount;
    private Func<int, string> displayFunc;
    private Func<int> syncIndexFunc;

    private void OnEnable() => LocalizationService.OnLanguageChanged += RefreshDisplay;
    private void OnDisable() => LocalizationService.OnLanguageChanged -= RefreshDisplay;

    public void Bind(int index, int count, Func<int, string> display, Action<int> change, Func<int> syncIndex = null)
    {
        currentIndex = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1));
        itemCount = Mathf.Max(1, count);
        displayFunc = display;
        syncIndexFunc = syncIndex;

        void Step(int direction)
        {
            currentIndex = (currentIndex + direction + itemCount) % itemCount;
            change(currentIndex);
            GameSettingsService.Save();
            RefreshDisplay();
            UIAudioHooks.Play(UISound.Confirm);
        }

        RefreshDisplay();
        previous.onClick.RemoveAllListeners();
        next.onClick.RemoveAllListeners();
        previous.onClick.AddListener(() => Step(-1));
        next.onClick.AddListener(() => Step(1));
    }

    private void RefreshDisplay()
    {
        if (displayFunc == null || !value) return;
        if (syncIndexFunc != null)
        {
            currentIndex = Mathf.Clamp(syncIndexFunc(), 0, Mathf.Max(0, itemCount - 1));
        }
        value.text = displayFunc(currentIndex);
    }
}
