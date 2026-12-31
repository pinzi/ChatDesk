using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Conversation = ClaudeBackup.Conversation;
using Message = ClaudeBackup.Message;

namespace ChatDesk;

public partial class MainWindow : Window
{
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(180) };
    List<Conversation> records = [];
    List<Message> hits = [];
    SessionLauncher session;
    string archive;
    string source = "";
    string backupDirectory = ClaudeBackup.Output;
    int position;
    bool busy;

    public MainWindow()
    {
        InitializeComponent();
        ResumeButton.IsVisible = OperatingSystem.IsWindows();
        if (OperatingSystem.IsMacOS()) Shortcuts.Text = "⌘ + F  搜索       F3  下一条       F5  刷新";
        Opened += async delegate { await Refresh(null); };
        Closing += (_, args) => {
            if (busy) { args.Cancel = true; Status.Text = "操作进行中，请等待完成后再关闭。"; }
        };
        Search.TextChanged += delegate { debounce.Stop(); debounce.Start(); };
        debounce.Tick += delegate { Filter(); };
        Chats.SelectionChanged += delegate { Display(); };
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        Display();
    }

    async void OnShortcut(object sender, KeyEventArgs args)
    {
        var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (args.Key == Key.F && args.KeyModifiers == modifier)
        {
            args.Handled = true;
            Search.Focus();
            Search.SelectAll();
        }
        else if (args.Key == Key.F5 && !busy)
        {
            args.Handled = true;
            await Refresh(archive);
        }
        else if (args.Key == Key.F3 || (args.Key == Key.Enter && Search.IsKeyboardFocusWithin))
        {
            args.Handled = true;
            if (debounce.IsEnabled) Filter();
            else Jump(args.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
        }
    }

    void SetBusy(bool value, string text = null)
    {
        busy = value;
        Actions.IsEnabled = !busy;
        RestoreButton.IsEnabled = archive != null;
        UpdateResumeControls();
        Progress.IsVisible = Progress.IsIndeterminate = busy;
        if (text != null) Status.Text = text;
    }

    async Task ReportError(Exception error)
    {
        Status.Text = "操作未完成，请检查提示后重试。";
        await Notice("操作未完成", error.GetBaseException().Message);
    }

    async Task Refresh(string path)
    {
        SetBusy(true, path == null ? "正在读取本机对话…" : "正在校验并读取备份…");
        try
        {
            var fresh = await Task.Run(() => ClaudeBackup.Browse(path));
            if (archive != path)
            {
                Search.Clear();
                source = "";
            }
            archive = path;
            records = fresh;
            Location.Text = path == null ? "本机记录  ·  仅在本地读取" : "备份预览  ·  " + Path.GetFileName(path);
            ToolTip.SetTip(Location, path ?? ClaudeBackup.Codex + "\n" + ClaudeBackup.Root);
            AllTab.Content = "全部  " + records.Count;
            CodexTab.Content = "Codex  " + records.Count(chat => chat.Source == "Codex");
            ClaudeTab.Content = "Claude Code  " + records.Count(chat => chat.IsClaude);
            SetBusy(false);
            Filter();
        }
        catch (Exception error) { await ReportError(error); }
        finally { SetBusy(false); }
    }

    async void ShowLocal(object sender, RoutedEventArgs args) => await Refresh(null);

    async void OpenBackup(object sender, RoutedEventArgs args)
    {
        try
        {
            var folder = Directory.Exists(backupDirectory) ?
                await StorageProvider.TryGetFolderFromPathAsync(new Uri(backupDirectory)) : null;
            var result = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = "打开 ChatDesk 或 ClaudeBackup 备份",
                SuggestedStartLocation = folder,
                FileTypeFilter = [new FilePickerFileType("ZIP 备份") { Patterns = ["*.zip", "*.ZIP"] }]
            });
            if (result.Count == 0) return;
            string path = result[0].TryGetLocalPath() ?? throw new IOException("请先将 ZIP 保存到本机。");
            await Refresh(path);
        }
        catch (Exception error) { await ReportError(error); }
    }

    void ClearSearch(object sender, RoutedEventArgs args)
    {
        Search.Clear();
        Search.Focus();
    }

    void SelectSource(object sender, RoutedEventArgs args)
    {
        source = sender == CodexTab ? "Codex" : sender == ClaudeTab ? "Claude Code" : "";
        Filter();
    }

    string Query => Search.Text?.Trim() ?? "";

    void Filter()
    {
        debounce.Stop();
        AllTab.Classes.Set("active", source == "");
        CodexTab.Classes.Set("active", source == "Codex");
        ClaudeTab.Classes.Set("active", source == "Claude Code");
        var word = Query;
        var previous = Chats.SelectedItem as Conversation;
        var visible = records.Where(chat => (source == "" || chat.Source == source) && chat.Matches(word)).ToList();
        Chats.ItemsSource = visible;
        Chats.SelectedItem = visible.FirstOrDefault(chat => chat.Id == previous?.Id && chat.Source == previous.Source)
            ?? visible.FirstOrDefault();
        if (Chats.SelectedIndex >= 0) Chats.ScrollIntoView(Chats.SelectedIndex);
        Display();
        int skipped = records.Sum(chat => chat.Skipped);
        if (!busy) Status.Text = (archive == null ? "本机" : "已校验 ZIP") + $"  ·  显示 {visible.Count} / {records.Count} 个会话"
            + (skipped == 0 ? "" : $"  ·  跳过 {skipped} 条无法解析的记录");
    }

    void Display()
    {
        var chat = Chats.SelectedItem as Conversation;
        UpdateResumeControls();
        Heading.Text = chat?.Title ?? (records.Count == 0 ? "暂无对话" : "未找到匹配的对话");
        ToolTip.SetTip(Heading, chat?.Title);
        Details.Text = chat == null ? "可切换来源、清空搜索或打开备份。" : chat.Source + "   /   " + chat.Project;
        ToolTip.SetTip(Details, chat == null ? null : chat.Project + "\n" + chat.Id);
        Messages.ItemsSource = chat?.Messages;
        var word = Query;
        hits = chat == null || word == "" ? [] : chat.Messages.Where(msg => msg.Body.Contains(word, StringComparison.OrdinalIgnoreCase)).ToList();
        position = -1;
        Next.IsEnabled = Previous.IsEnabled = hits.Count > 0;
        Last.IsEnabled = Copy.IsEnabled = Messages.ItemCount > 0;
        Count.Text = chat == null ? "" : Messages.ItemCount == 0 ? "没有可读的文字消息" : Messages.ItemCount + " 条消息";
        if (hits.Count > 0) Jump(1);
        else if (Messages.ItemCount > 0) Messages.ScrollIntoView(0);
    }

    void PreviousHit(object sender, RoutedEventArgs args) => Jump(-1);
    void NextHit(object sender, RoutedEventArgs args) => Jump(1);
    void LastMessage(object sender, RoutedEventArgs args) => Messages.ScrollIntoView(Messages.ItemCount - 1);

    void Jump(int offset)
    {
        if (hits.Count == 0) return;
        position = (position + offset + hits.Count) % hits.Count;
        var match = hits[position];
        Messages.SelectedItem = match;
        Messages.ScrollIntoView(Messages.SelectedIndex);
        Count.Text = $"命中消息  {position + 1} / {hits.Count}";
        Dispatcher.UIThread.Post(() => {
            if (Messages.SelectedItem != match) return;
            var container = Messages.ContainerFromIndex(Messages.SelectedIndex);
            var text = container?.GetVisualDescendants().OfType<SelectableTextBlock>().FirstOrDefault();
            string word = Query;
            int start = text?.Text?.IndexOf(word, StringComparison.OrdinalIgnoreCase) ?? -1;
            if (start < 0) return;
            text.SelectionStart = start;
            text.SelectionEnd = start + word.Length;
        }, DispatcherPriority.Loaded);
    }

    void UpdateResumeControls()
    {
        var chat = Chats.SelectedItem as Conversation;
        session = chat != null && Guid.TryParseExact(chat.Id, "D", out var id)
            ? new SessionLauncher(chat.IsClaude, id) : null;
        CommandBar.IsVisible = session != null;
        ResumeCommand.Text = session?.Command;
        CopyCommandButton.IsEnabled = !busy && session != null;
        string reason = archive != null ? "备份仅供预览。请先恢复，再从本机记录进入对话。"
            : chat == null ? "请先选择一条本机对话。"
            : session == null ? "无法识别此对话的会话 ID。"
            : null;
        ResumeButton.IsEnabled = !busy && reason == null;
        ToolTip.SetTip(ResumeButton, reason ?? $"在新的 CMD 窗口中使用 {chat.Source} 继续此对话");
    }

    async void CopyResumeCommand(object sender, RoutedEventArgs args)
    {
        if (busy || session == null || Clipboard == null) return;
        try
        {
            await Clipboard.SetTextAsync(session.Command);
            Status.Text = archive == null ? "已复制恢复命令，请在对应的项目目录中运行。"
                : "已复制恢复命令。请先恢复备份，再在对应的项目目录中运行。";
        }
        catch (Exception error) { await ReportError(error); }
    }

    async void ResumeConversation(object sender, RoutedEventArgs args)
    {
        if (!OperatingSystem.IsWindows() || busy || archive != null ||
            Chats.SelectedItem is not Conversation chat || session is not { } selectedSession) return;
        try
        {
            var project = chat.Project;
            if (!SessionLauncher.IsLocalDirectory(project))
            {
                var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = "原项目目录不可用，请选择此对话对应的本机项目目录"
                });
                if (folders.Count == 0) return;
                project = folders[0].TryGetLocalPath();
            }
            selectedSession.Open(project);
            Status.Text = $"已打开新的 CMD 窗口，请在 {chat.Source} 中继续对话。";
        }
        catch (Exception error) { await ReportError(error); }
    }

    async void CopyConversation(object sender, RoutedEventArgs args)
    {
        if (Chats.SelectedItem is not Conversation chat || Clipboard == null) return;
        try
        {
            var lines = chat.Messages.Select(msg => msg.Author + "    " + msg.Time + Environment.NewLine + msg.Body);
            await Clipboard.SetTextAsync(string.Join(Environment.NewLine + Environment.NewLine, lines));
            Status.Text = "已复制当前对话的可读消息。";
        }
        catch (Exception error) { await ReportError(error); }
    }
}
