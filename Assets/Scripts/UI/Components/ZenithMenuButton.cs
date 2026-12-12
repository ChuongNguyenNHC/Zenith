using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

public class ZenithMenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public Button button;
    public TextMeshProUGUI label;
    public Image brush, seal;
    Material ink;
    bool hovered, selected;
    float amount, stamp, punch;
    Vector2 origin;
    void Awake()
    {
        origin = label.rectTransform.anchoredPosition;
        ink = new Material(brush.material);
        brush.material = ink;
        button.onClick.AddListener(Click);
        Draw();
    }
    void OnDestroy() { if (ink) Destroy(ink); }
    void Click() { punch = 1; UIAudioHooks.Play(UISound.Click); }
    public void OnPointerEnter(PointerEventData e)
    {
        hovered = true;
        if (EventSystem.current && EventSystem.current.currentSelectedGameObject != gameObject)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
        UIAudioHooks.Play(UISound.Hover);
    }
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) { selected = false; hovered = false; }
    void Update()
    {
        float target = hovered || selected ? 1 : 0;
        amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime / .18f);
        stamp = Mathf.MoveTowards(stamp, target, Time.unscaledDeltaTime / .14f);
        punch = Mathf.MoveTowards(punch, 0, Time.unscaledDeltaTime / .1f);
        Draw();
    }
    void Draw()
    {
        float eased = 1 - Mathf.Pow(1 - amount, 3);
        ink.SetFloat("_WipeProgress", eased);
        label.rectTransform.anchoredPosition = origin + Vector2.right * (12 * eased);
        seal.canvasRenderer.SetAlpha(stamp);
        seal.transform.localScale = Vector3.one * Mathf.Lerp(1.32f, 1, stamp);
        transform.localScale = Vector3.one * (1 - .04f * Mathf.Sin(punch * Mathf.PI));
        label.color = Color.Lerp(new Color32(184, 176, 165, 255), punch > 0 ? (Color32)ZenithInkTheme.Vermilion : (Color32)ZenithInkTheme.CinderWhite, eased);
    }
}
