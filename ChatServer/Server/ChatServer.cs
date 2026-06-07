using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using ChatServer.Database;

namespace ChatServer.Server;

/// <summary>
/// 聊天服务器主类：TCP监听、接受连接、维护会话
/// </summary>
public class TcpChatServer
{
    private readonly int _port;
    private readonly ServerDb _db;
    private readonly ConcurrentDictionary<int, ClientSession> _sessions = new();
    private HeartbeatMonitor? _heartbeat;
    private TcpListener? _listener;

    public TcpChatServer(int port = 8888)
    {
        _port = port;
        _db = new ServerDb();
    }

    /// <summary>
    /// 启动服务器
    /// </summary>
    public async Task StartAsync()
    {
        // 注入全局依赖
        ClientSession.Sessions = _sessions;
        ClientSession.Router = new MessageRouter(_db);

        _heartbeat = new HeartbeatMonitor(_sessions, _db);

        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();

        Console.WriteLine("====================================");
        Console.WriteLine($"  聊天服务器已启动");
        Console.WriteLine($"  监听地址: 0.0.0.0:{_port}");
        Console.WriteLine($"  启动时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Console.WriteLine("====================================");
        Console.WriteLine();

        try
        {
            while (true)
            {
                var tcpClient = await _listener.AcceptTcpClientAsync();
                var remoteEndPoint = tcpClient.Client.RemoteEndPoint;
                Console.WriteLine($"[连接] 新客户端: {remoteEndPoint}");

                var session = new ClientSession(tcpClient);
                session.Disconnected += OnClientDisconnected;

                // 异步运行会话，不阻塞接受循环
                _ = session.RunAsync();
            }
        }
        catch (ObjectDisposedException)
        {
            // 服务器正常关闭
        }
    }

    private void OnClientDisconnected(ClientSession session)
    {
        if (!session.UserId.HasValue) return;

        var userId = session.UserId.Value;

        // 仅当前活跃会话断开时才下线（同账号挤下线时旧连接断开，不能移除新会话）
        if (!_sessions.TryGetValue(userId, out var current) || !ReferenceEquals(current, session))
        {
            Console.WriteLine($"[断开] 用户 {session.Username} (ID:{userId}) 旧连接已关闭（已被新登录替换）");
            return;
        }

        _sessions.TryRemove(userId, out _);
        ClientSession.Router?.OnUserDisconnected(userId);
        _db.SetUserOnline(userId, false);

        var offlineUser = _db.GetUserById(userId);
        var displayName = offlineUser?.Nickname ?? session.Username;
        var friends = _db.GetFriends(userId);
        foreach (var friend in friends)
        {
            if (_sessions.TryGetValue(friend.Id, out var friendSession))
            {
                _ = friendSession.SendAsync(new ChatProtocol.Models.MessageEnvelope
                {
                    Type = nameof(ChatProtocol.Models.MessageType.UserOffline),
                    SenderId = userId,
                    SenderName = displayName,
                    Payload = System.Text.Json.JsonSerializer.SerializeToElement(
                        new { UserId = userId, Nickname = displayName },
                        ChatProtocol.Protocol.MessageSerializer.Options)
                });
            }
        }

        Console.WriteLine($"[断开] 用户 {session.Username} (ID:{userId}) 已断开");
    }

    /// <summary>
    /// 停止服务器
    /// </summary>
    public void Stop()
    {
        _heartbeat?.Stop();
        _listener?.Stop();

        foreach (var session in _sessions.Values)
        {
            session.Disconnect();
        }
        _sessions.Clear();

        Console.WriteLine("服务器已停止");
    }
}
