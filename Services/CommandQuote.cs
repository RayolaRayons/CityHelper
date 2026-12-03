namespace CityHelper.Services;

/// <summary>
/// How a value is put inside a game command or a menu line. Normally it goes in double quotes. A value that contains a
/// double quote cannot (the quote would end the string early), so it is wrapped in the game's escape marks
/// <c>&lt;&amp; … &amp;&gt;</c> instead of the outside quotes, the way popmenu files write them.
/// </summary>
public static class CommandQuote
{
    private const string Open = "<&";
    private const string Close = "&>";

    /// <summary><c>"text"</c>, or <c>&lt;&amp; text &amp;&gt;</c> when the text has a double quote in it.</summary>
    public static string Wrap(string text) => text.Contains('"') ? $"{Open} {text} {Close}" : $"\"{text}\"";

    /// <summary>True if the text is already wrapped in double quotes or in <c>&lt;&amp; &amp;&gt;</c>.</summary>
    public static bool IsWrapped(string text)
    {
        text = text.Trim();
        return (text.Length >= 4 && text.StartsWith(Open) && text.EndsWith(Close))
            || (text.Length >= 2 && text[0] == '"' && text[^1] == '"');
    }

    /// <summary>The text without the wrapping (either kind); <paramref name="wrapped"/> says whether it had any.</summary>
    public static string Unwrap(string text, out bool wrapped)
    {
        var trimmed = text.Trim();
        if (trimmed.Length >= 4 && trimmed.StartsWith(Open) && trimmed.EndsWith(Close))
        {
            wrapped = true;
            return trimmed[Open.Length..^Close.Length].Trim();
        }
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            wrapped = true;
            return trimmed[1..^1];
        }
        wrapped = false;
        return text;
    }
}
