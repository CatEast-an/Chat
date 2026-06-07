using ChatServer.Database;
using ChatProtocol.Models;

namespace ChatServer.Services;

/// <summary>
/// 文件服务：文件存储、转发
/// </summary>
public class FileService
{
    private readonly ServerDb _db;

    public FileService(ServerDb db) => _db = db;

    public int SaveFile(int fromUserId, int toUserId, string fileName, long fileSize, byte[] fileData)
    {
        return _db.SaveFileTransfer(fromUserId, toUserId, fileName, fileSize, fileData);
    }

    public (string fileName, long fileSize, byte[] fileData)? GetFile(int transferId)
    {
        return _db.GetFileTransfer(transferId);
    }

    public (int fromUserId, int toUserId, string fileName, long fileSize, byte[] fileData)? GetFileDetails(int transferId)
    {
        return _db.GetFileTransferDetails(transferId);
    }

    public void MarkReceivedByPeer(int transferId) => _db.MarkFileReceivedByPeer(transferId);

    public void MarkReceiptNotified(int transferId) => _db.MarkFileReceiptNotified(transferId);

    public List<(int transferId, int toUserId, string fileName, long fileSize)> GetPendingReceiptsForSender(int fromUserId) =>
        _db.GetPendingReceiptsForSender(fromUserId);
}
