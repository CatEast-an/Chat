using ChatServer.Database;
using ChatProtocol.Models;

namespace ChatServer.Services;

/// <summary>
/// 认证服务：处理注册、登录、登出
/// </summary>
public class AuthService
{
    private readonly ServerDb _db;

    public AuthService(ServerDb db) => _db = db;

    public (bool success, string message, int userId, string nickname) Login(string username, string password)
    {
        var hash = ServerDb.HashPassword(password);
        var user = _db.LoginUser(username, hash);
        if (user == null)
            return (false, "用户名或密码错误", 0, "");

        return (true, "登录成功", user.Id, user.Nickname);
    }

    public (bool success, string message) Register(string username, string password, string nickname)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length < 3)
            return (false, "用户名至少3个字符");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            return (false, "密码至少6个字符");
        if (string.IsNullOrWhiteSpace(nickname))
            nickname = username;

        var hash = ServerDb.HashPassword(password);
        var userId = _db.RegisterUser(username, hash, nickname);
        if (userId == null)
            return (false, "用户名已存在");

        return (true, "注册成功");
    }

    public void SetOnline(int userId, bool online)
    {
        _db.SetUserOnline(userId, online);
    }

    public UserModel? GetUser(int userId)
    {
        return _db.GetUserById(userId);
    }

    public List<UserModel> SearchUsers(string keyword)
    {
        return _db.SearchUsers(keyword);
    }
}
