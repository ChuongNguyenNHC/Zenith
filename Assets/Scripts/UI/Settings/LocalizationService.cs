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
        ["cinematicBossName"] = ("NHAM MA", "MAGMA FIEND"),
        ["cinematicBossTitle"] = ("Hộ Vệ Hỏa Ngục", "Warden of the Crucible"),
        ["cinematicSeal"] = ("HẠ GỤC", "VANQUISHED"),
        ["cinematicBreak"] = ("PHÁ GIÁP!", "GUARD BREAK!"),
        ["play"] = ("BẮT ĐẦU", "PLAY"),
        ["bossName"] = ("NHAM MA", "MAGMA TITAN"),
        ["bossTitle"] = ("Hộ Vệ Hỏa Ngục", "Warden of the Cinder Gate"),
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
        ["window"] = ("Cửa sổ", "Windowed"),
        ["full"] = ("Toàn màn hình", "Fullscreen"),
        ["borderless"] = ("Không viền", "Borderless"),
        ["Move"] = ("Di chuyển", "Move"),
        ["Attack"] = ("Tấn công", "Attack"),
        ["Jump"] = ("Né đòn", "Step-Dodge"),
        ["Sprint"] = ("Chạy nhanh", "Sprint"),
        ["Interact"] = ("Tương tác", "Interact"),
        ["Next"] = ("Kế tiếp", "Next"),
        ["Previous"] = ("Trước đó", "Previous"),
        ["Crouch"] = ("Né đòn (Phụ)", "Dodge (Alt)"),
        ["up"] = ("tiến", "forward"),
        ["down"] = ("lùi", "backward"),
        ["left"] = ("trái", "left"),
        ["right"] = ("phải", "right"),
    };
    public static string Get(string key)
    {
        if (!Words.TryGetValue(key, out var pair)) return key;
        return GameSettingsService.Data?.languageCode == "en" ? pair.en : pair.vi;
    }
}
