using System.Diagnostics;

namespace ChatDesk;

internal sealed class SessionLauncher(bool isClaude, Guid id)
{
    readonly string command = isClaude ? "claude" : "codex";
    readonly string arguments = $"{(isClaude ? "--resume" : "resume")} {id:D}";

    internal string Command => $"{command} {arguments}";

    internal static bool IsLocalDirectory(string path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) &&
        path[1] == ':' && Directory.Exists(path);

    static string FindClient(string command)
    {
        var searchPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var entry in searchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var folder = entry.Trim('"');
            if (!Path.IsPathFullyQualified(folder) || folder.IndexOfAny(['"', '%', '\r', '\n']) >= 0) continue;
            foreach (var extension in new[] { ".exe", ".cmd", ".bat" })
            {
                var file = Path.Combine(folder, command + extension);
                if (File.Exists(file)) return file;
            }
        }
        throw new FileNotFoundException($"未找到 {command}。请安装对应客户端并将其加入 PATH，然后重启 ChatDesk。");
    }

    internal void Open(string project)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!IsLocalDirectory(project)) throw new IOException("请选择本机磁盘上可用的项目目录。");
        var client = FindClient(command);
        using var terminal = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = $"/d /v:off /s /k \"\"{client}\" {arguments}\"",
            WorkingDirectory = project,
            UseShellExecute = true
        }) ?? throw new InvalidOperationException("未能打开 CMD 窗口。");
    }
}
