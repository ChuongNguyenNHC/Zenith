using UnityEngine;
using UnityEngine.Events;
public sealed class BossAudioHooks : MonoBehaviour
{
    public UnityEvent OnRoar = new(), OnSwing = new(), OnSlamImpact = new(), OnAoECharge = new(),
        OnAoEExplode = new(), OnPhase2 = new(), OnStructureBreak = new(), OnDefeat = new();
}
