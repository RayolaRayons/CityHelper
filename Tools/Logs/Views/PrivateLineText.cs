using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;
using CityHelper.Tools.Logs.ViewModels;

namespace CityHelper.Tools.Logs.Views;

/// <summary>
/// Draws one private message: the part before the text (date, time, who) in a color for sent or received, then the text with
/// the search text marked. The text can be selected and copied.
/// </summary>
public sealed class PrivateLineText : SelectableTextBlock
{
    public static readonly StyledProperty<PrivateLineRow?> RowProperty =
        AvaloniaProperty.Register<PrivateLineText, PrivateLineRow?>(nameof(Row));

    public static readonly StyledProperty<string?> HighlightProperty =
        AvaloniaProperty.Register<PrivateLineText, string?>(nameof(Highlight));

    private static readonly IBrush HighlightBackground = new SolidColorBrush(Color.Parse("#E8C547"));
    private static readonly IBrush HighlightForeground = new SolidColorBrush(Color.Parse("#101010"));

    // Chosen for a dark background, and darker for the light theme so they stay readable
    private static readonly IBrush ReceivedDark = new SolidColorBrush(Color.Parse("#7FB2FF"));
    private static readonly IBrush ReceivedLight = new SolidColorBrush(Color.Parse("#0B5CAD"));
    private static readonly IBrush SentDark = new SolidColorBrush(Color.Parse("#6EBF6E"));
    private static readonly IBrush SentLight = new SolidColorBrush(Color.Parse("#1F7A1F"));

    static PrivateLineText()
    {
        RowProperty.Changed.AddClassHandler<PrivateLineText>((c, _) => c.Rebuild());
        HighlightProperty.Changed.AddClassHandler<PrivateLineText>((c, _) => c.Rebuild());
    }

    public PrivateLineText()
    {
        TextWrapping = TextWrapping.Wrap;
    }

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    public PrivateLineRow? Row
    {
        get => GetValue(RowProperty);
        set => SetValue(RowProperty, value);
    }

    /// <summary>The text to mark in the message (any case); empty marks nothing.</summary>
    public string? Highlight
    {
        get => GetValue(HighlightProperty);
        set => SetValue(HighlightProperty, value);
    }

    private void Rebuild()
    {
        var inlines = new InlineCollection();
        if (Row is { } row)
        {
            bool light = ActualThemeVariant == ThemeVariant.Light;
            var prefixBrush = row.IsSent ? (light ? SentLight : SentDark) : (light ? ReceivedLight : ReceivedDark);
            inlines.Add(new Run(row.Prefix + " ") { Foreground = prefixBrush });
            AddMessage(inlines, row.Message, Highlight?.Trim());
        }
        Inlines = inlines;
    }

    private static void AddMessage(InlineCollection inlines, string message, string? find)
    {
        if (string.IsNullOrEmpty(find))
        {
            inlines.Add(new Run(message));
            return;
        }
        int at = 0;
        while (at < message.Length)
        {
            int hit = message.IndexOf(find, at, StringComparison.OrdinalIgnoreCase);
            if (hit < 0)
                break;
            if (hit > at)
                inlines.Add(new Run(message[at..hit]));
            inlines.Add(new Run(message.Substring(hit, find.Length)) { Background = HighlightBackground, Foreground = HighlightForeground });
            at = hit + find.Length;
        }
        if (at < message.Length)
            inlines.Add(new Run(message[at..]));
    }
}
