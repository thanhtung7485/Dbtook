using System.IO;
using System.Text;
using SqlTableCleaner.Models;

namespace SqlTableCleaner.Services;

public sealed class DeleteHistoryLogger
{
    private readonly string _historyFilePath;

    public DeleteHistoryLogger(string historyFilePath)
    {
        _historyFilePath = Path.GetFullPath(historyFilePath);
    }

    public async Task AppendAsync(ClearResult result)
    {
        var directory = Path.GetDirectoryName(_historyFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var writeHeader = !File.Exists(_historyFilePath);
        await using var stream = new FileStream(_historyFilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        if (writeHeader)
        {
            await writer.WriteLineAsync("TableName,ActionType,RowCountBeforeDelete,DeletedAt,DeletedBy,Status,ErrorMessage");
        }

        await writer.WriteLineAsync(string.Join(",",
            Escape(result.TableName),
            result.ActionType,
            result.RowCountBeforeDelete,
            result.DeletedAt.ToString("O"),
            Escape(result.DeletedBy),
            Escape(result.Status),
            Escape(result.ErrorMessage ?? string.Empty)));
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
