# ZENITH — UI Design Bible ("Hỏa Ấn & Mặc Đạo / Ink & Ember")

Tài liệu chuẩn hóa ngôn ngữ thiết kế UI cho toàn bộ dự án **Zenith** (`Unity 6` · `URP 17.6` · `uGUI + TextMeshPro`).
Mọi thành viên (và mọi AI coding agent) làm UI cho **#1 (Main Menu & Settings)**, **#4 (Dialogue Sư Phụ)**, **#8 (Boss Lava HUD)**, **#15/#16 (Skill Bar & Inventory)** PHẢI tuân thủ tài liệu này để toàn bộ game có chung một "signature" thống nhất.

---

## 1. Triết Lý Thẩm Mỹ & Luật Chống "AI Slop" (Non-Negotiable Rules)

### Aesthetic Pillar: **Hỏa Ấn & Mặc Đạo (Ink & Ember)**
Giao thoa giữa **SIFU** (tối giản hiện đại, phản hồi dứt khoát) · **Sekiro** (hồn võ đạo Á Đông, nét cọ mực) · **LavaBoss** (tro tàn, than hồng, vàng đồng cháy).

### Anti-AI-Slop Rules (BẮT BUỘC CẤM)
1. **CẤM bo tròn kiểu Web/SaaS (`0px corner radius`)**: Không bao giờ dùng sprite bo góc mềm (`UISprite` mặc định của Unity) hay hộp tròn kiểu mobile app. Mọi hình khối đều dùng **góc vát chéo 12°–15°** hoặc **cạnh xước mực tàu**.
2. **CẤM đóng khung hộp đen giữa màn hình ở Main Menu**: Main Menu đặt bố cục **bất đối xứng lệch trái (1/3 trái)** trực tiếp trên nền Live 3D Scene + lớp phủ `UI_Vignette_Ink.png`, không bao khung hộp bao quanh danh sách nút.
3. **CẤM gradient tím-xanh / neon cyber / chữ xám mờ thiếu tương phản**: Chỉ dùng đúng bảng màu 5 tầng bên dưới.
4. **CẤM UI chết cứng không có phản hồi ("Game Feel")**: Mọi nút hover/click, tab switch, slider kéo, mở/đóng panel đều phải có **easing animation (`unscaledDeltaTime`)** + **Ink Wipe shader / brush sweep** + **Audio Hook** cho Issue `#6`.
5. **CẤM dùng `OnGUI` (IMGUI) cho UI sản phẩm**: Mọi UI mới đều xây bằng **Unity uGUI (`Canvas` + `TextMeshProUGUI`)**, hỗ trợ scale chuẩn `CanvasScaler` (`Scale With Screen Size`, Reference `1920x1080`, `Match = 0.5`).

---

## 2. Design Tokens (Bảng Màu, Typography, Spacing)

### 2.1. Color Palette
| Token | Hex | RGBA (Unity `Color`) | Công dụng |
| :--- | :--- | :--- | :--- |
| `InkObsidian` | `#0B0B0E` | `(0.043, 0.043, 0.055, 0.92)` | Nền panel chính, nền modal, vignette |
| `SlateSurface` | `#16161C` | `(0.086, 0.086, 0.110, 0.85)` | Nền row Settings, ô keycap, nút idle |
| `BoneIvory` | `#EFE9DD` | `(0.937, 0.914, 0.867, 1.00)` | Chữ chính, tiêu đề, icon active |
| `AshMuted` | `#8E887E` | `(0.557, 0.533, 0.494, 1.00)` | Chữ phụ, mô tả, label chưa chọn |
| `VermilionEmber` | `#E03A24` | `(0.878, 0.227, 0.141, 1.00)` | Hover brush, Hỏa Ấn seal, viền nhấn, cảnh báo, nguy hiểm |
| `ForgedGold` | `#E5A93C` | `(0.898, 0.663, 0.235, 1.00)` | Trạng thái Active/Selected, viền mảnh, slider handle, Parry/Confirm |
| `CinderWhite` | `#FFF7EA` | `(1.000, 0.969, 0.918, 1.00)` | Flash khi click / confirm / rebind |

### 2.2. Typography (Hỗ trợ đầy đủ Tiếng Việt & Tiếng Anh)
Cài 2 font miễn phí từ Google Fonts vào `Assets/UI/Fonts/` và tạo **TextMeshPro SDF Font Asset** (Character Set gồm `Unicode Range: 0020-007E, 00C0-024F, 1E00-1EFF` để đủ 100% dấu tiếng Việt):
- **Display / Header Font**: **`Cormorant Garamond Bold`** (hoặc **`Playfair Display Bold`**) — sắc cạnh, sang trọng, hợp với logo `ZENITH` cho tên màn hình, tên tab, tên Boss, callout `PARRY!`.
- **Body / Controls / Numbers Font**: **`Be Vietnam Pro SemiBold / Bold`** (hoặc **`Chakra Petch SemiBold`**) — cực sắc nét khi đọc ở cỡ nhỏ `16–22px`, hiển thị dấu tiếng Việt hoàn hảo, số thẳng hàng (tabular look) cho Sensitivity, Volume %, Keycap.

