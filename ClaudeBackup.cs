using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

public partial class ClaudeBackup
{
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static readonly string Codex = Path.GetFullPath(Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Home, ".codex"));
    static readonly string Root = Path.GetFullPath(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") ?? Path.Combine(Home, ".claude"));
    static readonly string Output = Path.Combine(Path.GetDirectoryName(typeof(ClaudeBackup).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory, "backups");
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
    const string Manifest = "ClaudeBackup-v1.txt";
    const string History = "history.jsonl";
    const string Index = "codex/session_index.jsonl";
    const string Combined = "ChatDesk-v2.txt";
    static readonly Regex Rollout = new Regex(@"^codex/(?:sessions|archived_sessions)/(?:\d{4}/\d{2}/\d{2}/)?rollout-[\w.-]+\.jsonl\z");

    static bool Journal(string name)
    {
        return name == History || name == "codex/history.jsonl" || name == Index;
    }

    static string Ask(string prompt)
    {
        Console.Write(prompt);
        return (Console.ReadLine() ?? "").Trim().Trim('"');
    }

    static int Main(string[] args)
    {
        bool menu = args.Length == 0;
        try
        {
            Console.WriteLine("Claude Code  |  本地会话迁移工具\n数据目录：{0}", Root);
            Console.WriteLine("请先退出 Claude Code。ZIP 未加密，请只在可信设备间传输。\n");
            string action = menu ? Ask("1  备份    2  恢复    3  校验    回车退出\n请选择：") : args[0];
            if (menu && action == "") return 0;
            if (action == "1" || action == "backup") Backup();
            else if (new[] { "2", "3", "restore", "verify" }.Contains(action))
            {
                string path = args.Length > 1 ? args[1] : Choose();
                if (path != null) ReadArchive(path, action == "2" || action == "restore");
            }
            else throw new ArgumentException("参数：backup | verify ZIP路径 | restore ZIP路径");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("操作未完成：{0}", error.Message);
            return 1;
        }
        finally
        {
            if (menu) Ask("\n按回车关闭。");
        }
    }

    static string Choose()
    {
        string[] files = Directory.Exists(Output) ? Directory.GetFiles(Output, "Claude-*.zip").OrderByDescending(path => path).ToArray() : new string[0];
        for (int index = 0; index < files.Length; index++)
            Console.WriteLine("{0}  {1}", index + 1, Path.GetFileName(files[index]));
        string input = Ask("输入备份编号，或拖入本工具生成的 ZIP 文件（回车取消）：");
        if (input == "") return null;
        int number;
        if (!int.TryParse(input, out number)) return input;
        if (number < 1 || number > files.Length) throw new ArgumentException("编号无效");
        return files[number - 1];
    }

    static bool Allowed(string name)
    {
        string[] parts = name.Split('/');
        foreach (string part in parts)
        {
            if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                Regex.IsMatch(part, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)", RegexOptions.IgnoreCase))
                return false;
        }
        if (Journal(name) || Rollout.IsMatch(name)) return true;
        if (parts[0] == "paste-cache") return parts.Length == 2 && name.EndsWith(".txt");
        if (parts.Length < 3 || parts[0] != "projects") return false;
        if (parts.Length == 3) return Regex.IsMatch(parts[2], @"\.jsonl(\.superseded-[\w-]+)?$");
        if (parts[2] == "memory") return name.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
        Guid session;
        return Guid.TryParseExact(parts[2], "D", out session) &&
            (parts.Length > 4 && (parts[3] == "subagents" || parts[3] == "tool-results" || parts[3] == "images"));
    }

    static void CheckLink(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("不处理符号链接或联接点：" + path);
        }
        catch (FileNotFoundException) {}
        catch (DirectoryNotFoundException) {}
    }

    static string Local(string name)
    {
        if (!Allowed(name)) throw new InvalidDataException("不支持的归档路径：" + name);
        bool codex = name.StartsWith("codex/", StringComparison.Ordinal);
        string path = codex ? Codex : Root;
        CheckLink(path);
        foreach (string part in name.Split('/').Skip(codex ? 1 : 0))
        {
            path = Path.Combine(path, part);
            CheckLink(path);
        }
        return path;
    }

    static IEnumerable<string> Collect(string folder)
    {
        string directory = folder.StartsWith("codex/") ? Path.Combine(Codex, folder.Substring(6)) : Path.Combine(Root, folder);
        CheckLink(directory);
        if (!Directory.Exists(directory)) yield break;
        foreach (string path in Directory.EnumerateFileSystemEntries(directory))
        {
            CheckLink(path);
            string name = folder + "/" + Path.GetFileName(path);
            if (Directory.Exists(path))
            {
                foreach (string child in Collect(name)) yield return child;
            }
            else if (Allowed(name)) yield return name;
        }
    }

    static string Digest(Stream input, Stream output)
    {
        using (var hash = SHA256.Create())
        {
            byte[] buffer = new byte[81920];
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output != null) output.Write(buffer, 0, count);
                hash.TransformBlock(buffer, 0, count, buffer, 0);
            }
            hash.TransformFinalBlock(buffer, 0, 0);
            return BitConverter.ToString(hash.Hash).Replace("-", "");
        }
    }

    static string Key(string path)
    {
        return Regex.Replace(path, "[^A-Za-z0-9]", "-");
    }

    static IEnumerable<string> Sources(bool claude, bool codex)
    {
        if (claude)
        {
            CheckLink(Root);
            foreach (string name in Collect("projects").Concat(Collect("paste-cache"))) yield return name;
            if (File.Exists(Local(History))) yield return History;
        }
        if (codex)
        {
            CheckLink(Codex);
            foreach (string name in Collect("codex/sessions").Concat(Collect("codex/archived_sessions"))) yield return name;
            foreach (string name in new[] { Index, "codex/history.jsonl" })
                if (File.Exists(Local(name))) yield return name;
        }
    }

    public static string Backup(bool claude = true, bool codex = false)
    {
        var files = Sources(claude, codex).ToList();
        if (files.Count == 0) throw new IOException("没有找到可备份的记录。");
        CheckLink(Output);
        Directory.CreateDirectory(Output);
        string prefix = claude && codex ? "ChatDesk-" : codex ? "Codex-" : "Claude-";
        string path = Path.Combine(Output, prefix + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zip");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        var lines = new List<string> { Key(Home) };
        Console.WriteLine("正在压缩 {0} 个文件…", files.Count);
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (string name in files)
                {
                    string source = Local(name);
                    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var output = zip.CreateEntry(name).Open())
                    {
                        long length = input.Length;
                        DateTime modified = File.GetLastWriteTimeUtc(source);
                        lines.Add(Digest(input, output) + "\t" + name);
                        if (input.Position != length || input.Length != length || File.GetLastWriteTimeUtc(source) != modified)
                            throw new IOException("备份期间有文件发生变化，请暂停对话后重试：" + name);
                    }
                }
                using (var writer = new StreamWriter(zip.CreateEntry(codex ? Combined : Manifest).Open(), Utf8))
                    foreach (string line in lines) writer.WriteLine(line);
            }
            ReadArchive(temp, false);
            File.Move(temp, path);
            Console.WriteLine("备份完成：{0}\n大小：{1:F2} MiB", path, new FileInfo(path).Length / 1048576.0);
            return path;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    static void ReadArchive(string path, bool restore, Action<ZipArchive, string[]> browse = null,
        Func<List<string>, string, Dictionary<string, string>> mapping = null,
        Func<string, bool> confirm = null, Action<string> report = null)
    {
        Console.WriteLine("正在校验 SHA-256…");
        using (var stream = File.OpenRead(path))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            var manifest = zip.GetEntry(Combined) ?? zip.GetEntry(Manifest);
            if (manifest == null || manifest.Length > 32 * 1024 * 1024) throw new InvalidDataException("备份清单缺失或过大。");
            var hashes = new Dictionary<string, string>(IgnoreCase);
            string home;
            using (var reader = new StreamReader(manifest.Open(), Utf8))
            {
                home = reader.ReadLine();
                if (String.IsNullOrEmpty(home) || !Regex.IsMatch(home, "^[A-Za-z0-9-]+$"))
                    throw new InvalidDataException("用户目录标识无效。");
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split('\t');
                    if (fields.Length != 2 || fields[0].Length != 64 || !Allowed(fields[1]) ||
                        (manifest.FullName == Manifest && fields[1].StartsWith("codex/")))
                        throw new InvalidDataException("清单格式或路径无效。");
                    hashes.Add(fields[1], fields[0]);
                }
            }
            var unseen = new HashSet<string>(hashes.Keys, StringComparer.Ordinal);
            if (hashes.Count == 0 || zip.Entries.Count != hashes.Count + 1) throw new InvalidDataException("文件数量不匹配。");
            foreach (var entry in zip.Entries)
            {
                if (entry == manifest) continue;
                string name = entry.FullName;
                using (var input = entry.Open())
                    if (!unseen.Remove(name) || hashes[name] != Digest(input, null))
                        throw new InvalidDataException("校验失败：" + name);
            }
            if (unseen.Count != 0) throw new InvalidDataException("归档不完整。");
            var projects = hashes.Keys.Where(name => name.StartsWith("projects/")).Select(name => name.Split('/')[1])
                .Distinct(IgnoreCase).OrderBy(key => key).ToList();
            int sessions = hashes.Keys.Count(name => Regex.IsMatch(name, @"^projects/[^/]+/[a-fA-F0-9-]{36}\.jsonl$"));
            Console.WriteLine("校验通过：Claude Code {0} 个，Codex {1} 个，共 {2} 个文件。", sessions, hashes.Keys.Count(Rollout.IsMatch), hashes.Count);
            if (browse != null) browse(zip, hashes.Keys.ToArray());
            if (restore) Restore(zip, hashes, projects, home, mapping, confirm, report ?? Console.WriteLine);
        }
    }

    static Dictionary<string, string> MapProjects(List<string> projects, string home)
    {
        var map = projects.ToDictionary(key => key, key => key, IgnoreCase);
        if (!IgnoreCase.Equals(home, Key(Home)) && projects.Any(key => Under(key, home)) &&
            IgnoreCase.Equals(Ask("用户目录不同，迁移其下项目到 " + Home + "？输入 Y 确认："), "Y"))
            foreach (string key in projects.Where(key => Under(key, home))) map[key] = Key(Home) + key.Substring(home.Length);
        while (true)
        {
            for (int index = 0; index < projects.Count; index++)
            {
                string key = projects[index];
                Console.WriteLine("{0,3}  {1}{2}", index + 1, key, map[key] == key ? "" : "  ->  " + map[key]);
            }
            string from = Ask("更改位置：输入项目编号，或原父目录（如 D:\\WorkSpace）。回车完成：");
            if (from == "") break;
            int number;
            bool single = int.TryParse(from, out number);
            string prefix = single ? "" : PathKey(from);
            var selected = single ? projects.Skip(Math.Max(0, number - 1)).Take(number > 0 ? 1 : 0).ToList()
                                  : projects.Where(key => Under(key, prefix)).ToList();
            if (selected.Count == 0) { Console.WriteLine("没有匹配的项目。"); continue; }
            string target = PathKey(Ask("输入对应的新绝对路径："));
            foreach (string key in selected) map[key] = single ? target : target + key.Substring(prefix.Length);
        }
        if (map.Values.Distinct(IgnoreCase).Count() != map.Count) throw new IOException("多个项目映射到同一目录，请重新选择。");
        if (map.Any(pair => pair.Value != pair.Key && pair.Value.Length > 200))
            throw new IOException("新路径过长，请改用较短的项目路径。");
        return map;
    }

    static bool Under(string key, string prefix)
    {
        return IgnoreCase.Equals(key, prefix) || key.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase);
    }

    static string PathKey(string path)
    {
        if (!Regex.IsMatch(path, @"^[A-Za-z]:[\\/]")) throw new ArgumentException("请使用含盘符的绝对路径。");
        return Key(Path.GetFullPath(path).TrimEnd('\\'));
    }

    static void Restore(ZipArchive zip, Dictionary<string, string> hashes, List<string> projects, string home,
        Func<List<string>, string, Dictionary<string, string>> mapping, Func<string, bool> confirm, Action<string> report)
    {
        var map = mapping == null ? MapProjects(projects, home) : mapping(projects, home);
        if (map == null) { report("已取消，未写入。"); return; }
        var pending = new Dictionary<string, string>();
        int same = 0, conflicts = 0, appended = 0;
        foreach (string name in hashes.Keys.OrderBy(Journal))
        {
            string[] parts = name.Split('/');
            if (parts[0] == "projects") parts[1] = map[parts[1]];
            string path = Local(String.Join("/", parts));
            if (!File.Exists(path)) pending.Add(name, path);
            else
            {
                using (var current = File.OpenRead(path))
                {
                    if (Digest(current, null) == hashes[name]) same++;
                    else if (Journal(name)) pending.Add(name, path);
                    else { Console.WriteLine("保留本机同名文件：" + path); conflicts++; }
                }
            }
        }
        string preview = String.Format("待处理 {0}，相同 {1}，冲突跳过 {2}。", pending.Count, same, conflicts);
        if (pending.Count == 0) { report(preview + " 无需写入。"); return; }
        if (pending.Keys.Any(name => name.StartsWith("codex/"))) preview += "\nCodex：" + Codex;
        if (pending.Keys.Any(name => !name.StartsWith("codex/"))) preview += "\nClaude Code：" + Root;
        preview += "\n\n已有文件不覆盖，历史和索引仅追加缺少的记录。请先退出对应客户端。";
        if (confirm == null ? !IgnoreCase.Equals(Ask(preview + "\n信任此备份并恢复？输入 Y 确认："), "Y") : !confirm(preview))
        {
            report("已取消，未写入。");
            return;
        }
        int created = 0;
        foreach (var pair in pending)
        {
            string path = pair.Value;
            using (var input = zip.GetEntry(pair.Key).Open())
            {
                if (Journal(pair.Key) && File.Exists(path))
                {
                    appended += AppendHistory(path, input, pair.Key == Index);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                        if (Digest(input, file) != hashes[pair.Key]) throw new IOException("写入校验失败：" + pair.Key);
                    File.Move(temp, path);
                    created++;
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
        }
        report(String.Format("恢复完成：新增 {0} 个文件，追加 {1} 条历史或索引，冲突跳过 {2} 个文件。", created, appended, conflicts));
    }

    static string IndexKey(string line)
    {
        var match = Regex.Match(line, @"""id""\s*:\s*""([a-fA-F0-9-]{36})""");
        return match.Success ? match.Groups[1].Value : line;
    }

    static int AppendHistory(string path, Stream input, bool index)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        using (var incoming = new StreamReader(input, Utf8))
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string line;
            using (var current = new StreamReader(file, Utf8, false, 4096, true))
                while ((line = current.ReadLine()) != null) seen.Add(index ? IndexKey(line) : line);
            long original = file.Length;
            bool separator = original > 0 && file.Seek(-1, SeekOrigin.End) >= 0 && file.ReadByte() != 10;
            int count = 0;
            try
            {
                using (var writer = new StreamWriter(file, Utf8, 4096, true))
                {
                    while ((line = incoming.ReadLine()) != null)
                    {
                        if (line.Length == 0 || (index ? seen.Contains(IndexKey(line)) : !seen.Add(line))) continue;
                        if (count == 0 && separator) writer.Write('\n');
                        writer.Write(line);
                        writer.Write('\n');
                        count++;
                    }
                }
                return count;
            }
            catch
            {
                file.SetLength(original);
                throw;
            }
        }
    }
}
