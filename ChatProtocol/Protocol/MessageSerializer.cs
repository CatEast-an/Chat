using System.Text.Json;

namespace ChatProtocol.Protocol;

/// <summary>
/// 消息序列化器：提供统一的JSON序列化/反序列化配置
/// </summary>
public static class MessageSerializer
{
    /// <summary>
    /// 共享的JsonSerializerOptions，使用CamelCase命名策略
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// 序列化对象为JSON字符串
    /// </summary>
    public static string Serialize<T>(T obj)
    {
        return JsonSerializer.Serialize(obj, Options);
    }

    /// <summary>
    /// 反序列化JSON字符串为指定类型
    /// </summary>
    public static T? Deserialize<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, Options);
    }

    /// <summary>
    /// 从MessageEnvelope的Payload中提取指定类型
    /// </summary>
    public static T? ExtractPayload<T>(JsonElement? payload)
    {
        if (payload == null) return default;
        return payload.Value.Deserialize<T>(Options);
    }
}
