using System.Text.Json;
using ChatClient.Database;
using ChatClient.Forms;
using ChatProtocol.Models;
using ChatProtocol.Protocol;

namespace ChatClient.Services;

/// <summary>
/// 消息分发器：将收到的消息按类型路由到对应的UI事件处理器
/// </summary>
public class MessageDispatcher
{
    private readonly ChatClientService _client;
    private LocalDb _localDb;
    private Form? _mainForm;
    private List<OfflineMessageDto>? _pendingOfflineMessages;

    /// <summary>私聊消息到达</summary>
    public event Action<int, string, string, string>? PrivateMessageReceived;  // fromUserId, fromName, content, timestamp

    /// <summary>私聊消息被撤回</summary>
    public event Action<MessageRecalledNotice>? PrivateMessageRecalled;

    /// <summary>群聊消息到达</summary>
    public event Action<int, int, string, string, string>? GroupMessageReceived;  // groupId, fromUserId, fromName, content, timestamp

    /// <summary>公共聊天室消息到达</summary>
    public event Action<int, string, string, string>? PublicMessageReceived;  // fromUserId, fromName, content, timestamp

    /// <summary>好友列表更新</summary>
    public event Action<FriendListModel>? FriendListReceived;

    /// <summary>用户上线/离线</summary>
    public event Action<int, string, bool>? UserStatusChanged;  // userId, nickname, isOnline

    /// <summary>好友请求通知</summary>
    public event Action<FriendRequestInfo>? FriendRequestReceived;

    /// <summary>群组搜索结果</summary>
    public event Action<List<GroupModel>>? GroupSearchResult;

    /// <summary>群组列表更新</summary>
    public event Action<List<GroupModel>>? GroupListUpdated;

    /// <summary>群成员列表</summary>
    public event Action<GroupMemberListModel>? GroupMemberListReceived;

    /// <summary>收到文件传输请求（待用户点击接收）</summary>
    public event Action<FileTransferResponse>? FileTransferRequestReceived;

    /// <summary>发送方上传成功确认</summary>
    public event Action<FileTransferResponse>? FileTransferUploaded;

    /// <summary>文件数据到达（用户点击接收后）</summary>
    public event Action<int, string, string, byte[], int>? FileDataReceived;  // fromUserId, fromName, fileName, fileData, transferId

    /// <summary>对方已接收并保存文件（通知发送方）</summary>
    public event Action<FileTransferResponse>? FileTransferReceivedByPeer;

    /// <summary>离线消息到达</summary>
    public event Action<List<OfflineMessageDto>>? OfflineMessagesReceived;

    /// <summary>操作响应（登录/注册结果等）</summary>
    public event Action<string, JsonElement?>? ResponseReceived;  // messageType, payload

    /// <summary>通知消息</summary>
    public event Action<string, string>? NotificationReceived;  // title, message

    /// <summary>账号在其他地方登录，需强制退出</summary>
    public event Action<string>? ForceLogoutReceived;

    /// <summary>被移出群组或群组已解散</summary>
    public event Action<int, string>? GroupRemoved;  // groupId, reason

    public MessageDispatcher(ChatClientService client)
    {
        _client = client;
        _localDb = new LocalDb();
        _client.MessageReceived += OnMessageReceived;
    }

    /// <summary>登录成功后切换为当前用户专属的本地历史库</summary>
    public void SetCurrentUser(int userId)
    {
        _localDb = new LocalDb($"chat_history_{userId}.db");
        Console.WriteLine($"[本地库] 使用: {_localDb.DbPath}");
    }

    public void SetMainForm(Form form)
    {
        _mainForm = form;
    }

    public List<ChatHistoryItem> GetHistory(string conversationKey, int limit = 100)
    {
        return _localDb.GetHistory(conversationKey, limit);
    }

    public void SaveToHistory(string conversationKey, int senderId, string senderName, string content, string timestamp, bool isGroup = false)
    {
        _localDb.SaveMessage(conversationKey, senderId, senderName, content, timestamp, isGroup);
    }

    public void UpdateHistoryMessage(string conversationKey, string contentPrefix, string newContent)
    {
        _localDb.UpdateMessageByPrefix(conversationKey, contentPrefix, newContent);
    }

    public void DeleteConversation(string conversationKey) =>
        _localDb.DeleteConversation(conversationKey);

    public bool RecallLocalMessage(string conversationKey, int senderId, string originalContent, string? originalTimestamp = null) =>
        _localDb.RecallMessage(conversationKey, senderId, originalContent, originalTimestamp);

