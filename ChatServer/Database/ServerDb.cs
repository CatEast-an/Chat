using Microsoft.Data.Sqlite;
using ChatProtocol.Models;

namespace ChatServer.Database;

/// <summary>
/// 服务端SQLite数据库：初始化建表 + 各业务CRUD方法
/// </summary>
public class ServerDb
{
    private readonly string _connectionString;

    public ServerDb(string dbPath = "chat_server.db")
    {
        _connectionString = $"Data Source={dbPath}";
        Initialize();
    }

    /// <summary>
    /// 创建所有表结构
    /// </summary>
    private void Initialize()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        var sql = @"
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                Nickname TEXT NOT NULL,
                CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                IsOnline INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Friends (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL,
                FriendId INTEGER NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Pending',
                CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                FOREIGN KEY (UserId) REFERENCES Users(Id),
                FOREIGN KEY (FriendId) REFERENCES Users(Id),
                UNIQUE(UserId, FriendId)
            );

            CREATE TABLE IF NOT EXISTS Groups (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                OwnerId INTEGER NOT NULL,
                Description TEXT,
                CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                FOREIGN KEY (OwnerId) REFERENCES Users(Id)
            );

            CREATE TABLE IF NOT EXISTS GroupMembers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                GroupId INTEGER NOT NULL,
                UserId INTEGER NOT NULL,
                Role TEXT NOT NULL DEFAULT 'Member',
                JoinedAt TEXT NOT NULL DEFAULT (datetime('now')),
                FOREIGN KEY (GroupId) REFERENCES Groups(Id),
                FOREIGN KEY (UserId) REFERENCES Users(Id),
                UNIQUE(GroupId, UserId)
            );

            CREATE TABLE IF NOT EXISTS OfflineMessages (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                MessageType TEXT NOT NULL,
                FromUserId INTEGER NOT NULL,
                ToUserId INTEGER,
                ToGroupId INTEGER,
                Content TEXT NOT NULL,
                SentAt TEXT NOT NULL DEFAULT (datetime('now')),
                IsRead INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS FileTransfers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FromUserId INTEGER NOT NULL,
                ToUserId INTEGER,
                ToGroupId INTEGER,
                FileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                FileData BLOB NOT NULL,
                SentAt TEXT NOT NULL DEFAULT (datetime('now'))
            );

            CREATE TABLE IF NOT EXISTS FriendRemarks (
                UserId INTEGER NOT NULL,
                FriendId INTEGER NOT NULL,
                Remark TEXT NOT NULL DEFAULT '',
                PRIMARY KEY (UserId, FriendId)
            );
        ";

        using var cmd = new SqliteCommand(sql, conn);
        cmd.ExecuteNonQuery();

        TryAddColumn(conn, "GroupMembers", "Remark", "TEXT NOT NULL DEFAULT ''");
        TryAddColumn(conn, "FileTransfers", "ReceivedByPeer", "INTEGER NOT NULL DEFAULT 0");
        TryAddColumn(conn, "FileTransfers", "ReceiptNotified", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void TryAddColumn(SqliteConnection conn, string table, string column, string definition)
    {
        try
        {
            using var cmd = new SqliteCommand($"ALTER TABLE {table} ADD COLUMN {column} {definition}", conn);
            cmd.ExecuteNonQuery();
        }
        catch (SqliteException) { /* 列已存在 */ }
    }

    /// <summary>
    /// 获取新的数据库连接
    /// </summary>
    public SqliteConnection GetConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    // ========== 用户相关 ==========

    public int? RegisterUser(string username, string passwordHash, string nickname)
    {
        using var conn = GetConnection();
        // 检查重名
        using var checkCmd = new SqliteCommand("SELECT Id FROM Users WHERE Username = @u", conn);
        checkCmd.Parameters.AddWithValue("@u", username);
        if (checkCmd.ExecuteScalar() != null) return null;

        using var cmd = new SqliteCommand(
            "INSERT INTO Users (Username, PasswordHash, Nickname) VALUES (@u, @p, @n); SELECT last_insert_rowid();", conn);
        cmd.Parameters.AddWithValue("@u", username);
        cmd.Parameters.AddWithValue("@p", passwordHash);
        cmd.Parameters.AddWithValue("@n", nickname);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public UserModel? LoginUser(string username, string passwordHash)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT Id, Username, Nickname FROM Users WHERE Username = @u AND PasswordHash = @p", conn);
        cmd.Parameters.AddWithValue("@u", username);
        cmd.Parameters.AddWithValue("@p", passwordHash);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var user = new UserModel
        {
            Id = reader.GetInt32(0),
            Username = reader.GetString(1),
            Nickname = reader.GetString(2)
        };

        // 更新在线状态
        reader.Close();
        using var updateCmd = new SqliteCommand("UPDATE Users SET IsOnline = 1 WHERE Id = @id", conn);
        updateCmd.Parameters.AddWithValue("@id", user.Id);
        updateCmd.ExecuteNonQuery();

        return user;
    }

    public void SetUserOnline(int userId, bool online)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand("UPDATE Users SET IsOnline = @o WHERE Id = @id", conn);
        cmd.Parameters.AddWithValue("@o", online ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    public UserModel? GetUserById(int userId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT Id, Username, Nickname, IsOnline, CreatedAt FROM Users WHERE Id = @id", conn);
        cmd.Parameters.AddWithValue("@id", userId);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return new UserModel
        {
            Id = reader.GetInt32(0),
            Username = reader.GetString(1),
            Nickname = reader.GetString(2),
            IsOnline = reader.GetInt32(3) == 1,
            CreatedAt = reader.GetString(4)
        };
    }

    public List<UserModel> SearchUsers(string keyword)
    {
        var users = new List<UserModel>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT Id, Username, Nickname, IsOnline FROM Users WHERE Username LIKE @k OR Nickname LIKE @k LIMIT 50", conn);
        cmd.Parameters.AddWithValue("@k", $"%{keyword}%");
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            users.Add(new UserModel
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                Nickname = reader.GetString(2),
                IsOnline = reader.GetInt32(3) == 1
            });
        }
        return users;
    }

    // ========== 好友相关 ==========

    public (bool success, string message, int requestId) AddFriend(int userId, int friendId)
    {
        using var conn = GetConnection();
        // 检查是否已是好友
        using var checkCmd = new SqliteCommand(
            "SELECT Status FROM Friends WHERE ((UserId=@u AND FriendId=@f) OR (UserId=@f AND FriendId=@u)) AND Status='Accepted'",
            conn);
        checkCmd.Parameters.AddWithValue("@u", userId);
        checkCmd.Parameters.AddWithValue("@f", friendId);
        if (checkCmd.ExecuteScalar() != null)
            return (false, "已经是好友了", 0);

        // 检查是否有待处理请求
        using var pendingCmd = new SqliteCommand(
            "SELECT Id FROM Friends WHERE UserId=@u AND FriendId=@f AND Status='Pending'", conn);
        pendingCmd.Parameters.AddWithValue("@u", userId);
        pendingCmd.Parameters.AddWithValue("@f", friendId);
        if (pendingCmd.ExecuteScalar() != null)
            return (false, "已发送过好友请求", 0);

        // 检查对方是否已向你发送请求，若是则直接接受
        using var reverseCmd = new SqliteCommand(
            "SELECT Id FROM Friends WHERE UserId=@f AND FriendId=@u AND Status='Pending'", conn);
        reverseCmd.Parameters.AddWithValue("@u", userId);
        reverseCmd.Parameters.AddWithValue("@f", friendId);
        var reverseId = reverseCmd.ExecuteScalar();
        if (reverseId != null)
        {
            using var acceptCmd = new SqliteCommand(
                "UPDATE Friends SET Status='Accepted' WHERE Id=@id", conn);
            acceptCmd.Parameters.AddWithValue("@id", reverseId);
            acceptCmd.ExecuteNonQuery();
            return (true, "已接受对方的好友请求", 0);
        }

        using var cmd = new SqliteCommand(
            "INSERT INTO Friends (UserId, FriendId, Status) VALUES (@u, @f, 'Pending')", conn);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.Parameters.AddWithValue("@f", friendId);
        cmd.ExecuteNonQuery();

        using var idCmd = new SqliteCommand("SELECT last_insert_rowid()", conn);
        var requestId = Convert.ToInt32(idCmd.ExecuteScalar());
        return (true, "好友请求已发送", requestId);
    }

    public int GetPendingRequestId(int toUserId, int fromUserId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT Id FROM Friends WHERE UserId=@from AND FriendId=@to AND Status='Pending'", conn);
        cmd.Parameters.AddWithValue("@from", fromUserId);
        cmd.Parameters.AddWithValue("@to", toUserId);
        var result = cmd.ExecuteScalar();
        return result != null ? Convert.ToInt32(result) : 0;
    }

    public int GetFriendRequestSender(int requestId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand("SELECT UserId FROM Friends WHERE Id=@id", conn);
        cmd.Parameters.AddWithValue("@id", requestId);
        var result = cmd.ExecuteScalar();
        return result != null ? Convert.ToInt32(result) : 0;
    }

    public (bool success, string message) RespondFriendRequest(int requestId, bool accept)
    {
        using var conn = GetConnection();
        if (accept)
        {
            using var cmd = new SqliteCommand("UPDATE Friends SET Status='Accepted' WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", requestId);
            cmd.ExecuteNonQuery();
            return (true, "已接受好友请求");
        }
        else
        {
            using var cmd = new SqliteCommand("DELETE FROM Friends WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", requestId);
            cmd.ExecuteNonQuery();
            return (true, "已拒绝好友请求");
        }
    }

    public bool AreFriends(int userId, int friendId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT 1 FROM Friends WHERE ((UserId=@u AND FriendId=@f) OR (UserId=@f AND FriendId=@u)) AND Status='Accepted' LIMIT 1",
            conn);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.Parameters.AddWithValue("@f", friendId);
        return cmd.ExecuteScalar() != null;
    }

    public void DeleteFriend(int userId, int friendId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "DELETE FROM Friends WHERE (UserId=@u AND FriendId=@f) OR (UserId=@f AND FriendId=@u)", conn);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.Parameters.AddWithValue("@f", friendId);
        cmd.ExecuteNonQuery();

        using var remarkCmd = new SqliteCommand(
            "DELETE FROM FriendRemarks WHERE (UserId=@u AND FriendId=@f) OR (UserId=@f AND FriendId=@u)", conn);
        remarkCmd.Parameters.AddWithValue("@u", userId);
        remarkCmd.Parameters.AddWithValue("@f", friendId);
        remarkCmd.ExecuteNonQuery();
    }

    public void SetFriendRemark(int userId, int friendId, string remark)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            INSERT INTO FriendRemarks (UserId, FriendId, Remark) VALUES (@u, @f, @r)
            ON CONFLICT(UserId, FriendId) DO UPDATE SET Remark=@r", conn);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.Parameters.AddWithValue("@f", friendId);
        cmd.Parameters.AddWithValue("@r", remark);
        cmd.ExecuteNonQuery();
    }

    public List<UserModel> GetFriends(int userId)
    {
        var friends = new List<UserModel>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT u.Id, u.Username, u.Nickname, u.IsOnline, COALESCE(fr.Remark, '')
            FROM Users u
            INNER JOIN Friends f ON (f.UserId = u.Id OR f.FriendId = u.Id)
            LEFT JOIN FriendRemarks fr ON fr.UserId = @uid AND fr.FriendId = u.Id
            WHERE (f.UserId = @uid OR f.FriendId = @uid) AND f.Status = 'Accepted' AND u.Id != @uid", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            friends.Add(new UserModel
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                Nickname = reader.GetString(2),
                IsOnline = reader.GetInt32(3) == 1,
                Remark = reader.GetString(4)
            });
        }
        return friends;
    }

    public List<(int requestId, int fromUserId, string fromUsername, string fromNickname, string createdAt)> GetPendingRequests(int userId)
    {
        var requests = new List<(int, int, string, string, string)>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT f.Id, u.Id, u.Username, u.Nickname, f.CreatedAt
            FROM Friends f INNER JOIN Users u ON f.UserId = u.Id
            WHERE f.FriendId = @uid AND f.Status = 'Pending'", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            requests.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }
        return requests;
    }

    // ========== 群组相关 ==========

    public (int groupId, string message) CreateGroup(int ownerId, string name, string description)
    {
        using var conn = GetConnection();

        using var dupCmd = new SqliteCommand("SELECT Id FROM Groups WHERE Name=@n COLLATE NOCASE", conn);
        dupCmd.Parameters.AddWithValue("@n", name.Trim());
        if (dupCmd.ExecuteScalar() != null)
            return (0, "已存在同名群组，请更换名称");

        using var cmd = new SqliteCommand(
            "INSERT INTO Groups (Name, OwnerId, Description) VALUES (@n, @o, @d); SELECT last_insert_rowid();", conn);
        cmd.Parameters.AddWithValue("@n", name);
        cmd.Parameters.AddWithValue("@o", ownerId);
        cmd.Parameters.AddWithValue("@d", description);
        var groupId = Convert.ToInt32(cmd.ExecuteScalar());

        // 将群主加为Owner成员
        using var memberCmd = new SqliteCommand(
            "INSERT INTO GroupMembers (GroupId, UserId, Role) VALUES (@g, @u, 'Owner')", conn);
        memberCmd.Parameters.AddWithValue("@g", groupId);
        memberCmd.Parameters.AddWithValue("@u", ownerId);
        memberCmd.ExecuteNonQuery();

        return (groupId, "群组创建成功");
    }

    public List<GroupModel> SearchGroups(string keyword)
    {
        var groups = new List<GroupModel>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT g.Id, g.Name, g.OwnerId, u.Username, g.Description, g.CreatedAt,
                   (SELECT COUNT(*) FROM GroupMembers WHERE GroupId = g.Id) as MemberCount
            FROM Groups g INNER JOIN Users u ON g.OwnerId = u.Id
            WHERE g.Name LIKE @k LIMIT 50", conn);
        cmd.Parameters.AddWithValue("@k", $"%{keyword}%");
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            groups.Add(new GroupModel
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                OwnerId = reader.GetInt32(2),
                OwnerName = reader.GetString(3),
                Description = reader.IsDBNull(4) ? "" : reader.GetString(4),
                MemberCount = reader.GetInt32(6),
                CreatedAt = reader.GetString(5)
            });
        }
        return groups;
    }

    public (bool success, string message) JoinGroup(int userId, int groupId)
    {
        using var conn = GetConnection();
        // 检查是否已是成员
        using var checkCmd = new SqliteCommand(
            "SELECT Id FROM GroupMembers WHERE GroupId=@g AND UserId=@u", conn);
        checkCmd.Parameters.AddWithValue("@g", groupId);
        checkCmd.Parameters.AddWithValue("@u", userId);
        if (checkCmd.ExecuteScalar() != null)
            return (false, "已是群成员");

        using var cmd = new SqliteCommand(
            "INSERT INTO GroupMembers (GroupId, UserId, Role) VALUES (@g, @u, 'Member')", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.ExecuteNonQuery();
        return (true, "加入群组成功");
    }

    public (bool success, string message) KickMember(int operatorId, int groupId, int targetUserId)
    {
        using var conn = GetConnection();
        // 验证操作者权限
        var role = GetMemberRole(groupId, operatorId);
        if (role != "Owner" && role != "Admin")
            return (false, "权限不足");

        var targetRole = GetMemberRole(groupId, targetUserId);
        if (targetRole == "Owner")
            return (false, "不能移除群主");

        using var cmd = new SqliteCommand(
            "DELETE FROM GroupMembers WHERE GroupId=@g AND UserId=@u", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.Parameters.AddWithValue("@u", targetUserId);
        cmd.ExecuteNonQuery();
        return (true, "已移除成员");
    }

    public (bool success, string message) LeaveGroup(int userId, int groupId)
    {
        using var conn = GetConnection();
        var role = GetMemberRole(groupId, userId);
        if (role == "Owner")
            return (false, "群主不能退出，请先转让群主或解散群组");

        using var cmd = new SqliteCommand(
            "DELETE FROM GroupMembers WHERE GroupId=@g AND UserId=@u", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.ExecuteNonQuery();
        return (true, "已退出群组");
    }

    public (bool success, string message) DissolveGroup(int userId, int groupId)
    {
        using var conn = GetConnection();
        var role = GetMemberRole(groupId, userId);
        if (role != "Owner")
            return (false, "只有群主可以解散群组");

        using var cmd = new SqliteCommand(
            "DELETE FROM GroupMembers WHERE GroupId=@g; DELETE FROM Groups WHERE Id=@g; DELETE FROM OfflineMessages WHERE ToGroupId=@g", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.ExecuteNonQuery();
        return (true, "群组已解散");
    }

    public string GetMemberRole(int groupId, int userId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT Role FROM GroupMembers WHERE GroupId=@g AND UserId=@u", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.Parameters.AddWithValue("@u", userId);
        return cmd.ExecuteScalar() as string ?? "";
    }

    public GroupModel? GetGroupById(int groupId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT g.Id, g.Name, g.OwnerId, u.Username, g.Description, g.CreatedAt,
                   (SELECT COUNT(*) FROM GroupMembers WHERE GroupId=g.Id)
            FROM Groups g INNER JOIN Users u ON g.OwnerId=u.Id
            WHERE g.Id=@id", conn);
        cmd.Parameters.AddWithValue("@id", groupId);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return new GroupModel
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            OwnerId = reader.GetInt32(2),
            OwnerName = reader.GetString(3),
            Description = reader.IsDBNull(4) ? "" : reader.GetString(4),
            MemberCount = reader.GetInt32(6),
            CreatedAt = reader.GetString(5)
        };
    }

    public List<GroupMemberModel> GetGroupMembers(int groupId)
    {
        var members = new List<GroupMemberModel>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT gm.UserId, u.Username, u.Nickname, gm.Role, u.IsOnline
            FROM GroupMembers gm INNER JOIN Users u ON gm.UserId = u.Id
            WHERE gm.GroupId = @g", conn);
        cmd.Parameters.AddWithValue("@g", groupId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            members.Add(new GroupMemberModel
            {
                UserId = reader.GetInt32(0),
                Username = reader.GetString(1),
                Nickname = reader.GetString(2),
                Role = reader.GetString(3),
                IsOnline = reader.GetInt32(4) == 1
            });
        }
        return members;
    }

    public void SetGroupRemark(int userId, int groupId, string remark)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "UPDATE GroupMembers SET Remark=@r WHERE GroupId=@g AND UserId=@u", conn);
        cmd.Parameters.AddWithValue("@r", remark);
        cmd.Parameters.AddWithValue("@g", groupId);
        cmd.Parameters.AddWithValue("@u", userId);
        cmd.ExecuteNonQuery();
    }

    public List<GroupModel> GetUserGroups(int userId)
    {
        var groups = new List<GroupModel>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT g.Id, g.Name, g.OwnerId, u.Username, g.Description, g.CreatedAt,
                   (SELECT COUNT(*) FROM GroupMembers WHERE GroupId=g.Id), COALESCE(gm.Remark, '')
            FROM Groups g
            INNER JOIN Users u ON g.OwnerId=u.Id
            INNER JOIN GroupMembers gm ON g.Id=gm.GroupId
            WHERE gm.UserId=@uid", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            groups.Add(new GroupModel
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                OwnerId = reader.GetInt32(2),
                OwnerName = reader.GetString(3),
                Description = reader.IsDBNull(4) ? "" : reader.GetString(4),
                MemberCount = reader.GetInt32(6),
                CreatedAt = reader.GetString(5),
                Remark = reader.GetString(7)
            });
        }
        return groups;
    }

    // ========== 消息相关 ==========

    public int SaveOfflineMessage(string messageType, int fromUserId, int? toUserId, int? toGroupId, string content)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            INSERT INTO OfflineMessages (MessageType, FromUserId, ToUserId, ToGroupId, Content, SentAt)
            VALUES (@mt, @f, @tu, @tg, @c, @sentAt); SELECT last_insert_rowid();", conn);
        cmd.Parameters.AddWithValue("@mt", messageType);
        cmd.Parameters.AddWithValue("@f", fromUserId);
        cmd.Parameters.AddWithValue("@tu", toUserId as object ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tg", toGroupId as object ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@c", content);
        cmd.Parameters.AddWithValue("@sentAt", DateTime.UtcNow.ToString("o"));
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<OfflineMessageDto> GetOfflineMessages(int userId)
    {
        var messages = new List<OfflineMessageDto>();
        using var conn = GetConnection();
        // 获取私聊离线消息
        using var cmd = new SqliteCommand(@"
            SELECT om.Id, om.FromUserId, u.Nickname, om.Content, om.MessageType, om.ToGroupId, om.SentAt
            FROM OfflineMessages om
            INNER JOIN Users u ON om.FromUserId = u.Id
            WHERE om.ToUserId = @uid AND om.IsRead = 0
            ORDER BY om.SentAt", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            messages.Add(new OfflineMessageDto
            {
                Id = reader.GetInt32(0),
                FromUserId = reader.GetInt32(1),
                FromUserName = reader.GetString(2),
                Content = reader.GetString(3),
                MessageType = reader.GetString(4),
                ToGroupId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                SentAt = reader.GetString(6)
            });
        }
        return messages;
    }

    public List<OfflineMessageDto> GetGroupOfflineMessages(int userId, int groupId)
    {
        var messages = new List<OfflineMessageDto>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT om.Id, om.FromUserId, u.Nickname, om.Content, om.MessageType, om.ToGroupId, om.SentAt
            FROM OfflineMessages om
            INNER JOIN Users u ON om.FromUserId = u.Id
            WHERE om.ToUserId = @uid AND om.ToGroupId = @gid AND om.IsRead = 0
            ORDER BY om.SentAt", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        cmd.Parameters.AddWithValue("@gid", groupId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            messages.Add(new OfflineMessageDto
            {
                Id = reader.GetInt32(0),
                FromUserId = reader.GetInt32(1),
                FromUserName = reader.GetString(2),
                Content = reader.GetString(3),
                MessageType = reader.GetString(4),
                ToGroupId = reader.GetInt32(5),
                SentAt = reader.GetString(6)
            });
        }
        return messages;
    }

    public void MarkOfflineMessagesRead(int userId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "UPDATE OfflineMessages SET IsRead = 1 WHERE ToUserId = @uid AND IsRead = 0", conn);
        cmd.Parameters.AddWithValue("@uid", userId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>删除未读的私聊离线消息（撤回时使用）</summary>
    public void DeleteUnreadPrivateOfflineMessage(int toUserId, int fromUserId, string content)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            DELETE FROM OfflineMessages
            WHERE ToUserId = @tu AND FromUserId = @fu AND Content = @c AND IsRead = 0
              AND MessageType = 'Private'", conn);
        cmd.Parameters.AddWithValue("@tu", toUserId);
        cmd.Parameters.AddWithValue("@fu", fromUserId);
        cmd.Parameters.AddWithValue("@c", content);
        cmd.ExecuteNonQuery();
    }

    // ========== 文件传输相关 ==========

    public int SaveFileTransfer(int fromUserId, int toUserId, string fileName, long fileSize, byte[] fileData)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            INSERT INTO FileTransfers (FromUserId, ToUserId, FileName, FileSize, FileData)
            VALUES (@f, @t, @fn, @fs, @fd); SELECT last_insert_rowid();", conn);
        cmd.Parameters.AddWithValue("@f", fromUserId);
        cmd.Parameters.AddWithValue("@t", toUserId);
        cmd.Parameters.AddWithValue("@fn", fileName);
        cmd.Parameters.AddWithValue("@fs", fileSize);
        cmd.Parameters.AddWithValue("@fd", fileData);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public (string fileName, long fileSize, byte[] fileData)? GetFileTransfer(int transferId)
    {
        var details = GetFileTransferDetails(transferId);
        if (details == null) return null;
        return (details.Value.fileName, details.Value.fileSize, details.Value.fileData);
    }

    public (int fromUserId, int toUserId, string fileName, long fileSize, byte[] fileData)? GetFileTransferDetails(int transferId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "SELECT FromUserId, ToUserId, FileName, FileSize, FileData FROM FileTransfers WHERE Id = @id", conn);
        cmd.Parameters.AddWithValue("@id", transferId);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetInt64(3), (byte[])reader.GetValue(4));
    }

    public void MarkFileReceivedByPeer(int transferId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "UPDATE FileTransfers SET ReceivedByPeer = 1 WHERE Id = @id", conn);
        cmd.Parameters.AddWithValue("@id", transferId);
        cmd.ExecuteNonQuery();
    }

    public void MarkFileReceiptNotified(int transferId)
    {
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(
            "UPDATE FileTransfers SET ReceiptNotified = 1 WHERE Id = @id", conn);
        cmd.Parameters.AddWithValue("@id", transferId);
        cmd.ExecuteNonQuery();
    }

    public List<(int transferId, int toUserId, string fileName, long fileSize)> GetPendingReceiptsForSender(int fromUserId)
    {
        var list = new List<(int, int, string, long)>();
        using var conn = GetConnection();
        using var cmd = new SqliteCommand(@"
            SELECT Id, ToUserId, FileName, FileSize FROM FileTransfers
            WHERE FromUserId = @f AND ReceivedByPeer = 1 AND ReceiptNotified = 0", conn);
        cmd.Parameters.AddWithValue("@f", fromUserId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            list.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetInt64(3)));
        return list;
    }

    // ========== 通用 ==========

    /// <summary>
    /// 对密码进行SHA256哈希
    /// </summary>
    public static string HashPassword(string password)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(password + "ChatSalt2026"));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
