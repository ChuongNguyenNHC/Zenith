using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Drives subtle 2.5D living-artwork parallax, breathing scale, and Settings focus dimming
/// on the Main Menu Key Art backdrop using unscaled time.
/// </summary>
public class MainMenuBackdropFX : MonoBehaviour
{
    public RectTransform keyArt;
    public Image keyArtImage;
    public float parallaxX = 18f;
    public float parallaxY = 10f;
    public float baseScale = 1.055f;
    public float breathAmplitude = 0.008f;
    public float breathSpeed = 0.65f;

    private bool settingsOpen;
    private float settingsBlend;
    private Vector2 smoothedOffset;

    public void SetSettingsOpen(bool open) => settingsOpen = open;

    private void LateUpdate()
    {
        if (!keyArt) return;

        float dt = Time.unscaledDeltaTime;
        float smooth = 1f - Mathf.Exp(-4.5f * dt);
        settingsBlend = Mathf.MoveTowards(settingsBlend, settingsOpen ? 1f : 0f, dt / 0.28f);
        float easedFocus = 1f - Mathf.Pow(1f - settingsBlend, 3f);

        Vector2 targetOffset = Vector2.zero;
        if (Mouse.current != null && !settingsOpen)
        {
            Vector2 pointer = Mouse.current.position.ReadValue();
            float nx = Mathf.Clamp(pointer.x / Mathf.Max(1f, Screen.width) - 0.5f, -0.5f, 0.5f);
            float ny = Mathf.Clamp(pointer.y / Mathf.Max(1f, Screen.height) - 0.5f, -0.5f, 0.5f);
            targetOffset = new Vector2(-nx * parallaxX * 2f, -ny * parallaxY * 2f);
        }

        // Gentle shift right when Settings modal opens to frame the modal cleanly
        targetOffset.x += easedFocus * 26f;
        smoothedOffset = Vector2.Lerp(smoothedOffset, targetOffset, smooth);
        keyArt.anchoredPosition = smoothedOffset;

        float breath = Mathf.Sin(Time.unscaledTime * breathSpeed) * breathAmplitude;
        float scale = baseScale + breath + easedFocus * 0.03f;
        keyArt.localScale = Vector3.one * scale;

        if (keyArtImage)
        {
            Color lit = Color.white;
            Color dimmed = new Color(0.50f, 0.47f, 0.48f, 1f);
            keyArtImage.color = Color.Lerp(lit, dimmed, easedFocus);
        }
    }
}