**Type Scale (1920×1080):**
- `MainMenu Button`: `32px`, Uppercase, Letter Spacing `+4`
- `Modal Header (SETTINGS / PAUSE)`: `42px`, Uppercase, Letter Spacing `+6`
- `Tab Label`: `20px`, Uppercase, Letter Spacing `+3`
- `Setting Row Label`: `20px`, SemiBold
- `Setting Value / Keycap`: `18px`, Bold, `ForgedGold` hoặc `BoneIvory`
- `Footer Hint ([ESC] Back / [R] Reset)`: `15px`, `AshMuted`

---

## 3. Bộ Asset Kit Có Sẵn Trong `Assets/UI/`

Tất cả sprite dưới đây đã được xuất **PNG RGBA nền trong suốt chuẩn**, khử viền halo, chống răng cưa. Khi import vào Unity, đặt **`Texture Type = Sprite (2D and UI)`**, **`Mesh Type = Full Rect`** (cho sprite dùng shader InkWipe), và cấu hình **9-Slice Border (`L, B, R, T`)** đúng bảng sau:

### 3.1. Signature Art & Effects (`Assets/UI/Art/`)
| File | Size | 9-Slice Border `(L,B,R,T)` | Cách dùng chuẩn |
| :--- | :--- | :--- | :--- |
| `UI_Logo_Zenith.png` | `1024×571` | None (Preserve Aspect) | Logo chính góc trên-trái Main Menu (chiều rộng ~460–520px ở 1080p) |
| `UI_Seal_Vermilion.png` | `256×256` | None | Con dấu Hỏa Ấn — hiện cạnh nút đang Hover / Loading / góc tiêu đề Settings |
| `UI_Seal_Mask.png` | `256×256` | None (White Tintable) | Bản trắng để tint `ForgedGold` khi Confirm / Parry |
| `UI_Brush_Hover.png` | `1024×186` | None (White Tintable) | Nền cọ mực quét ngang khi hover nút Menu — gắn `Zenith_UI_InkWipe.shader`, tint `#E03A24` (alpha `0.88`) |
| `UI_Brush_Divider.png` | `1024×36` | None (White Tintable) | Đường gạch phân cách nét cọ — tint `#E5A93C` (alpha `0.65`) hoặc `#8E887E` |
| `UI_Vignette_Ink.png` | `1024×576` | Stretch Fullscreen | Lớp phủ mực tối lệch trái đặt trên Live 3D Camera giúp chữ Main Menu luôn nổi bật |

### 3.2. Precision 9-Slice Components (`Assets/UI/Art/`)
| File | Size | 9-Slice Border `(L,B,R,T)` | Cách dùng chuẩn |
| :--- | :--- | :--- | :--- |
| `UI_Panel_BevelFrame.png` | `512×512` | `(64, 64, 64, 64)` | Khung bảng Settings, Pause Menu, Confirm Dialog, và sau này là Dialogue Sư Phụ (`#4`) / Inventory (`#15`) |
| `UI_Button_SkewFrame.png` | `512×112` | `(48, 20, 48, 20)` | Nút phụ (Apply, Reset, Back, Cancel) hoặc nút trong Pause Menu |
| `UI_Button_SkewMask.png` | `512×112` | `(48, 20, 48, 20)` | Mask trắng vát 12° dùng để tint nền row đang chọn hoặc thanh highlight |
| `UI_Slider_Track.png` | `512×32` | `(20, 8, 20, 8)` | Rãnh thanh trượt cho Mouse Sensitivity, Master/BGM/SFX Volume |
| `UI_Slider_Fill.png` | `512×32` | `(20, 8, 20, 8)` | Ruột thanh trượt (gradient Đỏ Son → Vàng Đồng); dùng luôn cho thanh Structure/Boss |
| `UI_Slider_Handle.png` | `64×64` | None | Nút kéo hình thoi vàng đồng (`28×28` đến `34×34` trên UI) |
| `UI_Toggle_Off.png` | `64×64` | None | Ô checkbox/toggle trạng thái Tắt |
| `UI_Toggle_On.png` | `64×64` | None | Ô checkbox/toggle trạng thái Bật (sáng lõi Hỏa Ấn) |
| `UI_Keycap_Frame.png` | `128×128` | `(28, 28, 28, 28)` | Khung nút hiển thị phím tắt (`[SHIFT]`, `[RMB]`, `[TAB]`) trong màn Keybind |
| `UI_Tab_ActiveUnderline.png` | `256×20` | `(24, 4, 24, 4)` | Gạch chân lưỡi dao dưới Tab đang chọn trong Settings |

