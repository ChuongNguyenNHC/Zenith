using UnityEngine;

public enum UISound { Hover, Click, Confirm, Back, TabSwitch, SliderTick, RebindStart, RebindComplete }

[CreateAssetMenu(menuName = "Zenith/UI Audio Bank")]
public class UIAudioBank : ScriptableObject
{
    public AudioClip hover, click, confirm, back, tabSwitch, sliderTick, rebindStart, rebindComplete;
    public AudioClip Clip(UISound sound) => sound switch
    {
        UISound.Hover => hover, UISound.Click => click, UISound.Confirm => confirm,
        UISound.Back => back, UISound.TabSwitch => tabSwitch, UISound.SliderTick => sliderTick,
        UISound.RebindStart => rebindStart, _ => rebindComplete
    };
}
