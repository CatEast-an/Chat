namespace ChatProtocol.Models;

/// <summary>
/// 消息类型枚举，定义客户端与服务端之间通信的所有消息类型
/// </summary>
public enum MessageType
{
    // --- 认证 ---
    Login,
    LoginResponse,
    /// <summary>账号在其他客户端登录，强制下线</summary>
    ForceLogout,
    Register,
    RegisterResponse,

    // --- 心跳 ---
    Heartbeat,
    HeartbeatResponse,

    // --- 在线状态 ---
    UserOnline,
    UserOffline,
    OnlineUserList,

    // --- 私聊 ---
    SendPrivateMessage,
    ReceivePrivateMessage,
    RecallPrivateMessage,
    PrivateMessageRecalled,

    // --- 群聊 ---
    SendGroupMessage,
    ReceiveGroupMessage,

    // --- 公共聊天室 ---
    SendPublicMessage,
    ReceivePublicMessage,
    JoinPublicRoom,
    LeavePublicRoom,

    // --- 好友管理 ---
    AddFriend,
    AddFriendResponse,
    DeleteFriend,
    RemarkFriend,
    FriendList,
    FriendRequest,
    FriendRequestResponse,

    // --- 群组管理 ---
    CreateGroup,
    CreateGroupResponse,
    SearchGroup,
    SearchGroupResponse,
    JoinGroup,
    JoinGroupResponse,
    InviteToGroup,
    InviteToGroupResponse,
    LeaveGroup,
    RemarkGroup,
    KickMember,
    DissolveGroup,
    GroupInfo,
    GroupMemberList,
    GroupList,

    // --- 文件传输 ---
    FileTransferRequest,
    FileTransferResponse,
    FileTransferData,
    /// <summary>接收方确认已保存文件，通知发送方</summary>
    FileTransferReceived,

    // --- 离线消息 ---
    OfflineMessages,

    // --- 错误 ---
    Error
}
