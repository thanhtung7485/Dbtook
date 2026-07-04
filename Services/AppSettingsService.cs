using System.IO;
using System.Text.Json;
using SqlTableCleaner.Models;

namespace SqlTableCleaner.Services;

public sealed class AppSettingsService
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public AppSettingsService(string filePath = "appsettings.json")
    {
        _filePath = Path.GetFullPath(filePath);
    }

    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            return new AppSettings();
        }

        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<AppSettings>(json, _options) ?? new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, _options);
        File.WriteAllText(_filePath, json);
    }
}
