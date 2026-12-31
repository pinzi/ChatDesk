using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Skia.Helpers;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;

namespace ChatDesk;

internal static class ConversationPdf
{
    const int Width = 688;
    const int Height = 1010;
    const int Margin = 52;

    internal static async Task WriteAsync(ConversationExport export, Stream output)
    {
        using var document = SKDocument.CreatePdf(output) ?? throw new IOException("无法创建 PDF。");
        SKCanvas canvas = null;
        double cursor = 0;
        int page = 0;

        void NewPage()
        {
            if (canvas != null) document.EndPage();
            canvas = document.BeginPage(595, 842);
            cursor = 0;
            using var paint = new SKPaint { TextSize = 9, Color = SKColors.SlateGray, IsAntialias = true };
            canvas.DrawText($"ChatDesk   /   {++page}", 39, 816, paint);
        }

        NewPage();
        for (int index = 0; index < export.Messages.Count; index++)
        {
            var message = export.Messages[index];
            var panel = new StackPanel { Spacing = 10 };
            if (index == 0)
                panel.Children.Add(new TextBlock
                {
                    Text = export.Title, TextWrapping = TextWrapping.Wrap,
                    FontSize = 25, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#203441")
                });
            panel.Children.Add(new TextBlock
            {
                Text = ConversationExport.Byline(message), FontSize = 16,
                FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#006D63")
            });
            panel.Children.Add(new MarkdownMessage { Body = message.Body });
            panel.Measure(new Size(Width, double.PositiveInfinity));
            double height = panel.DesiredSize.Height;
            panel.Arrange(new Rect(0, 0, Width, height));
            using var recorder = new SKPictureRecorder();
            var drawing = recorder.BeginRecording(new SKRect(0, 0, Width, (float)height));
            await DrawingContextHelper.RenderAsync(drawing, panel);
            using var picture = recorder.EndRecording();
            if (cursor > 0 && Height - cursor < Math.Min(height, 96)) NewPage();
            double offset = 0;
            while (offset < height)
            {
                double end = Math.Min(height, offset + Height - cursor);
                if (end < height) end = BreakBeforeLine(panel, offset, end);
                canvas.Save();
                canvas.Scale(0.75f);
                canvas.Translate(Margin, (float)(Margin + cursor));
                canvas.ClipRect(SKRect.Create(Width, (float)(end - offset)));
                canvas.Translate(0, (float)-offset);
                canvas.DrawPicture(picture);
                canvas.Restore();
                cursor += end - offset + 26;
                offset = end;
                if (offset < height) NewPage();
            }
            if (index % 10 == 0) await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        }
        document.EndPage();
        await Task.Run(document.Close);
    }

    static double BreakBeforeLine(Control panel, double start, double limit)
    {
        double end = limit;
        foreach (var text in panel.GetVisualDescendants().OfType<TextBlock>())
        {
            double top = text.TranslatePoint(default, panel)?.Y ?? 0;
            if (top >= end || top + text.Bounds.Height <= end) continue;
            foreach (var line in text.TextLayout.TextLines)
            {
                if (top + line.Height > end)
                {
                    end = top;
                    break;
                }
                top += line.Height;
            }
        }
        return end > start ? end : limit;
    }
}
