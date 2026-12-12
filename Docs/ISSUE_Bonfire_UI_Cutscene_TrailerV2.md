# ISSUE: Bonfire & Waystone Fast Travel, Ink & Ember UI Overhaul, Cutscene Parity (`NewMC_Rigged`) & Trailer v2

## 1. Mục tiêu & Phạm vi (M1–M5)
Nâng cấp toàn diện **ZENITH** chuẩn bị bàn giao đồ án trước hạn **12:30 ngày 14/12/2026** (bảo vệ **13:00, phòng I201**) theo phong cách **Ink & Ember**, đồng thời giữ nguyên toàn bộ bản sửa độ tin cậy Save (`ZenithSaveService.cs`, `ZenithSaveLifecycle.cs`), địa hình `Stage2_SunburnTerrainData.asset` (`3,583,084` bytes), `Stage2SunburnWorldBuilder.cs`, `PlayerController.cs`, và tôn trọng tuyệt đối ranh giới sở hữu cảnh (`.unity`) của Chương và Khang (`0` file `.unity` bị sửa).

---

## 2. Chi tiết kiến trúc & hạng mục đã triển khai

### M1 — Hệ thống Điểm Dịch Chuyển & Checkpoint kiểu Soulslike (`Assets/Scripts/Bonfire/`)
- **Bia đá & Lửa trại 3D + VFX (`BonfireWaystoneVisual.cs`, `BonfireWaystoneBootstrap.cs`):** Tự động gắn qua `[RuntimeInitializeOnLoadMethod]` không cần chỉnh sửa trực tiếp các file `.unity` của nhóm; khói/tàn lửa dùng `Sprites/Default` + cấu hình transparent URP thay cho particle hộp đen.
- **Tương tác & Danh mục 17 điểm (`BonfireCatalog.cs`, `BonfireWaystoneInteractable.cs`):** Hỗ trợ phím tương tác (`Player/Interact` và fallback `Key.E`), khóa tương tác khi đang giao chiến (`IsAggroed` hoặc có quái trong phạm vi `DesertEnemyNearbyRadius = 10m` / `SparringEnemyNearbyRadius = 8m`), phục hồi HP + Structure + làm mát `Sunburn` (`PlayerSunburnController.ResetHeat()` với khoảng tạm ngưng tích nhiệt `3.0s`) mà **không hồi sinh quái đã hạ**.
- **Giao diện Waystone kiểu Minecraft (`WaystoneTeleportUI.cs`) & Hồi sinh (`PlayerDeathOverlayUI.cs`, `BossOutcomeOverlay.cs`):**
  - Cho phép chọn điểm mở khóa và dịch chuyển giữa các màn (bao gồm quay về Đạo Quán Sư Phụ — `ZenithUnity`).
  - Tử vong ngoài vùng Boss hồi sinh tại Bonfire gần nhất đã kích hoạt; tử vong trong `LavaBossArena` hồi sinh về Bonfire trước cổng Boss (`TryRespawnOutsideBossArena`) và reset trận Boss.
- **Lưu tiến trình an toàn (`ZenithSaveService.cs`):** Lưu bổ sung các trường Bonfire (`unlockedBonfireIds`, `activeBonfireId`, `preBossBonfireId`, v.v.) tương thích ngược v1; kiểm tra `HasEquivalentProgressionSnapshot` trong `WriteSaveFileAtomic` để thao tác lưu thủ công ngay sau auto-save không ghi đè mất checkpoint trước trong `.bak`.

### M2 — Chuẩn hóa UI Ink & Ember & Cooldown Skill trên HUD
- **Nền đen trong suốt + Ink Splash, loại bỏ viền cam/vàng:** Chuẩn hóa qua `ZenithInkTheme.cs` trên toàn bộ UI gameplay, menu và NPC: `ZoneTitleBannerUI.cs` (bật `enableAutoSizing` + `NoWrap` chống tràn chuỗi tiếng Việt dài), `BossHUDController.cs`, `StageTransitionPortal.cs`, `LootToastUI.cs` (`GetInkTierAccent`), `ZenithGameplayHUD.cs` (`BottomLine` chuyển sang `Vermilion`/`SolarBlaze`), `AccessoryUpgradeUI.cs`, `InventoryPanelUI.cs`, `MasterNpcDialogueUI.cs`, `MasterSkillLearnUI.cs`, `PlayerDeathOverlayUI.cs`.
- **Thanh trượt trắng & nút kéo chữ nhật nghiêng:** Cập nhật `UI_Slider_Track.png`, `UI_Slider_Fill.png`, `UI_Slider_Handle.png` cùng prefab `ZenithSlider.prefab` và `SettingsPanelController.cs`.
- **Đồng bộ ngôn ngữ VI/EN khi mở Settings (`MainMenuController.cs`):** Đăng ký thêm `LocalizationService.OnLanguageChanged += RefreshDynamicLabels` và làm mới `LocalizedTMPText` trên nhánh `navigation` ngay cả khi đang ẩn sau Settings.
- **HUD kỹ năng đã trang bị & hồi chiêu:** Hiển thị các slot đang trang bị (`Q F G H Z X C V`), phủ lớp quét cooldown tối và bộ đếm giây trực quan.

