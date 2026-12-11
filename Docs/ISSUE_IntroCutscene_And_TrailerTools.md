# Issue: 2.5D Ink & Ember Comic Intro Cutscene & Trailer Cinema Director

**Branch:** `dai/intro-cutscene-and-trailer-tools`  
**Owner:** Đại (UI / Tools / Cutscene / Trailer)  
**Target Scenes:** Zero scene file modifications — hooks directly via `MainMenuController`, `ZenithGameplayHUD`, `PauseMenuController`, and `[RuntimeInitializeOnLoadMethod]`.

---

## 1. Gap Analysis Before Implementation
1. **MainMenu -> Gameplay Transition (`MainMenuController.cs`)**: Clicking `BẮT ĐẦU / PLAY` only faded to black (`0.35s`) and loaded `ZenithUnity` immediately without an opening story intro or title sequence.
2. **In-Game Trailer Recording Tools**: Only boss-specific scripted cinematics (`BossCinematicDirector.cs`) existed. Recording a promo trailer manually across `Stage1_MountainForest`, `Stage2_SunburnRidge`, `ZenithUnity`, and `LavaBossArena` lacked:
   - HUD / UI hide toggle (`ZenithGameplayHUD` + `BossHUDController`) for clean cinematic frames.
   - Free-cam / smooth A→B Dolly rail / Target Orbit controls overriding `ThirdPersonCamera`.
   - Time-scale slow-motion toggle for crisp Parry, Finisher, and Lava slam shots.
   - Full-screen animated **ZENITH** outro title card for clean video endings.

---

## 2. Deliverable A — 2.5D Ink & Ember Motion-Comic Intro Cutscene (`IntroCutscenePlayer.cs`)
- **Artwork Location:** `Assets/Resources/UI/Intro/Intro_Panel_01_Valley.png` … `Intro_Panel_06_Clash.png` (`1920×1080`, style matched to `Assets/UI/Art/UI_MainMenu_KeyArt.png`: bold sumi-e black ink outlines, vermilion crimson sun, glowing embers, dark obsidian shadows).
- **6-Panel Storyboard (VI / EN):**
  1. **Panel 1 — Thung Lũng Rừng Núi / Mountain Valley**: *"Thuở nhật thực đỏ rực phủ xuống Thung Lũng Rừng Núi..."* / *"When the crimson eclipse fell over the mountain forest valley..."*
  2. **Panel 2 — Hỏa Ngục Thức Giấc / Crucible Awakens**: *"Tàn hỏa cổ xưa bùng cháy, đánh thức Nham Ma sau cổng Hỏa Ngục Đài."* / *"Ancient embers ignited, awakening the Magma Titan beyond the Crucible Gate."*
  3. **Panel 3 — Vách Đá Cháy Nắng / Sunburn Ridge**: *"Ánh dương thiêu đốt Vách Đá Rực Nắng, thử thách thân xác và tâm trí."* / *"Blistering solar flares scorched Sunburn Ridge, testing both flesh and spirit."*
  4. **Panel 4 — Sư Phụ & Cổ Vật / Master & Relics**: *"Tại võ đường trà thất, Sư Phụ truyền thụ võ học và sáu món cổ vật trấn tâm."* / *"Inside the teahouse dojo, Master SuFu imparted forbidden martial forms and six ancient relics."*
  5. **Panel 5 — Lời Thề Võ Giả / The Martial Vow**: *"Mặc kệ hỏa ngục hay cuồng phong, nắm đấm trầm tĩnh mới là lưỡi kiếm sắc nhất."* / *"Neither hellfire nor tempest can shake a still mind forged in combat."*
  6. **Panel 6 — Quyết Chiến / Into the Crucible**: *"Bước qua lằn ranh sinh tử — chứng minh võ đạo tại Đỉnh Cao."* / *"Step across the threshold — prove your martial will at the Zenith."*
  7. **Beat 7 — Title Reveal**: Bold **ZENITH** serif title + vermilion brush stroke (`VÕ ĐẠO VÔ CỰC` / `THE PINNACLE OF MARTIAL WILL`).
- **Controls:** Auto-plays (`4.6s`/panel with smooth Ken Burns pan/zoom + ink flash); `Space` / `Enter` / Left Click advances immediately; `Esc` or Skip button exits cleanly; `F6` replays anytime during gameplay.

---

## 3. Deliverable B — Trailer Cinema Director (`TrailerCinemaDirector.cs`)
Auto-spawns silently in gameplay scenes (`ZenithUnity`, `Stage1_MountainForest`, `Stage2_SunburnRidge`, `LavaBossArena`). Zero UI clutter until activated:

| Hotkey | Action | Recording Use Case |
|---|---|---|
| `F6` | Replay 6-Panel Comic Intro | Record Intro footage or capture clean comic cuts inside OBS |
| `F7` | A → B Smooth Dolly Rail (1st = Set A, 2nd = Set B & Glide, 3rd = Clear) | Ultra-smooth sweeping landscape & temple establishing shots |
| `F8` | Toggle Free-Cam (`WASD` + `Q/E`, `Shift` fast, `Alt` slow, `Z/X` FOV, `[/]` speed) | Dynamic camera angles for combat & exploration |
| `O` | Toggle Auto Smooth Orbit (while Free-Cam ON; targets Boss or Player) | 360° hero stance or Boss confrontation orbit |
| `F9` | Toggle Clean Cinema Mode (Hides Gameplay HUD + Boss HUD) | Clean trailer shots without HUD clutter |
| `F10` | Cycle Slow-Motion (`1.0x → 0.35x → 0.15x → 1.0x`) | Crisp slow-motion Parry sparks, Dodge afterimages, Finisher |
| `F11` | Toggle Full-Screen **ZENITH** Outro Title Card | Clean dark Ink & Ember ending slate to end the trailer |

---

## 4. Recommended 65-Second Trailer Shot List (Ready to Record in OBS)
1. **0:00 – 0:10 (Hook & Story):** Capture Panel 1, 2, 5 from Comic Intro (`MainMenu` -> Play or `F6`).
2. **0:10 – 0:22 (World Beauty — Stage 1 & 2):** Press `F9` (Hide HUD) + `F7` (A→B Dolly) sweeping from Master SuFu Teahouse toward the forest valley, then a quick sunset silhouette walk on Stage 2 (`Stage2_SunburnRidge`) under Solar Flare light.
3. **0:22 – 0:36 (Core Combat & HUD Showcase):** Press `F9` (Show HUD briefly to flex the Ink & Ember HUD & Parry), do 2–3 Sekiro Parries + Kunai + Finisher at `0.35x` slow-mo (`F10`) + quick 2s cut to the `[Tab]` Inventory 6 Relics screen.
4. **0:36 – 0:54 (Climax — LavaBossArena):** Hide HUD (`F9`), enter Boss Arena triggering Boss Awakening, dodge magma shockwave, land pillar shatter + slow-mo (`F10`) Counter Finisher.
5. **0:54 – 1:05 (Title Outro):** Press `F11` for clean animated **ZENITH** Ink & Ember Title Card with `BGM_MainMenu.mp3`.
