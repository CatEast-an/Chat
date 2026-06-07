using ChatServer.Database;
using ChatProtocol.Models;

namespace ChatServer.Services;

/// <summary>
/// 好友服务：添加、删除、查询好友
/// </summary>
public class FriendService
{
    private readonly ServerDb _db;

    public FriendService(ServerDb db) => _db = db;

    public (bool success, string message, int requestId) AddFriend(int userId, int friendId)
    {
        if (userId == friendId)
            return (false, "不能添加自己为好友", 0);
        return _db.AddFriend(userId, friendId);
    }

    public int GetPendingRequestId(int toUserId, int fromUserId) =>
        _db.GetPendingRequestId(toUserId, fromUserId);

    public int GetFriendRequestSender(int requestId) =>
        _db.GetFriendRequestSender(requestId);

    public (bool success, string message) RespondRequest(int requestId, bool accept)
    {
        return _db.RespondFriendRequest(requestId, accept);
    }

    public void DeleteFriend(int userId, int friendId) => _db.DeleteFriend(userId, friendId);

    public bool AreFriends(int userId, int friendId) => _db.AreFriends(userId, friendId);

    public void SetFriendRemark(int userId, int friendId, string remark)
    {
        _db.SetFriendRemark(userId, friendId, remark);
    }

    public List<UserModel> GetFriends(int userId)
    {
        return _db.GetFriends(userId);
    }

    public List<(int requestId, int fromUserId, string fromUsername, string fromNickname, string createdAt)>
        GetPendingRequests(int userId)
    {
        return _db.GetPendingRequests(userId);
    }
}
