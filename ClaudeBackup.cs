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
    internal static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static readonly string Codex = ClientPath("CODEX_HOME", ".codex");
    internal static readonly string Root = ClientPath("CLAUDE_CONFIG_DIR", ".claude");
    internal static readonly string Output = Path.Combine(Home, "ChatDesk", "backups");
    internal static readonly StringComparer PathComparer = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
    static readonly char[] InvalidName = "<>:\"\\|?*".ToCharArray();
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

    static string ClientPath(string variable, string fallback)
    {
        var configured = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(configured)) return Path.Combine(Home, fallback);
        if (configured.StartsWith("~/", StringComparison.Ordinal)) configured = Path.Combine(Home, configured.Substring(2));
        return Path.GetFullPath(configured);
    }

    static bool Allowed(string name)
    {
        string[] parts = name.Split('/');
        foreach (string part in parts)
        {
            if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                part.IndexOfAny(InvalidName) >= 0 || part.Any(char.IsControl) ||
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

    internal static string Key(string path)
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

    public static string Backup(bool claude = true, bool codex = false, string directory = null)
    {
        string outputDirectory = Path.GetFullPath(directory ?? Output);
        foreach (var source in new[] { Root, Codex })
        {
            var relative = Path.GetRelativePath(source, outputDirectory);
            if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar))
                throw new IOException("请将备份放在客户端数据目录之外。");
        }
        var files = Sources(claude, codex).ToList();
        if (files.Count == 0) throw new IOException("没有找到可备份的记录。");
        CheckLink(outputDirectory);
        Directory.CreateDirectory(outputDirectory);
        string prefix = claude && codex ? "ChatDesk-" : codex ? "Codex-" : "Claude-";
        string path = Path.Combine(outputDirectory, prefix + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zip");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        var lines = new List<string> { Key(Home) };
        Console.WriteLine("正在压缩 {0} 个文件…", files.Count);
        try
        {
            using (var stream = CreatePrivateFile(temp))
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
            var hashes = new Dictionary<string, string>(PathComparer);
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
                .Distinct(PathComparer).OrderBy(key => key).ToList();
            int sessions = hashes.Keys.Count(name => Regex.IsMatch(name, @"^projects/[^/]+/[a-fA-F0-9-]{36}\.jsonl$"));
            Console.WriteLine("校验通过：Claude Code {0} 个，Codex {1} 个，共 {2} 个文件。", sessions, hashes.Keys.Count(Rollout.IsMatch), hashes.Count);
            if (browse != null) browse(zip, hashes.Keys.ToArray());
            if (restore) Restore(zip, hashes, projects, home, mapping, confirm, report ?? Console.WriteLine);
        }
    }

    internal static bool Under(string key, string prefix)
    {
        var comparison = Regex.IsMatch(prefix, @"^[a-zA-Z]-") ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return key.Equals(prefix, comparison) || key.StartsWith(prefix + "-", comparison);
    }

    internal static string PathKey(string path, bool source = false)
    {
        path = path.Trim().Trim('"');
        bool windows = Regex.IsMatch(path, @"^[a-zA-Z]:[\\/]");
        bool unix = path.StartsWith("/", StringComparison.Ordinal);
        if ((!windows && !unix) || (!source && windows != OperatingSystem.IsWindows()))
            throw new ArgumentException("请输入绝对路径，新路径应符合本机格式。");
        if (!source) path = Path.GetFullPath(path);
        var trimmed = path.TrimEnd('/', '\\');
        if (trimmed.Length == 0) throw new ArgumentException("请选择具体的项目或父目录。");
        return Key(trimmed);
    }

    static FileStream CreatePrivateFile(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(path, options);
    }

    static void Restore(ZipArchive zip, Dictionary<string, string> hashes, List<string> projects, string home,
        Func<List<string>, string, Dictionary<string, string>> mapping, Func<string, bool> confirm, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(confirm);
        var map = mapping(projects, home);
        if (map == null) { report("已取消，未写入。"); return; }
        if (map.Values.Distinct(PathComparer).Count() != projects.Count ||
            map.Any(pair => pair.Value.IndexOf('/') >= 0 || (pair.Key != pair.Value && pair.Value.Length > 200)))
            throw new IOException("项目映射重复或路径无效，请重新选择。");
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
        if (!confirm(preview))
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
                    using (var file = CreatePrivateFile(temp))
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
