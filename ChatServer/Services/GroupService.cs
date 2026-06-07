using ChatServer.Database;
using ChatProtocol.Models;

namespace ChatServer.Services;

/// <summary>
/// 群组服务：创建、搜索、加入、退出、踢人、解散
/// </summary>
public class GroupService
{
    private readonly ServerDb _db;

    public GroupService(ServerDb db) => _db = db;

    public (int groupId, string message) CreateGroup(int ownerId, string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (0, "群名称不能为空");
        return _db.CreateGroup(ownerId, name, description);
    }

    public List<GroupModel> SearchGroups(string keyword)
    {
        return _db.SearchGroups(keyword);
    }

    public (bool success, string message) JoinGroup(int userId, int groupId)
    {
        return _db.JoinGroup(userId, groupId);
    }

    public (bool success, string message) KickMember(int operatorId, int groupId, int targetUserId)
    {
        return _db.KickMember(operatorId, groupId, targetUserId);
    }

    public (bool success, string message) LeaveGroup(int userId, int groupId)
    {
        return _db.LeaveGroup(userId, groupId);
    }

    public (bool success, string message) DissolveGroup(int userId, int groupId)
    {
        return _db.DissolveGroup(userId, groupId);
    }

    public GroupModel? GetGroup(int groupId)
    {
        return _db.GetGroupById(groupId);
    }

    public List<GroupMemberModel> GetMembers(int groupId)
    {
        return _db.GetGroupMembers(groupId);
    }

    public List<GroupModel> GetUserGroups(int userId)
    {
        return _db.GetUserGroups(userId);
    }

    public string GetMemberRole(int groupId, int userId)
    {
        return _db.GetMemberRole(groupId, userId);
    }

    public void SetGroupRemark(int userId, int groupId, string remark)
    {
        _db.SetGroupRemark(userId, groupId, remark);
    }
}
