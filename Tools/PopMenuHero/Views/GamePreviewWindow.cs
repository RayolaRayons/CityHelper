using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using CityHelper.Tools.PopMenuHero.Core;
using CityHelper.Tools.PopMenuHero.ViewModels;

namespace CityHelper.Tools.PopMenuHero.Views;

/// <summary>
/// The menu drawn the way the game shows it: a dark panel with the title in white, entries in bold cyan, locked entries
/// greyed, dividers as faint lines, and a submenu opening to the right of its entry. Hover an entry to open its submenu;
/// the entry selected in the editor is lit green, with the menus above it open.
/// </summary>
public sealed class GamePreviewWindow : Window
{
    private static readonly IBrush PanelFill = new SolidColorBrush(Color.Parse("#F2120B0B"));
    private static readonly IBrush PanelEdge = new SolidColorBrush(Color.Parse("#7A3434"));
    private static readonly IBrush Cyan = new SolidColorBrush(Color.Parse("#5CF2FF"));
    private static readonly IBrush Grey = new SolidColorBrush(Color.Parse("#7C7C7C"));
    private static readonly IBrush Plain = new SolidColorBrush(Color.Parse("#E6E6E6"));
    private static readonly IBrush Glow = new SolidColorBrush(Color.Parse("#6FE08F"));
    private static readonly IBrush GlowFill = new SolidColorBrush(Color.Parse("#B03F7A55"));
    private static readonly IBrush Arrow = new SolidColorBrush(Color.Parse("#C8C8C8"));
    private static readonly IBrush Rule = new SolidColorBrush(Color.Parse("#40FFFFFF"));
    private const double Row = 30, TitleHeight = 34, DividerHeight = 13, PanelPadTop = 12, PanelWidth = 230;

    private readonly GamePreviewViewModel _vm;
    private readonly Canvas _canvas = new();
    private readonly ComboBox _roots = new() { MinWidth = 180, Margin = new Thickness(8, 6, 0, 6) };
    private List<MenuNode> _path = [];            // the submenus that are open below the root
    private bool _building;

    public GamePreviewWindow(GamePreviewViewModel vm)
    {
        _vm = vm;
        Title = "Game Preview";
        Width = 760; Height = 700; MinWidth = 420; MinHeight = 300;
        Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#7A4638"), 0), new GradientStop(Color.Parse("#3B2A2E"), 1) },
        };

        _roots.ItemTemplate = new FuncDataTemplate<MenuNode>((m, _) =>
            new TextBlock { Text = string.IsNullOrWhiteSpace(m?.Name) ? "(unnamed)" : m.Name });

