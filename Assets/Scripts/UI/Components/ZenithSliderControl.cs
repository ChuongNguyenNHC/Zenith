using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ZenithSliderControl : MonoBehaviour
{
    public Slider slider;
    public TextMeshProUGUI value;
    bool dirty;
    float quietTime;
    void Update()
    {
        if (!dirty) return;
        quietTime += Time.unscaledDeltaTime;
        if (quietTime >= .3f) Flush();
    }
    void OnDisable() => Flush();
    void OnApplicationQuit() => Flush();
    void Flush()
    {
        if (!dirty) return;
        dirty = false;
        GameSettingsService.Save();
    }
    public void Bind(float current, float min, float max, bool percent, Action<float> change)
    {
        string Format(float v) => percent ? v.ToString("P0") : v.ToString("0.0");
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(current);
        value.text = Format(current);
        slider.onValueChanged.AddListener(v => {
            value.text = Format(v);
            change(v);
            dirty = true;
            quietTime = 0;
            UIAudioHooks.Play(UISound.SliderTick);
            GameSettingsService.Apply();
        });
    }
}
