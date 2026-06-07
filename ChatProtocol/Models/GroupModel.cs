namespace ChatProtocol.Models;

/// <summary>
/// 群组信息DTO
/// </summary>
public class GroupModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int OwnerId { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    /// <summary>群备注（仅我的群列表中有效）</summary>
    public string Remark { get; set; } = string.Empty;
}

/// <summary>
/// 群成员信息
/// </summary>
public class GroupMemberModel
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Role { get; set; } = "Member";  // Owner, Admin, Member
    public bool IsOnline { get; set; }
}

/// <summary>
/// 创建群组请求
/// </summary>
public class CreateGroupRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// 搜索群组请求
/// </summary>
public class SearchGroupRequest
{
    public string Keyword { get; set; } = string.Empty;
}

public class SearchGroupResponse
{
    public List<GroupModel> Groups { get; set; } = new();
}

/// <summary>
/// 我的群组列表
/// </summary>
public class GroupListModel
{
    public List<GroupModel> Groups { get; set; } = new();
}

/// <summary>
/// 群操作请求（加入/邀请/踢人/退出/解散）
/// </summary>
public class GroupActionRequest
{
    public int GroupId { get; set; }
    public int? TargetUserId { get; set; }  // 踢人/邀请时指定目标用户
    public string Remark { get; set; } = string.Empty;
}

public class GroupActionResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int GroupId { get; set; }
}

/// <summary>
/// 群成员列表
/// </summary>
public class GroupMemberListModel
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public List<GroupMemberModel> Members { get; set; } = new();
}
