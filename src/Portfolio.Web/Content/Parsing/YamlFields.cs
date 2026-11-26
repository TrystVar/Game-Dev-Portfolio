using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Portfolio.Web.Content.Parsing;

/// <summary>Typed, error-collecting access to one YAML mapping. Field names in errors carry the path (for example <c>links[1].kind</c>).</summary>
internal sealed class YamlFields
{
    private readonly YamlMappingNode _node;
    private readonly string _file;
    private readonly string _prefix;
    private readonly List<ContentError> _errors;

    private YamlFields(YamlMappingNode node, string file, string prefix, List<ContentError> errors)
    {
        _node = node;
        _file = file;
        _prefix = prefix;
        _errors = errors;
    }

    public static YamlFields? Root(string yaml, string file, List<ContentError> errors, int lineOffset = 0)
    {
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            if (stream.Documents.Count > 0 && stream.Documents[0].RootNode is YamlMappingNode map)
            {
                return new YamlFields(map, file, string.Empty, errors);
            }

            errors.Add(new ContentError(file, string.Empty, "expected a YAML mapping of fields"));
        }
        catch (YamlException ex)
        {
            errors.Add(new ContentError(file, string.Empty, $"invalid YAML at line {ex.Start.Line + lineOffset}: {ex.Message}"));
        }

        return null;
    }

    public string? RequiredString(string name)
    {
        var value = OptionalString(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            if (!HasKey(name))
            {
                Error(name, "required field is missing");
            }
            else if (value is not null)
            {
                Error(name, "required field is blank");
            }

            return null;
        }

        return value;
    }

    public string? OptionalString(string name)
    {
        if (!_node.Children.TryGetValue(name, out var node))
        {
            return null;
        }

        if (node is YamlScalarNode scalar && scalar.Value is not null)
        {
            return scalar.Value;
        }

        Error(name, "expected a text value");
        return null;
    }

    public int? OptionalInt(string name)
    {
        var text = OptionalString(name);
        if (text is null)
        {
            return null;
        }

        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        Error(name, $"'{text}' is not a whole number");
        return null;
    }

    public bool OptionalBool(string name)
    {
        var text = OptionalString(name);
        if (text is null)
        {
            return false;
        }

        if (bool.TryParse(text, out var value))
        {
            return value;
        }

        Error(name, $"'{text}' is not true or false");
        return false;
    }

    public TEnum? RequiredEnum<TEnum>(string name)
        where TEnum : struct, Enum => ParseEnum<TEnum>(name, RequiredString(name));

    /// <summary>An enum field that may be absent (gives null). A present but blank or unknown value is an error.</summary>
    public TEnum? OptionalEnum<TEnum>(string name)
        where TEnum : struct, Enum
    {
        if (!HasKey(name))
        {
            return null;
        }

        var text = OptionalString(name);
        if (text is not null && string.IsNullOrWhiteSpace(text))
        {
            Error(name, $"must not be blank (allowed: {AllowedNames<TEnum>()})");
            return null;
        }

        return ParseEnum<TEnum>(name, text);
    }

    private TEnum? ParseEnum<TEnum>(string name, string? text)
        where TEnum : struct, Enum
    {
        if (text is null)
        {
            return null;
        }

        // Match defined names only: Enum.TryParse would also accept numeric strings such as "0".
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(candidate.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        Error(name, $"unknown value '{text}' (allowed: {AllowedNames<TEnum>()})");
        return null;
    }

    private static string AllowedNames<TEnum>()
        where TEnum : struct, Enum => string.Join(", ", Enum.GetNames<TEnum>().Select(n => n.ToLowerInvariant()));

    /// <summary>A list of text values. Absent gives an empty list; a required list also reports an empty one.</summary>
    public IReadOnlyList<string> StringList(string name, bool required = false)
    {
        if (!_node.Children.TryGetValue(name, out var node))
        {
            if (required)
            {
                Error(name, "required field is missing");
            }

            return [];
        }

        if (node is not YamlSequenceNode seq || seq.Children.Any(c => c is not YamlScalarNode { Value: not null }))
        {
            Error(name, "expected a list of text values");
            return [];
        }

        var items = seq.Children.Cast<YamlScalarNode>().Select(s => s.Value!).ToList();
        if (required && items.Count == 0)
        {
            Error(name, "required list is empty");
        }

        return items;
    }

    /// <summary>Each item of a list of mappings, with errors pathed as <c>name[i].field</c>.</summary>
    public IReadOnlyList<YamlFields> Items(string name)
    {
        if (!_node.Children.TryGetValue(name, out var node))
        {
            return [];
        }

        if (node is not YamlSequenceNode seq)
        {
            Error(name, "expected a list");
            return [];
        }

        var items = new List<YamlFields>();
        for (var i = 0; i < seq.Children.Count; i++)
        {
            if (seq.Children[i] is YamlMappingNode map)
            {
                items.Add(new YamlFields(map, _file, $"{_prefix}{name}[{i}].", _errors));
            }
            else
            {
                Error($"{name}[{i}]", "expected a set of fields");
            }
        }

        return items;
    }

    private bool HasKey(string name) => _node.Children.ContainsKey(name);

    internal void Error(string name, string message) => _errors.Add(new ContentError(_file, _prefix + name, message));
}
