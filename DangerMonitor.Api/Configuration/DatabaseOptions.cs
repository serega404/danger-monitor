namespace DangerMonitor.Api.Configuration;

public sealed class DatabaseOptions
{
    public string ConnectionString { get; set; } = "Data Source=danger-monitor.db";
}
