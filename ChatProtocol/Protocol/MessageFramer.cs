using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using ChatProtocol.Models;

namespace ChatProtocol.Protocol;

/// <summary>
/// 消息帧处理：负责TCP流的长度前缀帧读写，解决粘包/半包问题
/// 协议格式：[4字节消息长度(int32小端)][UTF-8编码的JSON消息体]
/// </summary>
public static class MessageFramer
{
    /// <summary>
    /// 将消息写入流：先写4字节长度，再写JSON体
    /// </summary>
    public static async Task WriteMessageAsync(Stream stream, MessageEnvelope message, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(message, MessageSerializer.Options);
        var bodyBytes = Encoding.UTF8.GetBytes(json);
        var lengthBytes = BitConverter.GetBytes(bodyBytes.Length);
        if (!BitConverter.IsLittleEndian)
            Array.Reverse(lengthBytes);

        // 将长度头和消息体合并为一次写入，减少网络小包
        var buffer = new byte[4 + bodyBytes.Length];
        Buffer.BlockCopy(lengthBytes, 0, buffer, 0, 4);
        Buffer.BlockCopy(bodyBytes, 0, buffer, 4, bodyBytes.Length);

        await stream.WriteAsync(buffer, ct);
        await stream.FlushAsync(ct);
    }

    /// <summary>
    /// 从流中异步读取消息序列，自动处理半包/粘包
    /// 使用方式：await foreach (var msg in MessageFramer.ReadMessagesAsync(stream)) { ... }
    /// </summary>
    public static async IAsyncEnumerable<MessageEnvelope> ReadMessagesAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var headerBuffer = new byte[4];

        while (!ct.IsCancellationRequested)
        {
            // 读取4字节长度头
            var bytesRead = 0;
            while (bytesRead < 4)
            {
                var n = await stream.ReadAsync(headerBuffer.AsMemory(bytesRead, 4 - bytesRead), ct);
                if (n == 0)
                    yield break; // 连接已关闭
                bytesRead += n;
            }

            if (!BitConverter.IsLittleEndian)
                Array.Reverse(headerBuffer);
            var messageLength = BitConverter.ToInt32(headerBuffer, 0);

            // 安全性检查：防止超大消息
            if (messageLength <= 0 || messageLength > 10 * 1024 * 1024) // 最大10MB
                yield break;

            // 读取消息体
            var bodyBuffer = new byte[messageLength];
            var bodyBytesRead = 0;
            while (bodyBytesRead < messageLength)
            {
                var n = await stream.ReadAsync(bodyBuffer.AsMemory(bodyBytesRead, messageLength - bodyBytesRead), ct);
                if (n == 0)
                    yield break;
                bodyBytesRead += n;
            }

            // 反序列化
            var json = Encoding.UTF8.GetString(bodyBuffer, 0, messageLength);
            MessageEnvelope? envelope = null;
            try
            {
                envelope = JsonSerializer.Deserialize<MessageEnvelope>(json, MessageSerializer.Options);
            }
            catch (JsonException)
            {
                // 跳过无法解析的消息，继续读取下一条
                continue;
            }

            if (envelope != null)
                yield return envelope;
        }
    }
}
