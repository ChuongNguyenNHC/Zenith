# PLAN — Nâng cấp World Building & Level Design (Stage 1: Mountain Forest)

> Trạng thái: **KẾ HOẠCH, chưa thực thi.** Làm SAU khi rework xong Zone 4 / 5 / 6 (ánh sáng, bỏ tre, cỏ, đá, đèn đường như Zone 1–3).
> Quy tắc xuyên suốt: **không sửa/di chuyển/xóa thứ user đã tự chỉnh trong scene**, không chạy lại các script `Stage1*Setup.Apply()` cũ; mọi thứ mới đặt trong container riêng (`ZoneX_...`) và làm theo kiểu additive. Luôn tôn trọng `_ZenithEditModeFreeze` (Scene View đứng im).

---

## 1. Chẩn đoán: vì sao map "chưa thỏa mãn"

Số liệu lấy từ scene hiện tại (đã kiểm tra):

| Quan sát | Hệ quả |
|---|---|
| **Mọi zone cùng một khuôn:** 1 bãi tròn + 3 camp × 3 quái (Zone 6 là boss) + 1 công trình + 1–2 rương | Chơi đến Zone 3 là đoán trước được Zone 4–5. Không có nhịp "căng → nghỉ → bất ngờ". |
| **6 zone là 6 lòng chảo cô lập**, nối nhau bằng 7 "pass" một chiều | Không có vòng lặp/đường tắt (kiểu Souls/Wukong), không có cảm giác "ồ, mình quay lại chỗ cũ bằng đường khác". |
| **Chỉ có 4 waystone** (Zone 1, 2, 4, 5). **Zone 3 không có**, đường dài Zone 2→3→4 không có điểm nghỉ | Tiến trình khó chịu, chết là chạy lại xa. |
| **Không có NPC/thương nhân/sự kiện** (0 đối tượng tên npc/merchant/shop; chỉ có `MasterNpcInteractable` ở nhà sư phụ) | Thế giới "chết", không có lý do dừng lại ngoài đánh quái. |
| **Âm thanh môi trường gần như không có** (Assets/Audio chỉ có BGM boss/menu, combat, UI; 14 AudioSource trong scene) | Map đẹp mà "câm" — mất 50% cảm giác nhập vai. |
| **Camp đều là vòng tròn + quái đứng sẵn**; chỉ 1 loại gặp quái (đứng chờ) | Không có phục kích, tuần tra, elite/mini-boss, quái trên cao bắn xuống... |
| **Địa hình lòng chảo phẳng**, vành núi cắt ngang, tỉ lệ cây/người chưa "đại ngàn" (cây TB 9.4m vs người 2.05m) | Thiếu cảm giác hùng vĩ, thiếu "reveal" (đứng chỗ cao nhìn thấy đích đến). |
| **Landmark không đọc được từ xa** (nhiều công trình cùng màu/hình khối thấp) | Người chơi không có "điểm mốc" để tự định hướng/khám phá. |
| **Chưa có kể chuyện bằng môi trường** (chỉ có props rải) | Không có lý do/ký ức cho từng nơi. |

---

## 2. Nguyên tắc thiết kế (Design Pillars)

1. **Mỗi zone có 1 "câu chuyện" + 1 "màu/ánh sáng" + 1 "trò chơi riêng"** (không dùng chung khuôn).
2. **Thấy trước – đi tới – được thưởng:** luôn có landmark nhìn từ xa → đường đi hơi vòng → phần thưởng/kinh ngạc ở cuối.
3. **Nhịp độ:** căng (chiến đấu) → thở (cảnh đẹp/NPC/checkpoint) → bất ngờ (phục kích/elite/bí mật).
4. **Vòng lặp & đường tắt:** về cuối mỗi chặng mở 1 lối tắt quay về waystone cũ.
5. **Mọi thứ phải hợp style low-poly stylized hiện tại** (KayKit / SimpleNaturePack / Nicrom LPW / Stylized Rocks) — không đưa asset realistic vào.

---

## 3. Các hạng mục (xếp theo hiệu quả ÷ công sức)

### A. Nhịp độ & luồng người chơi (Level Flow) — **ưu tiên cao nhất, 0 asset mới**
- **A1. Vẽ đường cong cường độ cho 6 zone** (file `docs/pacing.md`): mỗi zone có "mood", độ khó, tài nguyên (hồi máu, rương) và 1 "set-piece".
- **A2. Thêm waystone Zone 3** (giữa Khách Điếm và cổng Pass 3→4) và 1 waystone ở chân bậc thang Pass 4→6 (trước boss). Hiện chỉ 4 waystone → thành 6.
- **A3. Đường tắt (shortcut loop):**
  - Zone 3 → Zone 2: cổng gỗ một chiều mở từ phía Zone 3 (cần kéo cần gạt/đạp chốt) → gần waystone Zone 2.
  - Zone 5 → Zone 1 (Cầu Đông): cầu dây/thang thả xuống từ Zone 5 nối về Zone 1.
  - Zone 6 → waystone trước boss: cổng bậc thang mở sau khi vượt qua.
  - (Dùng prop/cổng sẵn có: `door`, `door_gate`, `wall_gate*` của KayKit Dungeon + Chinese_Teahouse.)
