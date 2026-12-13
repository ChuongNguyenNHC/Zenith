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
    public float hudScale = 1f;
    public string inputRebindsJson = "";

    public void Validate()
    {
        languageCode = languageCode == "en" ? "en" : "vi";
        mouseSensitivityX = Mathf.Clamp(mouseSensitivityX, .2f, 4f);
        mouseSensitivityY = Mathf.Clamp(mouseSensitivityY, .2f, 4f);
        masterVolume = Mathf.Clamp01(masterVolume);
        bgmVolume = Mathf.Clamp01(bgmVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);
        hudScale = Mathf.Clamp(hudScale <= 0.01f ? 1f : hudScale, 0.7f, 1.35f);

        int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
#if UNITY_ANDROID || UNITY_IOS
        qualityLevel = qualityLevel < 0
            ? Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, maxQuality)
            : Mathf.Clamp(qualityLevel, 0, maxQuality);
#else
        qualityLevel = qualityLevel < 0
            ? maxQuality
            : Mathf.Clamp(qualityLevel, 0, maxQuality);
#endif

        if (resolutionWidth < 1 || resolutionHeight < 1)
        {
            int sysW = Display.main != null ? Display.main.systemWidth : 0;
            int sysH = Display.main != null ? Display.main.systemHeight : 0;
            int curW = Screen.currentResolution.width;
            int curH = Screen.currentResolution.height;

            if (sysW >= 1280 && sysH >= 720)
            {
                resolutionWidth = sysW;
                resolutionHeight = sysH;
            }
            else if (curW >= 1280 && curH >= 720)
            {
                resolutionWidth = curW;
                resolutionHeight = curH;
            }
            else
            {
                resolutionWidth = Mathf.Max(1280, Application.isEditor ? Screen.width : 1920);
                resolutionHeight = Mathf.Max(720, Application.isEditor ? Screen.height : 1080);
            }
        }
    }
}
