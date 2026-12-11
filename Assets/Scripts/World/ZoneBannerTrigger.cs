using UnityEngine;

/// <summary>
/// Non-blocking trigger volume that announces a Zone name through ZoneTitleBannerUI the first
/// time the Player enters it during a run.
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public sealed class ZoneBannerTrigger : MonoBehaviour
{
    [SerializeField] private string titleLocKey;
    [SerializeField] private string subtitleLocKey;
    [SerializeField] private float triggerRadius = 22f;

    private bool hasTriggered;

    public void Configure(string titleKey, string subtitleKey, float radius)
    {
        titleLocKey = titleKey;
        subtitleLocKey = subtitleKey;
        triggerRadius = Mathf.Max(4f, radius);
        var sc = GetComponent<SphereCollider>();
        if (sc != null)
        {
            sc.isTrigger = true;
            sc.radius = triggerRadius;
        }
    }

    private void Awake()
    {
        var sc = GetComponent<SphereCollider>();
        if (sc != null)
        {
            sc.isTrigger = true;
            if (triggerRadius > 0.1f) sc.radius = triggerRadius;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered || other == null) return;
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerController>() == null) return;
        hasTriggered = true;
        ZoneTitleBannerUI.ShowToast(LocalizationService.Get(titleLocKey), LocalizationService.Get(subtitleLocKey));
    }
}
