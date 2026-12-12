using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tactical camp coordinator managing a squad of DesertEnemyControllers:
/// - Anti-gank Attack Token pool (max 1 simultaneous attacker in 2-enemy camps, max 2 in 3+ camps,
///   with >= 0.75s swing-start stagger so every strike is cleanly parryable)
/// - Unified squad aggro alert
/// - Camp-clear progression: automatically unseals linked LootChests & StageTransitionPortals when all enemies fall
/// </summary>
public sealed class EncounterZoneController : MonoBehaviour
{
    [Header("Camp Identity & Token Budget")]
    [SerializeField] private string campId = "camp_default";
    [SerializeField] private int maxSimultaneousAttackers = 1;
    [SerializeField] private float minAttackStaggerSeconds = 0.75f;

    [Header("Squad & Linked Rewards")]
    [SerializeField] private List<DesertEnemyController> enemies = new List<DesertEnemyController>();
    [SerializeField] private List<LootChest> unlockOnClearChests = new List<LootChest>();
    [SerializeField] private List<StageTransitionPortal> unlockOnClearPortals = new List<StageTransitionPortal>();

    public event Action<EncounterZoneController> OnCampCleared;

    public string CampId => campId;
    public int MaxSimultaneousAttackers => Mathf.Max(1, maxSimultaneousAttackers);
    public float MinAttackStaggerSeconds => minAttackStaggerSeconds;
    public int TotalEnemyCount => enemies.Count;
    public int AliveEnemyCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && !enemies[i].IsDead) count++;
            }
            return count;
        }
    }
    public int ActiveTokenCount => activeTokenHolders.Count;
    public bool IsCleared { get; private set; }

    private readonly HashSet<DesertEnemyController> activeTokenHolders = new HashSet<DesertEnemyController>();
    private float lastTokenGrantTime = -999f;

    public void Configure(string id, int maxAttackers, float staggerSec = 0.75f)
    {
        campId = id;
        maxSimultaneousAttackers = Mathf.Max(1, maxAttackers);
        minAttackStaggerSeconds = Mathf.Max(0f, staggerSec);
    }

    public void RegisterEnemy(DesertEnemyController enemy)
    {
        if (enemy == null) return;
        if (!enemies.Contains(enemy))
        {
            enemies.Add(enemy);
        }
    }

    public void LinkChestToUnlock(LootChest chest)
    {
        if (chest != null && !unlockOnClearChests.Contains(chest))
        {
            unlockOnClearChests.Add(chest);
        }
    }

    public void LinkPortalToUnlock(StageTransitionPortal portal)
    {
        if (portal != null && !unlockOnClearPortals.Contains(portal))
        {
            unlockOnClearPortals.Add(portal);
        }
    }

    private void Awake()
    {
        // Auto-collect any child DesertEnemyControllers if not explicitly populated
        var children = GetComponentsInChildren<DesertEnemyController>(true);
        for (int i = 0; i < children.Length; i++)
        {
            RegisterEnemy(children[i]);
            children[i].SetEncounterZone(this);
        }

        if (maxSimultaneousAttackers <= 0)
        {
            maxSimultaneousAttackers = enemies.Count <= 2 ? 1 : 2;
        }
    }

    public bool TryAcquireAttackToken(DesertEnemyController requester)
    {
        if (requester == null || requester.IsDead) return false;
        PruneDeadTokenHolders();

        if (activeTokenHolders.Contains(requester)) return true;
        if (activeTokenHolders.Count >= MaxSimultaneousAttackers) return false;
        if (activeTokenHolders.Count > 0 && (Time.time - lastTokenGrantTime) < minAttackStaggerSeconds) return false;

        activeTokenHolders.Add(requester);
        lastTokenGrantTime = Time.time;
        return true;
    }

    public void ReleaseAttackToken(DesertEnemyController holder)
    {
        if (holder != null) activeTokenHolders.Remove(holder);
    }

    public void NotifySquadAlert(PlayerController player)
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e != null && !e.IsDead && !e.IsAggroed)
            {
                e.AlertFromZone(player);
            }
        }
    }

    public void NotifyEnemyDied(DesertEnemyController fallen)
    {
        ReleaseAttackToken(fallen);
        if (fallen != null) fallen.SetLastManStandingVisual(false);
        if (IsCleared) return;

        int alive = AliveEnemyCount;
        if (alive == 0 && TotalEnemyCount > 0)
        {
            IsCleared = true;
            HandleCampCleared();
        }
        else if (alive == 1 && TotalEnemyCount >= 2)
        {
            // SIFU "Last Man Standing" aura on the final standing defender in a multi-enemy camp!
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && !enemies[i].IsDead)
                {
                    enemies[i].SetLastManStandingVisual(true);
                    break;
                }
            }
        }
    }

    private void HandleCampCleared()
    {
        bool unsealedAnything = false;

        for (int i = 0; i < unlockOnClearChests.Count; i++)
        {
            var chest = unlockOnClearChests[i];
            if (chest != null && chest.IsLocked)
            {
                chest.Unlock();
                unsealedAnything = true;
            }
        }

        for (int i = 0; i < unlockOnClearPortals.Count; i++)
        {
            var portal = unlockOnClearPortals[i];
            if (portal != null && portal.IsLocked)
            {
                portal.Unlock();
                unsealedAnything = true;
            }
        }

        if (unsealedAnything)
        {
            UIAudioHooks.Play(UISound.RebindComplete);
            ZoneTitleBannerUI.ShowToast(LocalizationService.Get("campClearedBanner"), string.Empty);
        }

        OnCampCleared?.Invoke(this);
    }

    private void PruneDeadTokenHolders()
    {
        if (activeTokenHolders.Count == 0) return;
        activeTokenHolders.RemoveWhere(e => e == null || e.IsDead || !e.isActiveAndEnabled);
    }
}