- **A4. Giảm "khuôn 3×3":** đổi cấu trúc camp theo zone (xem mục D).

### B. Địa hình & cảm giác hùng vĩ (Scale & Verticality)
(Đã đề xuất ở lượt trước — gộp vào plan chính thức.)
- **B1. Cây khổng lồ (Monumental trees):** 15–20 cổ thụ cao 22–36m (gấp 12–18 lần người) đặt làm *landmark* (không rải ngẫu nhiên) — dùng LPW/SNP trees scale lớn + `Stage1_AutumnAccentTreeWind` cho 1–2 cây "thần mộc" mỗi zone.
- **B2. Tháp đá kiểu Hoàng Sơn/Trương Gia Giới:** xếp chồng `Stylized Rocks` scale 10–35m trên vành núi phẳng y≈21m, cao thêm 30–55m; thông mọc trên đỉnh.
- **B3. Thác nước (2–3 cái):** thác Hồ Ngọc (Zone 1, đổ xuống `Zone1_JadePondWater`), thác Suối Trúc (Zone 4), thác khe núi (Zone 2/3 gần rương). Cần shader mới `Zenith_StylizedWaterfall_URP` (tôn trọng `_ZenithEditModeFreeze`) + particle sương.
- **B4. Lối leo / đài vọng cảnh:** 2–3 mỏm đá có bậc đá + 1 phần thưởng (rương/đèn/miếu) để người chơi chủ động leo lên ngắm map. *Không nắn lại mesh terrain* (tránh vỡ collider/cỏ/đèn đã chỉnh).
- **B5. "Reveal shot" mỗi zone:** 1 vị trí cổng/đèo nơi camera nhìn thấy đích kế tiếp (ví dụ từ Pass 3→4 thấy Cổ Tự Nguyệt Môn sáng đèn). Đặt landmark phát sáng (đèn lồng đỏ/lửa) ở điểm nhìn.

### C. Kể chuyện bằng môi trường (Environmental Storytelling)
Mỗi zone 1 "câu chuyện" gồm 3 mảnh (xa → gần → chi tiết):
| Zone | Câu chuyện đề xuất | Props / cảnh |
|---|---|---|
| 1 Nhà Sư Phụ | Nơi tu luyện bị bọn cướp quấy | Mô hình tập luyện, hàng rào gãy, vết cháy, lá cờ môn phái bị xé |
| 2 Trà Quán | Trà quán cạnh đường thương mại bị bỏ hoang vì phục kích | Xe hàng đổ, hàng hóa vương vãi, xác ngựa/ bao tải, dấu máu |
| 3 Khách Điếm đá | Trạm gác bỏ hoang, quân canh phản loạn | Cờ quân, giá binh khí, giường trại, rương quân nhu |
| 4 Cổ Tự Nguyệt Môn | Đạo tràng cổ đang bị chiếm | Tượng đá, chuông, lư hương, bia khắc, hàng đèn lồng |
| 5 Lầu Canh Đỉnh Thông | Tiền đồn canh giữ lối lên đỉnh | Pháo đài, tháp canh, giá cung nỏ, lửa báo động |
| 6 Đỉnh Boss | Bàn thờ cổ của hung thần | Cột đá nứt, ánh sáng bất thường, vòng đá |
- Làm bằng **bố cục cảnh** (3–5 prop/cụm, có hướng), không rải đều.
- Mỗi zone thêm **1 "tờ giấy/bia ký"** (prop + text ngắn) để kể lore — có thể gắn vào hệ thống tương tác hiện có (`LootChest`/`MasterNpcInteractable`).

### D. Chiến đấu như một phần của thế giới (Encounter Design)
Hiện: mỗi camp 3 quái đứng sẵn. Đề xuất đa dạng hoá (tất cả dùng prefab quái đã có):
- **D1. Phục kích (Ambush):** quái ẩn sau cây/tường, xuất hiện khi người chơi đi qua 1 trigger (Zone 2 `NorthPassAmbush`, Zone 5 rừng thông).
- **D2. Tuần tra (Patrol):** 1–2 quái đi theo đường định sẵn giữa 2 điểm (Zone 3–4–5).
- **D3. Elite/mini-boss tuỳ chọn:** 1 quái mạnh ở nhánh phụ có rương xịn (Zone 3 vườn sau, Zone 5 chân tháp canh).
- **D4. Quái trên cao:** cung thủ/nỏ trên vách hoặc tháp canh (Zone 4–5), buộc người chơi dùng địa hình.
- **D5. Khu an toàn:** mỗi zone ít nhất 1 chỗ không có quái (waystone + view đẹp) để "thở".
- **D6. Giảm tính trùng lặp tên:** tên camp/quái theo câu chuyện zone.

