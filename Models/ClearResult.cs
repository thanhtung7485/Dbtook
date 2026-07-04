namespace SqlTableCleaner.Models;

public sealed class ClearResult
{
    public required string TableName { get; init; }
    public required ClearActionType ActionType { get; init; }
    public required long RowCountBeforeDelete { get; init; }
    public required DateTime DeletedAt { get; init; }
    public required string DeletedBy { get; init; }
    public required string Status { get; init; }
    public string? ErrorMessage { get; init; }
}
