using System.Text.RegularExpressions;
using EnvDiff;
using Xunit;

namespace EnvDiff.Tests;

public class EnvComparerTests
{
    private static IReadOnlyList<Difference> Diff(string left, string right, CompareOptions? o = null) =>
        EnvComparer.Compare(
            EnvFile.Parse(left, "left"), EnvFile.Parse(right, "right"), o ?? new CompareOptions());

    [Fact]
    public void IdenticalFilesHaveNoDifferences()
    {
        Assert.Empty(Diff("A=1\nB=2\n", "B=2\nA=1\n"));
    }

    [Fact]
    public void ReportsMissingOnEachSide()
    {
        var diffs = Diff("A=1\nONLY_LEFT=x\n", "A=1\nONLY_RIGHT=y\n");
        Assert.Equal(2, diffs.Count);
        Assert.Contains(diffs, d => d.Key == "ONLY_LEFT" && d.Kind == DiffKind.MissingInRight);
        Assert.Contains(diffs, d => d.Key == "ONLY_RIGHT" && d.Kind == DiffKind.MissingInLeft);
    }

    [Fact]
    public void ReportsDifferingValues()
    {
        var diffs = Diff("A=1\n", "A=2\n");
        var d = Assert.Single(diffs);
        Assert.Equal(DiffKind.ValueDiffers, d.Kind);
        Assert.Equal("1", d.Left);
        Assert.Equal("2", d.Right);
    }

    [Fact]
    public void KeysOnlyIgnoresValueDrift()
    {
        Assert.Empty(Diff("A=1\n", "A=999\n", new CompareOptions { KeysOnly = true }));
        // ...but still catches a key that is not there at all.
        Assert.Single(Diff("A=1\nB=2\n", "A=9\n", new CompareOptions { KeysOnly = true }));
    }

    [Fact]
    public void IgnoredKeysAreExcluded()
    {
        var o = new CompareOptions { Ignore = new HashSet<string> { "BUILD_ID" } };
        Assert.Empty(Diff("BUILD_ID=1\n", "BUILD_ID=2\n", o));
    }

    [Fact]
    public void IgnorePatternIsExcluded()
    {
        var o = new CompareOptions { IgnorePattern = new Regex("^CI_") };
        Assert.Empty(Diff("CI_RUN=1\nCI_SHA=a\n", "CI_RUN=2\nCI_SHA=b\n", o));
    }

    [Fact]
    public void ResultsAreSortedByKey()
    {
        var diffs = Diff("Z=1\nA=1\nM=1\n", "");
        Assert.Equal(new[] { "A", "M", "Z" }, diffs.Select(d => d.Key));
    }

    [Fact]
    public void ComparisonIsCaseSensitive()
    {
        // PATH and Path are different variables on the platforms this runs on.
        Assert.Equal(2, Diff("PATH=1\n", "Path=1\n").Count);
    }

    [Fact]
    public void FingerprintIsStableAndHidesTheValue()
    {
        const string secret = "super-secret-token";
        var fp = EnvComparer.Fingerprint(secret);
        Assert.Equal(fp, EnvComparer.Fingerprint(secret));
        Assert.DoesNotContain("secret", fp);
        Assert.NotEqual(fp, EnvComparer.Fingerprint("different"));
    }

    [Fact]
    public void FingerprintDistinguishesNullFromEmpty()
    {
        Assert.Equal("-", EnvComparer.Fingerprint(null));
        Assert.Equal("(empty)", EnvComparer.Fingerprint(""));
    }
}
