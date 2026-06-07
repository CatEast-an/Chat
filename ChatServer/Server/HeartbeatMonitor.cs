using System.Collections.Concurrent;
using ChatServer.Database;

namespace ChatServer.Server;

/// <summary>
/// 心跳监控器：定时检查客户端心跳，超时自动离线
/// </summary>
public class HeartbeatMonitor
{
    private readonly ConcurrentDictionary<int, ClientSession> _sessions;
    private readonly ServerDb _db;
    private readonly Timer _timer;

    /// <summary>客户端超时时间（秒）</summary>
    private const int TimeoutSeconds = 30;
    /// <summary>检查间隔（秒）</summary>
    private const int CheckIntervalSeconds = 10;

    public HeartbeatMonitor(ConcurrentDictionary<int, ClientSession> sessions, ServerDb db)
    {
        _sessions = sessions;
        _db = db;
        _timer = new Timer(CheckHeartbeats, null, CheckIntervalSeconds * 1000, CheckIntervalSeconds * 1000);
    }

    private void CheckHeartbeats(object? state)
    {
        var now = DateTime.UtcNow;
        var timeoutUsers = new List<int>();

        foreach (var (userId, session) in _sessions)
        {
            if ((now - session.LastHeartbeat).TotalSeconds > TimeoutSeconds)
            {
                timeoutUsers.Add(userId);
            }
        }

        foreach (var userId in timeoutUsers)
        {
            Console.WriteLine($"[心跳检测] 用户 {userId} 超时未响应，设为离线");
            if (_sessions.TryRemove(userId, out var session))
            {
                session.Disconnect();
                _db.SetUserOnline(userId, false);
            }
        }
    }

    public void Stop()
    {
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        _timer.Dispose();
    }
}