### E. Tương tác & phần thưởng (Interactables & Rewards)
- **E1. Vật phẩm tương tác nhỏ:** bia ký (lore), chuông (gõ), đèn lồng thắp (bật sáng 1 vùng), cần gạt (mở cổng tắt). Tái dùng prefab Chinese_Teahouse / Wuxia_Inn / KayKit.
- **E2. Thương nhân/NPC phụ:** 1 NPC bán/đổi đồ ở Zone 2 (trà quán) và 1 ở Zone 4/5 → có lý do dừng lại. Tận dụng `MasterNpcInteractable` làm mẫu.
- **E3. Rương có "dẫn dụ":** mỗi rương ẩn có dấu hiệu (ánh sáng, chim, đèn, vết chân) và rủi ro (quái canh/bẫy) — hiện 9 rương, giữ nguyên chỗ nhưng thêm dấu hiệu dẫn tới.
- **E4. Collectible nhẹ:** 3–5 "bia/lọ" rải theo zone cho vòng khám phá (mở thưởng nhỏ).

### F. Ánh sáng, thời tiết & tâm trạng theo zone (Atmosphere)
Hiện có: 1 Volume, `MountainSkyFillLight`, 6 `ValleyMist`, `LivingWorldAtmosphere`, `MountainMistClouds`.
- **F1. Mood riêng mỗi zone** (cùng 1 skybox, thay đổi Local Volume + màu fog/đèn):
  - Z1 xanh sáng ấm (khởi đầu, dễ chịu) → Z2 vàng chiều → Z3 cam hoàng hôn → Z4 xanh ngọc/sương trăng → Z5 xanh lạnh gió → Z6 đỏ/đen u ám.
- **F2. Local Post-Processing Volume theo zone** (blend ở pass) — làm sau khi rework Z4–6.
- **F3. God rays/sương cục bộ** quanh landmark (tháp, thác, cổ thụ) — đã có light rays trong render, thêm cục bộ.
- **F4. Thời tiết nhẹ:** gió + lá rơi (đã có `LeavesFallEffect`) thêm mưa nhẹ/tuyết bụi ở Z5–Z6 (particle, không đổi gameplay).

### G. Âm thanh môi trường (Audio) — **hiệu quả cao nhất cho cảm giác nhập vai**
Thêm (cần asset âm thanh mới, nên dùng CC0 / free):
- **G1. Ambience loop theo zone** (AudioSource 3D + trigger volume cross-fade): gió núi, suối, côn trùng/ve, chim, tiếng lửa, chuông gió.
- **G2. Tiếng suối/thác/hồ** gắn vào `Zone1_JadePondWater`, thác nước, `BambooBrookWater`.
- **G3. Footstep theo bề mặt** (đất/cỏ/đá/gỗ/nước) — dựa trên splat map/collider tag.
- **G4. Nhạc nền theo zone** (hiện chỉ có BGM_MainMenu + Boss P1/P2): 1 track khám phá + 1 track combat nhẹ.
- Nguồn gợi ý (free): Freesound (CC0), Kenney Audio (CC0), Pixabay Audio.

### H. Bố cục & "đọc được" (Composition & Readability)
- **H1. Quy tắc 3 lớp (3-layer rule):** tiền cảnh (cỏ, đá nhỏ) / trung cảnh (cây, công trình) / hậu cảnh (núi, thác, mây) cho mọi góc nhìn chính.
- **H2. Đường dẫn mắt (leading lines):** đèn lồng, cờ, lá cờ đỏ, hàng đá dọc theo đường → luôn có cái để đi theo (đã có đèn dọc đường Z1–Z3, làm tương tự Z4–Z6).
- **H3. Silhouette landmark:** mỗi zone 1 hình bóng độc nhất từ xa (cổ thụ đỏ Z1, tháp đá Z2, tháp gác Z3, chùa/cổng nguyệt Z4, tháp canh Z5, đài đá Z6).
- **H4. Kiểm soát độ dày cây:** rừng "đặc" chỉ ở hai bên đường; khoảng trống có chủ đích (cánh đồng hoa, bãi đá) — tránh rải cây đều khắp map.
- **H5. Khoảng trống có mục đích:** mỗi khoảng trống lớn phải có 1 điểm nhấn (tảng đá lớn, cây đơn, giếng, xác xe).

