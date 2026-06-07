using System.Net.Sockets;
using System.Text.Json;
using ChatProtocol.Models;
using ChatProtocol.Protocol;

namespace ChatClient.Services;

/// <summary>
/// 聊天客户端服务：管理TCP连接、收发消息、心跳
/// </summary>
public class ChatClientService : IDisposable
{
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private CancellationTokenSource? _cts;
    private System.Threading.Timer? _heartbeatTimer;
    private bool _isConnected;

    /// <summary>当前登录用户ID</summary>
    public int UserId { get; set; }

    /// <summary>当前登录用户名</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>当前登录用户昵称</summary>
    public string Nickname { get; set; } = string.Empty;

    /// <summary>是否已连接</summary>
    public bool IsConnected => _isConnected && _tcpClient?.Connected == true;

    /// <summary>收到消息时触发</summary>
    public event EventHandler<MessageEnvelope>? MessageReceived;

    /// <summary>连接断开时触发</summary>
    public event EventHandler<string>? Disconnected;

    /// <summary>
    /// 连接到服务器
    /// </summary>
    public async Task<bool> ConnectAsync(string server, int port)
    {
        try
        {
            _cts = new CancellationTokenSource();
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync(server, port);
            _stream = _tcpClient.GetStream();
            _isConnected = true;

            // 启动接收循环
            _ = ReceiveLoopAsync(_cts.Token);

            // 启动心跳（每5秒）
            _heartbeatTimer = new System.Threading.Timer(async _ =>
            {
                if (_isConnected)
                {
                    try
                    {
                        await SendAsync(new MessageEnvelope { Type = nameof(MessageType.Heartbeat) });
                    }
                    catch { }
                }
            }, null, 5000, 5000);

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[客户端] 连接失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 接收循环（后台运行）
    /// </summary>
    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var message in MessageFramer.ReadMessagesAsync(_stream!, ct))
            {
                MessageReceived?.Invoke(this, message);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Console.WriteLine($"[客户端] 接收异常: {ex.Message}");
        }
        finally
        {
            _isConnected = false;
            Disconnected?.Invoke(this, "与服务器的连接已断开");
        }
    }

    /// <summary>
    /// 发送消息（线程安全）
    /// </summary>
    public async Task SendAsync(MessageEnvelope message)
    {
        if (!IsConnected || _stream == null) return;

        await _writeLock.WaitAsync();
        try
        {
            if (!IsConnected) return;
            await MessageFramer.WriteMessageAsync(_stream, message, _cts?.Token ?? default);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// 发送带负载的消息（便捷方法）
    /// </summary>
    public async Task SendAsync(string messageType, object payload)
    {
        await SendAsync(new MessageEnvelope
        {
            Type = messageType,
            Payload = JsonSerializer.SerializeToElement(payload, MessageSerializer.Options),
            SenderId = UserId,
            SenderName = Nickname,
            Timestamp = DateTime.UtcNow.ToString("o")
        });
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public void Disconnect()
    {
        _isConnected = false;
        _heartbeatTimer?.Change(Timeout.Infinite, Timeout.Infinite);
        _heartbeatTimer?.Dispose();
        _cts?.Cancel();
        try { _stream?.Close(); } catch { }
        try { _tcpClient?.Close(); } catch { }
    }

    public void Dispose()
    {
        Disconnect();
        _cts?.Dispose();
        _writeLock.Dispose();
    }
}
