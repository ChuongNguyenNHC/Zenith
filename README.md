# ZENITH — Third-Person Martial Arts Action Game

> *Khi mặt trời dừng hẳn giữa Thiên Đỉnh, vùng sơn nguyên rực cháy — còn ý chí của người luyện võ chỉ có thể tôi luyện giữa ranh giới của mực đen và than hồng.*

**ZENITH** là trò chơi hành động võ thuật 3D góc nhìn thứ ba phong cách **Ink & Ember** (*thủy mặc & than hồng*), lấy cảm hứng từ nhịp chiến đấu đỡ gạt – phá thế dứt khoát của **SIFU** và **Sekiro**, phát triển trên nền tảng **Unity 6 (Universal Render Pipeline — URP, C#)**.

---

## 1. Yêu Cầu Hệ Thống (Requirements)

| Thành phần | Yêu cầu khuyến nghị |
| :--- | :--- |
| **Unity Engine** | **Unity 6000.6.7f1** (Unity 6, URP 17.x) |
| **Input System** | Unity New Input System (`com.unity.inputsystem`) |
| **Git LFS** | Bắt buộc (quản lý các tài nguyên hình ảnh `.png`, âm thanh `.mp3`/`.wav`, mô hình `.fbx`, tài liệu `.pdf`) |
| **Hệ điều hành** | Windows 10/11 (64-bit) *(hỗ trợ xuất bản Linux x64, macOS, WebGL, Android)* |
| **Phần cứng** | GPU hỗ trợ DirectX 11/12 hoặc Vulkan, tối thiểu 8 GB RAM |

---

## 2. Cài Đặt & Chạy Dự Án (Getting Started)

### Bước 1: Clone Repository & Tải Git LFS
```bash
git clone https://github.com/ChuongNguyenNHC/Zenith.git
cd Zenith
git lfs pull
```
*(Trên Windows nếu gặp lỗi chứng chỉ TLS khi tải LFS, chạy: `git -c http.sslbackend=openssl lfs pull`.)*

### Bước 2: Mở Dự Án Bằng Unity Hub
1. Mở **Unity Hub** ➔ **Add** ➔ **Add project from disk** và chọn thư mục `Zenith`.
2. Chọn đúng phiên bản Editor **Unity 6000.6.7f1** và mở dự án (chờ nạp tài nguyên lần đầu khoảng 1–3 phút).

### Bước 3: Chạy Game Trong Editor
1. Mở scene khởi đầu: `Assets/Scenes/MainMenu.unity`.
2. Nhấn **Play (`Ctrl + P`)** để trải nghiệm từ màn hình chính (Hỗ trợ *Trò chơi mới*, *Tiếp tục*, *Luyện tập* và *Cài đặt* song ngữ Việt/Anh).

### Bước 4: Xuất Bản Bản Dựng (Standalone Build)
- Trong Unity Editor, mở menu: **`Zenith` ➔ `Export Builds` ➔ `Windows x64 (PC & itch.io ZIP)`** (hoặc chạy CLI qua `ZenithMultiPlatformExporter.ExportWindowsFromCli`).
- Sản phẩm đầu ra được tạo tại `Builds/Windows_x64/Zenith.exe` và gói nén `Builds/Zenith_Windows_x64_itchio.zip` (mặc định 1920×1080, hỗ trợ đổi kích thước cửa sổ).

---

## 3. Các Màn Chơi Chính Thức (4 Shipped Scenes)

| Thứ tự | Scene | Vai trò |
| :---: | :--- | :--- |
| 0 | `Assets/Scenes/MainMenu.unity` | Màn hình chính, quản lý tiến trình lưu, luyện tập, cài đặt song ngữ VI/EN |
| 1 | `Assets/ZenithUnity.unity` | Đạo Quán Sư Phụ — luyện tập cơ bản, học tuyệt kỹ, cường hóa cổ vật |
| 2 | `Assets/Scenes/Stage1_MountainForest.unity` | Thượng Sơn Lâm — hành trình khám phá nhiều khu vực, cơ chế Nhật Chước, Waystone, rương báu và kẻ địch đa dạng |
| 3 | `Assets/Scenes/LavaBossArena.unity` | Hỏa Ngục Đài — đấu trường đối đầu trùm 2 giai đoạn với đoạn phim kết 3D |

---

## 4. Điều Khiển Cơ Bản (Controls)

*Toàn bộ phím bấm có thể tùy chỉnh lại trong mục **Cài đặt ➔ Điều khiển (Keybinds)**.*

| Phím bấm | Hành động | Mô tả |
| :--- | :--- | :--- |
| **W, A, S, D** *(hoặc mũi tên)* | Di chuyển | Di chuyển 8 hướng mượt mà theo góc nhìn camera |
| **Di chuyển chuột** | Xoay Camera | Camera góc nhìn thứ ba, hỗ trợ tùy chỉnh độ nhạy X/Y & đảo trục Y |
| **Space** | Nhảy | Nhảy vượt địa hình |
| **Left Shift** | Chạy nhanh / Né (Dodge) | Nhấn để né có khung bất tử, giữ để chạy nhanh (`Left Ctrl` để bật/tắt chạy) |
| **Chuột Trái (LMB)** | Tấn công | Tung chuỗi đòn võ thuật có Input Buffering, Hitstop và Soft-Lock mục tiêu |
| **Chuột Phải (RMB)** | Đỡ gạt (Parry) & Né tại chỗ (Avoid) | Nhấn đúng nhịp để phản đòn phá tư thế; giữ kết hợp gạt hướng để né đòn theo độ cao |
| **Chuột Giữa (MMB)** | Khóa mục tiêu (Lock-On) | Khóa camera vào mục tiêu đang giao tranh |
| **Q, F, G, H, Z, X, C, V** | Tuyệt kỹ (Skills) | Kích hoạt các chiêu thức võ học đã lĩnh hội từ Sư Phụ |
| **1 / 2 / 3 / 4** | Vật phẩm nhanh | Sử dụng nhanh Thảo dược, Trà hồi chiêu, Bùa Thiết Bố Sam, Phi tiêu 3D |
| **E** | Tương tác | Trò chuyện Sư Phụ, mở rương, thắp Đèn Lửa (Waystone), đi qua cổng chuyển cảnh |
| **Tab** | Hành trang (Inventory) | 4 thẻ: Cổ vật (đeo tối đa 2 món), Túi đồ, Võ học, Nhiệm vụ |
| **J** | Theo dõi nhiệm vụ | Ẩn/hiện nhanh bảng mục tiêu nhiệm vụ |
| **Esc** | Tạm dừng / Đóng bảng | Mở Pause Menu, lưu game thủ công hoặc hủy thay đổi chưa lưu trong Cài đặt |

---

## 5. Tính Năng Nổi Bật

1. **Chiến Đấu Đỡ Gạt – Phá Thế (Deflection & Structure Combat):**
   - Hệ thống **Sinh Lực (HP)** song hành cùng thanh **Tư Thế (Structure)**; đỡ gạt chuẩn nhịp (Parry) và né hoàn hảo (Avoid) mở cửa sổ phản kích chí mạng.
   - Đòn đánh có Input Buffering, Impact Frame Timing, Hitstop, hệ thống khóa mục tiêu và kẻ địch trang bị vũ khí, chiêu thức riêng biệt.
2. **Cơ Chế Nhật Chước (Sunburn & Cooling):**
   - Ánh nắng Thiên Đỉnh tích tụ nhiệt khi chiến đấu ngoài trời và tăng tốc trong đợt Liệt Nhật; ở ngưỡng cao giúp gia tăng uy lực nhưng kèm rủi ro áp lực tư thế/thiêu đốt.
   - Hệ thống hạ nhiệt tự nhiên và chủ động: trú bóng râm 1:1 theo vật thể, lội suối, đập vỡ bình nước tạo sóng nước 3D, ném phi tiêu hạ mái che nắng, hoặc đỡ gạt chuẩn nhịp trong giao tranh.
3. **Tiến Trình Võ Học, Cổ Vật & Đèn Lửa (Bonfire / Waystone):**
   - Lĩnh hội tuyệt kỹ võ học bằng Vàng và cường hóa 8 Cổ vật bằng Đá rèn tại Sư Phụ.
   - Hệ thống Đèn Lửa / Waystone cho phép hồi phục, đặt điểm hồi sinh an toàn và dịch chuyển nhanh giữa các điểm đã mở khóa.
4. **Phim Cắt Cảnh 3D Thời Gian Thực & Lưu Game Nguyên Tử:**
   - Mở màn 3D realtime tại Thượng Sơn Lâm và đoạn vĩ thanh 3D sau trận trùm (`ZenithRealtimeCutsceneDirector`).
   - Lưu/nạp tiến trình bằng JSON nguyên tử kèm bản sao lưu `.bak` (`ZenithSaveService`), hỗ trợ chuyển đổi song ngữ **Tiếng Việt / English** tức thời trên toàn bộ UI.
5. **Kiểm Thử Tự Động (Unity PlayMode & E2E Tests):**
   - Bộ test PlayMode bao phủ Combat, Boss Phase 2, Cutscene 3D, Bonfire/Waystone, Save/Load, Inventory, Sunburn và kiểm tra giao diện VI/EN (`Assets/Tests/PlayMode/`).

---

## 6. Cấu Trúc Dự Án & Tài Liệu

```text
Zenith/
├── Assets/
│   ├── Audio/              # Nhạc nền, hiệu ứng chiến đấu, giao diện & môi trường
│   ├── Characters/         # Mô hình 3D Humanoid, vật liệu & animation nhân vật/trùm
│   ├── Editor/             # Công cụ setup cảnh & xuất bản đa nền tảng (ZenithMultiPlatformExporter)
│   ├── Prefabs/            # Prefab nhân vật, kẻ địch, trùm, đạo cụ & UI
│   ├── Resources/          # VFX, âm thanh gameplay & minh họa giao diện
│   ├── Scenes/             # MainMenu.unity, Stage1_MountainForest.unity, LavaBossArena.unity
│   ├── Scripts/            # Mã nguồn gameplay (Player, Combat, Enemy, Sunburn, Bonfire, Inventory, UI, Audio)
│   ├── Shaders/            # Shader URP tùy chỉnh (Sunburn aura, nước, soft particle)
│   ├── Tests/PlayMode/     # Bộ kiểm thử PlayMode & E2E
│   └── ZenithUnity.unity   # Scene Đạo Quán Sư Phụ
├── Docs/
│   ├── BaoCao_DoAn_Zenith.pdf          # Báo cáo đồ án
│   ├── GDD_Zenith_IndieGameAcademy.pdf # Tài liệu thiết kế game (GDD)
│   ├── Slide_BaoCao_Zenith.pptx        # Slide thuyết trình bảo vệ
│   └── HUONG_DAN_ZENITH.txt            # Hướng dẫn cài đặt & chơi nhanh
└── ProjectSettings/        # Cấu hình Unity 6 & Build Settings (4 scene chính thức)
```

---

## 7. Nhóm Phát Triển & Giấy Phép

- **Dự án đồ án Lập trình Game (HCMUE):** Phát triển bởi nhóm **ZENITH** (`ChuongNguyenNHC`, `nmdai679`, `khangdepzaivodich`).
- **Giấy phép:** MIT License.
