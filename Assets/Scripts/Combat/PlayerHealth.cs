using System;
using UnityEngine;
public sealed class PlayerHealth : MonoBehaviour
{
    public const float Maximum = 100;
    public float MaxHP { get; private set; } = Maximum;
    public float HP { get; private set; } = Maximum;
    public bool IsDead => HP <= 0;
    public bool CinematicInvulnerable { get; set; }
    public event Action<float> OnHealthChanged;
    public event Action OnDied;
    public void SetBonusMaxHP(float bonusMaxHP)
    {
        float targetMax = Maximum + Mathf.Max(0f, bonusMaxHP);
        if (Mathf.Approximately(targetMax, MaxHP)) return;
        float delta = targetMax - MaxHP;
        MaxHP = targetMax;
        if (delta > 0f && !IsDead)
        {
            HP = Mathf.Min(MaxHP, HP + delta);
        }
        else if (HP > MaxHP)
        {
            HP = MaxHP;
        }
        OnHealthChanged?.Invoke(HP);
    }
    public void TakeDamage(float damage)
    {
        if (CinematicInvulnerable || IsDead || damage <= 0) return;
        HP = Mathf.Max(0, HP - damage);
        OnHealthChanged?.Invoke(HP);
        if (IsDead) OnDied?.Invoke();
    }

    /// <summary>
    /// Non-lethal environmental heat burn (Sunburn): drains HP down to minFloorHp (default 1 HP)
    /// without ever triggering sudden environmental death.
    /// </summary>
    public void ApplyHeatBurnDamage(float damage, float minFloorHp = 1f)
    {
        if (CinematicInvulnerable || IsDead || damage <= 0f) return;
        float floor = Mathf.Clamp(minFloorHp, 0f, MaxHP);
        if (HP <= floor) return;
        float next = Mathf.Max(floor, HP - damage);
        if (!Mathf.Approximately(next, HP))
        {
            HP = next;
            OnHealthChanged?.Invoke(HP);
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0) return;
        HP = Mathf.Min(MaxHP, HP + amount);
        OnHealthChanged?.Invoke(HP);
    }

    public void RestoreFull() => ReviveFull();

    public void ReviveFull()
    {
        HP = MaxHP;
        OnHealthChanged?.Invoke(HP);
    }
}
