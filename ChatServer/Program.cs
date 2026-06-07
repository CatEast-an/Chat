using ChatServer.Server;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.Title = "聊天服务器";

var server = new TcpChatServer(port: 8888);

// 注册 Ctrl+C 优雅退出
Console.CancelKeyPress += (sender, e) =>
{
    e.Cancel = true;
    Console.WriteLine("\n正在关闭服务器...");
    server.Stop();
    Environment.Exit(0);
};

try
{
    await server.StartAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"服务器启动失败: {ex.Message}");
    Console.ReadLine();
}
