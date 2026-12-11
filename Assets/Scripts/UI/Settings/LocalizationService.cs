using System.Collections.Generic;

public static class LocalizationService
{
    public static event System.Action OnLanguageChanged;
    static string published;
    public static void PublishLanguage(string code)
    {
        if (code == published) return;
        published = code;
        OnLanguageChanged?.Invoke();
    }
    static readonly Dictionary<string, (string vi, string en)> Words = new()
    {
        ["cinematicBossName"] = ("NHAM MA", "MAGMA TITAN"),
        ["cinematicBossTitle"] = ("Hộ Vệ Hỏa Ngục", "Warden of the Crucible"),
        ["cinematicSeal"] = ("HẠ GỤC", "VANQUISHED"),
        ["cinematicBreak"] = ("PHÁ GIÁP!", "GUARD BREAK!"),
        ["play"] = ("BẮT ĐẦU", "PLAY"),
        ["bossName"] = ("NHAM MA", "MAGMA TITAN"),
        ["bossTitle"] = ("Hộ Vệ Hỏa Ngục", "Warden of the Crucible"),
        ["bossPhase"] = ("PHASE II — HỎA NGỤC BÙNG CHÁY", "PHASE II — INFERNO UNLEASHED"),
        ["critCounter"] = ("CHÍ MẠNG!", "CRITICAL!"),
        ["bossBreak"] = ("VỠ TƯ THẾ", "STRUCTURE BROKEN"),
        ["bossWin"] = ("CHIẾN THẮNG", "VICTORY"),
        ["bossLoss"] = ("THẤT BẠI", "DEFEAT"),
        ["bossRetry"] = ("THỬ LẠI", "RETRY"),
        ["settings"] = ("CÀI ĐẶT", "SETTINGS"),
        ["quit"] = ("THOÁT", "QUIT"),
        ["pause"] = ("TẠM DỪNG", "PAUSED"),
        ["resume"] = ("TIẾP TỤC", "RESUME"),
        ["menu"] = ("MÀN HÌNH CHÍNH", "MAIN MENU"),
        ["back"] = ("QUAY LẠI", "BACK"),
        ["confirm"] = ("XÁC NHẬN", "CONFIRM"),
        ["reset"] = ("ĐẶT LẠI MẶC ĐỊNH", "RESET DEFAULTS"),
        ["listen"] = ("NHẤN PHÍM…", "PRESS ANY KEY…"),
        ["gameplay"] = ("Lối chơi", "Gameplay"),
        ["controls"] = ("Điều khiển", "Controls"),
        ["audio"] = ("Âm thanh", "Audio"),
        ["video"] = ("Hiển thị", "Video"),
        ["language"] = ("Ngôn ngữ", "Language"),
        ["sensX"] = ("Độ nhạy ngang", "Horizontal sensitivity"),
        ["sensY"] = ("Độ nhạy dọc", "Vertical sensitivity"),
        ["invert"] = ("Đảo chuột dọc", "Invert Y-Axis"),
        ["shake"] = ("Rung camera", "Camera shake"),
        ["master"] = ("Âm lượng tổng", "Master volume"),
        ["bgm"] = ("Nhạc nền", "Music"),
        ["sfx"] = ("Hiệu ứng", "Sound effects"),
        ["mode"] = ("Chế độ màn hình", "Display mode"),
        ["resolution"] = ("Độ phân giải", "Resolution"),
        ["quality"] = ("Chất lượng", "Quality"),
        ["vsync"] = ("Đồng bộ dọc", "VSync"),
        ["hudScale"] = ("Tỉ lệ HUD", "HUD scale"),
        ["window"] = ("Cửa sổ", "Windowed"),
        ["full"] = ("Toàn màn hình", "Fullscreen"),
        ["borderless"] = ("Không viền", "Borderless"),
        ["Move"] = ("Di chuyển", "Move"),
        ["Attack"] = ("Đánh thường", "Light Attack"),
        ["Sprint"] = ("Chạy (Đè)", "Sprint (Hold)"),
        ["SprintToggle"] = ("Chạy (Bật/Tắt · Đè)", "Sprint (Toggle/Hold)"),
        ["Dodge"] = ("Né đòn", "Step-Dodge"),
        ["ParryGuard"] = ("Đỡ / Phản đòn (Parry)", "Guard / Parry"),
        ["LockOn"] = ("Khóa mục tiêu", "Lock-On Target"),
        ["Interact"] = ("Tương tác", "Interact"),
        ["Inventory"] = ("Mở túi đồ", "Inventory"),
        ["Skill1"] = ("Kỹ năng 1 (Lên gối)", "Skill 1 (Knee Strike)"),
        ["Skill2"] = ("Kỹ năng 2 (Chỏ xoay)", "Skill 2 (Spin Elbow)"),
        ["Skill3"] = ("Kỹ năng 3 (Quét trụ)", "Skill 3 (Front Sweep)"),
        ["Skill4"] = ("Kỹ năng 4 (Đá chẻ)", "Skill 4 (Axe Kick)"),
        ["Skill5"] = ("Kỹ năng 5 (Chặt chỏ)", "Skill 5 (Elbow Chop)"),
        ["Skill6"] = ("Kỹ năng 6 (Đấm ngược)", "Skill 6 (Back Fist)"),
        ["Skill7"] = ("Kỹ năng 7 (Thượng quyền)", "Skill 7 (Rising Fang)"),
        ["Skill8"] = ("Kỹ năng 8 (Tụ khí)", "Skill 8 (Focus Surge)"),
        ["Item1"] = ("Vật phẩm 1 (Thảo dược)", "Item 1 (Poultice)"),
        ["Item2"] = ("Vật phẩm 2 (Trà định thần)", "Item 2 (Focus Tea)"),
        ["Item3"] = ("Vật phẩm 3 (Thiết bố sam)", "Item 3 (Iron Tonic)"),
        ["Item4"] = ("Vật phẩm 4 (Phi tiêu)", "Item 4 (Kunai)"),
        ["Jump"] = ("Nhảy", "Jump"),
        ["Next"] = ("Kế tiếp", "Next"),
        ["Previous"] = ("Trước đó", "Previous"),
        ["Crouch"] = ("Né đòn (Phụ)", "Dodge (Alt)"),
        ["up"] = ("tiến", "forward"),
        ["down"] = ("lùi", "backward"),
        ["left"] = ("trái", "left"),
        ["right"] = ("phải", "right"),

        // Dojo Boss Portal
        ["portalName"] = ("HỎA NGỤC ĐÀI", "CRUCIBLE GATE"),
        ["portalSubtitle"] = ("Lãnh địa Nham Ma", "Magma Titan Sanctuary"),
        ["portalChallenge"] = ("Khiêu chiến Nham Ma", "Challenge Lava Boss"),

        // Master SuFu NPC
        ["npcMasterName"] = ("Sư phụ", "Master SuFu"),
        ["npcMasterSpeaker"] = ("SƯ PHỤ", "MASTER SUFU"),
        ["npcSpeak"] = ("Nói chuyện", "Speak"),
        ["npcGreeting"] = ("Võ đạo vô biên, tâm tĩnh thì chiêu mới sắc. Hôm nay con đến tìm ta để lĩnh hội võ học hay tôi luyện phụ kiện?", "Martial mastery knows no bounds; only a still mind sharpens every strike. Have you come to learn techniques or temper your relics?"),
        ["npcLearnSkill"] = ("Học skill", "Learn Skills"),
        ["npcUpgradeRelic"] = ("Nâng phụ kiện", "Temper Relics"),
        ["npcAskStory"] = ("Hỏi chuyện Thiên Đỉnh", "Ask about Zenith"),
        ["npcStoryContinueHint"] = ("[Space / Chuột] Tiếp tục   ·   [Esc] Đóng", "[Space / Click] Continue   ·   [Esc] Close"),
        ["npcStoryPage1"] = ("Con đã thấy bầu trời trên đỉnh núi rồi chứ? Mặt trời ngừng giữa Thiên Đỉnh, khiến hoàng hôn không thể buông xuống.", "Have you seen the sky above the peaks? The sun halted at its zenith, refusing to sink toward dusk."),
        ["npcStoryPage2"] = ("May mắn tán rừng thung lũng này còn che chở cho ta khỏi Liệt Nhật. Nhưng sâu dưới những trụ đá hắc diện bên dưới, mạch lửa đã bắt đầu cựa mình.", "The deep valley canopy still shields us from the scorching Sunburn. Yet far beneath split obsidian pillars, embers are waking in the dark."),
        ["npcStoryPage3"] = ("Đừng vội bước vào làn sương đỉnh núi tay không. Khắp sơn trang còn cất giấu nhiều cổ vật đồng và tràng hạt giúp ổn định hơi thở trước kẻ canh giữ.", "Do not step into the mountain mist empty-handed. Ancient bronze relics and beads hidden across this valley will steady your stance against what waits below."),
        ["npcStoryPage4"] = ("Hãy cầm lấy Cuộn Trúc và Ngọc Bội Thanh Tâm này. Khi sẵn sàng, cứ tìm ta luyện thêm chiêu thức rồi hãy tiến về Hỏa Ngục Đài.", "Take this Bamboo Scroll and Jade Serenity Pendant. Whenever you are ready, train your martial arts with me—then seek the Crucible Gate."),
        ["npcGuidanceNeedEquip"] = ("Ngọc bội ta vừa trao đang nằm trong [Tab → Phụ Kiện]. Hãy đeo nó vào rồi tìm thêm các rương cổ vật quanh thung lũng.", "The pendant I gave you rests in [Tab → Relics]. Attune it first, then seek the hidden relic chests across the valley."),
        ["npcGuidanceNeedChest"] = ("Khí tức cổ vật vẫn còn vang vọng gần khu rừng và trà thất cũ. Hãy mở ít nhất một rương cổ vật và luyện thế phản đòn [Chuột phải] trước khi lên đường.", "Resonance still lingers near the old woods and ruins. Open at least one relic chest and sharpen your deflect [RMB] before ascending."),
        ["npcGuidanceReadyBoss"] = ("Hơi thở và kình lực của con đã vững hơn nhiều. Con đường sâu trong làn sương dẫn thẳng tới Hỏa Ngục Đài — hãy cẩn trọng trước Nham Ma.", "Your breath and stance have grown steady. Follow the path deeper into the mist toward the Crucible Gate—and beware the Magma Titan."),
        ["npcGuidanceAfterBoss"] = ("Con đã hạ được Nham Ma và mang về mảnh Nhật Quỹ Đồng... Bước ra khỏi tán rừng, Liệt Nhật sẽ thiêu đốt không một bóng râm. Hãy luôn tìm bóng mát dọc hẻm núi.", "You felled the Magma Titan and returned with the cracked Bronze Sundial... Beyond the forest canopy, Sunburn strikes without mercy. Seek every pocket of shade on the ridge."),
        ["npcLearnSkillLine"] = ("Chiêu thức không chỉ nằm ở sức mạnh, mà ở nhịp thở và thời điểm. Con hãy chọn môn võ muốn lĩnh hội.", "True technique lies not in brute force, but in breath and timing. Choose the martial art you wish to master."),
        ["npcUpgradeRelicLine"] = ("Ngọc bội, hộ uyển hay ấn ký đều ẩn chứa linh khí. Hãy đưa phụ kiện của con đây, ta sẽ giúp tôi luyện thêm uy lực.", "Pendants, bracers, and sigils each harbor latent spirit. Present your relics, and I shall temper their power."),
        ["npcBack"] = ("Quay lại", "Back"),
        ["pauseSave"] = ("LƯU GAME", "SAVE GAME"),
        ["pauseSaved"] = ("ĐÃ LƯU!", "SAVED!"),
        ["menuContinue"] = ("TIẾP TỤC", "CONTINUE"),
        ["menuNewGame"] = ("TRÒ CHƠI MỚI", "NEW GAME"),

        // Accessory Upgrade UI (Cường hóa phụ kiện)
        ["upgTitle"] = ("CƯỜNG HÓA PHỤ KIỆN", "TEMPER RELICS"),
        ["upgCatHeader"] = ("PHỤ KIỆN", "RELICS"),
        ["upgOwnedHeader"] = ("Hiện có", "Owned"),
        ["upgNeedHeader"] = ("Cần", "Cost"),
        ["upgHoldPrompt"] = ("GIỮ [Space] CƯỜNG HÓA", "HOLD [Space] TO TEMPER"),
        ["upgMaxed"] = ("ĐÃ ĐẠT CẤP TỐI ĐA", "MAX LEVEL REACHED"),
        ["upgMaxTag"] = ("CẤP TỐI ĐA", "MAX LEVEL"),
        ["upgNotEnough"] = ("KHÔNG ĐỦ NGUYÊN LIỆU", "INSUFFICIENT MATERIALS"),
        ["upgNotOwnedToast"] = ("Phụ kiện chưa mở khóa — hãy mở rương trong sân tập.", "Relic locked — open chests in the training dojo first."),
        ["upgLockedSlotSuffix"] = ("CHƯA MỞ KHÓA", "LOCKED"),
        ["upgUnlockFromChest"] = ("MỞ KHÓA TỪ RƯƠNG", "UNLOCK VIA CHEST"),
        ["upgEquipFmt"] = ("ĐEO [E] ({0}/{1})", "EQUIP [E] ({0}/{1})"),
        ["upgUnequipFmt"] = ("THÁO [E] ({0}/{1})", "UNEQUIP [E] ({0}/{1})"),
        ["upgNotOwnedShort"] = ("CHƯA MỞ", "LOCKED"),
        ["upgStone1"] = ("Huyền Thiết Thạch (Bậc I)", "Obsidian Ironstone (Tier I)"),
        ["upgStone2"] = ("Xích Hỏa Tinh (Bậc II)", "Scarlet Emberite (Tier II)"),
        ["upgStone3"] = ("Kim Đỉnh Thạch (Bậc III)", "Gilded Apex Stone (Tier III)"),
        ["upgTierLockedFormat"] = ("Mở khóa cấp {0}", "Unlocks at Lv.{0}"),
        ["upgTierUnlockedFormat"] = ("Cấp {0}", "Lv.{0}"),
        ["upgFooterHint"] = ("[E] Đeo / Tháo    ·    [Space / Chuột] Giữ cường hóa    ·    [A / D] Chuyển món    ·    [ESC] Quay lại", "[E] Equip / Unequip    ·    [Space / Click] Hold to Temper    ·    [A / D] Switch Relic    ·    [ESC] Back"),

        // 6 Relics (shared by AccessoryUpgradeUI & PlayerInventoryService)
        ["relic_jade_pendant_name"] = ("NGỌC BỘI THANH TÂM", "JADE SERENITY PENDANT"),
        ["relic_jade_pendant_slot"] = ("Phụ kiện  •  Tâm pháp", "Relic  •  Mindset"),
        ["relic_jade_pendant_desc"] = ("Miếng ngọc cổ khắc ấn chú tĩnh tâm, giúp người luyện võ giữ hơi thở trầm ổn và tối ưu nhịp ra chiêu trong liên hoàn quyền cước.", "An ancient jade talisman etched with calming runes, steadying the martial artist's breath and sharpening combo cadence."),
        ["relic_jade_pendant_p1_title"] = ("Thanh Tâm Quyết", "Serene Heart Mantra"),
        ["relic_jade_pendant_p1_note"] = ("Gia tăng trực tiếp uy lực của chuỗi đòn đánh thường và đòn kết liễu.", "Directly amplifies the impact of light combo chains and finishing strikes."),
        ["relic_jade_pendant_p2_title"] = ("Tịnh Khí Quy Nguyên", "Returning Breath"),
        ["relic_jade_pendant_p2_note"] = ("Mỗi đòn kết liễu chuẩn xác hồi lại một lượng nhỏ Tư Thế.", "Precision finishers restore a small amount of Structure on hit."),
        ["relic_jade_pendant_s1"] = ("Sát thương", "Damage"),
        ["relic_jade_pendant_s2"] = ("Phá giáp", "Guard Break"),

        ["relic_ember_bracer_name"] = ("HỘ UYỂN HỎA ẤN", "EMBER SEAL BRACER"),
        ["relic_ember_bracer_slot"] = ("Phụ kiện  •  Phản đòn", "Relic  •  Deflection"),
        ["relic_ember_bracer_desc"] = ("Bọc cổ tay tôi từ tro tàn núi lửa, tích tụ hỏa kình tại khớp tay để chấn lùi đối thủ ngay khoảnh khắc giao phong.", "Forearm guard forged in volcanic cinder, channeling ember force through the wrist to shock foes upon deflection."),
        ["relic_ember_bracer_p1_title"] = ("Hỏa Ấn Chấn", "Ember Shockwave"),
        ["relic_ember_bracer_p1_note"] = ("Đòn đỡ gạt chuẩn xác (Parry) gây thêm sát thương Tư Thế lên kẻ địch.", "Perfect Parries inflict bonus Structure damage against the attacker."),
        ["relic_ember_bracer_p2_title"] = ("Liệt Diễm Phản Kích", "Blazing Riposte"),
        ["relic_ember_bracer_p2_note"] = ("Sau khi Parry thành công, đòn phản công đầu tiên được cường hóa hỏa sát.", "After a successful Parry, the first counterattack deals empowered flame damage."),
        ["relic_ember_bracer_s1"] = ("Phản đòn", "Parry Force"),
        ["relic_ember_bracer_s2"] = ("Kháng đòn", "Guard Resist"),

        ["relic_tiger_beads_name"] = ("CHUỖI HẠT BẠCH HỔ", "WHITE TIGER BEADS"),
        ["relic_tiger_beads_slot"] = ("Phụ kiện  •  Hộ thân", "Relic  •  Warding"),
        ["relic_tiger_beads_desc"] = ("Tràng hạt gỗ trầm ngâm linh dược nhiều năm, giúp điều hòa khí huyết và nhanh chóng lấy lại thăng bằng sau va chạm.", "Aged agarwood prayer beads steeped in spirit herbs, harmonizing vitality and steadying poise after heavy impacts."),
        ["relic_tiger_beads_p1_title"] = ("Hổ Phách Hộ Thể", "Amber Aegis"),
        ["relic_tiger_beads_p1_note"] = ("Rút ngắn thời gian hồi phục Tư Thế (Structure) khi không bị trúng đòn.", "Shortens Structure recovery delay when avoiding incoming hits."),
        ["relic_tiger_beads_p2_title"] = ("Bạch Hổ Trấn Tâm", "White Tiger Poise"),
        ["relic_tiger_beads_p2_note"] = ("Khi Tư Thế vượt ngưỡng 80%, tự động giảm sát thương nhận vào trong 3 giây.", "When Structure exceeds 80%, reduces incoming damage for 3 seconds."),
        ["relic_tiger_beads_s1"] = ("Hồi Tư Thế", "Structure Regen"),
        ["relic_tiger_beads_s2"] = ("Sinh lực", "Max Vitality"),

        ["relic_void_sigil_name"] = ("ẤN KÝ VÔ CỰC", "VOID STEP SIGIL"),
        ["relic_void_sigil_slot"] = ("Phụ kiện  •  Thân pháp", "Relic  •  Agility"),
        ["relic_void_sigil_desc"] = ("Ấn ký cổ truyền của Sư phụ, giúp thân pháp nhẹ tựa hồng mao để luồn lách và tung đòn phản công chớp nhoáng.", "An ancestral master sigil granting feather-light footwork to slip attacks and lash out in an instant."),
        ["relic_void_sigil_p1_title"] = ("Vô Ảnh Bộ", "Shadowless Step"),
        ["relic_void_sigil_p1_note"] = ("Tăng sát thương đòn phản kích ngay sau khi né đòn thành công.", "Boosts counterattack damage immediately after a clean dodge or avoid."),
        ["relic_void_sigil_p2_title"] = ("Hư Không Trạm", "Void Riposte"),
        ["relic_void_sigil_p2_note"] = ("Né đòn hoàn hảo (Avoid) để lại tàn ảnh làm chậm nhịp đánh kế tiếp của địch.", "Perfect Avoid leaves an afterimage that briefly slows the enemy's next strike."),
        ["relic_void_sigil_s1"] = ("Phản kích", "Counter Dmg"),
        ["relic_void_sigil_s2"] = ("Bạo kích", "Crit Chance"),

        ["relic_thunder_ring_name"] = ("NHẪN LÔI ĐÌNH", "THUNDERCLAP RING"),
        ["relic_thunder_ring_slot"] = ("Phụ kiện  •  Tốc độ", "Relic  •  Velocity"),
        ["relic_thunder_ring_desc"] = ("Nhẫn đồng khắc vân sấm, kích thích kinh mạch giúp tốc độ xuất chiêu nhanh và dứt khoát hơn.", "Bronze ring engraved with storm-cloud motifs, surging meridians for crisper, faster strike execution."),
        ["relic_thunder_ring_p1_title"] = ("Lôi Động", "Thunder Pulse"),
        ["relic_thunder_ring_p1_note"] = ("Tăng nhẹ tốc độ vung đòn trong chuỗi liên hoàn 5-hit.", "Slightly accelerates swing speed across your 5-hit light combo."),
        ["relic_thunder_ring_p2_title"] = ("Kinh Lôi Tích Tụ", "Storm Finale"),
        ["relic_thunder_ring_p2_note"] = ("Đòn thứ 5 của chuỗi đánh nhẹ gây thêm chấn động diện hẹp.", "The 5th strike of your light combo unleashes a tight-radius shockwave."),
        ["relic_thunder_ring_s1"] = ("Tốc đánh", "Attack Speed"),
        ["relic_thunder_ring_s2"] = ("Sát thương", "Damage"),

        ["relic_iron_gourd_name"] = ("HỒ LÔ THIẾT MỘC", "IRONWOOD GOURD"),
        ["relic_iron_gourd_slot"] = ("Phụ kiện  •  Bền bỉ", "Relic  •  Fortitude"),
        ["relic_iron_gourd_desc"] = ("Hồ lô rèn từ gỗ thiết mộc cổ thụ, giúp giảm hao tổn Tư Thế khi đỡ các đòn đánh nặng từ Boss.", "A martial gourd carved from ancient ironwood, dampening Structure strain when guarding crushing Boss blows."),
        ["relic_iron_gourd_p1_title"] = ("Bất Động Sơn", "Unmovable Mountain"),
        ["relic_iron_gourd_p1_note"] = ("Giảm lượng Tư Thế bị mất khi giữ thế thủ (Guard).", "Reduces Structure loss while holding Guard."),
        ["relic_iron_gourd_p2_title"] = ("Thiết Mộc Phản Chấn", "Ironwood Rebound"),
        ["relic_iron_gourd_p2_note"] = ("Đỡ đòn nặng không bị đẩy lùi và phản lại 15% sát thương Tư Thế.", "Heavy blocks resist knockback and reflect 15% Structure damage."),
        ["relic_iron_gourd_s1"] = ("Giảm phá thế", "Guard Stability"),
        ["relic_iron_gourd_s2"] = ("Sinh lực", "Max Vitality"),

        // Sunburn (Stage 2: Xich Nhat Coc)
        ["sunburnLabel"] = ("NHẬT CHƯỚC", "SUNBURN"),
        ["sunburnScorchedBadge"] = ("DƯƠNG KHÍ", "SCORCHED"),
        ["sunburnOverheatBadge"] = ("CHÁY NẮNG", "SUNBURNED"),
        ["sunburnCooledBadge"] = ("THANH LƯƠNG", "COOLED"),
        ["sunExposedShort"] = ("NẮNG", "SUN"),
        ["sunShadeShort"] = ("RÂM", "SHADE"),
        ["solarFlareTelegraph"] = ("LIỆT NHẬT SẮP ĐẾN — TÌM BÓNG RÂM", "SOLAR FLARE INCOMING — SEEK SHADE"),
        ["solarFlareActive"] = ("LIỆT NHẬT ĐỈNH NGỌ", "SOLAR FLARE ACTIVE"),
        ["mirrorRotatePrompt"] = ("Xoay gương đồng", "Rotate Bronze Mirror"),
        ["mirrorName"] = ("GƯƠNG ĐỒNG CỔ", "BRONZE SUN MIRROR"),
        ["sunSealLocked"] = ("Phong ấn Liệt Nhật — chiếu ánh dương để mở", "Solar Seal — focus sunlight to unseal"),
    };

    public static bool TryGet(string key, out string value)
    {
        if (string.IsNullOrEmpty(key) || !Words.TryGetValue(key, out var pair))
        {
            value = key;
            return false;
        }
        value = GameSettingsService.Data?.languageCode == "en" ? pair.en : pair.vi;
        return true;
    }

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key) || !Words.TryGetValue(key, out var pair)) return key;
        return GameSettingsService.Data?.languageCode == "en" ? pair.en : pair.vi;
    }
}
