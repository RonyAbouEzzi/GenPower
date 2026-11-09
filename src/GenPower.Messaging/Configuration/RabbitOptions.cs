namespace GenPower.Messaging.Configuration;

public sealed class RabbitOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "genpower";
    public string Password { get; set; } = "";
    public string VirtualHost { get; set; } = "/";
    public string AppName { get; set; } = "Client";
    public bool Enabled { get; set; } = true;
    public string Inbox => AppName == "Admin" ? "admin.inbox" : "client.inbox";
    public string FailureKey => AppName == "Admin" ? "admin.failed" : "client.failed";
    public string IncomingPrefix => AppName == "Admin" ? "client." : "admin.";
}
