using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EnvDiff;

public enum DiffKind
{
    /// <summary>Present on the left, absent on the right — usually the one that breaks a deploy.</summary>
    MissingInRight,

    /// <summary>Present on the right only; often a leftover or an undocumented key.</summary>
    MissingInLeft,

    /// <summary>In both, with different values.</summary>
    ValueDiffers,
}

public sealed record Difference(string Key, DiffKind Kind, string? Left, string? Right);

public sealed class CompareOptions
{
    /// <summary>Compare only which keys exist, ignoring values entirely.</summary>
    public bool KeysOnly { get; init; }

    /// <summary>Keys excluded from the comparison.</summary>
    public ISet<string> Ignore { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Keys matching this pattern are excluded from the comparison.</summary>
    public Regex? IgnorePattern { get; init; }

    public bool IsIgnored(string key) => Ignore.Contains(key) || IgnorePattern?.IsMatch(key) == true;
}

public static class EnvComparer
{
    /// <summary>
    /// Compare two env files, ordered by key so output is stable and diffable.
    /// </summary>
    public static IReadOnlyList<Difference> Compare(EnvFile left, EnvFile right, CompareOptions options)
    {
        var results = new List<Difference>();
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        keys.UnionWith(left.Values.Keys);
        keys.UnionWith(right.Values.Keys);

        foreach (var key in keys)
        {
            if (options.IsIgnored(key))
                continue;

            var inLeft = left.Values.TryGetValue(key, out var lv);
            var inRight = right.Values.TryGetValue(key, out var rv);

            if (inLeft && !inRight)
                results.Add(new Difference(key, DiffKind.MissingInRight, lv, null));
            else if (!inLeft && inRight)
                results.Add(new Difference(key, DiffKind.MissingInLeft, null, rv));
            else if (!options.KeysOnly && !string.Equals(lv, rv, StringComparison.Ordinal))
                results.Add(new Difference(key, DiffKind.ValueDiffers, lv, rv));
        }

        return results;
    }

    /// <summary>
    /// A short, stable fingerprint of a value.
    /// </summary>
    /// <remarks>
    /// Env files hold secrets and CI logs are rarely private, so values are
    /// fingerprinted rather than printed by default. Two identical values give
    /// the same fingerprint, which is enough to see whether an API key matches
    /// across environments without putting it on screen.
    /// </remarks>
    public static string Fingerprint(string? value)
    {
        if (value is null)
            return "-";
        if (value.Length == 0)
            return "(empty)";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash)[..8].ToLowerInvariant() + $"/{value.Length}";
    }
}
