namespace GenPower.Messaging.Configuration;

public sealed class RabbitOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "genpower";
    public string Password { get; set; } = "";
    public string VirtualHost { get; set; } = "/";
    public string AppName { get; set; } = "GenPower";
    public bool Enabled { get; set; } = true;
    public string Inbox => AppName == "Diesel" ? "diesel.inbox" : "genpower.inbox";
    public string FailureKey => AppName == "Diesel" ? "diesel.failed" : "genpower.failed";
    public string IncomingPrefix => AppName == "Diesel" ? "genpower." : "diesel.";
}
