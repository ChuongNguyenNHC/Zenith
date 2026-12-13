using System;
using System.IO;
using UnityEngine;

public static class GameSettingsService
{
    public static event Action OnSettingsChanged;
    public static GameSettingsData Data { get; private set; }
    public static string SavePath
    {
        get
        {
#if UNITY_EDITOR
            if (EditorTestSavePath != null) return EditorTestSavePath;
#endif
            return Path.Combine(Application.persistentDataPath, "zenith_settings.json");
        }
    }
#if UNITY_EDITOR
    public static string EditorTestSavePath { get; set; }
#endif

    private const string WebGlPrefsKey = "zenith_settings_json_v1";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        Data = new GameSettingsData();
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (PlayerPrefs.HasKey(WebGlPrefsKey))
            {
                JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(WebGlPrefsKey), Data);
            }
#else
            if (File.Exists(SavePath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(SavePath), Data);
#endif
        }
        catch (Exception e) { Debug.LogWarning("Settings: " + e.Message); }
        Apply();
        KeybindRebindService.Restore();
    }

    public static void Save()
    {
        Apply();
#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            PlayerPrefs.SetString(WebGlPrefsKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }
        catch (Exception e) { Debug.LogWarning("Settings WebGL save: " + e.Message); }
#else
        string temp = SavePath + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonUtility.ToJson(Data, true));
            if (File.Exists(SavePath)) File.Replace(temp, SavePath, null);
            else File.Move(temp, SavePath);
        }
        catch (IOException e) { Debug.LogWarning("Settings: " + e.Message); }
#endif
    }

    public static void Apply()
    {
        Data.Validate();
        AudioListener.volume = Data.masterVolume;
        if (QualitySettings.GetQualityLevel() != Data.qualityLevel)
            QualitySettings.SetQualityLevel(Data.qualityLevel);
#if !UNITY_WEBGL && !UNITY_ANDROID && !UNITY_IOS
        QualitySettings.vSyncCount = Data.vSyncEnabled ? 1 : 0;
        if (!Application.isEditor)
        {
            int targetW = Data.resolutionWidth;
            int targetH = Data.resolutionHeight;
            if (Data.fullscreenMode == FullScreenMode.Windowed && Display.main != null)
            {
                int sysW = Display.main.systemWidth;
                int sysH = Display.main.systemHeight;
                if (sysW >= 1280 && sysH >= 720 && (targetW >= sysW || targetH >= sysH))
                {
                    targetW = Mathf.Min(targetW, Mathf.Max(1280, sysW - 160));
                    targetH = Mathf.Min(targetH, Mathf.Max(720, sysH - 120));
                }
            }
            if (Screen.fullScreenMode != Data.fullscreenMode ||
                Screen.width != targetW || Screen.height != targetH)
                Screen.SetResolution(targetW, targetH, Data.fullscreenMode);
        }
#endif
        LocalizationService.PublishLanguage(Data.languageCode);
        OnSettingsChanged?.Invoke();
    }
}
