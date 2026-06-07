using System.Globalization;

namespace ChatClient.Services;

/// <summary>
/// 聊天消息时间戳的统一解析与显示
/// </summary>
public static class ChatTimeHelper
{
    /// <summary>将服务端/离线消息时间规范为 UTC ISO 字符串后存入本地库</summary>
    public static string NormalizeForStorage(string? sentAt)
    {
        if (string.IsNullOrWhiteSpace(sentAt))
            return DateTime.UtcNow.ToString("o");

        // 已是带时区的 ISO（实时消息、新离线消息）
        if (DateTime.TryParse(sentAt, null, DateTimeStyles.RoundtripKind, out var roundtrip))
            return roundtrip.ToUniversalTime().ToString("o");

        // 服务端 SQLite datetime('now')：UTC，无时区后缀
        if (DateTime.TryParse(sentAt, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc))
            return utc.ToString("o");

        return sentAt;
    }

    /// <summary>在气泡中显示本地时间 HH:mm</summary>
    public static string FormatDisplayTime(string time)
    {
        if (DateTime.TryParse(time, null, DateTimeStyles.RoundtripKind, out var dt))
            return dt.ToLocalTime().ToString("HH:mm");

        if (DateTime.TryParse(time, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc))
            return utc.ToLocalTime().ToString("HH:mm");

        return time;
    }

    public static DateTime ParseForSort(string time)
    {
        if (DateTime.TryParse(time, null, DateTimeStyles.RoundtripKind, out var dt))
            return dt.ToUniversalTime();
        if (DateTime.TryParse(time, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc))
            return utc;
        return DateTime.MinValue;
    }
}
