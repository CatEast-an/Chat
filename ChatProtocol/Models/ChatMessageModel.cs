namespace ChatProtocol.Models;

/// <summary>
/// 聊天消息负载（私聊、群聊、公共聊天室通用）
/// </summary>
public class ChatMessageModel
{
    /// <summary>消息内容</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>目标用户ID（私聊时使用）</summary>
    public int? ToUserId { get; set; }

    /// <summary>目标群组ID（群聊时使用）</summary>
    public int? ToGroupId { get; set; }

    /// <summary>消息类型：Private / Group / Public</summary>
    public string ChatType { get; set; } = "Private";
}

/// <summary>
/// 离线消息DTO
/// </summary>
public class OfflineMessageDto
{
    public int Id { get; set; }
    public int FromUserId { get; set; }
    public string FromUserName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;
    public int? ToGroupId { get; set; }
    public string SentAt { get; set; } = string.Empty;
}

/// <summary>离线消息推送负载</summary>
public class OfflineMessagesPayload
{
    public List<OfflineMessageDto> Messages { get; set; } = new();
}
