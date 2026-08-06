using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using SqlTableCleaner.Helpers;

namespace SqlTableCleaner.Models;

public sealed class OcelotRouteRow : INotifyPropertyChanged
{
    private readonly JsonObject _route;

    public OcelotRouteRow(JsonObject route)
    {
        _route = route;
    }

    public JsonObject RouteNode => _route;

    public string UpstreamPathTemplate
    {
        get => GetString("UpstreamPathTemplate");
        set => SetString("UpstreamPathTemplate", value);
    }

    public string DownstreamPathTemplate
    {
        get => GetString("DownstreamPathTemplate");
        set => SetString("DownstreamPathTemplate", value);
    }

    public string DownstreamScheme
    {
        get => GetString("DownstreamScheme");
        set => SetString("DownstreamScheme", value);
    }

    public string UpstreamHttpMethods
    {
        get => string.Join(", ", JsonNodeReader.AsStringList(_route["UpstreamHttpMethod"] ?? _route["UpstreamHttpMethods"]));
        set
        {
            var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            _route["UpstreamHttpMethod"] = new JsonArray(parts.Select(part => JsonValue.Create(part)).ToArray());
            OnPropertyChanged();
            OnPropertyChanged(nameof(SearchText));
        }
    }

    public string Host
    {
        get => GetFirstHostPort().host;
        set
        {
            var (_, port) = GetFirstHostPort();
            SetFirstHostPort(value, port);
        }
    }

    public string Port
    {
        get => GetFirstHostPort().port;
        set
        {
            var (host, _) = GetFirstHostPort();
            SetFirstHostPort(host, value);
        }
    }

    public string SearchText =>
        string.Join(' ',
            UpstreamPathTemplate,
            DownstreamPathTemplate,
            DownstreamScheme,
            UpstreamHttpMethods,
            Host,
            Port);

    public event PropertyChangedEventHandler? PropertyChanged;

    public static OcelotRouteRow CreateDefault()
    {
        var route = new JsonObject
        {
            ["UpstreamPathTemplate"] = "/api/example",
            ["UpstreamHttpMethod"] = new JsonArray("GET"),
            ["DownstreamPathTemplate"] = "/api/example",
            ["DownstreamScheme"] = "http",
            ["DownstreamHostAndPorts"] = new JsonArray(new JsonObject
            {
                ["Host"] = "localhost",
                ["Port"] = 5000
            })
        };

        return new OcelotRouteRow(route);
    }

    private string GetString(string propertyName) =>
        JsonNodeReader.AsString(_route[propertyName]);

    private void SetString(string propertyName, string value)
    {
        _route[propertyName] = value;
        OnPropertyChanged(propertyName);
        OnPropertyChanged(nameof(SearchText));
    }

    private (string host, string port) GetFirstHostPort()
    {
        if (_route["DownstreamHostAndPorts"] is not JsonArray hosts || hosts.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        if (hosts[0] is not JsonObject hostNode)
        {
            return (string.Empty, string.Empty);
        }

        var host = JsonNodeReader.AsString(hostNode["Host"]);
        var port = JsonNodeReader.AsPort(hostNode["Port"]);
        return (host, port);
    }

    private void SetFirstHostPort(string host, string port)
    {
        JsonObject hostNode;
        if (_route["DownstreamHostAndPorts"] is JsonArray hosts && hosts.Count > 0 && hosts[0] is JsonObject existing)
        {
            hostNode = existing;
        }
        else
        {
            hostNode = new JsonObject();
            _route["DownstreamHostAndPorts"] = new JsonArray(hostNode);
        }

        hostNode["Host"] = host.Trim();
        if (int.TryParse(port.Trim(), out var portNumber))
        {
            hostNode["Port"] = portNumber;
        }
        else if (string.IsNullOrWhiteSpace(port))
        {
            hostNode.Remove("Port");
        }

        OnPropertyChanged(nameof(Host));
        OnPropertyChanged(nameof(Port));
        OnPropertyChanged(nameof(SearchText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