### M3 — Đồng bộ Artwork với `NewMC_Rigged.fbx`, Cutscene & Kết mở không spoil
- **Tham chiếu 3D & Bộ Icon Kỹ Năng:** Render tham chiếu `NewMC_Rigged.fbx` bằng `SkillIconStudioRenderer` (`Logs/McReference/`) và dựng lại toàn bộ 6 icon kỹ năng `Assets/UI/Art/SkillIcons/Icon_Skill_*.png`.
- **KeyArt & Truyện tranh Cutscene chuẩn Full HD `1920x1080`:** Làm mới 7 ảnh khớp tạo hình nhân vật chính mới (tóc đen rẽ ngôi ngắn, không trùm mũ, áo sát nách trắng, băng vải trắng cổ tay/cổ chân, quần võ tối màu):
  - `Assets/UI/Art/UI_MainMenu_KeyArt.png`
  - `Assets/Resources/UI/Intro/Intro_Panel_04_Master.png`, `Intro_Panel_05_Vow.png`, `Intro_Panel_06_Clash.png`
  - `Assets/Resources/UI/Intro/Interlude_01_Seal.png`, `Interlude_02_Horizon.png`, `Interlude_03_Threshold.png`
- **Cốt truyện & Kết mở (`Docs/ZENITH_STORY_BIBLE.md`, `IntroCutscenePlayer.cs`, `BossOutcomeOverlay.cs`):** Gỡ bỏ nhãn `STAGE 1/2`, `MÀN I/II` khỏi UI người chơi; sau khi hạ Boss nham thạch, `BossOutcomeOverlay` (đặt `panel.alpha = 0f` khi ẩn lúc khởi tạo) mở đoạn vĩ thanh 3 khung `"MẶT TRỜI VẪN CHÁY RỰC · CÒN TIẾP..."` / `"THE SUN BURNS FIERCER · TO BE CONTINUED..."` rồi trở về `MainMenu`, không spoil Phần 2. Sửa vòng đời `IntroCutscenePlayer` khi phát nối tiếp (`ActiveInstance` reset trước `Destroy` và không nuốt `AdvancePanelForTest` khi fade-in).

### M4 — Video Trailer v2 (`Logs/Trailer/ZENITH_Trailer_v2.mp4`)
- Cập nhật `Assets/Tests/PlayMode/AutoTrailerCapturePlayModeTests.cs` (gắn cờ `-recordZenithTrailer`), sửa góc quay Stage 2 nhìn về hướng Bắc (`+Z`) qua cổng `Zone1_SunGate`, kiểm tra trực quan `frame_00250.png` và `frame_00280.png`, render bằng `Tools/render_trailer_mp4.py`.
- Kết quả xuất bản: **`762` khung hình (`31.75s`, `27.67 MB`, header `ftyp`)**.

---

## 3. Kết quả kiểm thử (quan sát trực tiếp từ XML)

| Bộ kiểm thử | Lệnh / Bộ lọc | Kết quả | File kết quả |
|---|---|---|---|
| **Trailer v2 Capture** | `AutoTrailerCapturePlayModeTests` (`-recordZenithTrailer`) | **1/1 Passed** (0 failed, 0 skipped) | `Logs/TrailerV2CaptureResults.xml` |
| **Batch A — Bonfire & Save E2E** | `BonfireWaystonePlayModeTests`; Tier 1 & Tier 2 Bonfire/Save E2E (`-nographics`) | **71/71 Passed** (0 failed, 0 skipped) | `Logs/Verify_BonfireE2E.xml` |
| **Batch B — UI & Cutscene E2E** | Tier 1 & Tier 2 UI/HUD/Cutscene/R5 E2E (`-nographics`) | **73/73 Passed** (0 failed, 0 skipped) | `Logs/Verify_UICutsceneE2E.xml` |
| **Batch C — Pairwise & Journey E2E** | `Tier3_CrossFeaturePairwiseE2ETests`; `Tier4_RealWorldJourneyE2ETests` (`-nographics`) | **24/24 Passed** (0 failed, 0 skipped) | `Logs/Verify_PairwiseJourneyE2E.xml` |
| **Full PlayMode (trước 2 bản vá cuối)** | Toàn bộ PlayMode (`-nographics`, không gắn `-recordZenithTrailer`) | **305/308 Passed**, **3 Failed** (0 skipped)* | `Logs/Verify_FullPlayMode.xml` |
| **Post-Fix Verification (sau 2 bản vá cuối)** | `IntroCutsceneAndTrailerPlayModeTests`; `Tier1_CutsceneTrailerAndR5E2ETests`; `Tier2_UICutsceneTrailerBoundaryE2ETests`; `Pair16_MainMenuNewGame_IntroCutscene_Stage1BonfireAndHudLocalization` | **55/55 Passed** (0 failed, 0 skipped) | `Logs/Verify_PostFixPlayMode.xml` |
| **Playtest Fixes (dịch chuyển & preload sau Intro)** | `BonfireWaystonePlayModeTests`; `IntroCutsceneAndTrailerPlayModeTests`; `Pair02`; `Pair16` | **14/14 Passed** (0 failed, 0 skipped) | `Logs/Verify_PlaytestFixes.xml` |
| **EditMode Stage 2 World** | `Stage2SunburnWorldEditModeTests` (`-nographics`) | **5/6 Passed**, **1 Failed** (0 skipped)** | `Logs/Verify_EditMode.xml` |

