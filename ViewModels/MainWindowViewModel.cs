using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using SqlTableCleaner.Helpers;
using SqlTableCleaner.Models;
using SqlTableCleaner.Services;

namespace SqlTableCleaner.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly AppSettingsService _settingsService = new();
    private readonly DatabaseService _databaseService = new();
    private readonly TableDependencySorter _dependencySorter = new();
    private AppSettings _settings;
    private DeleteHistoryLogger _historyLogger;
    private string _server = string.Empty;
    private string _database = string.Empty;
    private string _user = string.Empty;
    private string _password = string.Empty;
    private string _searchText = string.Empty;
    private string _connectionStatus = "Not connected";
    private string _logText = string.Empty;
    private bool _isConnected;
    private bool _isBusy;
    private ClearActionType _selectedActionType = ClearActionType.Delete;

    public MainWindowViewModel()
    {
        _settings = _settingsService.Load();
        _historyLogger = new DeleteHistoryLogger(_settings.Logging.HistoryFilePath);

        Server = _settings.Connection.Server;
        Database = _settings.Connection.Database;
        User = _settings.Connection.User;
        Password = _settings.Connection.Password;

        TablesView = CollectionViewSource.GetDefaultView(Tables);
        TablesView.Filter = FilterTable;

        TestConnectionCommand = new AsyncRelayCommand(_ => TestConnectionAsync(), _ => !IsBusy);
        RefreshCommand = new AsyncRelayCommand(_ => LoadTablesAsync(), _ => IsConnected && !IsBusy);
        ClearSelectedCommand = new AsyncRelayCommand(_ => ClearSelectedTablesAsync(), _ => IsConnected && !IsBusy);
        SelectAllCommand = new RelayCommand(_ => SetSelectionForVisibleTables(true), _ => IsConnected && !IsBusy);
        DeselectAllCommand = new RelayCommand(_ => SetSelectionForVisibleTables(false), _ => IsConnected && !IsBusy);
    }

    public ObservableCollection<TableInfo> Tables { get; } = [];
    public ICollectionView TablesView { get; }
    public IReadOnlyList<ClearActionType> ActionTypes { get; } = [ClearActionType.Delete, ClearActionType.Truncate];

    public AsyncRelayCommand TestConnectionCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ClearSelectedCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand DeselectAllCommand { get; }

    public string Server
    {
        get => _server;
        set => SetField(ref _server, value);
    }

    public string Database
    {
        get => _database;
        set => SetField(ref _database, value);
    }

    public string User
    {
        get => _user;
        set => SetField(ref _user, value);
    }

    public string Password
    {
        get => _password;
        set => SetField(ref _password, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetField(ref _searchText, value))
            {
                TablesView.Refresh();
            }
        }
    }

    public string ConnectionStatus
    {
        get => _connectionStatus;
        set => SetField(ref _connectionStatus, value);
    }

    public string LogText
    {
        get => _logText;
        set => SetField(ref _logText, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (SetField(ref _isConnected, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetField(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public ClearActionType SelectedActionType
    {
        get => _selectedActionType;
        set => SetField(ref _selectedActionType, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private async Task TestConnectionAsync()
    {
        IsBusy = true;
        try
        {
            ApplyConnectionSettingsFromUi();
            ConnectionStatus = "Testing connection...";
            await _databaseService.TestConnectionAsync(_settings.Connection);
            _settingsService.Save(_settings);

            IsConnected = true;
            ConnectionStatus = $"Connected to {_settings.Connection.Server}/{_settings.Connection.Database}";
            AppendLog("Connection successful.");
            await LoadTablesAsync();
        }
        catch (Exception ex)
        {
            IsConnected = false;
            ConnectionStatus = "Connection failed";
            AppendLog($"Connection failed: {ex.Message}");
            MessageBox.Show(ex.Message, "Connection failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadTablesAsync()
    {
        if (!IsConnected)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Tables.Clear();
            var tables = await _databaseService.GetTablesAsync(_settings.Connection, _settings.Safety.BlockedTables);
            foreach (var table in tables)
            {
                Tables.Add(table);
            }

            TablesView.Refresh();
            AppendLog($"Loaded {Tables.Count} user tables. Blocked tables cannot be selected.");
        }
        catch (Exception ex)
        {
            AppendLog($"Refresh failed: {ex.Message}");
            MessageBox.Show(ex.Message, "Refresh failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ClearSelectedTablesAsync()
    {
        var selectedTables = Tables.Where(table => table.IsSelected && !table.IsBlocked).ToList();
        if (selectedTables.Count == 0)
        {
            MessageBox.Show("Please select at least one table.", "No table selected", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var totalRows = selectedTables.Sum(table => table.RowCount);
        var confirmation = $"You are about to run {SelectedActionType} on {selectedTables.Count} table(s), current total rows: {totalRows:N0}.\n\nThis cannot be undone. Continue?";
        if (MessageBox.Show(confirmation, "Confirm clear data", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            AppendLog("Clear cancelled by user.");
            return;
        }

        IsBusy = true;
        try
        {
            var orderedTables = selectedTables;
            if (SelectedActionType == ClearActionType.Delete)
            {
                var relations = await _databaseService.GetForeignKeysAsync(_settings.Connection);
                orderedTables = _dependencySorter.SortForDelete(selectedTables, relations).ToList();
                AppendLog("DELETE order prepared by foreign-key dependency: child tables first.");
            }

            foreach (var table in orderedTables)
            {
                await ClearSingleTableAsync(table);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ClearSingleTableAsync(TableInfo table)
    {
        var deletedAt = DateTime.Now;
        var deletedBy = Environment.UserName;
        long rowCountBefore = 0;

        try
        {
            table.Status = "Counting rows...";
            rowCountBefore = await _databaseService.GetRowCountAsync(_settings.Connection, table);
            table.RowCount = rowCountBefore;

            table.Status = "Clearing...";
            await _databaseService.ClearTableAsync(_settings.Connection, table, SelectedActionType);

            table.RowCount = 0;
            table.Status = "Success";
            AppendLog($"{SelectedActionType} {table.FullName}: success, rows before clear {rowCountBefore:N0}.");

            await _historyLogger.AppendAsync(new ClearResult
            {
                TableName = table.FullName,
                ActionType = SelectedActionType,
                RowCountBeforeDelete = rowCountBefore,
                DeletedAt = deletedAt,
                DeletedBy = deletedBy,
                Status = "Success"
            });
        }
        catch (Exception ex)
        {
            var message = BuildUserFriendlyError(ex);
            table.Status = "Failed";
            AppendLog($"{SelectedActionType} {table.FullName}: failed. {message}");

            await _historyLogger.AppendAsync(new ClearResult
            {
                TableName = table.FullName,
                ActionType = SelectedActionType,
                RowCountBeforeDelete = rowCountBefore,
                DeletedAt = deletedAt,
                DeletedBy = deletedBy,
                Status = "Failed",
                ErrorMessage = message
            });
        }
    }

    private static string BuildUserFriendlyError(Exception ex)
    {
        if (ex is Microsoft.Data.SqlClient.SqlException sqlException)
        {
            var hasForeignKeyError = sqlException.Errors.Cast<Microsoft.Data.SqlClient.SqlError>()
                .Any(error => error.Number is 547 or 4712 or 3726);

            if (hasForeignKeyError)
            {
                return $"Foreign-key constraint blocked this action. SQL Server message: {sqlException.Message}";
            }
        }

        return ex.Message;
    }

    private void SetSelectionForVisibleTables(bool isSelected)
    {
        foreach (var table in TablesView.Cast<TableInfo>().Where(table => !table.IsBlocked))
        {
            table.IsSelected = isSelected;
        }
    }

    private bool FilterTable(object item)
    {
        if (item is not TableInfo table || string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return table.FullName.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyConnectionSettingsFromUi()
    {
        _settings.Connection.Server = Server.Trim();
        _settings.Connection.Database = Database.Trim();
        _settings.Connection.User = User.Trim();
        _settings.Connection.Password = Password;
        _historyLogger = new DeleteHistoryLogger(_settings.Logging.HistoryFilePath);
    }

    private void AppendLog(string message)
    {
        LogText += $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
    }

    private void RaiseCommandStates()
    {
        TestConnectionCommand.RaiseCanExecuteChanged();
        RefreshCommand.RaiseCanExecuteChanged();
        ClearSelectedCommand.RaiseCanExecuteChanged();
        SelectAllCommand.RaiseCanExecuteChanged();
        DeselectAllCommand.RaiseCanExecuteChanged();
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
