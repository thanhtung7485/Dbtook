using System.Text.Json.Nodes;

namespace SqlTableCleaner.Helpers;

internal static class JsonNodeReader
{
    public static string AsString(JsonNode? node)
    {
        if (node is null)
        {
            return string.Empty;
        }

        if (node is JsonValue value)
        {
            if (value.TryGetValue<string>(out var text))
            {
                return text;
            }

            if (value.TryGetValue<bool>(out var boolean))
            {
                return boolean ? "true" : "false";
            }

            if (value.TryGetValue<int>(out var number))
            {
                return number.ToString();
            }

            if (value.TryGetValue<long>(out var longNumber))
            {
                return longNumber.ToString();
            }

            if (value.TryGetValue<double>(out var doubleNumber))
            {
                return doubleNumber.ToString();
            }

            return value.ToJsonString().Trim('"');
        }

        return node.ToJsonString().Trim('"');
    }

    public static string AsPort(JsonNode? node)
    {
        if (node is null)
        {
            return string.Empty;
        }

        if (node is JsonValue value)
        {
            if (value.TryGetValue<int>(out var port))
            {
                return port.ToString();
            }

            if (value.TryGetValue<long>(out var longPort))
            {
                return longPort.ToString();
            }

            if (value.TryGetValue<string>(out var text) && int.TryParse(text, out var parsed))
            {
                return parsed.ToString();
            }

            return AsString(node);
        }

        return string.Empty;
    }

    public static IEnumerable<string> AsStringList(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                var text = AsString(item);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    yield return text;
                }
            }

            yield break;
        }

        var single = AsString(node);
        if (!string.IsNullOrWhiteSpace(single))
        {
            yield return single;
        }
    }
}