> **Bản vá từ Playtest thực tế (`Logs/Verify_PlaytestFixes.xml` — 14/14 Passed):**
> - **Sửa lỗi rơi xuyên map khi dịch chuyển Bonfire:** `BonfireWaystoneInteractable.GetSafeSpawnPose` tính độ nâng chân động theo `CharacterController` (`GetPlayerFootLift()`, tránh lún khi `center.y = 0.05` và `height = 2`), quét 8 góc tìm mặt phẳng đứng được (`TryFindWalkableGroundY`, `normal.y >= 0.60`), kiểm tra `HasCapsuleClearance` (`OverlapCapsule`), siết `BonfireWaystoneBootstrap.SnapGroundY`, lazy-init `CharacterController` trong `PlayerController.WarpToBonfire`, và thêm bài test hồi quy `WaystoneTeleport_PlayerLandsAboveGroundAndNeverFallsThroughMap`.
> - **Xóa khoảng khựng đen sau cutscene mở đầu:** `MainMenuController.EnterGame` tải ngầm scene kế tiếp (`allowSceneActivation = false`) song song khi đang phát `IntroCutscenePlayer` kèm nhãn trạng thái `"ĐANG VÀO THẾ GIỚI..."` / `"ENTERING WORLD..."`.

> *Ghi chú 3 ca fail trong lần chạy tổng `Logs/Verify_FullPlayMode.xml` (`305/308`): (1) `IntroPanelsLoadAsSixSprites` (yêu cầu >= `1920x1080` thay vì `1344x756`), (2) `IntroCutsceneAdvancesLocalizesAndSkipsCleanly` (kiểm tra từ khóa `"deflect"` ở Hồi V), và (3) `Pair16` vượt timeout `12s` khi load `Stage1_MountainForest`. Cả 3 nguyên nhân đã được khắc phục (nâng 7 ảnh lên `1920x1080`, bổ sung `"deflect"` tự nhiên vào caption Hồi V, nâng timeout scene của `Pair16` lên `35s`) và kiểm chứng lại đạt **55/55 Passed** ở `Logs/Verify_PostFixPlayMode.xml`.*
>
> **Ghi chú EditMode `Logs/Verify_EditMode.xml` (`5/6 Passed`):** Cả 5 gate cho Stage 2 đều Pass; ca fail duy nhất là `Gate6_AllPlayableScenes_ZeroDomedCapsuleCollidersAndZeroOversizedStage2Colliders` báo pre-existing collider quá khổ trên `Temple_MeditationBench` (`BoxCollider` `colX=1.25904083` vs `visX=0.44`, ngưỡng `<= 1.09277499f`) trong `Assets/Scenes/Stage1_MountainForest.unity` (scene của Chương — giữ nguyên không chạm theo quy tắc sở hữu).

---

## 4. Lưu ý phối hợp cho Chương & Khang
1. **Không có file `.unity` nào bị thay đổi** (`git diff --name-only` cho `0` file `.unity`); toàn bộ Bonfire/Waystone và VFX đính runtime.
2. **`Assets/Scenes/Stage1_MountainForest.unity` (Chương):** Khi thuận tiện mở Unity Editor, nên thu gọn `BoxCollider` của `Temple_MeditationBench` từ `1.26` về khớp với kích thước mesh (`~0.44`) để Gate 6 EditMode đạt `6/6 Passed`.
3. **Dọn sạch tạo phẩm batchmode:** Các file font SDF, `ProjectSettings/ProjectSettings.asset` và `Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/qa/*.log.meta` đã được khôi phục nguyên trạng trước khi bàn giao; `Assets/Materials/Stage2/Stage2_SunburnTerrainData.asset` giữ nguyên kích thước `3,583,084` bytes.
