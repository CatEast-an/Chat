namespace ChatProtocol.Models;

/// <summary>撤回私聊消息请求</summary>
public class RecallMessageModel
{
    public int ToUserId { get; set; }
    public string OriginalTimestamp { get; set; } = string.Empty;
    public string OriginalContent { get; set; } = string.Empty;
}

/// <summary>撤回结果通知（广播给双方）</summary>
public class MessageRecalledNotice
{
    public int FromUserId { get; set; }
    public string FromUserName { get; set; } = string.Empty;
    public int ToUserId { get; set; }
    public string OriginalTimestamp { get; set; } = string.Empty;
    public string OriginalContent { get; set; } = string.Empty;
    public bool Success { get; set; } = true;
    public string? ErrorMessage { get; set; }
}