### 3.3. Minimalist Sharp Icons (`Assets/UI/Art/` — White Tintable `128×128`)
- `Icon_Gameplay.png` — Tab Gameplay
- `Icon_Controls.png` — Tab Điều khiển / Keybinds
- `Icon_Audio.png` — Tab Âm thanh
- `Icon_Video.png` — Tab Hiển thị
- `Icon_Arrow_Left.png` / `Icon_Arrow_Right.png` — Selector chuyển đổi (Ngôn ngữ VI/EN, Chất lượng đồ họa, Độ phân giải)
- `Icon_LockOn_Reticle.png` — Tái sử dụng cho tâm Lock-On trong Combat HUD sau này

### 3.4. Custom URP UI Shader (`Assets/UI/Materials/`)
- `Zenith_UI_InkWipe.shader` (`Shader "Zenith/UI/InkWipe"`):
  - Property `_WipeProgress` (`0..1`): Animate từ `0 → 1` trong `0.18s` (ease-out) khi Hover nút hoặc mở Panel để tạo hiệu ứng **vệt mực quét chéo 12° có tia vàng đồng ở mép quét**.
  - Đã hỗ trợ sẵn `UNITY_UI_CLIP_RECT` và Stencil Masking cho ScrollRect.

---

## 4. Motion & Juice Spec (Bắt buộc dùng `Time.unscaledDeltaTime`)
> Quan trọng: Vì Pause Menu đặt `Time.timeScale = 0f`, **toàn bộ tween/animation UI phải chạy theo `Time.unscaledDeltaTime`**.

- **Main Menu Button Hover**:
  - `UI_Brush_Hover` animate `_WipeProgress`: `0 → 1` trong `0.18s` (`OutCubic`).
  - Text trượt sang phải `+10px` và đổi màu `AshMuted/BoneIvory → CinderWhite`.
  - `UI_Seal_Vermilion` fade `0 → 1` + scale `1.35 → 1.0` (`0.14s`, cảm giác đóng dấu triện dứt khoát!).
- **Button Click / Confirm**:
  - Scale punch nhẹ `1.0 → 0.96 → 1.0` (`0.10s`) + flash `ForgedGold` ngắn.
- **Panel Open / Close (Settings & Pause)**:
  - `CanvasGroup.alpha` `0 → 1` + trượt từ `-24px` về `0` trong `0.22s` (`OutQuart`).
- **Keybind Listening State**:
  - Ô `UI_Keycap_Frame` nhấp nháy viền `VermilionEmber ↔ ForgedGold` theo nhịp `sin(unscaledTime * 6f)`, hiện chữ `"NHẤN PHÍM..."` / `"PRESS ANY KEY..."`, bấm `Esc` để hủy an toàn.

---

## 5. Kiến Trúc Đồng Bộ Với Repo Nhóm (`ChuongNguyenNHC/Zenith`)

1. **Không phá 11 bài test trong `ZenithPlayModeTests.cs`**:
   - Hiện tại `ZenithPlayModeTests.LoadShowcaseScene()` gọi `SceneManager.LoadSceneAsync(0)`.
   - Khi thêm `Assets/Scenes/MainMenu.unity` vào `BuildSettings` index `0`, PHẢI cập nhật dòng đó sang `SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single)` để toàn bộ PlayMode Tests tiếp tục pass 100%.
2. **Tương thích động với Issue `#15` (`khangdepzaivodich`)**:
   - Đọc danh sách action trực tiếp từ `InputActionAsset` (`Assets/InputSystem_Actions.inputactions`, map `"Player"`), dùng `InputActionRebindingExtensions.PerformInteractiveRebinding()` và lưu/nạp JSON qua `SaveBindingOverridesAsJson()` / `LoadBindingOverridesFromJson()`.
   - Khi `#15` thêm action mới (`Parry`, `Dodge`, `Skill1..`, `Item1..4`, `Inventory`), màn Keybinds **tự động nhận diện** mà không cần sửa code UI.
3. **Hook âm thanh cho Issue `#6`**:
   - Mọi tương tác UI gọi thông qua `UIAudioHooks` (Static/Singleton event hoặc `ScriptableObject` channel: `PlayHover()`, `PlayClick()`, `PlayBack()`, `PlayTabSwitch()`, `PlaySliderTick()`, `PlayRebindComplete()`). Nếu chưa gán `AudioClip` thì im lặng an toàn, không báo lỗi NullReference.
4. **Cầu nối cho `ThirdPersonCamera.cs`**:
   - Expose 1 method gọn trong `ThirdPersonCamera.cs`: `ApplySettings(float sensX, float sensY, bool invertY, bool cameraShakeEnabled)` và tự đăng ký event `GameSettingsService.OnSettingsChanged` trong `OnEnable/OnDisable` (giữ nguyên giá trị mặc định cũ để test không đổi hành vi).
5. **Song ngữ Việt / Anh (`VI` / `EN`)**:
   - Hệ thống `LocalizationService` gọn nhẹ đọc từ bảng key-value (JSON hoặc static dictionary + ScriptableObject), bắn event `OnLanguageChanged`, component `LocalizedTMPText` gắn lên mọi `TextMeshProUGUI` để đổi ngôn ngữ tức thì ngay trong màn Settings mà không cần reload scene.
