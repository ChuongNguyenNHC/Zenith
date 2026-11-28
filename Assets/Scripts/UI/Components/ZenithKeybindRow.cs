using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ZenithKeybindRow : MonoBehaviour
{
    public Button button;
    public TextMeshProUGUI label, value;
    private bool listening;
    private InputAction boundAction;
    private int boundIndex;

    private void OnEnable() => LocalizationService.OnLanguageChanged += RefreshLabels;
    private void OnDisable() => LocalizationService.OnLanguageChanged -= RefreshLabels;

    public void Bind(InputAction action, int index)
    {
        boundAction = action;
        boundIndex = index;
        RefreshLabels();

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            KeybindRebindService.Begin(action, index, _ =>
            {
                listening = false;
                if (!this) return;
                button.image.color = Color.white;
                RefreshLabels();
            });
            listening = true;
            value.text = LocalizationService.Get("listen");
        });
    }

    private void RefreshLabels()
    {
        if (boundAction == null) return;
        var binding = boundAction.bindings[boundIndex];
        if (label)
        {
            label.text = LocalizationService.Get(boundAction.name) +
                         (binding.isPartOfComposite ? " · " + LocalizationService.Get(binding.name) : "");
        }
        if (value)
        {
            value.text = listening ? LocalizationService.Get("listen") : boundAction.GetBindingDisplayString(boundIndex);
        }
    }

    private void Update()
    {
        if (listening)
        {
            button.image.color = Color.Lerp(
                new Color32(224, 58, 36, 255),
                new Color32(229, 169, 60, 255),
                0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
        }
    }
}
