using UnityEngine;

/// <summary>Commits completed campaign transactions once per frame, including while paused.</summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(10000)]
public sealed class ZenithSaveLifecycle : MonoBehaviour
{
    private void LateUpdate()
    {
        ZenithSaveService.FlushPendingAutoSave();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ZenithSaveService.SaveBeforeApplicationSuspends();
    }

    private void OnApplicationQuit()
    {
        ZenithSaveService.SaveBeforeApplicationSuspends();
    }
}
