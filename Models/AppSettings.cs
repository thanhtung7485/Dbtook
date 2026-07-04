namespace SqlTableCleaner.Models;

public sealed class AppSettings
{
    public ConnectionSettings Connection { get; set; } = new();
    public SafetySettings Safety { get; set; } = new();
    public LoggingSettings Logging { get; set; } = new();
}

public sealed class ConnectionSettings
{
    public string Server { get; set; } = string.Empty;
    public string Database { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool TrustServerCertificate { get; set; } = true;
    public bool Encrypt { get; set; } = true;
    public int ConnectionTimeout { get; set; } = 15;
}

public sealed class SafetySettings
{
    public List<string> BlockedTables { get; set; } = [];
}

public sealed class LoggingSettings
{
    public string HistoryFilePath { get; set; } = "Logs/delete-history.csv";
}
