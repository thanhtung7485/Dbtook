using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SqlTableCleaner.Models;

public sealed class TableInfo : INotifyPropertyChanged
{
    private bool _isSelected;
    private string _status = string.Empty;
    private long _rowCount;

    public required string SchemaName { get; init; }
    public required string TableName { get; init; }
    public bool IsBlocked { get; init; }

    public string FullName => $"{SchemaName}.{TableName}";
    public string QuotedName => $"[{SchemaName.Replace("]", "]]")}].[{TableName.Replace("]", "]]")}]";

    public long RowCount
    {
        get => _rowCount;
        set => SetField(ref _rowCount, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (IsBlocked)
            {
                SetField(ref _isSelected, false);
                return;
            }

            SetField(ref _isSelected, value);
        }
    }

    public string Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
