using System.Collections.Concurrent;
using System.Net.Sockets;
using ChatProtocol.Models;
using ChatProtocol.Protocol;

namespace ChatServer.Server;

/// <summary>
/// 客户端会话：管理单个TCP客户端连接的生命周期
/// </summary>
public class ClientSession
{
    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();

    public int? UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public DateTime LastHeartbeat { get; set; } = DateTime.UtcNow;
    public bool IsInPublicRoom { get; set; }

    public event Action<ClientSession>? Disconnected;

    /// <summary>全局会话字典，由ChatServer注入</summary>
    public static ConcurrentDictionary<int, ClientSession>? Sessions { get; set; }
    /// <summary>消息路由器，由ChatServer注入</summary>
    public static MessageRouter? Router { get; set; }

    public ClientSession(TcpClient tcpClient)
    {
        _tcpClient = tcpClient;
        _stream = tcpClient.GetStream();
    }

    /// <summary>
    /// 启动接收循环，异步运行
    /// </summary>
    public async Task RunAsync()
    {
        try
        {
            await foreach (var message in MessageFramer.ReadMessagesAsync(_stream, _cts.Token))
            {
                LastHeartbeat = DateTime.UtcNow;

                if (Router != null)
                    await Router.DispatchAsync(message, this);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常取消
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            Console.WriteLine($"[会话] 连接异常断开: {ex.Message}");
        }
        finally
        {
            Disconnect();
            Disconnected?.Invoke(this);
        }
    }

    /// <summary>
    /// 发送消息（线程安全）
    /// </summary>
    public async Task SendAsync(MessageEnvelope message)
    {
        await _writeLock.WaitAsync();
        try
        {
            await MessageFramer.WriteMessageAsync(_stream, message, _cts.Token);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public void Disconnect()
    {
        _cts.Cancel();
        try { _tcpClient.Close(); } catch { }
    }
}