        var top = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Color.Parse("#99000000")) };
        top.Children.Add(new TextBlock { Text = "Menu:", Foreground = Plain, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
        top.Children.Add(_roots);
        top.Children.Add(new TextBlock
        {
            Text = "Hover an entry to open its submenu. Locked entries are shown greyed.",
            Foreground = Grey, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), FontSize = 11,
        });
        var dock = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        dock.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _canvas,
        });
        Content = dock;

        _roots.SelectionChanged += (_, _) => { if (!_building) { _path = []; Rebuild(); } };
        vm.Changed += OnChanged;
        Closed += (_, _) => { vm.Changed -= OnChanged; vm.IsOpen = false; };
        OnChanged();
    }

    private void OnChanged()
    {
        if (_vm.File is not { } file)
            return;

        _building = true;
        var previous = _roots.SelectedItem as MenuNode;
        _roots.ItemsSource = file.RootMenus;
        var holding = _vm.Selected is { } sel ? file.RootMenus.FirstOrDefault(m => PathTo(m, sel) is not null) : null;
        _roots.SelectedItem = holding ?? (previous is not null && file.RootMenus.Contains(previous) ? previous : file.RootMenus.FirstOrDefault());
        _building = false;

        // Open the menus above the selected entry
        _path = holding is not null && _vm.Selected is { } s && PathTo(holding, s) is { } p ? p.Skip(1).ToList() : [];
        if (_vm.Selected is MenuNode selMenu && holding is not null && !ReferenceEquals(selMenu, holding) && !_path.Contains(selMenu))
            _path.Add(selMenu);
        Rebuild();
    }

    /// <summary>The menus from <paramref name="menu"/> down to the one holding (or being) the target, or null if it is not in there.</summary>
    private static List<MenuNode>? PathTo(MenuNode menu, MnuNode target)
    {
        if (ReferenceEquals(menu, target))
            return [menu];
        foreach (var child in menu.Children)
        {
            if (ReferenceEquals(child, target))
                return [menu];
            if (child is MenuNode sub && PathTo(sub, target) is { } below)
                return [menu, .. below];
        }
        return null;
    }

    private void Rebuild()
    {
        _canvas.Children.Clear();
        if (_roots.SelectedItem is not MenuNode root)
            return;

        var open = new List<MenuNode> { root };
        open.AddRange(_path);

        double x = 16, y = 16, bottom = 0;
        for (int level = 0; level < open.Count; level++)
        {
            var next = level + 1 < open.Count ? open[level + 1] : null;
            var panel = BuildPanel(open[level], level, open, next, out var nextTop);
            Canvas.SetLeft(panel, x);
            Canvas.SetTop(panel, y);
            _canvas.Children.Add(panel);

            panel.Measure(Size.Infinity);
            bottom = Math.Max(bottom, y + panel.DesiredSize.Height);
            x += PanelWidth - 4;
            y += nextTop;                       // the submenu starts level with its entry
        }
        _canvas.Width = x + PanelWidth + 40;
        _canvas.Height = bottom + 40;
    }

    private Border BuildPanel(MenuNode menu, int level, List<MenuNode> open, MenuNode? next, out double nextTop)
    {
        var stack = new StackPanel { Spacing = 0 };
        double top = 0;
        nextTop = 0;

        foreach (var child in menu.Children)
        {
            switch (child)
            {
                case TitleNode t:
                    stack.Children.Add(new TextBlock
                    {
                        Text = t.Text, Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeight.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
                        Height = TitleHeight, Padding = new Thickness(0, 5, 0, 0),
                    });
                    top += TitleHeight;
                    break;
                case DividerNode:
                    stack.Children.Add(new Border { Height = 1, Background = Rule, Margin = new Thickness(26, 6, 26, 6) });
                    top += DividerHeight;
                    break;
                case CommentNode:
                    break;
                case TextNode t:
                    stack.Children.Add(Entry(t.Text, Plain, false, false, null, level, open));
                    top += Row;
                    break;
                default:
                    var (text, brush, hasArrow) = Describe(child);
                    bool lit = ReferenceEquals(child, _vm.Selected) || ReferenceEquals(child, next);
                    if (ReferenceEquals(child, next))
                        nextTop = top;
                    stack.Children.Add(Entry(text, brush, lit, hasArrow, child as MenuNode, level, open));
                    top += Row;
                    break;
            }
        }

        nextTop += PanelPadTop;
        return new Border
        {
            Width = PanelWidth, MinHeight = 60, Padding = new Thickness(0, PanelPadTop, 0, 14),
            Background = PanelFill, BorderBrush = PanelEdge, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8),
            Child = stack,
        };
    }

    private static (string Text, IBrush Brush, bool Arrow) Describe(MnuNode node) => node switch
    {
        OptionNode o => (o.DisplayName, Cyan, false),
        DialogNode d => (d.DisplayName, Cyan, false),
        LockedOptionNode l => (l.DisplayName, Grey, false),
        MenuNode m => (m.Name, Cyan, true),
        _ => ("", Plain, false),
    };

    private Control Entry(string text, IBrush brush, bool lit, bool arrow, MenuNode? submenu, int level, List<MenuNode> open)
    {
        var grid = new Grid { Height = Row - 4, ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(new TextBlock
        {
            Text = text, Foreground = brush, FontSize = 15, FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(21, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (arrow)
        {
            var tri = new Polygon
            {
                Points = [new Point(0, 0), new Point(10, 8), new Point(0, 16)], Fill = Arrow,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
            };
            Grid.SetColumn(tri, 1);
            grid.Children.Add(tri);
        }

        var border = new Border
        {
            Margin = new Thickness(4, 2), CornerRadius = new CornerRadius(12), Child = grid,
            Background = lit ? GlowFill : Brushes.Transparent,
            BorderBrush = lit ? Glow : Brushes.Transparent, BorderThickness = new Thickness(2),
        };
        // Hovering an entry opens (or closes) the submenu beside it
        border.PointerEntered += (_, _) =>
        {
            var path = open.Skip(1).Take(level).ToList();
            if (submenu is not null) path.Add(submenu);
            if (path.SequenceEqual(_path)) return;
            _path = path;
            Rebuild();
        };
        return border;
    }
}
