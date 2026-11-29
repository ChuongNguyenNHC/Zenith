# ZENITH — Lava Boss Design Specification (Issue #8: Boss Cuối Màn 1)

Tài liệu thiết kế chi tiết cho **Issue #8**: *"Thiết kế + xây dựng boss lava cuối màn 1"* (**NHAM MA · MAGMA TITAN**), tối ưu trọn vẹn cho hệ thống chiến đấu chuẩn **SIFU × Sekiro** của Zenith.

---

## 1. Danh Tính & Thông Số Cốt Lõi
- **Tên Boss**: `NHAM MA` (VI) / `MAGMA TITAN` (EN) — Phụ đề: `Hộ Vệ Hỏa Ngục` / `Warden of the Cinder Gate`.
- **Model & Rig**: `Assets/Characters/LavaBoss/RiggedBoss_WeightAdjusted.fbx` (Humanoid Avatar chuẩn) + PBR textures (`Material_001_Pbr_Diffuse.jpg`, `Material_001_Pbr_Normal.jpg`). Chiều cao trong game: **`2.35m`** (áp đảo Player `1.85m` nhưng camera Lock-On vẫn quan sát toàn thân rõ ràng).
- **Thông số cân bằng (Serialized trong `LavaBossConfig` ScriptableObject hoặc Inspector)**:
  - **Boss Max HP**: `1000` (Phase 2 kích hoạt tại **`≤ 50% HP = 500`**)
  - **Boss Max Structure**: `100` (hồi chậm `5/s` sau `4.0s` không bị đánh)
  - **Structure Break Stagger**: `2.6s` choáng nặng + nhận **`1.8x` sát thương HP** trong lúc Stagger!
  - **Player Max HP** (trong `PlayerHealth.cs`): `100` (đòn thường Boss gây `16–20`, đòn Heavy Slam gây `26`, đòn AoE Nổ Dung Nham gây `34`; đỡ Block giảm 100% HP damage nhưng tích Structure như cũ; Parry/Avoid/Step-Dodge nhận `0` HP damage).
  - **Sát thương của Player lên Boss**:
    - Light hit: `28 HP` (`+10 Structure`), Light finisher (hit 5): `52 HP` (`+18 Structure`)
    - Heavy hit: `46 HP` (`+18 Structure`), Heavy finisher (hit 3): `68 HP` (`+26 Structure`)
    - **Avoid Counter Bonus** (khi `player.HasAvoidCounterWindow == true`): **`+25%` HP & Structure damage**
    - **Timed Parry thành công lên đòn Boss**: Boss nhận **`+28 Structure`** (đòn Heavy Slam: **`+38 Structure`**!) + Hitstop + Camera Shake + gián đoạn chuỗi combo của Boss!

---

## 2. Hệ Thống 2 Phase & Moveset (Sử Dụng 100% Animation Humanoid Sẵn Có Trong Repo)