    /// <summary>处理可能在 UI 订阅前到达的离线消息缓冲</summary>
    public void FlushPendingOfflineMessages()
    {
        if (_pendingOfflineMessages == null || _pendingOfflineMessages.Count == 0) return;
        var pending = _pendingOfflineMessages;
        _pendingOfflineMessages = null;
        DeliverOfflineMessages(pending);
    }

    private void SaveOfflineMessagesToHistory(IEnumerable<OfflineMessageDto> messages)
    {
        foreach (var m in messages)
        {
            if (m.FromUserId <= 0 || string.IsNullOrWhiteSpace(m.Content)) continue;

            var timestamp = ChatTimeHelper.NormalizeForStorage(m.SentAt);
            var senderName = string.IsNullOrWhiteSpace(m.FromUserName)
                ? $"用户{m.FromUserId}"
                : m.FromUserName;

            if (IsGroupOfflineMessage(m))
            {
                SaveToHistory($"group_{m.ToGroupId}", m.FromUserId, senderName, m.Content, timestamp, isGroup: true);
            }
            else
            {
                SaveToHistory($"user_{m.FromUserId}", m.FromUserId, senderName, m.Content, timestamp);
            }
        }
    }

    private static bool IsGroupOfflineMessage(OfflineMessageDto m) =>
        m.ToGroupId is > 0 &&
        m.MessageType.Equals("Group", StringComparison.OrdinalIgnoreCase);

    private void DeliverOfflineMessages(List<OfflineMessageDto> messages)
    {
        SaveOfflineMessagesToHistory(messages);
        OfflineMessagesReceived?.Invoke(messages);
    }

