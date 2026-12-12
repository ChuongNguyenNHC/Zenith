using System.Collections.Generic;

/// <summary>
/// Standalone bilingual (VI/EN) string table for the Bonfire & Waystone module.
/// Keeps LocalizationService.cs untouched across milestone boundaries while reacting
/// live to GameSettingsService and LocalizationService language switches.
/// </summary>
public static class BonfireLocalization
{
    public static bool IsEnglish => GameSettingsService.Data != null && GameSettingsService.Data.languageCode == "en";

    private static readonly Dictionary<string, (string vi, string en)> Entries = new()
    {
        ["promptRest"] = ("Nghỉ ngơi & Dịch chuyển", "Rest & Waystone"),
        ["promptLocked"] = ("Đang giao chiến — Địch ở gần", "Combat Active — Enemies Nearby"),
        ["bonfireTag"] = ("ĐIỂM HỒI SỨC · CỔ BI", "WAYSTONE · BONFIRE"),
        ["bonfireLitToast"] = ("ĐÃ THẮP SÁNG CỔ BI", "WAYSTONE KINDLED"),
        ["bonfireRestToast"] = ("KHÍ HUYẾT & TƯ THẾ ĐÃ HỒI PHỤC", "VITALITY & POSTURE RESTORED"),
        ["bonfireLockedAggro"] = ("Không thể nghỉ khi đang bị địch truy đuổi", "Cannot rest or travel while enemies are aggroed"),
        ["bonfireLockedNearby"] = ("Không thể nghỉ khi có kẻ địch ở quá gần", "Cannot rest or travel with enemies nearby"),
        ["uiTitle"] = ("MẠCH DỊCH CHUYỂN CỔ BI", "WAYSTONE NETWORK"),
        ["uiSubtitle"] = ("Thắp lửa hồi sinh khí huyết — Dịch chuyển giữa Sư Môn và các điểm đã khai mở", "Rest to mend vitality and posture — Travel between the Master's Sanctuary and unlocked Waystones"),
        ["regionMaster"] = ("SƯ MÔN THÁNH ĐỊA", "MASTER'S SANCTUARY"),
        ["regionForest"] = ("THƯƠNG SƠN LÂM", "MOUNTAIN FOREST"),
        ["regionSunburn"] = ("LIỆT NHẬT LĨNH", "SUNBURN RIDGE"),
        ["badgeCurrent"] = ("ĐANG Ở ĐÂY", "CURRENT"),
        ["badgeCheckpoint"] = ("ĐIỂM HỒI SINH", "CHECKPOINT"),
        ["badgeUnlocked"] = ("ĐÃ MỞ KHÓA", "UNLOCKED"),
        ["badgeLocked"] = ("CHƯA KHAI MỞ", "LOCKED"),
        ["badgeTrainingLocked"] = ("CHỈ CHIẾN DỊCH", "CAMPAIGN ONLY"),
        ["btnRest"] = ("NGHỈ NGƠI & HỒI ĐẦY", "REST & HEAL"),
        ["btnTeleport"] = ("DỊCH CHUYỂN", "TELEPORT"),
        ["btnClose"] = ("ĐÓNG [ESC]", "CLOSE [ESC]"),
        ["summaryUnlocked"] = ("Đã khai mở: {0}/{1}", "Unlocked: {0}/{1}"),
        ["trainingNotice"] = ("Đang ở Chế độ Luyện tập — tiến trình chiến dịch được giữ nguyên", "Training Mode active — campaign progress and checkpoints remain untouched"),
        ["reviveAtBonfire"] = ("HỒI SINH TẠI LỬA TRẠI", "REVIVE AT BONFIRE"),
        ["bossReviveAtBonfire"] = ("HỒI SINH TRƯỚC CỬA HỎA NGỤC", "REVIVE AT WAYSTONE"),
        ["bossRespawnToast"] = ("ĐÃ TRỞ VỀ TRƯỚC NGƯỠNG HỎA NGỤC", "RETURNED TO CRUCIBLE THRESHOLD")
    };

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        if (Entries.TryGetValue(key, out var pair))
        {
            return IsEnglish ? pair.en : pair.vi;
        }
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string template = Get(key);
        return args != null && args.Length > 0 ? string.Format(template, args) : template;
    }
}