| # | Tên Chiêu | Phase | Animation Clip (có sẵn) | Tầng đòn (`AttackHeight`) | Windup | Damage / Knockback | Hyper-Armor | Khắc chế chuẩn |
| :-: | :--- | :---: | :--- | :--- | :---: | :---: | :---: | :--- |
| 1 | **Molten Haymaker (2-Hit)** | P1 & P2 | `Atk_P_1` → `back fist` | `HighMid` → `HighMid` | `0.48s` / `0.34s` | `16` + `18` / `5.5` | Hit 1 không, Hit 2 có | Parry (`Q`) / Avoid `Q+A/D/S` |
| 2 | **Scorching Sweep (Low)** | P1 & P2 | `front sweep` | `Low` | `0.58s` | `20` / `6.5` | Có trong windup | **Hop Avoid (`Q+W`)** / Step-Dodge |
| 3 | **Obsidian Slam (Heavy)** | P1 & P2 | `charge fist` (hoặc `axe kick`) | `HighMid` + sóng nhiệt `2.8m` | `0.72s` | `26` / `8.5` | Có | Timed Parry (`+38` Structure!) / Step-Dodge |
| 4 | **Phase 2 Awakening** | **50% HP** | `super blast` | **Unblockable AoE** (`4.5m`) | `0.95s` | `0` (chỉ đẩy lùi + rung cam) | Bất tử trong lúc chuyển pha | Lùi nhẹ / Step-Dodge, chuẩn bị Phase 2 |
| 5 | **Inferno Mix-up (3-Hit)** | **P2 only** | `Atk_P_1` → `spinning elbow` → `front sweep` | `HighMid` → `HighMid` → **`Low`** | `0.42s` / `0.32s` / `0.48s` | `16` / `18` / `22` | Có ở đòn 2–3 | Mix-up đỉnh cao: `Q+A/D/S` → `Q+A/D/S` → **`Q+W`**! |
| 6 | **Volcanic Eruption (AoE Đỏ)** | **P2 only** | `super blast` + `Zenith_Boss_AoETelegraph` | **Unblockable Ground AoE** (`4.2m`) | `1.15s` | `34` / `10.0` | Có (hở sườn **`1.45s`** sau nổ!) | **Bắt buộc Step-Dodge ra khỏi vòng tròn dung nham**, sau đó lao vào punish! |
| 7 | **Magma Rush (Gap Closer)** | P1 & P2 (`dist > 6.5m`) | `Run_F` → `jumping uppercut` | `HighMid` | `0.52s` | `22` / `7.5` | Có | Parry / Avoid `Q+A/D/S` |

### Luật AI Công Bằng & Chống Spam (Anti-BS Rules)
- Không bao giờ ra 2 chiêu giống hệt nhau 3 lần liên tiếp (`lastMoveIndex` cooldown).
- Luôn có **Recovery Window (`0.9s–1.45s`)** sau mỗi chuỗi đòn để Player được thưởng khi né/parry đúng.
- **Visual Telegraph rõ trong 0.1 giây**:
  - Đòn `HighMid` & `Low`: dùng `AttackWarningSignal` (đã có trong `CombatVisualFX.cs` — dấu `!` + vòng canh parry tầm ngực hoặc mắt cá chân).
  - Đòn `Unblockable AoE` (`Volcanic Eruption`): hiện vòng tròn dung nham dưới sàn dùng shader **`Zenith/Boss/AoETelegraph`** với `_Progress` chạy `0 → 1` trong `1.15s`, khi nổ kích hoạt **`Zenith/Boss/LavaShockwave`** + particle tàn lửa + Camera Shake!
- **Biến hình Phase 2 trực quan**: Khi xuống `≤ 50% HP`, tăng HDR `_EmissionColor` cam rực trên vật liệu Boss + bật particle tàn lửa quanh vai/ngực Boss + hiện banner **"PHASE II — HỎA NGỤC BÙNG CHÁY"**.

---

## 3. Bộ Asset Boss HUD & VFX Đã Dựng Sẵn

### A. Boss & Player Combat HUD (`Assets/Boss/UI/Art/` — khớp 100% *Hỏa Ấn & Mặc Đạo*)
| File | Size | 9-Slice `(L,B,R,T)` | Công dụng |
| :--- | :--- | :--- | :--- |
| `UI_Boss_Emblem.png` | `256×256` | None | Huy hiệu Nham Ma đặt cạnh tên Boss & banner Chiến Thắng |
| `UI_BossBar_Frame.png` | `1024×80` | `(64, 20, 64, 20)` | Khung thanh máu Boss phía trên màn hình (có **mốc kim cương vàng 50%** đánh dấu ngưỡng Phase 2!) |
| `UI_BossBar_Fill.png` | `1024×44` | Simple (`Filled` Horizontal) | Ruột thanh máu đỏ dung nham → cam lửa |
| `UI_BossBar_DelayFill.png` | `1024×44` | Simple (`Filled` Horizontal) | Thanh tụt trễ màu vàng ngà (delayed damage trail `0.35s`) |
| `UI_BossStruct_Frame.png` | `768×36` | `(32, 8, 32, 8)` | Khung thanh Structure Boss nằm ngay dưới thanh máu |
| `UI_BossStruct_Fill.png` | `768×20` | Simple (`Filled` Horizontal) | Thanh Structure vàng đồng → trắng nóng khi sắp vỡ tư thế |
| `UI_PlayerHUD_Frame.png` | `512×112` | `(48, 24, 48, 24)` | Khung thanh Player HP + Structure góc dưới-trái trong Boss Arena |

