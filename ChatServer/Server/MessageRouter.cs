using System.Collections.Concurrent;
using System.Text.Json;
using ChatProtocol.Models;
using ChatProtocol.Protocol;
using ChatServer.Database;
using ChatServer.Services;

namespace ChatServer.Server;

/// <summary>
/// 消息路由器：根据消息类型分发到对应的业务处理器
/// </summary>
public class MessageRouter
{
    private readonly ServerDb _db;
    private readonly AuthService _auth;
    private readonly FriendService _friend;
    private readonly GroupService _group;
    private readonly ChatService _chat;
    private readonly FileService _file;

    /// <summary>公共聊天室：记录当前加入的用户ID集合</summary>
    private readonly HashSet<int> _publicRoomUsers = new();

    public MessageRouter(ServerDb db)
    {
        _db = db;
        _auth = new AuthService(db);
        _friend = new FriendService(db);
        _group = new GroupService(db);
        _chat = new ChatService(db);
        _file = new FileService(db);
    }

    private ConcurrentDictionary<int, ClientSession> Sessions =>
        ClientSession.Sessions ?? new ConcurrentDictionary<int, ClientSession>();

    /// <summary>
    /// 分发消息到对应处理器
    /// </summary>
    public async Task DispatchAsync(MessageEnvelope message, ClientSession session)
    {
        if (!Enum.TryParse<MessageType>(message.Type, out var msgType))
        {
            await session.SendAsync(ErrorMsg("未知的消息类型: " + message.Type));
            return;
        }

        try
        {
            switch (msgType)
            {
                // --- 认证 ---
                case MessageType.Login:
                    await HandleLogin(message, session);
                    break;
                case MessageType.Register:
                    await HandleRegister(message, session);
                    break;

                // --- 心跳 ---
                case MessageType.Heartbeat:
                    session.LastHeartbeat = DateTime.UtcNow;
                    await session.SendAsync(new MessageEnvelope { Type = nameof(MessageType.HeartbeatResponse) });
                    break;

                // --- 私聊 ---
                case MessageType.SendPrivateMessage:
                    await HandlePrivateMessage(message, session);
                    break;
                case MessageType.RecallPrivateMessage:
                    await HandleRecallPrivateMessage(message, session);
                    break;

                // --- 群聊 ---
                case MessageType.SendGroupMessage:
                    await HandleGroupMessage(message, session);
                    break;

                // --- 公共聊天室 ---
                case MessageType.JoinPublicRoom:
                    if (session.UserId != null)
                    {
                        _publicRoomUsers.Add(session.UserId.Value);
                        session.IsInPublicRoom = true;
                        Console.WriteLine($"[公共聊天室] {session.Username} 加入，当前 {_publicRoomUsers.Count} 人");
                    }
                    break;
                case MessageType.LeavePublicRoom:
                    if (session.UserId != null)
                    {
                        _publicRoomUsers.Remove(session.UserId.Value);
                        session.IsInPublicRoom = false;
                        Console.WriteLine($"[公共聊天室] {session.Username} 离开，当前 {_publicRoomUsers.Count} 人");
                    }
                    break;
                case MessageType.SendPublicMessage:
                    await HandlePublicMessage(message, session);
                    break;

                // --- 好友管理 ---
                case MessageType.AddFriend:
                    await HandleAddFriend(message, session);
                    break;
                case MessageType.FriendList:
                    await HandleFriendList(message, session);
                    break;
                case MessageType.FriendRequest:
                    await HandleFriendRequest(message, session);
                    break;
                case MessageType.FriendRequestResponse:
                    await HandleFriendRequestResponse(message, session);
                    break;
                case MessageType.DeleteFriend:
                    await HandleDeleteFriend(message, session);
                    break;
                case MessageType.RemarkFriend:
                    await HandleRemarkFriend(message, session);
                    break;

                // --- 群组管理 ---
                case MessageType.CreateGroup:
                    await HandleCreateGroup(message, session);
                    break;
                case MessageType.SearchGroup:
                    await HandleSearchGroup(message, session);
                    break;
                case MessageType.JoinGroup:
                    await HandleJoinGroup(message, session);
                    break;
                case MessageType.InviteToGroup:
                    await HandleInviteToGroup(message, session);
                    break;
                case MessageType.LeaveGroup:
                    await HandleLeaveGroup(message, session);
                    break;
                case MessageType.RemarkGroup:
                    await HandleRemarkGroup(message, session);
                    break;
                case MessageType.KickMember:
                    await HandleKickMember(message, session);
                    break;
                case MessageType.DissolveGroup:
                    await HandleDissolveGroup(message, session);
                    break;
                case MessageType.GroupInfo:
                    await HandleGroupInfo(message, session);
                    break;
                case MessageType.GroupMemberList:
                    await HandleGroupMemberList(message, session);
                    break;
                case MessageType.GroupList:
                    await HandleGroupList(message, session);
                    break;

                // --- 文件传输 ---
                case MessageType.FileTransferRequest:
                    await HandleFileTransferRequest(message, session);
                    break;
                case MessageType.FileTransferResponse:
                    await HandleFileTransferResponse(message, session);
                    break;
                case MessageType.FileTransferData:
                    await HandleFileTransferData(message, session);
                    break;
                case MessageType.FileTransferReceived:
                    await HandleFileTransferReceived(message, session);
                    break;

                // --- 离线消息 ---
                case MessageType.OfflineMessages:
                    await HandleOfflineMessages(session);
                    break;

                default:
                    await session.SendAsync(ErrorMsg("不支持的消息类型"));
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[路由错误] {msgType}: {ex.Message}");
            await session.SendAsync(ErrorMsg($"处理消息时出错: {ex.Message}"));
        }
    }

    // ==================== 认证处理 ====================

    private async Task HandleLogin(MessageEnvelope msg, ClientSession session)
    {
        var req = MessageSerializer.ExtractPayload<LoginRequest>(msg.Payload);
        if (req == null) { await session.SendAsync(ErrorMsg("参数错误")); return; }

        var (success, message, userId, nickname) = _auth.Login(req.Username, req.Password);
        if (!success)
        {
            await session.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.LoginResponse),
                Payload = JsonSerializer.SerializeToElement(new LoginResponse { Success = false, Message = message })
            });
            return;
        }

        // 同账号已在线则拒绝重复登录
        if (Sessions.TryGetValue(userId, out var existing) && !ReferenceEquals(existing, session))
        {
            await session.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.LoginResponse),
                Payload = JsonSerializer.SerializeToElement(new LoginResponse
                {
                    Success = false,
                    Message = "该账号已在其他地方登录，请先退出后再试"
                })
            });
            return;
        }

        session.UserId = userId;
        session.Username = req.Username;
        Sessions[userId] = session;

        // 通知好友上线
        var friends = _friend.GetFriends(userId);
        foreach (var friend in friends)
        {
            if (Sessions.TryGetValue(friend.Id, out var friendSession))
            {
                await friendSession.SendAsync(new MessageEnvelope
                {
                    Type = nameof(MessageType.UserOnline),
                    SenderId = userId,
                    SenderName = nickname,
                    Payload = JsonSerializer.SerializeToElement(
                        new { UserId = userId, Nickname = nickname }, MessageSerializer.Options)
                });
            }
        }

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.LoginResponse),
            Payload = JsonSerializer.SerializeToElement(new LoginResponse
            {
                Success = true,
                Message = message,
                UserId = userId,
                Nickname = nickname
            }, MessageSerializer.Options)
        });

        // 离线消息由客户端 MainForm 就绪后主动请求，避免登录响应与离线推送的时序竞争导致消息丢失
        await SendPendingFileReceiptsAsync(userId);

        Console.WriteLine($"[登录] {req.Username} (ID:{userId}) 登录成功");
    }

    private async Task SendPendingFileReceiptsAsync(int userId)
    {
        if (!Sessions.TryGetValue(userId, out var session)) return;
        foreach (var receipt in _file.GetPendingReceiptsForSender(userId))
        {
            await session.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.FileTransferReceived),
                SenderId = receipt.toUserId,
                Timestamp = DateTime.UtcNow.ToString("o"),
                Payload = JsonSerializer.SerializeToElement(new FileTransferResponse
                {
                    TransferId = receipt.transferId,
                    FileName = receipt.fileName,
                    FileSize = receipt.fileSize,
                    FromUserId = userId,
                    ToUserId = receipt.toUserId
                }, MessageSerializer.Options)
            });
            _file.MarkReceiptNotified(receipt.transferId);
        }
    }

    private async Task HandleRegister(MessageEnvelope msg, ClientSession session)
    {
        var req = MessageSerializer.ExtractPayload<RegisterRequest>(msg.Payload);
        if (req == null) { await session.SendAsync(ErrorMsg("参数错误")); return; }

        var (success, message) = _auth.Register(req.Username, req.Password, req.Nickname);

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.RegisterResponse),
            Payload = JsonSerializer.SerializeToElement(new RegisterResponse { Success = success, Message = message })
        });
    }

    // ==================== 私聊处理 ====================

    private async Task HandlePrivateMessage(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;

        var chatMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
        if (chatMsg == null || chatMsg.ToUserId == null) return;

        if (!_friend.AreFriends(session.UserId.Value, chatMsg.ToUserId.Value))
        {
            await session.SendAsync(ErrorMsg("对方不是你的好友，无法发送消息"));
            return;
        }

        var sender = _auth.GetUser(session.UserId.Value);
        var senderName = sender?.Nickname ?? session.Username;

        var outgoingMsg = new MessageEnvelope
        {
            Type = nameof(MessageType.ReceivePrivateMessage),
            SenderId = session.UserId.Value,
            SenderName = senderName,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Payload = JsonSerializer.SerializeToElement(new ChatMessageModel
            {
                Content = chatMsg.Content,
                ToUserId = chatMsg.ToUserId,
                ChatType = "Private"
            })
        };

        if (Sessions.TryGetValue(chatMsg.ToUserId.Value, out var targetSession))
        {
            // 目标在线 → 直接转发
            await targetSession.SendAsync(outgoingMsg);
        }
        else
        {
            // 目标离线 → 存离线消息
            _chat.SaveOfflineMessage("Private", session.UserId.Value, chatMsg.ToUserId, null, chatMsg.Content);
            Console.WriteLine($"[私聊] {session.Username} → 用户{chatMsg.ToUserId} (离线存储)");
        }

        // 回传给发送者确认
        await session.SendAsync(outgoingMsg);
    }

    private async Task HandleRecallPrivateMessage(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;

        var recall = MessageSerializer.ExtractPayload<RecallMessageModel>(msg.Payload);
        if (recall == null || recall.ToUserId <= 0 || string.IsNullOrWhiteSpace(recall.OriginalContent)) return;

        var sender = _auth.GetUser(session.UserId.Value);
        var senderName = sender?.Nickname ?? session.Username;

        if (!DateTime.TryParse(recall.OriginalTimestamp, null, System.Globalization.DateTimeStyles.RoundtripKind, out var sentAt))
        {
            await session.SendAsync(BuildRecallNotice(session.UserId.Value, senderName, recall, false, "无法撤回：时间无效"));
            return;
        }

        var elapsed = DateTime.UtcNow - sentAt.ToUniversalTime();
        if (elapsed.TotalMinutes > 3)
        {
            await session.SendAsync(BuildRecallNotice(session.UserId.Value, senderName, recall, false, "超过3分钟，无法撤回"));
            return;
        }

        _chat.DeleteUnreadPrivateOfflineMessage(recall.ToUserId, session.UserId.Value, recall.OriginalContent);

        var notice = BuildRecallNotice(session.UserId.Value, senderName, recall, true, null);
        await session.SendAsync(notice);

        if (Sessions.TryGetValue(recall.ToUserId, out var targetSession))
            await targetSession.SendAsync(notice);
    }

    private static MessageEnvelope BuildRecallNotice(int fromUserId, string fromUserName, RecallMessageModel recall, bool success, string? error)
    {
        return new MessageEnvelope
        {
            Type = nameof(MessageType.PrivateMessageRecalled),
            SenderId = fromUserId,
            SenderName = fromUserName,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Payload = JsonSerializer.SerializeToElement(new MessageRecalledNotice
            {
                FromUserId = fromUserId,
                FromUserName = fromUserName,
                ToUserId = recall.ToUserId,
                OriginalTimestamp = recall.OriginalTimestamp,
                OriginalContent = recall.OriginalContent,
                Success = success,
                ErrorMessage = error
            })
        };
    }

    // ==================== 群聊处理 ====================

    private async Task HandleGroupMessage(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;

        var chatMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
        if (chatMsg == null || chatMsg.ToGroupId == null) return;

        var sender = _auth.GetUser(session.UserId.Value);
        var senderName = sender?.Nickname ?? session.Username;

        var outgoingMsg = new MessageEnvelope
        {
            Type = nameof(MessageType.ReceiveGroupMessage),
            SenderId = session.UserId.Value,
            SenderName = senderName,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Payload = JsonSerializer.SerializeToElement(new ChatMessageModel
            {
                Content = chatMsg.Content,
                ToGroupId = chatMsg.ToGroupId,
                ChatType = "Group"
            }, MessageSerializer.Options)
        };

        var senderRole = _group.GetMemberRole(chatMsg.ToGroupId.Value, session.UserId.Value);
        if (string.IsNullOrEmpty(senderRole))
        {
            await session.SendAsync(ErrorMsg("你不是该群成员，无法发送消息"));
            return;
        }

        var members = _group.GetMembers(chatMsg.ToGroupId.Value);
        foreach (var member in members)
        {
            if (Sessions.TryGetValue(member.UserId, out var memberSession))
            {
                await memberSession.SendAsync(outgoingMsg);
            }
            else if (member.UserId != session.UserId.Value)
            {
                _chat.SaveOfflineMessage("Group", session.UserId.Value, member.UserId, chatMsg.ToGroupId, chatMsg.Content);
            }
        }
    }

    // ==================== 公共聊天室处理 ====================

    private async Task HandlePublicMessage(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;

        var chatMsg = MessageSerializer.ExtractPayload<ChatMessageModel>(msg.Payload);
        if (chatMsg == null) return;

        var sender = _auth.GetUser(session.UserId.Value);
        var senderName = sender?.Nickname ?? session.Username;

        var outgoingMsg = new MessageEnvelope
        {
            Type = nameof(MessageType.ReceivePublicMessage),
            SenderId = session.UserId.Value,
            SenderName = senderName,
            Timestamp = DateTime.UtcNow.ToString("o"),
            Payload = JsonSerializer.SerializeToElement(new ChatMessageModel
            {
                Content = chatMsg.Content,
                ChatType = "Public"
            })
        };

        foreach (var (userId, userSession) in Sessions)
        {
            if (userId == session.UserId.Value) continue;
            if (userSession.IsInPublicRoom)
                await userSession.SendAsync(outgoingMsg);
        }

        // 回传给发送者确认
        await session.SendAsync(outgoingMsg);
    }

    /// <summary>用户断开连接时清理公共聊天室状态</summary>
    public void OnUserDisconnected(int userId)
    {
        _publicRoomUsers.Remove(userId);
    }

    // ==================== 好友管理处理 ====================

    private async Task HandleAddFriend(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<FriendRequest>(msg.Payload);
        if (req == null) return;

        var (success, message, requestId) = _friend.AddFriend(session.UserId.Value, req.TargetUserId);
        var sender = _auth.GetUser(session.UserId.Value);

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.AddFriendResponse),
            Payload = JsonSerializer.SerializeToElement(
                new FriendRequestResponse { Success = success, Message = message }, MessageSerializer.Options)
        });

        if (!success) return;

        // 双方已有待请求时自动成为好友，刷新双方列表
        if (requestId == 0)
        {
            await SendFriendListToUserAsync(session.UserId.Value);
            await SendFriendListToUserAsync(req.TargetUserId);
            return;
        }

        // 通知对方有新好友请求
        if (Sessions.TryGetValue(req.TargetUserId, out var targetSession))
        {
            await targetSession.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.FriendRequest),
                SenderId = session.UserId.Value,
                SenderName = sender?.Nickname ?? session.Username,
                Payload = JsonSerializer.SerializeToElement(new FriendRequestInfo
                {
                    RequestId = requestId,
                    FromUserId = session.UserId.Value,
                    FromUsername = session.Username,
                    FromNickname = sender?.Nickname ?? session.Username,
                    CreatedAt = DateTime.UtcNow.ToString("o")
                }, MessageSerializer.Options)
            });
        }
    }

    private async Task HandleFriendRequestResponse(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var payload = msg.Payload?.Deserialize<Dictionary<string, JsonElement>>(MessageSerializer.Options);
        if (payload == null) return;

        if (!payload.TryGetValue("accept", out var acceptEl)) return;

        var requestId = payload.TryGetValue("requestId", out var reqIdEl) ? reqIdEl.GetInt32() : 0;
        if (requestId <= 0 && payload.TryGetValue("fromUserId", out var fromUserIdEl))
            requestId = _friend.GetPendingRequestId(session.UserId.Value, fromUserIdEl.GetInt32());

        if (requestId <= 0) return;

        var fromUserId = _friend.GetFriendRequestSender(requestId);
        var accept = acceptEl.GetBoolean();
        _friend.RespondRequest(requestId, accept);

        await SendFriendListToUserAsync(session.UserId.Value);
        if (accept && fromUserId > 0)
            await SendFriendListToUserAsync(fromUserId);
    }

    private async Task HandleFriendList(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        await SendFriendListToSessionAsync(session);
    }

    private async Task SendFriendListToUserAsync(int userId)
    {
        if (Sessions.TryGetValue(userId, out var session))
            await SendFriendListToSessionAsync(session);
    }

    private async Task SendFriendListToSessionAsync(ClientSession session)
    {
        if (session.UserId == null) return;

        var friends = _friend.GetFriends(session.UserId.Value);
        var pending = _friend.GetPendingRequests(session.UserId.Value);
        var friendList = new FriendListModel
        {
            Friends = friends,
            PendingRequests = pending.Select(p => new FriendRequestInfo
            {
                RequestId = p.requestId,
                FromUserId = p.fromUserId,
                FromUsername = p.fromUsername,
                FromNickname = p.fromNickname,
                CreatedAt = p.createdAt
            }).ToList()
        };

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.FriendList),
            Payload = JsonSerializer.SerializeToElement(friendList, MessageSerializer.Options)
        });
    }

    private async Task HandleFriendRequest(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<UserSearchRequest>(msg.Payload);
        if (req == null) return;

        var users = _auth.SearchUsers(req.Keyword);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.FriendRequest),
            Payload = JsonSerializer.SerializeToElement(new UserSearchResponse { Users = users })
        });
    }

    private async Task HandleDeleteFriend(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<FriendRequest>(msg.Payload);
        if (req == null) return;

        _friend.DeleteFriend(session.UserId.Value, req.TargetUserId);

        await SendFriendListToSessionAsync(session);
        await SendFriendListToUserAsync(req.TargetUserId);
    }

    private async Task HandleRemarkFriend(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<FriendRequest>(msg.Payload);
        if (req == null) return;

        _friend.SetFriendRemark(session.UserId.Value, req.TargetUserId, req.Remark ?? "");
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.RemarkFriend),
            Payload = JsonSerializer.SerializeToElement(new FriendRequestResponse
            {
                Success = true,
                Message = "好友备注已更新"
            })
        });
    }

    // ==================== 群组管理处理 ====================

    private async Task HandleCreateGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<CreateGroupRequest>(msg.Payload);
        if (req == null) return;

        var (groupId, message) = _group.CreateGroup(session.UserId.Value, req.Name, req.Description);

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.CreateGroupResponse),
            Payload = JsonSerializer.SerializeToElement(
                new GroupActionResponse { Success = groupId > 0, Message = message }, MessageSerializer.Options)
        });

        if (groupId > 0)
            await SendGroupListToSessionAsync(session);
    }

    private async Task HandleSearchGroup(MessageEnvelope msg, ClientSession session)
    {
        var req = MessageSerializer.ExtractPayload<SearchGroupRequest>(msg.Payload);
        if (req == null) return;

        var groups = _group.SearchGroups(req.Keyword);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.SearchGroupResponse),
            Payload = JsonSerializer.SerializeToElement(new SearchGroupResponse { Groups = groups })
        });
    }

    private async Task HandleJoinGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        var (success, message) = _group.JoinGroup(session.UserId.Value, req.GroupId);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.JoinGroupResponse),
            Payload = JsonSerializer.SerializeToElement(
                new GroupActionResponse { Success = success, Message = message }, MessageSerializer.Options)
        });

        if (success)
        {
            await BroadcastGroupListToGroupAsync(req.GroupId);
            await BroadcastGroupMemberListAsync(req.GroupId);
        }
    }

    private async Task HandleInviteToGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null || req.TargetUserId == null) return;

        var (success, message) = _group.JoinGroup(req.TargetUserId.Value, req.GroupId);

        if (success && Sessions.TryGetValue(req.TargetUserId.Value, out var targetSession))
        {
            var group = _group.GetGroup(req.GroupId);
            await targetSession.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.InviteToGroupResponse),
                SenderId = session.UserId.Value,
                SenderName = session.Username,
                Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
                {
                    Success = true,
                    Message = $"你已被 {session.Username} 邀请加入群组 \"{group?.Name ?? ""}\""
                })
            });
        }

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.InviteToGroupResponse),
            Payload = JsonSerializer.SerializeToElement(new GroupActionResponse { Success = success, Message = message })
        });

        if (success)
        {
            await BroadcastGroupListToGroupAsync(req.GroupId);
            await BroadcastGroupMemberListAsync(req.GroupId);
        }
    }

    private async Task HandleLeaveGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        var (success, message) = _group.LeaveGroup(session.UserId.Value, req.GroupId);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.LeaveGroup),
            Payload = JsonSerializer.SerializeToElement(new GroupActionResponse { Success = success, Message = message })
        });

        if (success)
        {
            await BroadcastGroupListToGroupAsync(req.GroupId);
            await BroadcastGroupMemberListAsync(req.GroupId);
            await SendGroupListToSessionAsync(session);
        }
    }

    private async Task HandleRemarkGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        _group.SetGroupRemark(session.UserId.Value, req.GroupId, req.Remark ?? "");
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.RemarkGroup),
            Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
            {
                Success = true,
                Message = "群备注已更新"
            })
        });
    }

    private async Task HandleKickMember(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null || req.TargetUserId == null) return;

        var (success, message) = _group.KickMember(session.UserId.Value, req.GroupId, req.TargetUserId.Value);

        if (success)
        {
            if (Sessions.TryGetValue(req.TargetUserId.Value, out var targetSession))
            {
                await targetSession.SendAsync(new MessageEnvelope
                {
                    Type = nameof(MessageType.KickMember),
                    SenderId = session.UserId.Value,
                    Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
                    {
                        Success = true,
                        Message = "你已被移出群组",
                        GroupId = req.GroupId
                    })
                });
                await SendGroupListToSessionAsync(targetSession);
            }

            await BroadcastGroupListToGroupAsync(req.GroupId);
            await BroadcastGroupMemberListAsync(req.GroupId);
        }

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.KickMember),
            Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
            {
                Success = success,
                Message = message,
                GroupId = req.GroupId
            })
        });
    }

    private async Task HandleDissolveGroup(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        var members = _group.GetMembers(req.GroupId);
        var (success, message) = _group.DissolveGroup(session.UserId.Value, req.GroupId);

        if (success)
        {
            foreach (var member in members)
            {
                if (Sessions.TryGetValue(member.UserId, out var memberSession))
                {
                    await memberSession.SendAsync(new MessageEnvelope
                    {
                        Type = nameof(MessageType.DissolveGroup),
                        SenderId = session.UserId.Value,
                        Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
                        {
                            Success = true,
                            Message = "群组已被解散",
                            GroupId = req.GroupId
                        })
                    });
                    await SendGroupListToSessionAsync(memberSession);
                }
            }
        }

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.DissolveGroup),
            Payload = JsonSerializer.SerializeToElement(new GroupActionResponse
            {
                Success = success,
                Message = message,
                GroupId = req.GroupId
            })
        });
    }

    private async Task HandleGroupList(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        await SendGroupListToSessionAsync(session);
    }

    private async Task SendGroupListToSessionAsync(ClientSession session)
    {
        if (session.UserId == null) return;
        var groups = _group.GetUserGroups(session.UserId.Value);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.GroupList),
            Payload = JsonSerializer.SerializeToElement(new GroupListModel { Groups = groups }, MessageSerializer.Options)
        });
    }

    private async Task BroadcastGroupListToGroupAsync(int groupId)
    {
        var members = _group.GetMembers(groupId);
        foreach (var member in members)
        {
            if (Sessions.TryGetValue(member.UserId, out var memberSession))
                await SendGroupListToSessionAsync(memberSession);
        }
    }

    private async Task BroadcastGroupMemberListAsync(int groupId)
    {
        var group = _group.GetGroup(groupId);
        if (group == null) return;

        var members = _group.GetMembers(groupId);
        var model = new GroupMemberListModel
        {
            GroupId = groupId,
            GroupName = group.Name,
            Members = members
        };
        var payload = JsonSerializer.SerializeToElement(model, MessageSerializer.Options);

        foreach (var member in members)
        {
            if (Sessions.TryGetValue(member.UserId, out var memberSession))
            {
                await memberSession.SendAsync(new MessageEnvelope
                {
                    Type = nameof(MessageType.GroupMemberList),
                    Payload = payload
                });
            }
        }
    }

    private async Task HandleGroupInfo(MessageEnvelope msg, ClientSession session)
    {
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        var group = _group.GetGroup(req.GroupId);
        if (group != null)
        {
            await session.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.GroupInfo),
                Payload = JsonSerializer.SerializeToElement(group)
            });
        }
    }

    private async Task HandleGroupMemberList(MessageEnvelope msg, ClientSession session)
    {
        var req = MessageSerializer.ExtractPayload<GroupActionRequest>(msg.Payload);
        if (req == null) return;

        var group = _group.GetGroup(req.GroupId);
        var members = _group.GetMembers(req.GroupId);

        var model = new GroupMemberListModel
        {
            GroupId = req.GroupId,
            GroupName = group?.Name ?? "",
            Members = members
        };

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.GroupMemberList),
            Payload = JsonSerializer.SerializeToElement(model, MessageSerializer.Options)
        });
    }

    // ==================== 文件传输处理 ====================

    /// <summary>发送方上传文件到服务器，通知接收方有待接收文件</summary>
    private async Task HandleFileTransferData(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var data = MessageSerializer.ExtractPayload<FileTransferData>(msg.Payload);
        if (data == null || string.IsNullOrEmpty(data.DataBase64) || data.ToUserId == null) return;

        if (!_friend.AreFriends(session.UserId.Value, data.ToUserId.Value))
        {
            await session.SendAsync(ErrorMsg("对方不是你的好友，无法发送文件"));
            return;
        }

        var fileBytes = Convert.FromBase64String(data.DataBase64);
        var transferId = _file.SaveFile(session.UserId.Value, data.ToUserId.Value, data.FileName, data.FileSize, fileBytes);
        var sender = _auth.GetUser(session.UserId.Value);
        var senderName = sender?.Nickname ?? session.Username;

        var notifyPayload = new FileTransferResponse
        {
            TransferId = transferId,
            FileName = data.FileName,
            FileSize = data.FileSize,
            FromUserId = session.UserId.Value,
            FromUserName = senderName
        };

        if (Sessions.TryGetValue(data.ToUserId.Value, out var targetSession))
        {
            await targetSession.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.FileTransferRequest),
                SenderId = session.UserId.Value,
                SenderName = senderName,
                Timestamp = DateTime.UtcNow.ToString("o"),
                Payload = JsonSerializer.SerializeToElement(notifyPayload, MessageSerializer.Options)
            });
        }

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.FileTransferResponse),
            Payload = JsonSerializer.SerializeToElement(new FileTransferResponse
            {
                Accepted = true,
                TransferId = transferId,
                FileName = data.FileName,
                FileSize = data.FileSize,
                Message = data.ToUserId.Value is var uid && Sessions.ContainsKey(uid)
                    ? "文件已发送，等待对方接收"
                    : "文件已发送，对方上线后可接收"
            }, MessageSerializer.Options)
        });
    }

    /// <summary>接收方点击接收后，服务器下发文件数据</summary>
    private async Task HandleFileTransferResponse(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var resp = MessageSerializer.ExtractPayload<FileTransferResponse>(msg.Payload);
        if (resp == null || !resp.Accepted || resp.TransferId <= 0) return;

        var details = _file.GetFileDetails(resp.TransferId);
        if (details == null)
        {
            await session.SendAsync(ErrorMsg("文件不存在或已过期"));
            return;
        }

        var (fromUserId, toUserId, fileName, fileSize, fileData) = details.Value;
        if (toUserId != session.UserId.Value)
        {
            await session.SendAsync(ErrorMsg("无权接收此文件"));
            return;
        }

        var sender = _auth.GetUser(fromUserId);
        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.FileTransferData),
            SenderId = fromUserId,
            SenderName = sender?.Nickname ?? "",
            Timestamp = DateTime.UtcNow.ToString("o"),
            Payload = JsonSerializer.SerializeToElement(new FileTransferData
            {
                TransferId = resp.TransferId,
                FileName = fileName,
                FileSize = fileSize,
                DataBase64 = Convert.ToBase64String(fileData)
            }, MessageSerializer.Options)
        });
    }

    /// <summary>接收方确认已保存文件，通知发送方更新状态</summary>
    private async Task HandleFileTransferReceived(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var resp = MessageSerializer.ExtractPayload<FileTransferResponse>(msg.Payload);
        if (resp == null || resp.TransferId <= 0) return;

        var details = _file.GetFileDetails(resp.TransferId);
        if (details == null) return;

        var (fromUserId, toUserId, fileName, fileSize, _) = details.Value;
        if (toUserId != session.UserId.Value) return;

        _file.MarkReceivedByPeer(resp.TransferId);

        var receipt = new FileTransferResponse
        {
            TransferId = resp.TransferId,
            FileName = fileName,
            FileSize = fileSize,
            FromUserId = fromUserId,
            ToUserId = toUserId
        };

        if (Sessions.TryGetValue(fromUserId, out var senderSession))
        {
            await senderSession.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.FileTransferReceived),
                SenderId = session.UserId.Value,
                Timestamp = DateTime.UtcNow.ToString("o"),
                Payload = JsonSerializer.SerializeToElement(receipt, MessageSerializer.Options)
            });
            _file.MarkReceiptNotified(resp.TransferId);
        }
    }

    /// <summary>兼容旧客户端：仅含元数据的请求（不含文件体）</summary>
    private async Task HandleFileTransferRequest(MessageEnvelope msg, ClientSession session)
    {
        if (session.UserId == null) return;
        var req = MessageSerializer.ExtractPayload<FileTransferRequest>(msg.Payload);
        if (req == null) return;

        if (Sessions.TryGetValue(req.ToUserId, out var targetSession))
        {
            var sender = _auth.GetUser(session.UserId.Value);
            await targetSession.SendAsync(new MessageEnvelope
            {
                Type = nameof(MessageType.FileTransferRequest),
                SenderId = session.UserId.Value,
                SenderName = sender?.Nickname ?? session.Username,
                Payload = JsonSerializer.SerializeToElement(new FileTransferResponse
                {
                    FileName = req.FileName,
                    FileSize = req.FileSize,
                    FromUserId = session.UserId.Value,
                    FromUserName = sender?.Nickname ?? session.Username
                }, MessageSerializer.Options)
            });
        }
    }

    // ==================== 离线消息处理 ====================

    private async Task HandleOfflineMessages(ClientSession session)
    {
        if (session.UserId == null) return;
        await PushOfflineMessagesAsync(session);
    }

    private async Task PushOfflineMessagesAsync(ClientSession session)
    {
        if (session.UserId == null) return;

        var messages = _chat.GetOfflineMessages(session.UserId.Value);
        if (messages.Count == 0) return;

        await session.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.OfflineMessages),
            Payload = JsonSerializer.SerializeToElement(
                new OfflineMessagesPayload { Messages = messages }, MessageSerializer.Options)
        });
        _chat.MarkRead(session.UserId.Value);
        Console.WriteLine($"[离线消息] 向用户 {session.UserId} 推送 {messages.Count} 条");
    }

    // ==================== 辅助方法 ====================

    private static MessageEnvelope ErrorMsg(string message)
    {
        return new MessageEnvelope
        {
            Type = nameof(MessageType.Error),
            Payload = JsonSerializer.SerializeToElement(new { Message = message })
        };
    }
}
