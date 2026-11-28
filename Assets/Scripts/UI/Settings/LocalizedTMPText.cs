using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public class LocalizedTMPText : MonoBehaviour
{
    public string key;
    void OnEnable() { LocalizationService.OnLanguageChanged += Refresh; Refresh(); }
    void OnDisable() => LocalizationService.OnLanguageChanged -= Refresh;
    public void Refresh()
    {
        if (!string.IsNullOrEmpty(key)) GetComponent<TextMeshProUGUI>().text = LocalizationService.Get(key);
    }
}
