using System.Text.Json;

namespace ChatProtocol.Models;

/// <summary>
/// 消息信封，所有TCP消息的顶层结构
/// </summary>
public class MessageEnvelope
{
    /// <summary>消息类型，值为 MessageType 枚举名称</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>消息负载，使用 JsonElement 实现多态反序列化</summary>
    public JsonElement? Payload { get; set; }

    /// <summary>发送者用户ID（服务端转发时可覆写）</summary>
    public int SenderId { get; set; }

    /// <summary>消息时间戳（ISO 8601）</summary>
    public string Timestamp { get; set; } = DateTime.UtcNow.ToString("o");

    /// <summary>发送者用户名</summary>
    public string SenderName { get; set; } = string.Empty;
}
