namespace ChatProtocol.Models;

/// <summary>
/// 文件传输请求
/// </summary>
public class FileTransferRequest
{
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int ToUserId { get; set; }
    public int? ToGroupId { get; set; }
}

/// <summary>
/// 文件传输响应
/// </summary>
public class FileTransferResponse
{
    public bool Accepted { get; set; }
    public string Message { get; set; } = string.Empty;
    public int TransferId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public int FromUserId { get; set; }
    public string FromUserName { get; set; } = string.Empty;
    public int ToUserId { get; set; }
}

/// <summary>
/// 文件数据块
/// </summary>
public class FileTransferData
{
    public int TransferId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    /// <summary>目标用户ID（上传文件时使用）</summary>
    public int? ToUserId { get; set; }
    /// <summary>Base64 编码的文件数据</summary>
    public string DataBase64 { get; set; } = string.Empty;
}

/// <summary>
/// 好友操作请求
/// </summary>
public class FriendRequest
{
    public int TargetUserId { get; set; }
    public string Remark { get; set; } = string.Empty;
}

public class FriendRequestResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// 好友列表项
/// </summary>
public class FriendListModel
{
    public List<UserModel> Friends { get; set; } = new();
    public List<FriendRequestInfo> PendingRequests { get; set; } = new();
}

public class FriendRequestInfo
{
    public int RequestId { get; set; }
    public int FromUserId { get; set; }
    public string FromUsername { get; set; } = string.Empty;
    public string FromNickname { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
}
