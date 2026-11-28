using System;
using UnityEngine;
using UnityEngine.UI;

public class ZenithToggleControl : MonoBehaviour
{
    public Button button;
    public Image icon;
    public Sprite off, on;
    public void Bind(bool current, Action<bool> change)
    {
        icon.sprite = current ? on : off;
        button.onClick.AddListener(() => {
            current = !current;
            icon.sprite = current ? on : off;
            change(current);
            GameSettingsService.Save();
            UIAudioHooks.Play(UISound.Confirm);
        });
    }
}
