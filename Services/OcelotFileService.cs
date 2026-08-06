using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SqlTableCleaner.Models;

namespace SqlTableCleaner.Services;

public sealed class OcelotFileService
{
    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true
    };

    public OcelotDocument Load(string filePath)
    {
        var json = File.ReadAllText(filePath, Encoding.UTF8);
        var root = JsonNode.Parse(json, documentOptions: ParseOptions)?.AsObject()
            ?? throw new InvalidOperationException("File JSON phải là một object (có thể có mảng Routes).");

        var routes = GetOrCreateRoutes(root);
        var rows = new List<OcelotRouteRow>();
        var index = 0;
        foreach (var node in routes)
        {
            index++;
            if (node is JsonObject routeObject)
            {
                rows.Add(new OcelotRouteRow(routeObject));
                continue;
            }

            if (node is not null)
            {
                throw new InvalidOperationException($"Route thứ {index} không phải object JSON hợp lệ.");
            }
        }

        return new OcelotDocument(filePath, root, routes, rows);
    }

    public void Save(OcelotDocument document, string? targetPath = null)
    {
        var path = targetPath ?? document.FilePath
            ?? throw new InvalidOperationException("Chưa chọn file. Dùng Lưu thành...");

        document.SyncRoutesFromRows();
        var json = document.Root.ToJsonString(WriteOptions);
        File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        document.FilePath = path;
        document.MarkClean();
    }

    private static JsonArray GetOrCreateRoutes(JsonObject root)
    {
        foreach (var key in new[] { "Routes", "routes", "ReRoutes", "reRoutes" })
        {
            if (!root.TryGetPropertyValue(key, out var node) || node is null)
            {
                continue;
            }

            if (node is JsonArray routes)
            {
                return routes;
            }

            throw new InvalidOperationException($"Thuộc tính \"{key}\" phải là mảng JSON (array of route objects).");
        }

        var created = new JsonArray();
        root["Routes"] = created;
        return created;
    }
}

public sealed class OcelotDocument
{
    public OcelotDocument(string? filePath, JsonObject root, JsonArray routesArray, IReadOnlyList<OcelotRouteRow> rows)
    {
        FilePath = filePath;
        Root = root;
        RoutesArray = routesArray;
        Rows = rows;
    }

    public string? FilePath { get; set; }

    public JsonObject Root { get; }

    public JsonArray RoutesArray { get; }

    public IReadOnlyList<OcelotRouteRow> Rows { get; private set; }

    public bool IsDirty { get; private set; }

    public void ReplaceRows(IEnumerable<OcelotRouteRow> rows)
    {
        Rows = rows.ToList();
        MarkDirty();
    }

    public void SyncRoutesFromRows()
    {
        RoutesArray.Clear();
        foreach (var row in Rows)
        {
            RoutesArray.Add(row.RouteNode);
        }
    }

    public void MarkDirty() => IsDirty = true;

    public void MarkClean() => IsDirty = false;
}