    private void OnMessageReceived(object? sender, MessageEnvelope msg)
    {
        if (!Enum.TryParse<MessageType>(msg.Type, out var msgType)) return;

        // 需要跨线程更新UI的消息，通过事件转发（UI侧使用Invoke处理）
        try
        {
            switch (msgType)
            {
                case MessageType.LoginResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.LoginResponse), msg.Payload);
                    break;

                case MessageType.ForceLogout:
                    var kickMsg = "账号已在其他地方登录";
                    if (msg.Payload is JsonElement kickPayload &&
                        kickPayload.TryGetProperty("message", out var kickMsgEl))
                        kickMsg = kickMsgEl.GetString() ?? kickMsg;
                    ForceLogoutReceived?.Invoke(kickMsg);
                    break;

                case MessageType.RegisterResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.RegisterResponse), msg.Payload);
                    break;

                case MessageType.PrivateMessageRecalled:
                    var recallNotice = MessageSerializer.ExtractPayload<MessageRecalledNotice>(msg.Payload);
                    if (recallNotice != null)
                        PrivateMessageRecalled?.Invoke(recallNotice);
                    break;

                case MessageType.ReceivePrivateMessage:
                    var privMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
                    if (privMsg?.ToUserId != null)
                    {
                        var isSelf = msg.SenderId == _client.UserId;
                        var peerId = isSelf ? privMsg.ToUserId.Value : msg.SenderId;

                        // 自己发送的消息已在 SendMessage 中本地保存并显示，跳过服务端回显
                        if (!isSelf)
                        {
                            var convKey = $"user_{peerId}";
                            _localDb.SaveMessage(convKey, msg.SenderId, msg.SenderName, privMsg.Content, msg.Timestamp);

                            PrivateMessageReceived?.Invoke(msg.SenderId, msg.SenderName, privMsg.Content, msg.Timestamp);

                            _mainForm?.BeginInvoke(() =>
                            {
                                NotificationReceived?.Invoke("新消息", $"{msg.SenderName}: {privMsg.Content[..Math.Min(20, privMsg.Content.Length)]}");
                            });
                        }
                    }
                    break;

                case MessageType.ReceiveGroupMessage:
                    var groupMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
                    if (groupMsg?.ToGroupId != null)
                    {
                        var gKey = $"group_{groupMsg.ToGroupId}";
                        _localDb.SaveMessage(gKey, msg.SenderId, msg.SenderName, groupMsg.Content, msg.Timestamp, true);

                        GroupMessageReceived?.Invoke(groupMsg.ToGroupId.Value, msg.SenderId, msg.SenderName, groupMsg.Content, msg.Timestamp);
                    }
                    break;

                case MessageType.ReceivePublicMessage:
                    var pubMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
                    if (pubMsg != null)
                    {
                        _localDb.SaveMessage("public", msg.SenderId, msg.SenderName, pubMsg.Content, msg.Timestamp);
                        PublicMessageReceived?.Invoke(msg.SenderId, msg.SenderName, pubMsg.Content, msg.Timestamp);
                    }
                    break;

                case MessageType.UserOnline:
                case MessageType.UserOffline:
                    var userId = msg.SenderId;
                    if (userId <= 0 && msg.Payload is JsonElement statusPayload)
                    {
                        if (statusPayload.TryGetProperty("userId", out var uidEl) ||
                            statusPayload.TryGetProperty("UserId", out uidEl))
                            userId = uidEl.GetInt32();
                    }
                    if (userId > 0)
                    {
                        var isOnline = msg.Type == nameof(MessageType.UserOnline);
                        UserStatusChanged?.Invoke(userId, msg.SenderName, isOnline);
                    }
                    break;

                case MessageType.FriendList:
                    var friendList = MessageSerializer.ExtractPayload<FriendListModel>(msg.Payload);
                    if (friendList != null)
                        FriendListReceived?.Invoke(friendList);
                    break;

                case MessageType.FriendRequest:
                    // 同一消息类型：搜索用户响应 vs 收到好友请求通知
                    if (msg.Payload is { } reqPayload &&
                        (reqPayload.TryGetProperty("users", out _) || reqPayload.TryGetProperty("Users", out _)))
                    {
                        ResponseReceived?.Invoke(nameof(MessageType.FriendRequest), msg.Payload);
                        break;
                    }

                    var friendReq = MessageSerializer.ExtractPayload<FriendRequestInfo>(msg.Payload);
                    if (friendReq != null)
                    {
                        if (friendReq.FromUserId == 0) friendReq.FromUserId = msg.SenderId;
                        if (string.IsNullOrWhiteSpace(friendReq.FromUsername))
                            friendReq.FromUsername = msg.SenderName;
                        if (string.IsNullOrWhiteSpace(friendReq.FromNickname))
                            friendReq.FromNickname = msg.SenderName;

                        var notifyName = !string.IsNullOrWhiteSpace(friendReq.FromNickname)
                            ? friendReq.FromNickname
                            : friendReq.FromUsername;
                        NotificationReceived?.Invoke("好友请求", $"{notifyName} 请求添加你为好友");
                        FriendRequestReceived?.Invoke(friendReq);
                    }
                    break;

                case MessageType.AddFriendResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.AddFriendResponse), msg.Payload);
                    break;

                case MessageType.RemarkFriend:
                    ResponseReceived?.Invoke(nameof(MessageType.RemarkFriend), msg.Payload);
                    _ = _client.SendAsync(nameof(MessageType.FriendList), new { });
                    break;

                case MessageType.GroupList:
                    var groupListModel = MessageSerializer.ExtractPayload<GroupListModel>(msg.Payload);
                    if (groupListModel?.Groups != null)
                        GroupListUpdated?.Invoke(groupListModel.Groups);
                    break;

                case MessageType.SearchGroupResponse:
                    var groups = MessageSerializer.ExtractPayload<SearchGroupResponse>(msg.Payload);
                    if (groups != null)
                        GroupSearchResult?.Invoke(groups.Groups);
                    break;

                case MessageType.CreateGroupResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.CreateGroupResponse), msg.Payload);
                    var createResp = MessageSerializer.ExtractPayload<GroupActionResponse>(msg.Payload);
                    if (createResp?.Success == true)
                        _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.JoinGroupResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.JoinGroupResponse), msg.Payload);
                    var joinResp = MessageSerializer.ExtractPayload<GroupActionResponse>(msg.Payload);
                    if (joinResp?.Success == true)
                        _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.InviteToGroupResponse:
                    ResponseReceived?.Invoke(nameof(MessageType.InviteToGroupResponse), msg.Payload);
                    var inviteResp = MessageSerializer.ExtractPayload<GroupActionResponse>(msg.Payload);
                    if (inviteResp?.Success == true)
                    {
                        _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                        if (!string.IsNullOrWhiteSpace(inviteResp.Message))
                            NotificationReceived?.Invoke("群组邀请", inviteResp.Message);
                    }
                    break;

                case MessageType.LeaveGroup:
                    ResponseReceived?.Invoke(msg.Type, msg.Payload);
                    _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.DissolveGroup:
                    ResponseReceived?.Invoke(msg.Type, msg.Payload);
                    var dissolveResp = MessageSerializer.ExtractPayload<GroupActionResponse>(msg.Payload);
                    if (dissolveResp?.Success == true && dissolveResp.GroupId > 0)
                        GroupRemoved?.Invoke(dissolveResp.GroupId, dissolveResp.Message);
                    _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.KickMember:
                    ResponseReceived?.Invoke(msg.Type, msg.Payload);
                    var kickResp = MessageSerializer.ExtractPayload<GroupActionResponse>(msg.Payload);
                    if (kickResp?.Success == true && kickResp.GroupId > 0 &&
                        kickResp.Message.Contains("你已被移出", StringComparison.Ordinal))
                        GroupRemoved?.Invoke(kickResp.GroupId, kickResp.Message);
                    _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.RemarkGroup:
                    ResponseReceived?.Invoke(nameof(MessageType.RemarkGroup), msg.Payload);
                    _ = _client.SendAsync(nameof(MessageType.GroupList), new { });
                    break;

                case MessageType.GroupMemberList:
                    var memberList = MessageSerializer.ExtractPayload<GroupMemberListModel>(msg.Payload);
                    if (memberList != null)
                        GroupMemberListReceived?.Invoke(memberList);
                    break;

                case MessageType.FileTransferRequest:
                    var fileReq = MessageSerializer.ExtractPayload<FileTransferResponse>(msg.Payload);
                    if (fileReq != null)
                    {
                        if (fileReq.FromUserId == 0) fileReq.FromUserId = msg.SenderId;
                        if (string.IsNullOrWhiteSpace(fileReq.FromUserName))
                            fileReq.FromUserName = msg.SenderName;

                        var timestamp = ChatTimeHelper.NormalizeForStorage(msg.Timestamp);
                        var convKey = $"user_{fileReq.FromUserId}";
                        SaveToHistory(convKey, fileReq.FromUserId, fileReq.FromUserName,
                            FileMessageHelper.Format(fileReq.TransferId, fileReq.FileName, fileReq.FileSize, "pending"),
                            timestamp);

                        FileTransferRequestReceived?.Invoke(fileReq);
                        NotificationReceived?.Invoke("文件传输",
                            $"{fileReq.FromUserName} 向你发送文件: {fileReq.FileName}，请点击接收");
                    }
                    break;

                case MessageType.FileTransferResponse:
                    var uploadResp = MessageSerializer.ExtractPayload<FileTransferResponse>(msg.Payload);
                    if (uploadResp?.TransferId > 0 && !string.IsNullOrEmpty(uploadResp.FileName))
                        FileTransferUploaded?.Invoke(uploadResp);
                    ResponseReceived?.Invoke(nameof(MessageType.FileTransferResponse), msg.Payload);
                    break;

                case MessageType.FileTransferData:
                    var fileData = MessageSerializer.ExtractPayload<FileTransferData>(msg.Payload);
                    if (fileData != null && !string.IsNullOrEmpty(fileData.DataBase64))
                    {
                        var bytes = Convert.FromBase64String(fileData.DataBase64);
                        FileDataReceived?.Invoke(msg.SenderId, msg.SenderName, fileData.FileName, bytes, fileData.TransferId);
                    }
                    break;

                case MessageType.FileTransferReceived:
                    var receivedNotice = MessageSerializer.ExtractPayload<FileTransferResponse>(msg.Payload);
                    if (receivedNotice?.TransferId > 0)
                    {
                        if (receivedNotice.FromUserId == _client.UserId && receivedNotice.ToUserId > 0)
                        {
                            var convKey = $"user_{receivedNotice.ToUserId}";
                            UpdateHistoryMessage(convKey, $"[FILE|{receivedNotice.TransferId}|",
                                FileMessageHelper.Format(receivedNotice.TransferId, receivedNotice.FileName,
                                    receivedNotice.FileSize, "peer_received"));
                        }
                        FileTransferReceivedByPeer?.Invoke(receivedNotice);
                    }
                    break;

                case MessageType.OfflineMessages:
                    var offlinePayload = MessageSerializer.ExtractPayload<OfflineMessagesPayload>(msg.Payload);
                    if (offlinePayload?.Messages is { Count: > 0 } offlineMsgs)
                    {
                        if (OfflineMessagesReceived != null)
                            DeliverOfflineMessages(offlineMsgs);
                        else
                            (_pendingOfflineMessages ??= new()).AddRange(offlineMsgs);
                    }
                    break;

                case MessageType.Error:
                    var errPayload = msg.Payload?.Deserialize<Dictionary<string, JsonElement>>();
                    if (errPayload != null && errPayload.TryGetValue("message", out var errMsg))
                    {
                        NotificationReceived?.Invoke("错误", errMsg.GetString() ?? "未知错误");
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[分发器] 处理消息异常: {ex.Message}");
        }
    }
}
