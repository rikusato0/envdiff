using EnvDiff;
using Xunit;

namespace EnvDiff.Tests;

public class EnvFileTests
{
    [Fact]
    public void ParsesPlainAssignments()
    {
        var env = EnvFile.Parse("A=1\nB=two\n");
        Assert.Equal("1", env.Values["A"]);
        Assert.Equal("two", env.Values["B"]);
    }

    [Fact]
    public void SkipsBlanksAndComments()
    {
        var env = EnvFile.Parse("# a comment\n\n   \nA=1\n");
        Assert.Single(env.Values);
    }

    [Fact]
    public void StripsExportPrefix()
    {
        var env = EnvFile.Parse("export API_KEY=abc\n");
        Assert.Equal("abc", env.Values["API_KEY"]);
    }

    [Theory]
    [InlineData("A=\"hello world\"", "hello world")]
    [InlineData("A='hello world'", "hello world")]
    [InlineData("A=\"with # hash\"", "with # hash")]
    [InlineData("A=\"line\\nbreak\"", "line\nbreak")]
    [InlineData("A='no \\n escape'", "no \\n escape")]
    [InlineData("A=", "")]
    public void ParsesQuotedValues(string line, string expected)
    {
        Assert.Equal(expected, EnvFile.Parse(line).Values["A"]);
    }

    [Fact]
    public void StripsInlineCommentsOnlyAfterWhitespace()
    {
        var env = EnvFile.Parse("A=value  # trailing note\nB=#ff0000\n");
        Assert.Equal("value", env.Values["A"]);
        Assert.Equal("#ff0000", env.Values["B"]); // a colour, not a comment
    }

    [Fact]
    public void LastAssignmentWinsAndWarns()
    {
        var env = EnvFile.Parse("A=1\nA=2\n");
        Assert.Equal("2", env.Values["A"]);
        Assert.Single(env.Warnings);
    }

    [Fact]
    public void ValueEqualsSignsAreKept()
    {
        var env = EnvFile.Parse("TOKEN=abc=def==\n");
        Assert.Equal("abc=def==", env.Values["TOKEN"]);
    }

    [Fact]
    public void RejectsLineWithoutEquals()
    {
        var e = Assert.Throws<EnvFormatException>(() => EnvFile.Parse("A=1\nJUST_A_KEY\n", "x.env"));
        Assert.Equal(2, e.Line);
        Assert.Contains("x.env:2", e.Message);
    }

    [Fact]
    public void RejectsEmptyKey()
    {
        Assert.Throws<EnvFormatException>(() => EnvFile.Parse("=value\n"));
    }

    [Fact]
    public void RejectsUnterminatedQuote()
    {
        var e = Assert.Throws<EnvFormatException>(() => EnvFile.Parse("A=\"open\n"));
        Assert.Contains("unterminated", e.Message);
    }

    [Fact]
    public void HandlesCrlf()
    {
        var env = EnvFile.Parse("A=1\r\nB=2\r\n");
        Assert.Equal("1", env.Values["A"]);
        Assert.Equal("2", env.Values["B"]);
    }
}
