namespace ChatClient.Services;

/// <summary>撤回消息在本地历史中的标记</summary>
public static class RecallMessageHelper
{
    public const string RecallMarker = "[RECALL]";

    public static bool IsRecalled(string content) =>
        content == RecallMarker || content.StartsWith(RecallMarker + "|", StringComparison.Ordinal);

    public static string ToRecallContent() => RecallMarker;

    public static string DisplayText(bool isSelf, string senderName) =>
        isSelf ? "你撤回了一条消息" : $"{senderName} 撤回了一条消息";
}
