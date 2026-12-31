using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Platform.Storage;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HtmlToOpenXml;
using Markdig;
using Markdig.Extensions.TaskLists;
using Markdig.Renderers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Conversation = ClaudeBackup.Conversation;
using Message = ClaudeBackup.Message;

namespace ChatDesk;

internal sealed class ConversationExport
{
    internal static readonly (string Name, string Extension)[] Formats =
        [("Markdown", "md"), ("PDF", "pdf"), ("Word", "docx"), ("HTML", "html")];

    readonly string source;
    readonly bool single;
    internal string Title { get; }
    internal IReadOnlyList<Message> Messages { get; }
    internal string Scope => single ? "这条 AI 回复" : $"整段对话（{Messages.Count} 条消息）";

    internal ConversationExport(Conversation chat, Message reply = null)
    {
        source = chat.Source;
        single = reply != null;
        Title = single ? "AI 回复" : Regex.Replace(chat.Title, @"[\r\n]+", " ");
        Messages = single ? [reply] : chat.Messages;
    }

    internal string FileName(string extension)
    {
        var label = single ? $"{Title} {Messages[0].Time}" : Title;
        var title = Regex.Replace(label, @"[\x00-\x1f<>:""/\\|?*]+", "_");
        title = string.Concat(title.EnumerateRunes().Take(56)).Trim(' ', '.');
        return $"{source} - {(title.Length == 0 ? "对话" : title)}.{extension}";
    }

    internal static string Byline(Message message) => string.IsNullOrWhiteSpace(message.Time)
        ? message.Author : $"{message.Author} · {message.Time}";

    internal string MarkdownText()
    {
        if (single) return Messages[0].Body;
        var title = Regex.Replace(Title, @"[\\`*_{}\[\]()<>#!|~&]", @"\$0");
        var document = new StringBuilder();
        document.Append("# ").AppendLine(title).AppendLine();
        document.AppendLine($"> {source} · {Messages.Count} 条消息");
        foreach (var message in Messages)
        {
            document.AppendLine().Append("## ").AppendLine(Byline(message));
            document.AppendLine().AppendLine(message.Body);
        }
        return document.ToString();
    }

    string HtmlBody()
    {
        using var writer = new StringWriter();
        writer.WriteLine($"<h1>{WebUtility.HtmlEncode(Title)}</h1>");
        foreach (var message in Messages)
        {
            writer.WriteLine($"<section><h2 class=\"author\">{WebUtility.HtmlEncode(Byline(message))}</h2>");
            var document = Markdown.Parse(message.Body, MarkdownMessage.Pipeline);
            foreach (var image in document.Descendants<LinkInline>().Where(link => link.IsImage).ToList())
                image.ReplaceBy(new LiteralInline("[图片] "));
            foreach (var task in document.Descendants<TaskList>().ToList())
                task.ReplaceBy(new LiteralInline(task.Checked ? "☑" : "☐"));
            var renderer = new HtmlRenderer(writer)
            {
                LinkRewriter = url => Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                    uri.Scheme is "https" or "http" or "mailto" ? uri.AbsoluteUri : "#"
            };
            MarkdownMessage.Pipeline.Setup(renderer);
            renderer.Render(document);
            writer.WriteLine("</section>");
        }
        return writer.ToString();
    }

    string HtmlPage() => $$"""
        <!doctype html>
        <html lang="zh-CN"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
        <title>{{WebUtility.HtmlEncode(Title)}}</title>
        <style>
        body{max-width:850px;margin:2em auto;padding:0 1.2em;color:#203441;font:16px/1.7 system-ui,sans-serif;overflow-wrap:anywhere}
        section{border-top:1px solid #cfdee0;margin-top:1.5em}.author{color:#006d63;font-size:1em}
        pre,code{background:#edf3f6;border-radius:5px}pre{padding:1em;white-space:pre-wrap}
        blockquote{border-left:3px solid #007d71;margin-left:0;padding-left:1em}
        table{border-collapse:collapse}th,td{border:1px solid #cfdee0;padding:.35em .7em}th{background:#edf3f6}
        </style></head><body>{{HtmlBody()}}</body></html>
        """;

    async Task WriteWord(Stream output)
    {
        using var document = WordprocessingDocument.Create(output, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        main.Document = new Document(new Body());
        await new HtmlConverter(main).ParseBody(HtmlBody());
    }

    internal async Task SaveAsync(IStorageFile file, string extension)
    {
        if (!file.Name.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"请选择扩展名为 .{extension} 的文件。");
        using var output = new MemoryStream();
        switch (extension)
        {
            case "pdf": await ConversationPdf.WriteAsync(this, output); break;
            case "docx": await Task.Run(() => WriteWord(output)); break;
            case "html":
            case "md":
                var text = await Task.Run(() => extension == "md" ? MarkdownText() : HtmlPage());
                output.Write(Encoding.UTF8.GetBytes(text));
                break;
            default: throw new NotSupportedException("不支持的导出格式。");
        }
        output.Position = 0;
        await using var destination = await file.OpenWriteAsync();
        if (destination.CanSeek) destination.SetLength(0);
        await output.CopyToAsync(destination);
    }
}