### I. Công cụ / kỹ thuật (Tooling & Perf)
- **I1. Đóng gói nhóm lại** thành script `Stage1WorldPass` (additive, idempotent, không chạy lại script cũ).
- **I2. Checklist QA tự động** trước khi bàn giao 1 zone: collider hitbox thừa, vật thể xuyên nhau, đèn lệch tay ngang, nước lơ lửng, cỏ trống, bóng tối quá — dùng raycast + ảnh chụp tự động (đã có quy trình).
- **I3. Ngân sách hiệu năng:** giữ SRP Batcher, cỏ dạng chunk mesh (đã có), LOD/culling cho cây khổng lồ, giới hạn đèn point realtime ≤ 6 trong tầm nhìn.

---

## 4. Asset đề xuất (phải hợp style low-poly stylized hiện tại)

> Kiểm tra giấy phép từng gói trên trang gốc trước khi dùng. User tự import, mình sẽ dùng sau.

| Mục đích | Asset | Giấy phép / giá | Hợp style? |
|---|---|---|---|
| Cây/bụi/đá/hoa đa dạng, cổ thụ | **Quaternius – Stylized Nature MegaKit** | CC0 (miễn phí) | Rất hợp (low-poly vẽ tay, Ghibli) |
| Bổ sung cây/đá/cỏ | **KayKit – Forest Nature Pack** | Free | Rất hợp (cùng họ KayKit Dungeon đã dùng) |
| Props thiên nhiên đơn giản | **Kenney – Nature Kit** | CC0 | Hợp (đơn giản, dễ phối màu) |
| Công trình Á Đông (cổng torii, đèn đá, cầu, mái chùa) | Tìm trên itch.io / Unity Asset Store: "Stylized Torii", "Japanese low poly", "Asian temple low poly" | Free/trả phí tuỳ gói | **Chọn bản low-poly flat/hand-painted**, tránh realistic |
| Hiệu ứng/âm thanh | Freesound (CC0), Kenney Audio (CC0) | Free | — |
| Thác nước (nếu không tự làm shader) | Tìm "Stylized waterfall URP" free trên Asset Store | Tuỳ | Kiểm tra hợp URP |
| Quân trại/xe/ngựa/cờ | **KayKit Medieval Hexagon / Adventurers** + Quaternius Medieval Village (CC0) | Free/CC0 | Hợp |

> **Ưu tiên cài trước:** *Quaternius Stylized Nature MegaKit* + *KayKit Forest Nature Pack* (đa dạng thực vật/đá, tăng quy mô cổ thụ) và **một gói âm thanh môi trường CC0**.

---

## 5. Lộ trình đề xuất (sau khi rework xong Zone 4–6)

| Giai đoạn | Nội dung | Phụ thuộc |
|---|---|---|
| **P0** | Rework Zone 4/5/6 (ánh sáng, bỏ tre, cỏ, đá, đèn đường) | — (user đang làm) |
| **P1 – Khung gameplay** | A1–A3 (pacing doc, waystone Zone 3 + trước boss, 3 đường tắt), D1–D5 | Không cần asset mới |
| **P2 – Quy mô & hùng vĩ** | B1–B5 (cây khổng lồ, tháp đá, thác nước, lối leo, reveal) | Có thể cần MegaKit/KayKit Forest |
| **P3 – Kể chuyện & thưởng** | C, E (props theo câu chuyện, bia ký, NPC, rương dẫn dụ) | Asset Á Đông (tuỳ chọn) |
| **P4 – Hồn của thế giới** | F + G (mood theo zone, ambience, footstep, nhạc zone) | Gói audio CC0 |
| **P5 – Hoàn thiện** | H, I (composition pass, QA, perf) | — |

Mỗi giai đoạn kết thúc bằng: ảnh chụp kiểm tra, số liệu raycast (collider/xuyên vật), scene lưu sạch (`isDirty=false`, `_ZenithEditModeFreeze=1`).

---

## 6. Câu hỏi cần user chốt trước khi bắt đầu
1. Độ ưu tiên: **gameplay flow (P1)** hay **hùng vĩ thị giác (P2)** làm trước?
2. Có muốn **thêm NPC/thương nhân** (cần thêm UI mua bán) hay chỉ giữ NPC sư phụ?
3. Bạn sẽ import **Quaternius MegaKit / KayKit Forest / gói audio** hay dùng asset hiện có?
4. Thác nước: tự viết shader (không asset) hay dùng asset ngoài?
5. Có muốn thêm **thời tiết/ban ngày–đêm** hay giữ 1 mốc ánh sáng cố định?
