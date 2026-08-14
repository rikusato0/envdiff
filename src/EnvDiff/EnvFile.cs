using System.Text;

namespace EnvDiff;

/// <summary>Thrown when a line cannot be read as a dotenv assignment.</summary>
public sealed class EnvFormatException(string fileName, int line, string message)
    : FormatException($"{fileName}:{line}: {message}")
{
    /// <summary>The file the bad line came from. Named to avoid hiding <see cref="Exception.Source"/>.</summary>
    public string FileName { get; } = fileName;

    /// <summary>1-based line number of the offending line.</summary>
    public int Line { get; } = line;
}

/// <summary>
/// A parsed dotenv file.
/// </summary>
/// <remarks>
/// Deliberately strict: a line that is neither blank, a comment, nor an
/// assignment is an error with a line number rather than something silently
/// skipped. A config diff that quietly ignores half its input is worse than no
/// diff at all.
/// </remarks>
public sealed class EnvFile
{
    private readonly Dictionary<string, string> _values;

    private EnvFile(string source, Dictionary<string, string> values, List<string> warnings)
    {
        Source = source;
        _values = values;
        Warnings = warnings;
    }

    /// <summary>Where this file came from, used in messages.</summary>
    public string Source { get; }

    /// <summary>Key to value, with later assignments overriding earlier ones.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Non-fatal notes, e.g. a key assigned twice.</summary>
    public IReadOnlyList<string> Warnings { get; }

    public static EnvFile Load(string path) => Parse(File.ReadAllText(path), path);

    public static EnvFile Parse(string text, string source = "<input>")
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var warnings = new List<string>();
        var lineNo = 0;

        foreach (var raw in text.Split('\n'))
        {
            lineNo++;
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            if (line.StartsWith("export ", StringComparison.Ordinal))
                line = line["export ".Length..].TrimStart();

            var eq = line.IndexOf('=');
            if (eq < 0)
                throw new EnvFormatException(source, lineNo, $"expected KEY=VALUE, got \"{Clip(line)}\"");

            var key = line[..eq].TrimEnd();
            if (key.Length == 0)
                throw new EnvFormatException(source, lineNo, "empty key");

            var value = ParseValue(line[(eq + 1)..].TrimStart(), source, lineNo);

            if (values.ContainsKey(key))
                warnings.Add($"{source}:{lineNo}: {key} assigned more than once; the last value wins");
            values[key] = value;
        }

        return new EnvFile(source, values, warnings);
    }

    /// <summary>
    /// Read the right-hand side of an assignment.
    /// </summary>
    /// <remarks>
    /// Quoted values are taken literally to the closing quote, so a <c>#</c> or
    /// a trailing space inside quotes survives. Only double quotes honour
    /// backslash escapes, matching the shell.
    /// </remarks>
    private static string ParseValue(string rest, string source, int lineNo)
    {
        if (rest.Length == 0)
            return string.Empty;

        var quote = rest[0];
        if (quote is '"' or '\'')
        {
            var sb = new StringBuilder();
            for (var i = 1; i < rest.Length; i++)
            {
                var c = rest[i];
                if (c == '\\' && quote == '"' && i + 1 < rest.Length)
                {
                    i++;
                    sb.Append(rest[i] switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '\\' => '\\',
                        '"' => '"',
                        var other => other,
                    });
                    continue;
                }
                if (c == quote)
                    return sb.ToString();
                sb.Append(c);
            }
            throw new EnvFormatException(source, lineNo, $"unterminated {quote} quote");
        }

        // Unquoted: an inline comment needs whitespace before the '#', so a
        // value like "colour=#ff0000" is not cut in half.
        var hash = rest.IndexOf('#');
        while (hash > 0)
        {
            if (char.IsWhiteSpace(rest[hash - 1]))
                return rest[..hash].TrimEnd();
            hash = rest.IndexOf('#', hash + 1);
        }
        return rest.TrimEnd();
    }

    private static string Clip(string s) => s.Length <= 40 ? s : s[..37] + "...";
}
