using ChatServer.Database;
using ChatProtocol.Models;

namespace ChatServer.Services;

/// <summary>
/// 聊天服务：私聊、群聊、公共聊天室消息转发 + 离线消息管理
/// </summary>
public class ChatService
{
    private readonly ServerDb _db;

    public ChatService(ServerDb db) => _db = db;

    public int SaveOfflineMessage(string messageType, int fromUserId, int? toUserId, int? toGroupId, string content)
    {
        return _db.SaveOfflineMessage(messageType, fromUserId, toUserId, toGroupId, content);
    }

    public List<OfflineMessageDto> GetOfflineMessages(int userId)
    {
        return _db.GetOfflineMessages(userId);
    }

    public List<OfflineMessageDto> GetGroupOfflineMessages(int userId, int groupId)
    {
        return _db.GetGroupOfflineMessages(userId, groupId);
    }

    public void MarkRead(int userId)
    {
        _db.MarkOfflineMessagesRead(userId);
    }

    public void DeleteUnreadPrivateOfflineMessage(int toUserId, int fromUserId, string content) =>
        _db.DeleteUnreadPrivateOfflineMessage(toUserId, fromUserId, content);
}
