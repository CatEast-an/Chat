namespace ChatProtocol.Models;

/// <summary>
/// 用户信息DTO
/// </summary>
public class UserModel
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public string CreatedAt { get; set; } = string.Empty;

    /// <summary>好友备注（仅好友列表中有效）</summary>
    public string Remark { get; set; } = string.Empty;
}

/// <summary>
/// 在线用户列表负载
/// </summary>
public class OnlineUserListModel
{
    public List<UserModel> Users { get; set; } = new();
}

/// <summary>
/// 用户搜索请求/响应
/// </summary>
public class UserSearchRequest
{
    public string Keyword { get; set; } = string.Empty;
}

public class UserSearchResponse
{
    public List<UserModel> Users { get; set; } = new();
}
