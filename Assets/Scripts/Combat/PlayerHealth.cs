using System;
using UnityEngine;
public sealed class PlayerHealth : MonoBehaviour
{
    public const float Maximum = 100;
    public float HP { get; private set; } = Maximum;
    public bool IsDead => HP <= 0;
    public bool CinematicInvulnerable { get; set; }
    public event Action<float> OnHealthChanged;
    public event Action OnDied;
    public void TakeDamage(float damage)
    {
        if (CinematicInvulnerable || IsDead || damage <= 0) return;
        HP = Mathf.Max(0, HP - damage);
        OnHealthChanged?.Invoke(HP);
        if (IsDead) OnDied?.Invoke();
    }
}
