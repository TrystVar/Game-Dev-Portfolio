using System.Text.RegularExpressions;

namespace Portfolio.Tests;

/// <summary>One CSS style rule: the at-rule it sits in ("" at top level), its selector and its declarations.</summary>
internal sealed record CssRule(string Context, string Selector, IReadOnlyList<KeyValuePair<string, string>> Declarations);

/// <summary>A minimal parser for tokens.css (style rules and one level of at-rule nesting) with var() resolution.</summary>
internal sealed partial class TokenSheet
{
    private TokenSheet(string source, IReadOnlyList<CssRule> rules)
    {
        Source = source;
        Rules = rules;
    }

    public string Source { get; }

    public IReadOnlyList<CssRule> Rules { get; }

    public static TokenSheet Parse(string css)
    {
        var text = CommentPattern().Replace(css, string.Empty);
        var rules = new List<CssRule>();
        var index = 0;
        ParseBlock(text, ref index, string.Empty, rules, nested: false);
        return new TokenSheet(text, rules);
    }

    /// <summary>Custom properties declared on the top-level :root rule (the only theme).</summary>
    public Dictionary<string, string> Root()
    {
        var result = new Dictionary<string, string>();
        foreach (var declaration in Rules.Where(r => r.Context == string.Empty && r.Selector == ":root").SelectMany(r => r.Declarations))
        {
            result[declaration.Key] = declaration.Value;
        }

        return result;
    }

    public string Resolve(string name)
    {
        var root = Root();
        var value = root[name];
        for (var depth = 0; depth < 20; depth++)
        {
            var match = WholeVarPattern().Match(value);
            if (!match.Success)
            {
                return value;
            }

            value = root[match.Groups[1].Value];
        }

        throw new InvalidOperationException($"var() cycle while resolving {name}");
    }

    public IEnumerable<string> AllDeclaredNames() =>
        Rules.SelectMany(r => r.Declarations).Select(d => d.Key).Distinct();

    private static void ParseBlock(string text, ref int index, string context, List<CssRule> rules, bool nested)
    {
        var prelude = new System.Text.StringBuilder();
        while (index < text.Length)
        {
            var c = text[index++];
            switch (c)
            {
                case '{':
                    var head = prelude.ToString().Trim();
                    prelude.Clear();
                    if (head.StartsWith('@'))
                    {
                        ParseBlock(text, ref index, head, rules, nested: true);
                    }
                    else
                    {
                        var close = text.IndexOf('}', index);
                        if (close < 0 || text.IndexOf('{', index, close - index) >= 0)
                        {
                            throw new FormatException($"Unbalanced braces in rule '{head}'");
                        }

                        rules.Add(new CssRule(context, head, ParseDeclarations(text[index..close])));
                        index = close + 1;
                    }

                    break;
                case '}':
                    if (!nested)
                    {
                        throw new FormatException("Unexpected closing brace");
                    }

                    return;
                default:
                    prelude.Append(c);
                    break;
            }
        }

        if (nested)
        {
            throw new FormatException($"Unclosed block '{context}'");
        }

        if (prelude.ToString().Trim().Length > 0)
        {
            throw new FormatException("Trailing content outside any rule");
        }
    }

    private static List<KeyValuePair<string, string>> ParseDeclarations(string body)
    {
        var result = new List<KeyValuePair<string, string>>();
        foreach (var part in body.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = part.IndexOf(':');
            if (colon < 0)
            {
                throw new FormatException($"Declaration without colon: '{part}'");
            }

            result.Add(new(part[..colon].Trim(), part[(colon + 1)..].Trim()));
        }

        return result;
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"^var\(\s*(--[\w-]+)\s*\)$")]
    private static partial Regex WholeVarPattern();
}