*(Tái sử dụng trực tiếp các asset sẵn có trong `Assets/UI/Art/`: `UI_Panel_BevelFrame.png`, `UI_Brush_Divider.png`, `UI_Brush_Hover.png`, `UI_Button_SkewFrame.png`, `Icon_LockOn_Reticle.png` và font `BeVietnamPro-SemiBold SDF.asset`, `CormorantGaramond-Bold SDF.asset`!)*

### B. Boss VFX Shaders & Textures (`Assets/Boss/VFX/`)
- `Textures/FX_LavaRing_Telegraph.png` (`512×512`) + `Shaders/Zenith_Boss_AoETelegraph.shader`
- `Textures/FX_MagmaShockwave.png` (`512×512`) + `Shaders/Zenith_Boss_LavaShockwave.shader`
- `Textures/FX_LavaCrack_Noise.png` (`512×512` tileable Voronoi crack mask)
- Tái sử dụng `Assets/UI/Art/FX_Ember_SoftDot.png` cho particle tàn lửa văng ra khi Boss gầm / đập đất / chuyển Phase 2!

---

## 4. Kiến Trúc Tích Hợp Sạch Với Repo Nhóm
1. **Tách Interface `IEnemyAttackSource`** (`Assets/Scripts/Combat/IEnemyAttackSource.cs`):
   - `void TakeParryStagger(Vector3 pushDirection);`
   - `void OpenCounterPunishWindow(float punishDuration);`
   - Cả `SparringEnemy` và `LavaBossController` cùng implement `IEnemyAttackSource` + `IDamageable`.
   - Trong `PlayerController.cs`: thêm overload (hoặc đổi tham số `SparringEnemy sourceEnemy` thành `IEnemyAttackSource sourceEnemy`, vì `SparringEnemy` đã implement `IEnemyAttackSource` nên **100% tương thích ngược với mọi code & test cũ!**).
   - Thêm method `PlayerController.ReceiveUnblockableAoE(Vector3 origin, float damage, float knockbackForce)`: chỉ **Step-Dodge i-frames (`IsInvulnerable`)** mới né được, Guard/Parry KHÔNG chặn được!
2. **Mở rộng sát thương nhẹ qua `IDamageable` / `IBossDamageable`**:
   - Giữ nguyên `IDamageable.TakeHit(Vector3 hitDirection, float knockbackForce)` cho `DummyEnemy` và `SparringEnemy`.
   - Thêm `IBossDamageable : IDamageable` với `void TakeCombatHit(Vector3 hitDirection, float knockbackForce, float hpDamage, float structureDamage, bool isHeavy, bool isAvoidCounter)`. Trong `PlayerController.CheckAndApplyHit()`, nếu target là `IBossDamageable` thì gọi `TakeCombatHit(...)`, ngược lại gọi `TakeHit(...)` như cũ!
3. **Đóng gói 1 Prefab + 1 Scene độc lập**:
   - **`Assets/Prefabs/Enemies/LavaBoss.prefab`**: Kéo thả vào bất kỳ màn chơi nào (như cuối Map màn 1 ở Issue #3) là hoạt động ngay!
   - **`Assets/Scenes/LavaBossArena.unity`**: Đấu trường nham thạch tối giản (sàn đá tối, 4 trụ nham thạch có đèn cam, tường giới hạn, Player + `PlayerHealth` + `BossArenaHUD` + `PauseMenu` + `LavaBoss.prefab`) để demo & chạy PlayMode Test độc lập, **KHÔNG phá `ZenithUnity.unity` và giữ 100% 17/17 test cũ PASS!**
4. **Hook âm thanh sẵn cho Issue #5 (Combat SFX)**:
   - `BossAudioHooks.cs` (bắn event `OnRoar`, `OnSwing`, `OnSlamImpact`, `OnAoECharge`, `OnAoEExplode`, `OnPhase2`, `OnStructureBreak`, `OnDefeat`) — im lặng an toàn khi chưa gắn AudioClip.
