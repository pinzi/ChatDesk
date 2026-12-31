using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace ChatDesk;

public sealed class MarkdownMessage : StackPanel
{
    public static readonly StyledProperty<string> BodyProperty =
        AvaloniaProperty.Register<MarkdownMessage, string>(nameof(Body));

    internal static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml().UsePipeTables().UseTaskLists().UseSoftlineBreakAsHardlineBreak()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough).Build();
    static readonly FontFamily Mono = new("Consolas, Menlo, DejaVu Sans Mono");
    static readonly IBrush Ink = Brush.Parse("#203441");
    static readonly IBrush Accent = Brush.Parse("#006D63");
    static readonly IBrush Muted = Brush.Parse("#526A77");
    static readonly IBrush Selection = Brush.Parse("#A6E3D8");
    static readonly IBrush Line = Brush.Parse("#D2DFE4");
    static readonly IBrush Tint = Brush.Parse("#EDF3F6");

    public string Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BodyProperty) return;
        Children.Clear();
        if (string.IsNullOrEmpty(Body)) return;
        Spacing = 9;
        try
        {
            var document = Markdown.Parse(Body, Pipeline);
            if (document.Descendants().Take(5001).Count() <= 5000)
                RenderBlocks(document, this);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Children.Clear();
        }
        if (Children.Count == 0) Children.Add(Text(Body));
    }

    static SelectableTextBlock Text(string value = null) => new()
    {
        Text = value, TextWrapping = TextWrapping.Wrap, FontSize = 15, LineHeight = 24,
        Foreground = Ink, SelectionBrush = Selection
    };

    static StackPanel Group(ContainerBlock blocks)
    {
        var panel = new StackPanel { Spacing = 6 };
        RenderBlocks(blocks, panel);
        return panel;
    }

    static void RenderBlocks(ContainerBlock blocks, StackPanel panel)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case CodeBlock code:
                    var source = Text(code.Lines.ToString());
                    source.FontFamily = Mono;
                    source.FontSize = 14;
                    source.LineHeight = 21;
                    source.Foreground = Brushes.White;
                    panel.Children.Add(new Border
                    {
                        Background = Ink, Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(6),
                        Child = source
                    });
                    break;
                case ThematicBreakBlock:
                    panel.Children.Add(new Border { Height = 1, Background = Line });
                    break;
                case QuoteBlock quote:
                    panel.Children.Add(new Border
                    {
                        BorderBrush = Accent, BorderThickness = new Thickness(3, 0, 0, 0),
                        Padding = new Thickness(12, 2, 0, 2), Child = Group(quote)
                    });
                    break;
                case ListBlock list:
                    int number = int.TryParse(list.OrderedStart, out int first) ? first : 1;
                    foreach (ListItemBlock item in list)
                    {
                        if (!list.IsOrdered && item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: TaskList })
                        {
                            panel.Children.Add(Group(item));
                            continue;
                        }
                        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
                        var marker = Text(list.IsOrdered ? $"{number++}." : "•");
                        marker.Foreground = Accent;
                        marker.Margin = new Thickness(2, 0, 9, 0);
                        var content = Group(item);
                        Grid.SetColumn(content, 1);
                        row.Children.Add(marker);
                        row.Children.Add(content);
                        panel.Children.Add(row);
                    }
                    break;
                case Table table:
                    panel.Children.Add(RenderTable(table));
                    break;
                case LeafBlock { Inline: not null } leaf:
                    var paragraph = Text();
                    if (leaf is HeadingBlock heading)
                    {
                        paragraph.FontWeight = FontWeight.Bold;
                        paragraph.FontSize = heading.Level switch { 1 => 23, 2 => 20, 3 => 18, _ => 16 };
                        paragraph.LineHeight = paragraph.FontSize + 9;
                    }
                    RenderInlines(leaf.Inline, paragraph.Inlines);
                    panel.Children.Add(paragraph);
                    break;
            }
        }
    }

    static Grid RenderTable(Table table)
    {
        var grid = new Grid();
        for (int column = 0; column < table.ColumnDefinitions.Count; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        foreach (TableRow row in table)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int column = 0; column < row.Count; column++)
            {
                var content = Group((TableCell)row[column]);
                if (row.IsHeader)
                    foreach (var text in content.Children.OfType<TextBlock>()) text.FontWeight = FontWeight.Bold;
                var cell = new Border
                {
                    BorderThickness = new Thickness(1, 1, column == row.Count - 1 ? 1 : 0,
                        grid.RowDefinitions.Count == table.Count ? 1 : 0),
                    BorderBrush = Line, Background = row.IsHeader ? Tint : Brushes.White,
                    Padding = new Thickness(8, 4), Child = content
                };
                Grid.SetRow(cell, grid.RowDefinitions.Count - 1);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }
        return grid;
    }

    static void RenderInlines(ContainerInline parent, InlineCollection output)
    {
        foreach (var inline in parent)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    output.Add(new Run(literal.Content.ToString()));
                    break;
                case LineBreakInline:
                    output.Add(new LineBreak());
                    break;
                case CodeInline code:
                    output.Add(new Run(code.Content) { FontFamily = Mono, Foreground = Accent, Background = Tint });
                    break;
                case HtmlEntityInline entity:
                    output.Add(new Run(entity.Transcoded.ToString()));
                    break;
                case TaskList task:
                    output.Add(new Run(task.Checked ? "☑" : "☐") { Foreground = Accent });
                    break;
                case AutolinkInline link:
                    output.Add(new Run(link.Url) { Foreground = Accent, TextDecorations = TextDecorations.Underline });
                    break;
                case LinkInline { IsImage: true } image:
                    output.Add(new Run("[图片] ") { Foreground = Muted });
                    RenderInlines(image, output);
                    break;
                case ContainerInline container:
                    var span = new Span();
                    if (container is EmphasisInline emphasis)
                    {
                        if (emphasis.DelimiterChar == '~') span.TextDecorations = TextDecorations.Strikethrough;
                        else if (emphasis.DelimiterCount == 2) span.FontWeight = FontWeight.Bold;
                        else span.FontStyle = FontStyle.Italic;
                    }
                    if (container is LinkInline)
                    {
                        span.Foreground = Accent;
                        span.TextDecorations = TextDecorations.Underline;
                    }
                    RenderInlines(container, span.Inlines);
                    output.Add(span);
                    if (container is LinkInline { Url.Length: > 0 } target && target.Url != span.Inlines.Text)
                        output.Add(new Run($" ({target.Url})") { Foreground = Muted });
                    break;
            }
        }
    }
}
