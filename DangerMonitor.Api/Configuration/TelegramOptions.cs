namespace DangerMonitor.Api.Configuration;

public sealed class TelegramOptions
{
    public int ApiId { get; set; }
    public string ApiHash { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string SessionPath { get; set; } = "telegram.session";
    public string VerificationCode { get; set; } = string.Empty;
    public string TwoFactorPassword { get; set; } = string.Empty;
    public string[] Channels { get; set; } = [];
    public bool BackfillOnStartup { get; set; }
    public int BackfillLimit { get; set; } = 50;
    public ProxyOptions Proxy { get; set; } = new();
}

public sealed class ProxyOptions
{
    public bool Enabled { get; set; }

    /// <summary>
    /// Full MTProxy URL, e.g. "https://t.me/proxy?server=1.2.3.4&amp;port=443&amp;secret=dd..."
    /// If set, Host/Port/Secret are ignored.
    /// </summary>
    public string MtProxyUrl { get; set; } = string.Empty;

    /// <summary>MTProxy server host (used when MtProxyUrl is empty).</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>MTProxy server port (used when MtProxyUrl is empty).</summary>
    public int Port { get; set; }

    /// <summary>MTProxy secret (optional, used when MtProxyUrl is empty).</summary>
    public string Secret { get; set; } = string.Empty;
}
