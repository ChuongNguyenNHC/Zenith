using UnityEngine;
using UnityEngine.InputSystem;

public class ShowcaseHUD : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private bool showHUD = true;
    [SerializeField] private bool showShowcasePanels = false;
    [SerializeField] private Key togglePanelsKey = Key.F1;

    public bool ShowShowcasePanels => showShowcasePanels;

    private GUIStyle panelStyle;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle comboStyle;
    private GUIStyle bannerStyle;
    private GUIStyle reticleStyle;
    private GUIStyle miniBarStyle;
    private GUIStyle reticleHintStyle;
    private Texture2D bgTex;
    private Texture2D whiteTex;
    private SparringEnemy[] sparringEnemies;

    private void Awake()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerController>();
        }
        sparringEnemies = FindObjectsByType<SparringEnemy>();
    }

    private void Update()
    {
        if (PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen || PlayerController.IsInventoryOpenAny) return;
        if (Keyboard.current == null) return;

        if (Keyboard.current[togglePanelsKey].wasPressedThisFrame)
        {
            showShowcasePanels = !showShowcasePanels;
        }
    }

    private void OnDestroy()
    {
        if (bgTex != null) Destroy(bgTex);
        if (whiteTex != null) Destroy(whiteTex);
    }

    private void InitStyles()
    {
        if (panelStyle != null) return;

        bgTex = new Texture2D(1, 1);
        bgTex.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.09f, 0.78f));
        bgTex.Apply();

        whiteTex = new Texture2D(1, 1);
        whiteTex.SetPixel(0, 0, Color.white);
        whiteTex.Apply();

        panelStyle = new GUIStyle(GUI.skin.box)
        {
            normal = { background = bgTex },
            padding = new RectOffset(14, 14, 12, 12)
        };

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.98f, 0.78f, 0.25f) }
        };

        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            richText = true,
            normal = { textColor = new Color(0.92f, 0.94f, 0.96f) }
        };

        comboStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 19,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            richText = true,
            normal = { textColor = Color.white }
        };

        bannerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true,
            normal = { textColor = new Color(1.0f, 0.85f, 0.28f) }
        };

        reticleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            richText = true,
            normal = { textColor = Color.white }
        };

        miniBarStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter
        };

        reticleHintStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter
        };
    }

    private void OnGUI()
    {
        if (PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen || PlayerController.IsInventoryOpenAny) return;
        if (!showHUD) return;
        InitStyles();

        string invKey = player != null ? player.GetBindingDisplay("Inventory", "Tab") : "Tab";

        if (showShowcasePanels)
        {
            string sprintKey = player != null ? player.GetBindingDisplay("Sprint", "Shift") : "Shift";
            string sprintToggleKey = player != null ? player.GetBindingDisplay("SprintToggle", "Ctrl") : "Ctrl";
            string dodgeKey = player != null ? player.GetBindingDisplay("Dodge", "Shift") : "Shift";
            string parryKey = player != null ? player.GetBindingDisplay("ParryGuard", "RMB") : "RMB";
            string atkKey = player != null ? player.GetBindingDisplay("Attack", "LMB") : "LMB";
            string lockKey = player != null ? player.GetBindingDisplay("LockOn", "MMB") : "MMB";

            // Top-Left: Optional Full Controls Guide (toggled via F1)
            GUILayout.BeginArea(new Rect(18, 48, 440, 298), panelStyle);
            GUILayout.Label("ZENITH — HƯỚNG DẪN PHÍM", titleStyle);
            GUILayout.Space(4);
            GUILayout.Label(
                $"<b>WASD</b>                 Di chuyển / Lock-On Strafe\n" +
                $"<b>Giữ {sprintKey}/{sprintToggleKey}</b>      Chạy  (<b>Nhấn {sprintToggleKey}</b> Bật/tắt chạy)\n" +
                $"<b>{dodgeKey}</b> (Nhấn)          Lướt né (Step-Dodge)\n" +
                $"<b>{parryKey}</b>                Parry (Nhấn) / Đỡ đòn (Giữ)\n" +
                $"<b>Giữ {parryKey}+WASD</b>     Sifu Avoid (W nhảy · S hụp · A/D lách)\n" +
                $"<b>{atkKey}</b>                Đánh thường liên hoàn 5 đòn\n" +
                $"<b>{FormatKeyRange(player, "Skill", 8)}</b>        Kỹ năng võ học\n" +
                $"<b>{FormatKeyRange(player, "Item", 4)}</b>          Vật phẩm nhanh\n" +
                $"<b>{invKey}</b> Hành trang | <b>J</b> Nhiệm vụ | <b>{lockKey}</b> Khóa mục tiêu\n" +
                $"<b>{togglePanelsKey}</b> Ẩn hướng dẫn | <b>Esc</b> Tạm dừng",
                bodyStyle);
            GUILayout.EndArea();
        }

        if (player == null) return;

        if (showShowcasePanels)
        {
            // Top-Right: Live Combat State & Target Info
            float rightWidth = 335f;
            GUILayout.BeginArea(new Rect(Screen.width - rightWidth - 18, 18, rightWidth, 165), panelStyle);

            string stateText;
            if (player.IsStructureBroken)
            {
                stateText = "<color=#FF4D4D>GUARD BROKEN!</color>";
            }
            else if (player.IsAvoiding)
            {
                stateText = $"<color=#38BDF8>SIFU AVOID ({player.CurrentAvoidDirection.ToString().ToUpper()})</color>";
            }
            else if (player.IsDodging)
            {
                stateText = "<color=#56D4FF>STEP-DODGE</color>";
            }
            else if (player.IsParryWindowActive)
            {
                stateText = "<color=#FFD740>DEFLECT WINDOW</color>";
            }
            else if (player.IsGuarding)
            {
                stateText = "<color=#60A5FA>GUARD STANCE</color>";
            }
            else if (player.ComboStep > 0)
            {
                string kind = player.IsHeavyAttack ? "HEAVY" : "LIGHT";
                string color = player.IsHeavyAttack ? "#FF7043" : "#FFC840";
                stateText = $"<color={color}>{kind} {player.ComboStep}/{player.MaxComboSteps}</color> — {player.CurrentMoveName.ToUpper()}";
            }
            else if (player.IsSprinting)
            {
                stateText = "<color=#A3E635>RUNNING</color>";
            }
            else if (player.IsActivelyLockOnStrafing && player.CurrentPlanarSpeed > 0.25f)
            {
                stateText = "<color=#93C5FD>LOCK-ON FOOTWORK</color>";
            }
            else
            {
                stateText = "<color=#9AA5B1>IDLE</color>";
            }

            GUILayout.Label(stateText, comboStyle);
            GUILayout.Space(4);

            string lockStatus = player.IsLockedOn
                ? $"<color=#FFD740>LOCKED:</color> <color=#5CE67E>{player.LockedTarget.name}</color>"
                : $"Soft-Lock: {(player.TargetEnemy != null ? $"<color=#5CE67E>{player.TargetEnemy.name}</color>" : "<color=#88929E>None</color>")}";
            string counterTag = player.HasAvoidCounterWindow ? "<color=#38BDF8><b>AVOID COUNTER READY!</b></color>" : (player.HasBufferedAttack ? "<color=#FFC840>QUEUED</color>" : "-");
            GUILayout.Label($"{lockStatus}\nPunish / Buffer: {counterTag}\nAvoids: {player.AvoidsLanded}  |  Parries: {player.ParriesLanded}", bodyStyle);
            GUILayout.EndArea();
        }

        // Optional debug skill cooldown strip only when F1 is toggled on (ZenithGameplayHUD owns production HUD)
        if (showShowcasePanels)
        {
            DrawQuickSkillsAndItemsBar();
        }

        // World-Projected Lock-On Reticle & Unlocked Enemy Attack Telegraphs
        DrawLockOnReticle();
        DrawUnlockedAttackWarnings();

        // Screen-edge crimson damage pulse when hit
        DrawPlayerHitVignette();
    }

    private static string FormatKeyRange(PlayerController p, string prefix, int count)
    {
        if (p == null) return prefix == "Skill" ? "Q F G H Z X C V" : "1 2 3 4";
        var sb = new System.Text.StringBuilder();
        for (int i = 1; i <= count; i++)
        {
            if (i > 1) sb.Append(' ');
            sb.Append(p.GetBindingDisplay(prefix + i, i.ToString()));
        }
        return sb.ToString();
    }

    private void DrawStructureMeters()
    {
        float barWidth = 260f;
        float barHeight = 9f;
        float x = Screen.width * 0.5f - barWidth * 0.5f;

        // Clean slim Player HP bar (reflects live MaxHP bonus from accessories!)
        PlayerHealth ph = player.Health;
        if (ph != null)
        {
            float hpNorm = ph.MaxHP > 0.01f ? ph.HP / ph.MaxHP : 1f;
            float bonusHp = ph.MaxHP - PlayerHealth.Maximum;
            string hpLabel = bonusHp > 0.5f
                ? $"HP  {Mathf.RoundToInt(ph.HP)}/{Mathf.RoundToInt(ph.MaxHP)}  <color=#66CC94>(+{Mathf.RoundToInt(bonusHp)})</color>"
                : $"HP  {Mathf.RoundToInt(ph.HP)}/{Mathf.RoundToInt(ph.MaxHP)}";
            Color hpColor = Color.Lerp(new Color(0.88f, 0.20f, 0.14f), new Color(0.28f, 0.78f, 0.52f), Mathf.Clamp01(hpNorm));
            DrawBar(new Rect(x, Screen.height - 46f, barWidth, barHeight), hpNorm, hpColor, hpLabel);
        }

        if (showShowcasePanels || player.StructureNormalized > 0.005f || player.IsGuarding || player.IsStructureBroken)
        {
            Color playerBarColor = Color.Lerp(new Color(0.98f, 0.78f, 0.22f), new Color(0.95f, 0.22f, 0.22f), player.StructureNormalized);
            DrawBar(new Rect(x, Screen.height - 20f, barWidth, 7f), player.StructureNormalized, playerBarColor, "TƯ THẾ");
        }

        SparringEnemy activeEnemy = null;
        if (player.LockedTarget != null) activeEnemy = player.LockedTarget.GetComponent<SparringEnemy>();
        if (activeEnemy == null && player.TargetEnemy != null) activeEnemy = player.TargetEnemy.GetComponent<SparringEnemy>();

        if (activeEnemy != null && (player.IsLockedOn || activeEnemy.StructureNormalized > 0.005f))
        {
            Color enemyColor = Color.Lerp(new Color(0.95f, 0.55f, 0.2f), new Color(1.0f, 0.2f, 0.45f), activeEnemy.StructureNormalized);
            DrawBar(new Rect(x, 34f, barWidth, barHeight), activeEnemy.StructureNormalized, enemyColor, $"{activeEnemy.name.ToUpper()}");
        }
    }

    private void DrawQuickSkillsAndItemsBar()
    {
        if (!showShowcasePanels)
        {
            // Clean single-line compact quick-item + gold + equipped badge strip at bottom-center
            float w = 470f;
            float h = 28f;
            float cx = Screen.width * 0.5f - w * 0.5f;
            float cy = Screen.height - 96f;

            GUI.color = new Color(0.05f, 0.05f, 0.06f, 0.62f);
            GUI.DrawTexture(new Rect(cx, cy, w, h), whiteTex);
            GUI.color = Color.white;

            var compact = new System.Text.StringBuilder();
            string[] shortLabels = { "Thuốc", "Trà", "Hộ thân", "Tiêu" };
            for (int i = 0; i < player.ItemSlotCount; i++)
            {
                var it = player.GetItemSlot(i);
                string key = player.GetBindingDisplay(it.ActionName, (i + 1).ToString());
                string col = it.Count > 0 ? "#EAE3D8" : "#6B7280";
                string label = i < shortLabels.Length ? shortLabels[i] : it.DisplayName;
                compact.Append($"<color={col}><b>[{key}]</b> {label} ×{it.Count}</color>  ");
            }
            compact.Append($"·  <color=#E5A93C><b>{PlayerInventoryService.Gold:N0}G</b></color>");
            int eq = PlayerInventoryService.EquippedCount;
            if (eq > 0)
            {
                compact.Append($"  ·  <color=#66CC94><b>Đeo {eq}/{PlayerInventoryService.MaxEquippedAccessories}</b></color>");
            }
            GUI.Label(new Rect(cx + 10f, cy + 4f, w - 20f, 22f), compact.ToString(), reticleHintStyle);
            return;
        }

        float panelW = 630f;
        float panelH = 74f;
        float x = Screen.width * 0.5f - panelW * 0.5f;
        float y = Screen.height - 148f;

        GUILayout.BeginArea(new Rect(x, y, panelW, panelH), panelStyle);
        var sb = new System.Text.StringBuilder();
        sb.Append($"<color=#E5A93C><b>VÀNG: {PlayerInventoryService.Gold:N0}</b></color>  |  ");
        sb.Append($"<color=#EAE3D8>Đá: {PlayerInventoryService.StoneTier1}/{PlayerInventoryService.StoneTier2}/{PlayerInventoryService.StoneTier3}</color>  |  ");
        sb.Append($"<color=#66CC94>Phụ kiện đeo: {PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}</color>  |  ");
        sb.Append($"<color=#C2BBB0>Sở hữu: {PlayerInventoryService.OwnedAccessoryCount}/{PlayerInventoryService.Accessories.Count}</color>\n");
        sb.Append("<b>SKILLS:</b> ");
        for (int i = 0; i < player.SkillCount; i++)
        {
            var s = player.GetSkillSlot(i);
            string key = player.GetBindingDisplay(s.ActionName, $"S{i + 1}");
            bool hasSkill = !string.IsNullOrEmpty(s.SkillId) && !string.IsNullOrEmpty(s.AnimStateName);
            if (!hasSkill)
                sb.Append($"<color=#5A5E66>[{key}:—]</color> ");
            else if (s.CooldownRemaining > 0.05f)
                sb.Append($"<color=#78828E>[{key}:{s.CooldownRemaining:F1}s]</color> ");
            else
                sb.Append($"<color=#FFD740>[{key}]</color> ");
        }
        sb.Append("\n<b>ITEMS:</b>  ");
        for (int i = 0; i < player.ItemSlotCount; i++)
        {
            var it = player.GetItemSlot(i);
            string key = player.GetBindingDisplay(it.ActionName, (i + 1).ToString());
            string col = it.Count > 0 ? "#5CE67E" : "#78828E";
            sb.Append($"<color={col}>[{key}] {it.DisplayName} x{it.Count}</color>  ");
        }
        GUILayout.Label(sb.ToString(), bodyStyle);
        GUILayout.EndArea();
    }

    private void DrawBar(Rect rect, float normalized, Color fillColor, string label)
    {
        GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.85f);
        GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), whiteTex);

        GUI.color = new Color(0.22f, 0.24f, 0.28f, 0.9f);
        GUI.DrawTexture(rect, whiteTex);

        float fillW = Mathf.Clamp01(normalized) * rect.width;
        if (fillW > 0.5f)
        {
            GUI.color = fillColor;
            GUI.DrawTexture(new Rect(rect.x, rect.y, fillW, rect.height), whiteTex);
        }

        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x, rect.y - 16f, rect.width, 16f), label, miniBarStyle);
    }

    private void DrawLockOnReticle()
    {
        if (!player.IsLockedOn) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 anchorWorld = player.LockedTarget.position + Vector3.up * 1.15f;
        Vector3 screenPos = cam.WorldToScreenPoint(anchorWorld);
        if (screenPos.z <= 0.1f) return;

        float guiY = Screen.height - screenPos.y;
        string glyph = "<color=#FFD740>◆</color>";
        string hint = string.Empty;

        SparringEnemy enemy = player.LockedTarget.GetComponent<SparringEnemy>();
        if (enemy != null)
        {
            if (enemy.CurrentState == SparringEnemy.AIState.Windup)
            {
                string parryKey = player.GetBindingDisplay("ParryGuard", "RMB");
                if (enemy.IsLowSweep)
                {
                    glyph = "<color=#FF3377>◈</color>";
                    hint = $"<color=#FF4D88><b>LOW SWEEP [{parryKey}+W]</b></color>";
                }
                else
                {
                    glyph = "<color=#FF8C22>◈</color>";
                    hint = $"<color=#FFA640><b>HIGH [{parryKey}+A/D/S]</b></color>";
                }
            }
            else if (enemy.CurrentState == SparringEnemy.AIState.Parried)
            {
                glyph = "<color=#38BDF8>◈</color>";
                hint = "<color=#38BDF8><b>OPEN!</b></color>";
            }
        }

        GUI.Label(new Rect(screenPos.x - 24f, guiY - 24f, 48f, 48f), glyph, reticleStyle);
        if (!string.IsNullOrEmpty(hint))
        {
            GUI.Label(new Rect(screenPos.x - 75f, guiY - 42f, 150f, 18f), hint, reticleHintStyle);
        }
    }

    private void DrawUnlockedAttackWarnings()
    {
        if (sparringEnemies == null || sparringEnemies.Length == 0) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        for (int i = 0; i < sparringEnemies.Length; i++)
        {
            SparringEnemy enemy = sparringEnemies[i];
            if (enemy == null || !enemy.gameObject.activeInHierarchy) continue;
            if (enemy.CurrentState != SparringEnemy.AIState.Windup) continue;
            if (player.IsLockedOn && player.LockedTarget == enemy.transform) continue;

            Vector3 screenPos = cam.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.25f);
            string parryKey = player.GetBindingDisplay("ParryGuard", "RMB");
            string dodgeKey = player.GetBindingDisplay("Dodge", "Shift");
            string hint = enemy.IsLowSweep
                ? $"<color=#FF3366><b>! LOW SWEEP [{parryKey}+W]</b></color>"
                : $"<color=#FF4D2E><b>! INCOMING [{parryKey} / {dodgeKey}]</b></color>";

            if (screenPos.z > 0.1f)
            {
                float gx = Mathf.Clamp(screenPos.x, 90f, Screen.width - 90f);
                float gy = Mathf.Clamp(Screen.height - screenPos.y, 28f, Screen.height - 60f);
                GUI.Label(new Rect(gx - 90f, gy - 20f, 180f, 22f), hint, reticleHintStyle);
            }
            else
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 100f, 52f, 200f, 22f), hint, reticleHintStyle);
            }
        }
    }

    private void DrawPlayerHitVignette()
    {
        if (player == null || whiteTex == null) return;
        float flash = player.HitFlashNormalized;
        if (flash <= 0.01f) return;

        float alpha = Mathf.Clamp01(flash * 0.36f);
        float border = 16f;
        GUI.color = new Color(0.95f, 0.08f, 0.08f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, border), whiteTex);
        GUI.DrawTexture(new Rect(0f, Screen.height - border, Screen.width, border), whiteTex);
        GUI.DrawTexture(new Rect(0f, border, border, Screen.height - border * 2f), whiteTex);
        GUI.DrawTexture(new Rect(Screen.width - border, border, border, Screen.height - border * 2f), whiteTex);
        GUI.color = Color.white;
    }
}
