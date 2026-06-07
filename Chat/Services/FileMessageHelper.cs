namespace ChatClient.Services;

/// <summary>
/// 文件消息在聊天历史中的序列化格式：[FILE|transferId|fileName|fileSize|status]
/// status: sent / pending / received / peer_received
/// </summary>
public static class FileMessageHelper
{
    private const string Prefix = "[FILE|";

    public static string Format(int transferId, string fileName, long fileSize, string status) =>
        $"{Prefix}{transferId}|{fileName.Replace("|", "_")}|{fileSize}|{status}]";

    public static bool TryParse(string content, out FileMessageInfo info)
    {
        info = new FileMessageInfo();
        if (!content.StartsWith(Prefix) || !content.EndsWith(']')) return false;

        var inner = content[Prefix.Length..^1];
        var parts = inner.Split('|', 4);
        if (parts.Length < 4) return false;
        if (!int.TryParse(parts[0], out var transferId)) return false;
        if (!long.TryParse(parts[2], out var fileSize)) return false;

        info = new FileMessageInfo
        {
            TransferId = transferId,
            FileName = parts[1],
            FileSize = fileSize,
            Status = parts[3]
        };
        return true;
    }

    public static string DisplayText(FileMessageInfo info) =>
        $"📎 {info.FileName} ({info.FileSize / 1024}KB)";
}

public class FileMessageInfo
{
    public int TransferId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string Status { get; set; } = "pending";
}
