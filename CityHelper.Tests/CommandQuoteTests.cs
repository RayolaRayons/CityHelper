using CityHelper.Services;
using CityHelper.Tools.Bind.ViewModels;
using Xunit;

namespace CityHelper.Tests;

public class CommandQuoteTests
{
    [Fact]
    public void Plain_text_goes_in_double_quotes_and_text_with_a_quote_in_the_escape_marks()
    {
        Assert.Equal("\"abc\"", CommandQuote.Wrap("abc"));
        Assert.Equal("<& say \"hi\" &>", CommandQuote.Wrap("say \"hi\""));
    }

    [Theory]
    [InlineData("\"abc\"", "abc", true)]
    [InlineData("<& say \"hi\" &>", "say \"hi\"", true)]
    [InlineData("<&say \"hi\"&>", "say \"hi\"", true)]
    [InlineData("abc", "abc", false)]
    public void Unwrap_takes_off_either_kind(string text, string expected, bool wrapped)
    {
        Assert.Equal(expected, CommandQuote.Unwrap(text, out var w));
        Assert.Equal(wrapped, w);
        Assert.Equal(wrapped, CommandQuote.IsWrapped(text));
    }

    [Fact]
    public void Wrap_then_Unwrap_round_trips()
    {
        foreach (var t in new[] { "abc", "a \"b\" c" })
            Assert.Equal(t, CommandQuote.Unwrap(CommandQuote.Wrap(t), out _));
    }

    [Fact]
    public void The_binds_tool_reads_escape_marks_and_leaves_untouched_lines_as_they_were()
    {
        var shown = BindViewModel.Unquote("<& say \"hi\" &>", out var quoted);
        Assert.Equal("say \"hi\"", shown);
        Assert.True(quoted);

        var row = new BindRowViewModel("F1", shown, () => { }, _ => { })
        { Quoted = quoted, OriginalRaw = "<&say \"hi\"&>", OriginalCommand = shown };
        Assert.Equal("<&say \"hi\"&>", row.ToFileCommand());

        row.Command = "say \"bye\"";
        Assert.Equal("<& say \"bye\" &>", row.ToFileCommand());
        row.Command = "say bye";
        Assert.Equal("\"say bye\"", row.ToFileCommand());
    }
}
