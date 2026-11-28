using System;
using UnityEngine;

[Serializable]
public class GameSettingsData
{
    public string languageCode = "vi";
    public float mouseSensitivityX = 1.2f, mouseSensitivityY = 1f;
    public bool invertY, cameraShakeEnabled = true;
    public float masterVolume = 1f, bgmVolume = .8f, sfxVolume = 1f;
    public FullScreenMode fullscreenMode = FullScreenMode.FullScreenWindow;
    public int resolutionWidth = 0, resolutionHeight = 0;
    public int qualityLevel = -1;
    public bool vSyncEnabled = true;
    public string inputRebindsJson = "";

    public void Validate()
    {
        languageCode = languageCode == "en" ? "en" : "vi";
        mouseSensitivityX = Mathf.Clamp(mouseSensitivityX, .2f, 4f);
        mouseSensitivityY = Mathf.Clamp(mouseSensitivityY, .2f, 4f);
        masterVolume = Mathf.Clamp01(masterVolume);
        bgmVolume = Mathf.Clamp01(bgmVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);

        int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
        qualityLevel = qualityLevel < 0
            ? Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, maxQuality)
            : Mathf.Clamp(qualityLevel, 0, maxQuality);

        if (resolutionWidth < 1 || resolutionHeight < 1)
        {
            resolutionWidth = Mathf.Max(1, Screen.width);
            resolutionHeight = Mathf.Max(1, Screen.height);
        }
    }
}
