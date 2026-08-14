using System.Text.Json;
using System.Text.RegularExpressions;

namespace EnvDiff;

/// <summary>
/// envdiff — compare two dotenv files and fail a build when they drift apart.
/// </summary>
public static class Program
{
    private const int ExitSame = 0;
    private const int ExitDifferent = 1;
    private const int ExitError = 2;

    public static int Main(string[] args)
    {
        try
        {
            return Run(args, Console.Out);
        }
        catch (EnvFormatException e)
        {
            Console.Error.WriteLine($"envdiff: {e.Message}");
            return ExitError;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"envdiff: {e.Message}");
            return ExitError;
        }
    }

    private static int Run(string[] args, TextWriter stdout)
    {
        var files = new List<string>();
        var ignore = new HashSet<string>(StringComparer.Ordinal);
        Regex? ignorePattern = null;
        bool keysOnly = false, showValues = false, asJson = false, quiet = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h" or "--help":
                    Usage(stdout);
                    return ExitSame;
                case "--version":
                    stdout.WriteLine("envdiff 0.1.0");
                    return ExitSame;
                case "-k" or "--keys-only":
                    keysOnly = true;
                    break;
                case "--show-values":
                    showValues = true;
                    break;
                case "--json":
                    asJson = true;
                    break;
                case "-q" or "--quiet":
                    quiet = true;
                    break;
                case "--ignore":
                    ignore.Add(Next(args, ref i, "--ignore"));
                    break;
                case "--ignore-pattern":
                    ignorePattern = new Regex(Next(args, ref i, "--ignore-pattern"));
                    break;
                default:
                    if (args[i].StartsWith('-'))
                        throw new ArgumentException($"unknown option {args[i]} (try --help)");
                    files.Add(args[i]);
                    break;
            }
        }

        if (files.Count != 2)
            throw new ArgumentException($"expected 2 files, got {files.Count} (try --help)");

        var left = EnvFile.Load(files[0]);
        var right = EnvFile.Load(files[1]);
        var options = new CompareOptions { KeysOnly = keysOnly, Ignore = ignore, IgnorePattern = ignorePattern };
        var diffs = EnvComparer.Compare(left, right, options);

        if (!quiet)
        {
            foreach (var w in left.Warnings.Concat(right.Warnings))
                Console.Error.WriteLine($"envdiff: warning: {w}");

            if (asJson)
                WriteJson(stdout, left, right, diffs, showValues);
            else
                WriteText(stdout, left, right, diffs, showValues);
        }

        return diffs.Count == 0 ? ExitSame : ExitDifferent;
    }

    private static void WriteText(
        TextWriter o, EnvFile left, EnvFile right, IReadOnlyList<Difference> diffs, bool showValues)
    {
        if (diffs.Count == 0)
        {
            o.WriteLine($"{left.Source} and {right.Source} agree ({left.Values.Count} keys).");
            return;
        }

        string Show(string? v) => v is null ? "-" : showValues ? v : EnvComparer.Fingerprint(v);

        var byKind = diffs.ToLookup(d => d.Kind);
        Section(o, byKind[DiffKind.MissingInRight], $"missing in {right.Source}", d => $"  - {d.Key}");
        Section(o, byKind[DiffKind.MissingInLeft], $"missing in {left.Source}", d => $"  + {d.Key}");
        Section(o, byKind[DiffKind.ValueDiffers], "different values",
            d => $"  ~ {d.Key}\n      {left.Source}: {Show(d.Left)}\n      {right.Source}: {Show(d.Right)}");

        o.WriteLine($"{diffs.Count} difference(s).");
        if (!showValues && byKind[DiffKind.ValueDiffers].Any())
            o.WriteLine("Values shown as sha256/length. Pass --show-values to print them.");
    }

    private static void Section(
        TextWriter o, IEnumerable<Difference> items, string title, Func<Difference, string> render)
    {
        var list = items.ToList();
        if (list.Count == 0)
            return;
        o.WriteLine($"{title} ({list.Count}):");
        foreach (var d in list)
            o.WriteLine(render(d));
        o.WriteLine();
    }

    private static void WriteJson(
        TextWriter o, EnvFile left, EnvFile right, IReadOnlyList<Difference> diffs, bool showValues)
    {
        var report = new DiffReport(
            left.Source,
            right.Source,
            diffs.Count == 0,
            diffs.Select(d => new DiffEntry(
                d.Key,
                d.Kind.ToString(),
                showValues ? d.Left : EnvComparer.Fingerprint(d.Left),
                showValues ? d.Right : EnvComparer.Fingerprint(d.Right))).ToList());

        o.WriteLine(JsonSerializer.Serialize(report, ReportJsonContext.Default.DiffReport));
    }

    private static string Next(string[] args, ref int i, string flag)
    {
        if (++i >= args.Length)
            throw new ArgumentException($"{flag} needs a value");
        return args[i];
    }

    private static void Usage(TextWriter o) => o.WriteLine(
        """
        usage: envdiff [options] <left.env> <right.env>

        Compare two dotenv files. Exits 0 when they agree, 1 when they differ,
        2 on a usage or parse error — so it drops straight into CI.

        options:
          -k, --keys-only          compare which keys exist, ignore values
              --ignore KEY         exclude a key (repeatable)
              --ignore-pattern RE  exclude keys matching a regex
              --show-values        print values instead of sha256 fingerprints
              --json               emit JSON
          -q, --quiet              no output, exit code only
              --version            print version and exit
          -h, --help               show this help

        example:
          envdiff .env.example .env --keys-only
        """);
}
