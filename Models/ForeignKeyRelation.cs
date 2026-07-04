namespace SqlTableCleaner.Models;

public sealed class ForeignKeyRelation
{
    public required string ChildFullName { get; init; }
    public required string ParentFullName { get; init; }
}
