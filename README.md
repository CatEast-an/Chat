# Chat 实时通讯系统

基于 C# / .NET 8 的桌面即时通讯应用，采用 **客户端—服务端** 架构，通过 TCP 长连接实现私聊、群聊、公共聊天室、好友管理、文件传输等功能。

---

## 目录

- [系统架构](#系统架构)
- [项目结构](#项目结构)
- [运行环境](#运行环境)
- [编译与启动](#编译与启动)
- [功能说明](#功能说明)
- [客户端使用指南](#客户端使用指南)
- [通信协议](#通信协议)
- [数据存储](#数据存储)
- [核心模块说明](#核心模块说明)
- [已知限制](#已知限制)

---

## 系统架构

```
┌─────────────────────────────────────────────────────────────┐
│                      Chat 客户端 (WinForms)                  │
│  LoginForm → MainForm → 私聊 / 群聊 / 公共聊天室 / 对话框    │
│       │                                                      │
│  ChatClientService (TCP)  ←→  MessageDispatcher (消息路由)     │
│       │                              │                       │
│  LocalDb (SQLite 本地聊天历史)        Theme / Controls         │
└──────────────────────────┬──────────────────────────────────┘
                           │ TCP :8888
                           │ [4字节长度][JSON MessageEnvelope]
┌──────────────────────────▼──────────────────────────────────┐
│                      ChatServer 服务端                       │
│  TcpChatServer → ClientSession → MessageRouter               │
│       │                                                      │
│  AuthService / FriendService / GroupService / ChatService    │
│  FileService / HeartbeatMonitor                              │
│       │                                                      │
│  ServerDb (SQLite server.db)                                 │
└─────────────────────────────────────────────────────────────┘
                           ▲
                           │
              ChatProtocol（共享协议与模型）
```

**设计要点：**

- 三项目解耦：`Chat`（客户端 UI）、`ChatServer`（服务端）、`ChatProtocol`（共享协议）
- 消息采用长度前缀帧 + JSON，解决 TCP 粘包/半包
- 客户端本地缓存聊天历史；服务端负责用户、好友、群组、离线消息、文件暂存
- 单账号单会话：同一账号已在线时，拒绝重复登录

---

## 项目结构

```
Chat/
├── Chat.sln                    # 解决方案
├── README.md                   # 本文档
│
├── ChatProtocol/               # 共享协议层
│   ├── Models/                 # 数据模型、MessageType 枚举
│   └── Protocol/               # MessageFramer、MessageSerializer
│
├── ChatServer/                 # 服务端控制台程序
│   ├── Program.cs              # 入口，监听 8888 端口
│   ├── Server/
│   │   ├── ChatServer.cs       # TCP 监听与会话管理
│   │   ├── ClientSession.cs    # 单客户端连接
│   │   ├── MessageRouter.cs    # 消息分发与业务处理
│   │   └── HeartbeatMonitor.cs # 心跳超时检测（30秒）
│   ├── Services/               # 认证、好友、群组、聊天、文件
│   └── Database/
│       └── ServerDb.cs         # SQLite 持久化
│
└── Chat/                       # WinForms 客户端
    ├── Program.cs              # 入口，启动 LoginForm
    ├── Forms/                  # 窗体
    │   ├── LoginForm.cs        # 登录 / 注册
    │   ├── MainForm.cs         # 主界面、好友/群列表、托盘
    │   ├── PrivateChatForm.cs  # 私聊
    │   ├── GroupChatForm.cs    # 群聊
    │   ├── PublicChatForm.cs   # 公共聊天室
    │   ├── AddFriendForm.cs    # 添加好友 / 选择好友 / 邀请入群
    │   ├── CreateGroupForm.cs  # 创建群组
    │   └── JoinGroupForm.cs    # 搜索加入群组
    ├── Services/
    │   ├── ChatClientService.cs    # TCP 连接、心跳、收发
    │   ├── MessageDispatcher.cs  # 服务端消息 → UI 事件
    │   └── LocalDb.cs              # 本地聊天历史
    ├── Controls/               # 自定义控件（气泡、列表项等）
    └── Theme/                  # 主题、布局、图标
```

---

## 运行环境

| 项目 | 要求 |
|------|------|
| 操作系统 | Windows 10 / 11 |
| 运行时 | [.NET 8 SDK](https://dotnet.microsoft.com/download) |
| 数据库 | SQLite（通过 Microsoft.Data.Sqlite，无需单独安装） |
| UI 库 | Guna.UI2.WinForms 2.0.4.6（客户端） |
| 网络 | 本机 `127.0.0.1:8888`（默认） |

---

## 编译与启动

### 1. 编译整个解决方案

```bash
cd Chat
dotnet build Chat.sln
```

### 2. 启动服务端（必须先启动）

```bash
dotnet run --project ChatServer
```

控制台显示 `聊天服务器已启动`、监听 `0.0.0.0:8888` 后，客户端方可连接。按 `Ctrl+C` 优雅退出。

### 3. 启动客户端

```bash
dotnet run --project Chat
```

默认连接 `127.0.0.1:8888`。可多次启动客户端实例，使用不同账号进行联调。

### 生成文件位置

| 组件 | 输出路径 |
|------|----------|
| 客户端 | `Chat/bin/Debug/net8.0-windows/Chat.exe` |
| 服务端 | `ChatServer/bin/Debug/net8.0/ChatServer.exe` |
| 服务端数据库 | 运行目录下 `server.db` |
| 客户端历史库 | 运行目录下 `chat_history_{userId}.db` |

---

## 功能说明

### 认证

| 功能 | 说明 |
|------|------|
| 注册 | 用户名 ≥3 字符，密码 ≥6 字符 |
| 登录 | 验证成功后进入主界面 |
| 重复登录 | 账号已在线时拒绝新登录，提示先退出 |
| 心跳 | 客户端每 5 秒发送，服务端 30 秒无响应断开 |

### 好友

| 功能 | 说明 |
|------|------|
| 搜索添加 | 按用户名/昵称搜索，发送好友请求 |
| 接受/拒绝 | 在线弹窗处理；登录时处理待处理请求 |
| 互加自动通过 | 双方互相添加时直接成为好友 |
| 备注 | 自定义显示名称 |
| 删除好友 | 双向解除关系，双方列表同步刷新 |
| 在线状态 | 绿点/灰点实时更新 |

### 私聊

| 功能 | 说明 |
|------|------|
| 文本消息 | 气泡样式，自己右对齐、对方左对齐 |
| 消息撤回 | 自己发送的消息 3 分钟内可撤回 |
| 复制 | 右键文本气泡复制 |
| 文件传输 | 上传至服务端，对方点击接收后下载 |
| 本地历史 | 每会话最多保留 100 条 |
| 离线消息 | 对方离线时由服务端存储，上线后拉取 |

### 群组

| 功能 | 说明 |
|------|------|
| 创建群组 | 创建者为群主 |
| 搜索加入 | 按群名关键词搜索 |
| 邀请入群 | 群主/成员通过主界面群右键邀请好友 |
| 踢出成员 | 群主右键群成员踢出 |
| 退出群组 | 普通成员可退出 |
| 解散群组 | 仅群主可解散 |
| 群备注 | 仅自己可见的群显示名 |
| 成员列表 | 群聊右侧实时显示，含在线状态与群主标识 |

### 公共聊天室

| 功能 | 说明 |
|------|------|
| 加入/离开 | 打开窗口即加入，关闭即离开 |
| 广播消息 | 仅**已打开公共聊天室**的在线用户可见 |
| 本地历史 | 消息保存在本地 `public` 会话 |

### 其他

| 功能 | 说明 |
|------|------|
| 主题切换 | 主界面标题栏切换亮色/暗色 |
| 系统托盘 | 关闭主窗口最小化到托盘 |
| 断线处理 | 服务端断开后提示并退出客户端 |

---

## 客户端使用指南

### 主界面布局

```
┌──────────────────────────────────────────────────┐
│ 标题栏：昵称、在线状态、主题/最小化/最大化/关闭    │
├────┬─────────────────────────────────────────────┤
│ 💬 │  👤 好友列表                                 │
│ 👥 │  ─────────────────                          │
│ 🌐 │  👥 我的群组                                 │
│ ➕ │                                             │
│ 🔍 │                                             │
└────┴─────────────────────────────────────────────┘
```

| 侧栏按钮 | 功能 |
|----------|------|
| 💬 | 选择好友发起私聊 |
| 👥 | 创建群组 |
| 🌐 | 打开公共聊天室 |
| ➕ | 添加好友 |
| 🔍 | 搜索并加入群组 |

### 常用操作

- **私聊**：双击好友列表中的好友
- **群聊**：双击群组列表中的群组
- **好友右键**：备注、删除聊天（仅本地）、删除好友
- **群组右键**：备注、邀请成员、退出群组、解散群组（群主）
- **私聊气泡右键**：复制、撤回（自己的消息，3 分钟内）
- **群成员右键**（群主）：踢出群组
- **关闭主窗口**：最小化到系统托盘（托盘右键可退出）

---

## 通信协议

### 帧格式

```
┌────────────────┬──────────────────────────────┐
│ 4 字节 int32   │ UTF-8 JSON 消息体             │
│ (小端，消息长度) │ MessageEnvelope 序列化结果    │
└────────────────┴──────────────────────────────┘
```

### 消息信封 (MessageEnvelope)

```json
{
  "Type": "SendPrivateMessage",
  "Payload": { ... },
  "SenderId": 1,
  "SenderName": "昵称",
  "Timestamp": "2026-06-07T12:00:00.0000000Z"
}
```

`Type` 为 `MessageType` 枚举的字符串名称，`Payload` 结构随类型变化。

### 主要消息类型

| 分类 | 客户端 → 服务端 | 服务端 → 客户端 |
|------|-----------------|---------------|
| 认证 | Login, Register | LoginResponse, RegisterResponse |
| 心跳 | Heartbeat | HeartbeatResponse |
| 私聊 | SendPrivateMessage, RecallPrivateMessage | ReceivePrivateMessage, PrivateMessageRecalled |
| 群聊 | SendGroupMessage | ReceiveGroupMessage |
| 公共室 | JoinPublicRoom, LeavePublicRoom, SendPublicMessage | ReceivePublicMessage |
| 好友 | AddFriend, DeleteFriend, RemarkFriend, FriendRequest, FriendRequestResponse | FriendList, FriendRequest |
| 群组 | CreateGroup, SearchGroup, JoinGroup, InviteToGroup, LeaveGroup, KickMember, DissolveGroup, RemarkGroup, GroupList, GroupMemberList | 各类 Response / 广播 |
| 文件 | FileTransferData, FileTransferResponse, FileTransferReceived | FileTransferRequest, FileTransferData, FileTransferReceived |
| 其他 | OfflineMessages | OfflineMessages, UserOnline, UserOffline, Error |

完整定义见 `ChatProtocol/Models/MessageType.cs`。

### 典型流程

**私聊发送**

```
客户端 SendPrivateMessage → 服务端校验好友关系
  → 对方在线：ReceivePrivateMessage
  → 对方离线：写入 OfflineMessages
  → 回显给发送方（客户端本地已显示则跳过）
```

**文件传输**

```
发送方 FileTransferData（含 Base64 文件体）→ 服务端存库
  → 接收方 FileTransferRequest 通知
  → 接收方 FileTransferResponse(Accepted=true)
  → 服务端 FileTransferData 下发文件
  → 接收方保存后 FileTransferReceived
  → 发送方更新为「对方已接收」
```

---

## 数据存储

### 服务端 (server.db)

| 表名 | 用途 |
|------|------|
| Users | 用户账号、密码哈希、昵称、在线标记 |
| Friends | 好友关系（Pending / Accepted） |
| FriendRemarks | 好友备注 |
| Groups | 群组信息 |
| GroupMembers | 群成员及角色（Owner / Admin / Member） |
| OfflineMessages | 私聊/群聊离线消息 |
| FileTransfers | 文件暂存及接收状态 |

### 客户端 (chat_history_{userId}.db)

| 表名 | 用途 |
|------|------|
| Messages | 本地聊天历史（按 conversationKey 分会话） |

会话键约定：

| 类型 | conversationKey |
|------|-----------------|
| 私聊 | `user_{对方ID}` |
| 群聊 | `group_{群ID}` |
| 公共室 | `public` |

---

## 核心模块说明

### ChatClientService

- 管理 TCP 连接生命周期
- 后台接收循环 + 线程安全发送
- 5 秒定时心跳

### MessageDispatcher

- 将 `MessageEnvelope` 按 `Type` 路由为 UI 事件
- 负责本地历史读写、离线消息入库
- 提供 `FriendListReceived`、`GroupMessageReceived` 等事件供窗体订阅

### MessageRouter（服务端）

- 所有业务逻辑的入口
- 维护 `Sessions` 字典（userId → ClientSession）
- 调用各 Service 完成持久化与消息转发

### LayoutHelper / ThemeManager

- 无边框窗体拖动、列表宽度自适应、消息气泡重排
- 亮色/暗色主题切换，全局控件刷新

### 自定义控件

| 控件 | 用途 |
|------|------|
| ChatBubble | 文本消息气泡 |
| FileBubble | 文件消息气泡（含自绘接收按钮） |
| UserListItem | 好友列表项 |
| GroupListItem | 群组列表项 |
| MemberListItem | 群成员列表项 |
| StatusIndicator | 在线状态圆点 + 文字 |

---

## 已知限制

1. **单会话**：同一账号仅允许一处在线，重复登录会被拒绝。
2. **公共聊天室**：不存储离线消息；未打开公共室的用户收不到广播。
3. **群聊**：不支持消息撤回和文件传输。
4. **好友请求**：拒绝后服务端删除请求记录；离线期间的好友请求需上线后从待处理列表处理。
5. **服务器地址**：客户端默认硬编码 `127.0.0.1:8888`，未提供 UI 配置。
6. **协议预留**：`InviteToGroup`、`KickMember` 等服务端已支持；`OnlineUserList` 等类型暂无客户端 UI。
7. **历史条数**：本地每会话最多加载 100 条历史消息。

---

## 技术栈汇总

| 层次 | 技术 |
|------|------|
| 语言 | C# 12 / .NET 8 |
| 客户端 UI | Windows Forms + Guna.UI2 |
| 网络 | System.Net.Sockets (TCP) |
| 序列化 | System.Text.Json |
| 数据库 | SQLite (Microsoft.Data.Sqlite) |
| 架构模式 | 事件驱动 + 服务端路由 |

---

## 许可证

本项目为学习/课程用途的桌面通讯系统实现，未指定开源许可证。如需二次分发，请自行补充许可声明。
