using ChatClient.Services;
using Microsoft.Data.Sqlite;

namespace ChatClient.Database;

/// <summary>
/// 客户端本地SQLite数据库：存储聊天历史记录
/// </summary>
public class LocalDb
{
    private readonly string _connectionString;
    public string DbPath { get; }

    public LocalDb(string dbPath = "chat_history.db")
    {
        DbPath = Path.IsPathRooted(dbPath)
            ? dbPath
            : Path.Combine(AppContext.BaseDirectory, dbPath);
        _connectionString = $"Data Source={DbPath}";
        Initialize();
    }

    private void Initialize()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        var sql = @"
            CREATE TABLE IF NOT EXISTS ChatHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ConversationKey TEXT NOT NULL,
                SenderId INTEGER NOT NULL,
                SenderName TEXT NOT NULL,
                Content TEXT NOT NULL,
                Timestamp TEXT NOT NULL,
                IsGroup INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS idx_history_conv ON ChatHistory(ConversationKey, Timestamp);
        ";
        using var cmd = new SqliteCommand(sql, conn);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 保存一条聊天记录
    /// </summary>
    public void SaveMessage(string conversationKey, int senderId, string senderName, string content, string timestamp, bool isGroup = false)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var checkCmd = new SqliteCommand(@"
            SELECT 1 FROM ChatHistory
            WHERE ConversationKey=@ck AND SenderId=@si AND Content=@c AND Timestamp=@t
            LIMIT 1", conn);
        checkCmd.Parameters.AddWithValue("@ck", conversationKey);
        checkCmd.Parameters.AddWithValue("@si", senderId);
        checkCmd.Parameters.AddWithValue("@c", content);
        checkCmd.Parameters.AddWithValue("@t", timestamp);
        if (checkCmd.ExecuteScalar() != null) return;

        using var cmd = new SqliteCommand(@"
            INSERT INTO ChatHistory (ConversationKey, SenderId, SenderName, Content, Timestamp, IsGroup)
            VALUES (@ck, @si, @sn, @c, @t, @ig)", conn);
        cmd.Parameters.AddWithValue("@ck", conversationKey);
        cmd.Parameters.AddWithValue("@si", senderId);
        cmd.Parameters.AddWithValue("@sn", senderName);
        cmd.Parameters.AddWithValue("@c", content);
        cmd.Parameters.AddWithValue("@t", timestamp);
        cmd.Parameters.AddWithValue("@ig", isGroup ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    /// <summary>按内容前缀更新消息（用于文件消息 pending → received）</summary>
    public void UpdateMessageByPrefix(string conversationKey, string contentPrefix, string newContent)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = new SqliteCommand(@"
            UPDATE ChatHistory SET Content = @nc
            WHERE ConversationKey = @ck AND Content LIKE @prefix || '%'", conn);
        cmd.Parameters.AddWithValue("@nc", newContent);
        cmd.Parameters.AddWithValue("@ck", conversationKey);
        cmd.Parameters.AddWithValue("@prefix", contentPrefix);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 获取指定会话的聊天历史
    /// </summary>
    public List<ChatHistoryItem> GetHistory(string conversationKey, int limit = 100)
    {
        var items = new List<ChatHistoryItem>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = new SqliteCommand(@"
            SELECT Id, ConversationKey, SenderId, SenderName, Content, Timestamp, IsGroup
            FROM ChatHistory
            WHERE ConversationKey = @ck", conn);
        cmd.Parameters.AddWithValue("@ck", conversationKey);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new ChatHistoryItem
            {
                Id = reader.GetInt32(0),
                ConversationKey = reader.GetString(1),
                SenderId = reader.GetInt32(2),
                SenderName = reader.GetString(3),
                Content = reader.GetString(4),
                Timestamp = reader.GetString(5),
                IsGroup = reader.GetInt32(6) == 1
            });
        }

        items.Sort((a, b) => ChatTimeHelper.ParseForSort(a.Timestamp).CompareTo(ChatTimeHelper.ParseForSort(b.Timestamp)));
        if (items.Count > limit)
            items = items.Skip(items.Count - limit).ToList();
        return items;
    }

    /// <summary>将指定消息标记为已撤回</summary>
    public bool RecallMessage(string conversationKey, int senderId, string originalContent, string? originalTimestamp = null)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        if (!string.IsNullOrEmpty(originalTimestamp))
        {
            using var byTime = new SqliteCommand(@"
                UPDATE ChatHistory SET Content = @recall
                WHERE ConversationKey = @ck AND SenderId = @si AND Timestamp = @ts AND Content = @c", conn);
            byTime.Parameters.AddWithValue("@recall", RecallMessageHelper.RecallMarker);
            byTime.Parameters.AddWithValue("@ck", conversationKey);
            byTime.Parameters.AddWithValue("@si", senderId);
            byTime.Parameters.AddWithValue("@ts", originalTimestamp);
            byTime.Parameters.AddWithValue("@c", originalContent);
            if (byTime.ExecuteNonQuery() > 0) return true;
        }

        using var byContent = new SqliteCommand(@"
            UPDATE ChatHistory SET Content = @recall
            WHERE Id = (
                SELECT Id FROM ChatHistory
                WHERE ConversationKey = @ck AND SenderId = @si AND Content = @c
                ORDER BY Timestamp DESC
                LIMIT 1
            )", conn);
        byContent.Parameters.AddWithValue("@recall", RecallMessageHelper.RecallMarker);
        byContent.Parameters.AddWithValue("@ck", conversationKey);
        byContent.Parameters.AddWithValue("@si", senderId);
        byContent.Parameters.AddWithValue("@c", originalContent);
        return byContent.ExecuteNonQuery() > 0;
    }

    /// <summary>删除指定会话的全部聊天记录（仅本机）</summary>
    public void DeleteConversation(string conversationKey)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = new SqliteCommand("DELETE FROM ChatHistory WHERE ConversationKey = @ck", conn);
        cmd.Parameters.AddWithValue("@ck", conversationKey);
        cmd.ExecuteNonQuery();
    }
}

/// <summary>
/// 聊天历史记录项
/// </summary>
public class ChatHistoryItem
{
    public int Id { get; set; }
    public string ConversationKey { get; set; } = string.Empty;
    public int SenderId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Timestamp { get; set; } = string.Empty;
    public bool IsGroup { get; set; }
}
