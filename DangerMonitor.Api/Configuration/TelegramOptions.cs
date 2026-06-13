namespace DangerMonitor.Api.Configuration;

public sealed class TelegramOptions
{
    public int ApiId { get; set; }
    public string ApiHash { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string SessionPath { get; set; } = "telegram.session";
    public string[] Channels { get; set; } = [];
    public bool BackfillOnStartup { get; set; }
    public int BackfillLimit { get; set; } = 50;
}
