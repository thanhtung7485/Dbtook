using System.Collections.ObjectModel;
using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using Microsoft.Win32;
using SqlTableCleaner.Helpers;
using SqlTableCleaner.Models;
using SqlTableCleaner.Services;

namespace SqlTableCleaner.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly OcelotFileService _fileService = new();
    private OcelotDocument? _document;
    private string _searchText = string.Empty;
    private string _statusText = "Mở file Ocelot.json để bắt đầu.";
    private string _filePathDisplay = "(chưa mở file)";
    private OcelotRouteRow? _selectedRoute;

    public MainWindowViewModel()
    {
        Routes = [];
        RoutesView = CollectionViewSource.GetDefaultView(Routes);
        RoutesView.Filter = FilterRoute;

        OpenFileCommand = new RelayCommand(_ => OpenFile());
        SaveFileCommand = new RelayCommand(_ => SaveFile(), _ => HasOpenFile);
        SaveAsFileCommand = new RelayCommand(_ => SaveAsFile(), _ => HasOpenFile);
        AddRouteCommand = new RelayCommand(_ => AddRoute(), _ => HasOpenFile);
        DeleteRouteCommand = new RelayCommand(_ => DeleteSelectedRoutes(), _ => HasOpenFile && SelectedRoute is not null);
    }

    public ObservableCollection<OcelotRouteRow> Routes { get; }

    public ICollectionView RoutesView { get; }

    public RelayCommand OpenFileCommand { get; }
    public RelayCommand SaveFileCommand { get; }
    public RelayCommand SaveAsFileCommand { get; }
    public RelayCommand AddRouteCommand { get; }
    public RelayCommand DeleteRouteCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetField(ref _searchText, value))
            {
                RoutesView.Refresh();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetField(ref _statusText, value);
    }

    public string FilePathDisplay
    {
        get => _filePathDisplay;
        set => SetField(ref _filePathDisplay, value);
    }

    public OcelotRouteRow? SelectedRoute
    {
        get => _selectedRoute;
        set
        {
            if (SetField(ref _selectedRoute, value))
            {
                DeleteRouteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasOpenFile => _document is not null;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OpenFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Mở Ocelot.json",
            Filter = "Ocelot JSON (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
        {
            return;
        }

        try
        {
            var document = _fileService.Load(dialog.FileName);
            Routes.Clear();
            foreach (var row in document.Rows)
            {
                HookRouteChanges(row);
                Routes.Add(row);
            }

            _document = document;
            FilePathDisplay = _document.FilePath ?? dialog.FileName;
            StatusText = $"Đã mở {_document.Rows.Count} route. Chỉnh sửa trực tiếp trên lưới, sau đó Lưu.";
            SearchText = string.Empty;
            RoutesView.Refresh();
            RaiseCommandStates();
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException is null ? ex.Message : $"{ex.Message}{Environment.NewLine}{ex.InnerException.Message}";
            MessageBox.Show(detail, "Không mở được file", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText = $"Mở file thất bại: {detail}";
        }
    }

    private void SaveFile()
    {
        if (_document?.FilePath is null)
        {
            SaveAsFile();
            return;
        }

        SaveToPath(_document.FilePath);
    }

    private void SaveAsFile()
    {
        if (_document is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Lưu Ocelot.json",
            Filter = "Ocelot JSON (*.json)|*.json|All files (*.*)|*.*",
            FileName = Path.GetFileName(_document.FilePath ?? "ocelot.json"),
            AddExtension = true,
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        SaveToPath(dialog.FileName);
    }

    private void SaveToPath(string path)
    {
        if (_document is null)
        {
            return;
        }

        try
        {
            _document.ReplaceRows(Routes);
            _fileService.Save(_document, path);
            FilePathDisplay = _document.FilePath ?? path;
            StatusText = $"Đã lưu {Routes.Count} route vào {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lưu file thất bại", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText = $"Lưu thất bại: {ex.Message}";
        }
    }

    private void AddRoute()
    {
        if (_document is null)
        {
            return;
        }

        var row = OcelotRouteRow.CreateDefault();
        HookRouteChanges(row);
        Routes.Insert(0, row);
        _document.MarkDirty();
        SelectedRoute = row;
        RoutesView.Refresh();
        StatusText = "Đã thêm route mới. Nhớ Lưu để ghi ra file.";
    }

    private void DeleteSelectedRoutes()
    {
        if (_document is null || SelectedRoute is null)
        {
            return;
        }

        var upstream = SelectedRoute.UpstreamPathTemplate;
        var confirm = MessageBox.Show(
            $"Xóa route \"{upstream}\" khỏi danh sách? (Cần Lưu để ghi ra file.)",
            "Xác nhận xóa",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        UnhookRouteChanges(SelectedRoute);
        Routes.Remove(SelectedRoute);
        _document.MarkDirty();
        SelectedRoute = null;
        RoutesView.Refresh();
        StatusText = $"Còn {Routes.Count} route. Nhớ Lưu nếu muốn ghi thay đổi ra file.";
        DeleteRouteCommand.RaiseCanExecuteChanged();
    }

    private void HookRouteChanges(OcelotRouteRow row)
    {
        row.PropertyChanged += OnRoutePropertyChanged;
    }

    private void UnhookRouteChanges(OcelotRouteRow row)
    {
        row.PropertyChanged -= OnRoutePropertyChanged;
    }

    private void OnRoutePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _document?.MarkDirty();
        if (e.PropertyName is nameof(OcelotRouteRow.SearchText) or nameof(OcelotRouteRow.UpstreamPathTemplate)
            or nameof(OcelotRouteRow.DownstreamPathTemplate) or nameof(OcelotRouteRow.Host))
        {
            RoutesView.Refresh();
        }
    }

    private bool FilterRoute(object item)
    {
        if (item is not OcelotRouteRow route || string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return route.SearchText.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private void RaiseCommandStates()
    {
        OpenFileCommand.RaiseCanExecuteChanged();
        SaveFileCommand.RaiseCanExecuteChanged();
        SaveAsFileCommand.RaiseCanExecuteChanged();
        AddRouteCommand.RaiseCanExecuteChanged();
        DeleteRouteCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(HasOpenFile));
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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
