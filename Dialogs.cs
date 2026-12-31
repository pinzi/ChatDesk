using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace ChatDesk;

public partial class MainWindow
{
    static TextBlock Note(string text) => new() {
        Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 22, Foreground = Brush.Parse("#465F6D")
    };

    static Button Command(string caption) => new() {
        Content = caption, Padding = new Thickness(14, 8), CornerRadius = new CornerRadius(7)
    };

    Task<bool> Prompt(string title, StackPanel content, string submit, Func<bool> validate = null, bool cancel = true)
    {
        var window = new Window {
            Title = title, Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Background = Brushes.White
        };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        if (cancel)
        {
            var dismiss = Command("取消");
            dismiss.IsCancel = true;
            dismiss.Click += delegate { window.Close(false); };
            actions.Children.Add(dismiss);
        }
        var accept = Command(submit);
        accept.Background = Brush.Parse("#007D71");
        accept.Foreground = Brushes.White;
        accept.Click += delegate { if (validate == null || validate()) window.Close(true); };
        actions.Children.Add(accept);
        content.Children.Insert(0, new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Spacing = 12;
        content.Margin = new Thickness(24);
        content.Children.Add(actions);
        window.Content = new ScrollViewer { Content = content, MaxHeight = 700 };
        return window.ShowDialog<bool>(this);
    }

    Task<bool> Notice(string title, string text) =>
        Prompt(title, new StackPanel { Children = { new SelectableTextBlock {
            Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 23
        } } }, "知道了", cancel: false);

    async void CreateBackup(object sender, RoutedEventArgs args)
    {
        try
        {
            var all = new RadioButton { Content = "全部（Codex 和 Claude Code）", IsChecked = true };
            var codex = new RadioButton { Content = "仅 Codex" };
            var claude = new RadioButton { Content = "仅 Claude Code" };
            var path = new TextBox { Text = backupDirectory, IsReadOnly = true };
            var select = Command("选择目录");
            DockPanel.SetDock(select, Dock.Right);
            select.Margin = new Thickness(8, 0, 0, 0);
            var warning = Note("");
            select.Click += async delegate {
                try
                {
                    var owner = TopLevel.GetTopLevel(select);
                    var result = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择备份保存目录" });
                    if (result.Count > 0)
                    {
                        path.Text = result[0].TryGetLocalPath() ?? throw new IOException("请选择本机目录。");
                        warning.Text = "";
                    }
                }
                catch (Exception error) { warning.Text = error.Message; }
            };
            var content = new StackPanel { Children = {
                all, codex, claude, Note("保存位置"), new DockPanel { Children = { select, path } },
                Note("备份所选来源的全部本机记录，不受搜索或当前预览影响。\nZIP 未加密，请妥善保管。建议先暂停对话。"), warning
            } };
            if (!await Prompt("新建本机备份", content, "开始备份")) return;
            bool includeClaude = all.IsChecked == true || claude.IsChecked == true;
            bool includeCodex = all.IsChecked == true || codex.IsChecked == true;
            string directory = path.Text;
            SetBusy(true, "正在备份所选记录并逐文件校验…");
            string saved = await Task.Run(() => ClaudeBackup.Backup(includeClaude, includeCodex, directory));
            backupDirectory = directory;
            Status.Text = "已备份并通过 SHA-256 校验。";
            await Notice("备份完成", "已通过 SHA-256 校验。\n\n" + saved);
        }
        catch (Exception error) { await ReportError(error); }
        finally { SetBusy(false); }
    }

    async void Recover(object sender, RoutedEventArgs args)
    {
        if (archive == null) return;
        SetBusy(true, "重新校验备份并检查本机同名文件…");
        try
        {
            string result = await Task.Run(() => ClaudeBackup.RestoreArchive(archive,
                (projects, home) => Dispatcher.UIThread.Invoke(() => MapProjects(projects, home)).GetAwaiter().GetResult(),
                preview => Dispatcher.UIThread.Invoke(() => Prompt("确认恢复", new StackPanel { Children = {
                    Note(preview), Note("将恢复整个 ZIP，不受筛选影响。请仅恢复来源可信的备份。")
                } }, "确认恢复")).GetAwaiter().GetResult()));
            Status.Text = result;
            await Notice("恢复结果", result + "\n当前仍为 ZIP 预览，点击「本机记录」查看本机。");
        }
        catch (Exception error) { await ReportError(error); }
        finally { SetBusy(false); }
    }

    async Task<Dictionary<string, string>> MapProjects(List<string> projects, string home)
    {
        var map = projects.ToDictionary(key => key, key => key, ClaudeBackup.PathComparer);
        if (projects.Count == 0) return map;
        var list = new ListBox { Height = 176 };
        var old = new TextBox { Watermark = "原父目录（单个项目留空）" };
        var target = new TextBox { Watermark = "本机项目或父目录的绝对路径" };
        var error = Note("");
        error.Foreground = Brushes.Firebrick;
        var apply = Command("应用映射");
        var reset = Command("重置");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { apply, reset } };
        void Update()
        {
            list.ItemsSource = projects.Select(key => key == map[key] ? key : key + "  →  " + map[key]).ToArray();
            old.Clear();
            target.Clear();
            error.Text = "";
        }
        Update();
        reset.Click += delegate {
            foreach (string key in projects) map[key] = key;
            Update();
        };
        string userKey = ClaudeBackup.Key(ClaudeBackup.Home);
        if (home != userKey && projects.Any(key => ClaudeBackup.Under(key, home)))
        {
            var migrate = Command("迁移用户目录");
            migrate.Click += delegate {
                foreach (var key in projects.Where(key => ClaudeBackup.Under(key, home)))
                    map[key] = userKey + key[home.Length..];
                Update();
            };
            actions.Children.Add(migrate);
        }
        apply.Click += delegate {
            try
            {
                string prefix = string.IsNullOrWhiteSpace(old.Text) ? "" : ClaudeBackup.PathKey(old.Text, source: true);
                string dest = ClaudeBackup.PathKey(target.Text ?? "");
                var selected = projects.Where((key, index) => prefix == "" ? index == list.SelectedIndex : ClaudeBackup.Under(key, prefix)).ToList();
                if (selected.Count == 0) throw new ArgumentException("请选择一个项目，或输入匹配的原父目录。");
                foreach (var key in selected) map[key] = prefix == "" ? dest : dest + key[prefix.Length..];
                Update();
            }
            catch (Exception problem) { error.Text = problem.Message; }
        };
        bool Validate()
        {
            if (!string.IsNullOrEmpty(old.Text) || !string.IsNullOrEmpty(target.Text)) error.Text = "请先应用映射或清空输入框。";
            else if (map.Values.Distinct(ClaudeBackup.PathComparer).Count() != map.Count) error.Text = "有多个项目指向同一目录，请调整映射。";
            else if (map.Any(pair => pair.Key != pair.Value && pair.Value.Length > 200)) error.Text = "新路径过长，请选择更短的路径。";
            else return true;
            return false;
        }
        var panel = new StackPanel { Children = {
            Note("路径不变可直接继续。选中项目并填写新路径，或输入新旧父目录批量映射。只调整 Claude Code 存储位置，不移动源码。"),
            list, old, target, actions, error
        } };
        return await Prompt("Claude Code · 恢复位置", panel, "继续检查", Validate) ? map : null;
    }
}
