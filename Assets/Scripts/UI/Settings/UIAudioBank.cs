using UnityEngine;

public enum UISound { Hover, Click, Confirm, Back, TabSwitch, SliderTick, RebindStart, RebindComplete, PauseOpen, PauseClose, Error, Equip, Unequip }

[CreateAssetMenu(menuName = "Zenith/UI Audio Bank")]
public class UIAudioBank : ScriptableObject
{
    public AudioClip hover, click, confirm, back, tabSwitch, sliderTick, rebindStart, rebindComplete;
    public AudioClip pauseOpen, pauseClose, error, equip, unequip;
    public AudioClip itemPickup;
    public AudioClip Clip(UISound sound) => sound switch
    {
        UISound.Hover => hover, UISound.Click => click, UISound.Confirm => confirm,
        UISound.Back => back, UISound.TabSwitch => tabSwitch, UISound.SliderTick => sliderTick,
        UISound.RebindStart => rebindStart, UISound.RebindComplete => rebindComplete,
        UISound.PauseOpen => pauseOpen, UISound.PauseClose => pauseClose,
        UISound.Error => error, UISound.Equip => equip ? equip : confirm,
        UISound.Unequip => unequip ? unequip : back, _ => null
    };
}
