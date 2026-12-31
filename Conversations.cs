using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Fields = System.Collections.Generic.Dictionary<string, object>;

public partial class ClaudeBackup
{
    public class Message
    {
        public string Author { get; set; }
        public string Body { get; set; }
        public string Time { get; set; }
        public bool Mine { get; set; }
    }

    public class Conversation
    {
        public string Source { get; set; }
        public string Title { get; set; }
        public string Project { get; set; }
        public string Id { get; set; }
        public DateTime Updated { get; set; }
        public string Date { get { return Updated == DateTime.MinValue ? "" : Updated.ToString("yy/MM/dd HH:mm"); } }
        public List<Message> Messages { get; set; }
        public int Skipped { get; set; }
        public bool Matches(string word)
        {
            return word == "" || Contains(Title, word) || Contains(Project, word) || Contains(Id, word) ||
                Messages.Any(message => Contains(message.Body, word));
        }
    }

    static bool Contains(string value, string word)
    {
        return value != null && value.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static object Field(Fields data, string name)
    {
        object value;
        return data != null && data.TryGetValue(name, out value) ? value : null;
    }

    static string Str(Fields data, string name)
    {
        return Field(data, name) as string ?? "";
    }

    static string Content(Fields data)
    {
        object content = Field(data, "content");
        if (content is string) return (string)content;
        var parts = new List<string>();
        foreach (Fields block in (content as object[] ?? new object[0]).OfType<Fields>())
        {
            switch (Str(block, "type"))
            {
                case "text": case "input_text": case "output_text": parts.Add(Str(block, "text")); break;
                case "image": case "input_image": parts.Add("[图片]"); break;
            }
        }
        return String.Join("\n", parts).Trim();
    }

    static Fields Parse(JavaScriptSerializer json, string line)
    {
        try { return json.DeserializeObject(line) as Fields; }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (FormatException) { return null; }
    }

    static readonly Regex Candidate = new Regex(@"""type""\s*:\s*""(user|assistant|ai-title|custom-title|session_meta|response_item|event_msg)""", RegexOptions.Compiled);
    static readonly Regex TextContent = new Regex(@"""(?:content""\s*:\s*""|type""\s*:\s*""(?:text|image)"")", RegexOptions.Compiled);
    static readonly Regex SessionId = new Regex(@"[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$");
    static readonly Regex ClaudeLog = new Regex(@"^projects/[^/]+/[^/]+\.jsonl$");

    static Conversation ReadSession(string name, Stream stream, Dictionary<string,string> titles)
    {
        bool codex = name.StartsWith("codex/");
        string stem = Path.GetFileNameWithoutExtension(name);
        string id = SessionId.Match(stem).Value;
        var chat = new Conversation { Id = id == "" ? stem : id, Source = codex ? "Codex" : "Claude Code",
            Project = "", Messages = new List<Message>() };
        var json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        var events = new List<Message>();
        string title = "", custom = "";
        using (var reader = new StreamReader(stream, Encoding.UTF8, true, 65536))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                if (!Candidate.IsMatch(line)) continue;
                if (codex)
                {
                    if (!line.Contains(@"""session_meta""") && !line.Contains(@"""message""") &&
                        !line.Contains(@"""user_message""") && !line.Contains(@"""agent_message""")) continue;
                }
                else if (!line.Contains(@"""ai-title""") && !line.Contains(@"""custom-title""") &&
                    !TextContent.IsMatch(line)) continue;
                Fields record = Parse(json, line);
                if (record == null) { chat.Skipped++; continue; }
                string kind = Str(record, "type");
                string body, role;
                bool eventMessage = false;
                if (codex)
                {
                    var payload = Field(record, "payload") as Fields;
                    string type = Str(payload, "type");
                    if (kind == "session_meta")
                    {
                        if (chat.Project == "") chat.Project = Str(payload, "cwd");
                        continue;
                    }
                    if (kind == "response_item" && type == "message")
                    {
                        role = Str(payload, "role");
                        if (role != "user" && role != "assistant") continue;
                        body = Content(payload);
                        if (role == "user" && (body.StartsWith("<environment_context>") ||
                            body.StartsWith("# AGENTS.md instructions for ") || body.StartsWith("<permissions instructions>") ||
                            body.StartsWith("<turn_aborted>") || body.StartsWith("<subagent_notification>"))) continue;
                    }
                    else if (kind == "event_msg" && (type == "user_message" || type == "agent_message"))
                    {
                        eventMessage = true;
                        role = type == "user_message" ? "user" : "assistant";
                        body = Str(payload, "message");
                    }
                    else continue;
                }
                else
                {
                    if (kind == "ai-title") { title = Str(record, "aiTitle"); continue; }
                    if (kind == "custom-title") { custom = Str(record, "customTitle"); continue; }
                    if (kind != "assistant" && kind != "user") continue;
                    if (chat.Project == "") chat.Project = Str(record, "cwd");
                    if (true.Equals(Field(record, "isMeta")) || true.Equals(Field(record, "isCompactSummary"))) continue;
                    role = kind;
                    body = Content(Field(record, "message") as Fields);
                    if (body.StartsWith("<local-command-") || body.StartsWith("<command-name>") ||
                        body.StartsWith("<system-reminder>")) continue;
                }
                if (String.IsNullOrWhiteSpace(body)) continue;
                DateTime time;
                DateTime.TryParse(Str(record, "timestamp"), out time);
                if (time > chat.Updated) chat.Updated = time;
                (eventMessage ? events : chat.Messages).Add(new Message { Mine = role == "user",
                    Author = role == "user" ? "我" : chat.Source, Body = body.Trim(),
                    Time = time == DateTime.MinValue ? "" : time.ToString("yyyy-MM-dd  HH:mm") });
            }
        }
        if (codex)
        {
            if (events.Count != 0)
            {
                bool haveUser = chat.Messages.Any(msg => msg.Mine);
                bool haveAssistant = chat.Messages.Any(msg => !msg.Mine);
                if (!haveUser || !haveAssistant)
                    chat.Messages = chat.Messages.Concat(events.Where(msg => msg.Mine ? !haveUser : !haveAssistant))
                        .OrderBy(msg => msg.Time).ToList();
            }
            string indexed;
            if (titles.TryGetValue(chat.Id, out indexed)) title = indexed;
        }
        if (chat.Project.StartsWith(@"\\?\")) chat.Project = chat.Project.Substring(4);
        if (chat.Project == "") chat.Project = codex ? "未记录项目路径" : name.Split('/')[1];
        var first = chat.Messages.FirstOrDefault(msg => msg.Mine) ?? chat.Messages.FirstOrDefault();
        string label = new[] { custom, title, first == null ? "" : first.Body, chat.Id }.First(value => !String.IsNullOrWhiteSpace(value));
        chat.Title = Regex.Replace(label.Substring(0, Math.Min(160, label.Length)), @"\s+", " ").Trim();
        return chat;
    }

    static List<Conversation> LoadData(string[] files, Func<string, Stream> open)
    {
        var titles = new Dictionary<string,string>(IgnoreCase);
        if (files.Contains(Index))
        {
            var json = new JavaScriptSerializer();
            using (var reader = new StreamReader(open(Index)))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var record = Parse(json, line);
                    if (Str(record, "thread_name") != "") titles[Str(record, "id")] = Str(record, "thread_name");
                }
            }
        }
        var result = new List<Conversation>();
        foreach (string name in files.Where(file => Rollout.IsMatch(file) || ClaudeLog.IsMatch(file)))
        {
            using (var stream = open(name)) result.Add(ReadSession(name, stream, titles));
        }
        return result.OrderByDescending(chat => chat.Updated).ToList();
    }

    public static List<Conversation> Browse(string path)
    {
        if (String.IsNullOrEmpty(path))
            return LoadData(Sources(true, true).ToArray(), name => new FileStream(Local(name), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        List<Conversation> result = null;
        ReadArchive(path, false, (zip, files) => result = LoadData(files, name => zip.GetEntry(name).Open()));
        return result;
    }

    public static string RestoreArchive(string path, Func<List<string>, string, Dictionary<string, string>> mapping,
        Func<string,bool> confirm)
    {
        string result = "";
        ReadArchive(path, true, null, mapping, confirm, message => result = message);
        return result;
    }
}
