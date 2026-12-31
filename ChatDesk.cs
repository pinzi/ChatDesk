using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardKey = System.Windows.Input.Key;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

public partial class ClaudeBackup
{
    public class Desktop
    {
        readonly Window view;
        readonly ListBox chats, messages;
        readonly TextBox search;
        readonly DispatcherTimer debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        List<Conversation> records = new List<Conversation>();
        List<Message> hits = new List<Message>();
        int position;
        string archive;
        bool busy;

        [STAThread]
        public static void Main()
        {
            var app = new Application();
            try
            {
                var desk = new Desktop();
                desk.view.Loaded += async delegate { await desk.Refresh(null); };
                app.Run(desk.view);
            }
            catch (Exception error) { MessageBox.Show(error.GetBaseException().Message, "ChatDesk"); }
        }

        T Find<T>(string name) where T : FrameworkElement { return (T)view.FindName(name); }
        Button ActionButton(string name) { return Find<Button>(name); }
        TextBlock Label(string name) { return Find<TextBlock>(name); }
        RadioButton Tab(string name) { return Find<RadioButton>(name); }

        public Desktop()
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("ChatDesk.xaml"))
                view = (Window)XamlReader.Load(resource);
            chats = Find<ListBox>("Chats");
            messages = Find<ListBox>("Messages");
            search = Find<TextBox>("Search");
            search.TextChanged += delegate {
                Label("Hint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
                debounce.Stop();
                debounce.Start();
            };
            debounce.Tick += delegate { debounce.Stop(); Filter(); };
            foreach (string key in new[] { "All", "Claude", "Codex" }) Tab(key).Checked += delegate { Filter(); };
            chats.SelectionChanged += delegate { Display(); };
            ActionButton("Clear").Click += delegate { search.Clear(); search.Focus(); };
            ActionButton("Local").Click += async delegate { await Refresh(null); };
            ActionButton("Open").Click += async delegate {
                var picker = new OpenFileDialog { Title = "打开本工具生成的备份", Filter = "对话备份 (*.zip)|*.zip" };
                if (Directory.Exists(Output)) picker.InitialDirectory = Output;
                if (picker.ShowDialog(view) == true) await Refresh(picker.FileName);
            };
            ActionButton("Backup").Click += async delegate { await CreateBackup(); };
            ActionButton("Restore").Click += async delegate { await Recover(); };
            ActionButton("Previous").Click += delegate { Jump(-1); };
            ActionButton("Next").Click += delegate { Jump(1); };
            ActionButton("End").Click += delegate {
                if (messages.Items.Count > 0) messages.ScrollIntoView(messages.Items[messages.Items.Count - 1]);
            };
            ActionButton("Copy").Click += delegate {
                var chat = chats.SelectedItem as Conversation;
                if (chat == null) return;
                try
                {
                    Clipboard.SetText(String.Join("\r\n\r\n", chat.Messages.Select(msg => msg.Author + "    " + msg.Time + "\r\n" + msg.Body)));
                    Label("Status").Text = "已复制当前对话的可读消息。";
                }
                catch (Exception error) { ShowError(error); }
            };
            view.PreviewKeyDown += async (sender, args) => {
                if (args.Key == KeyboardKey.F && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    args.Handled = true;
                    search.Focus(); search.SelectAll();
                }
                else if (args.Key == KeyboardKey.F5 && !busy) { args.Handled = true; await Refresh(archive); }
                else if (args.Key == KeyboardKey.F3 || (args.Key == KeyboardKey.Enter && search.IsKeyboardFocused))
                {
                    args.Handled = true;
                    if (debounce.IsEnabled) { debounce.Stop(); Filter(); }
                    else Jump(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1);
                }
            };
            view.Closing += (sender, args) => {
                if (busy) { args.Cancel = true; Label("Status").Text = "请等待当前操作完成后再关闭。"; }
            };
        }

        void ShowError(Exception error)
        {
            Label("Status").Text = "操作未完成，请检查提示后重试。";
            MessageBox.Show(view, error.GetBaseException().Message, "ChatDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        void Busy(bool value, string status = null)
        {
            busy = value;
            foreach (string key in new[] { "Local", "Open", "Backup" }) ActionButton(key).IsEnabled = !value;
            ActionButton("Restore").IsEnabled = archive != null && !value;
            var progress = Find<ProgressBar>("Progress");
            progress.IsIndeterminate = value;
            progress.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            if (status != null) Label("Status").Text = status;
        }

        async Task Refresh(string path)
        {
            Busy(true, path == null ? "正在读取本机对话…" : "正在校验并读取 ZIP，不会解压到本机记录目录…");
            try
            {
                var fresh = await Task.Run(() => Browse(path));
                bool changed = path != archive;
                archive = path;
                records = fresh;
                Label("Location").Text = path == null ? "本机记录  ·  仅在本地读取" : "备份预览  ·  " + Path.GetFileName(path);
                Label("Location").ToolTip = path ?? Codex + "\n" + Root;
                Tab("All").Content = "全部  " + records.Count;
                Tab("Codex").Content = "Codex  " + records.Count(chat => chat.Source == "Codex");
                Tab("Claude").Content = "Claude Code  " + records.Count(chat => chat.Source == "Claude Code");
                if (changed) { search.Clear(); Tab("All").IsChecked = true; }
                debounce.Stop();
                Busy(false);
                Filter();
            }
            catch (Exception error) { ShowError(error); }
            finally { Busy(false); }
        }

        void Filter()
        {
            string source = Tab("Codex").IsChecked == true ? "Codex" : Tab("Claude").IsChecked == true ? "Claude Code" : "";
            string word = search.Text.Trim();
            var previous = chats.SelectedItem as Conversation;
            var visible = records.Where(chat => (source == "" || chat.Source == source) && chat.Matches(word)).ToList();
            chats.ItemsSource = visible;
            chats.SelectedItem = visible.FirstOrDefault(chat => previous != null && chat.Id == previous.Id && chat.Source == previous.Source)
                ?? visible.FirstOrDefault();
            if (chats.SelectedItem == null) Display();
            else chats.ScrollIntoView(chats.SelectedItem);
            int skipped = records.Sum(chat => chat.Skipped);
            if (!busy) Label("Status").Text = String.Format("{0}  ·  显示 {1} / {2} 个会话", archive == null ? "本机" : "已校验 ZIP", visible.Count, records.Count)
                + (skipped > 0 ? "  ·  跳过 " + skipped + " 条无法解析的记录" : "");
        }

        void Display()
        {
            var chat = chats.SelectedItem as Conversation;
            string word = search.Text.Trim();
            Label("Heading").Text = chat == null ? (records.Count == 0 ? "暂无对话" : "未找到匹配的对话") : chat.Title;
            Label("Heading").ToolTip = chat == null ? null : chat.Title;
            Label("Details").Text = chat == null ? "可切换来源、清空搜索或打开备份。" : chat.Source + "   /   " + chat.Project;
            Label("Details").ToolTip = chat == null ? null : chat.Project + "\n" + chat.Id;
            messages.ItemsSource = chat == null ? null : chat.Messages;
            hits = chat == null || word == "" ? new List<Message>() : chat.Messages.Where(msg => Contains(msg.Body, word)).ToList();
            position = -1;
            ActionButton("Next").IsEnabled = ActionButton("Previous").IsEnabled = hits.Count > 0;
            ActionButton("End").IsEnabled = ActionButton("Copy").IsEnabled = messages.Items.Count > 0;
            Label("Count").Text = chat == null ? "" : messages.Items.Count == 0 ? "没有可读的文字消息" : messages.Items.Count + " 条消息";
            if (hits.Count > 0) Jump(1);
            else if (messages.Items.Count > 0) messages.ScrollIntoView(messages.Items[0]);
        }

        static TextBox MessageText(DependencyObject parent)
        {
            if (parent == null || parent is TextBox) return parent as TextBox;
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var found = MessageText(VisualTreeHelper.GetChild(parent, index));
                if (found != null) return found;
            }
            return null;
        }

        void Jump(int offset)
        {
            if (hits.Count == 0) return;
            position = (position + offset + hits.Count) % hits.Count;
            var match = hits[position];
            messages.SelectedItem = match;
            messages.ScrollIntoView(match);
            Label("Count").Text = String.Format("命中消息  {0} / {1}", position + 1, hits.Count);
            view.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate {
                if (messages.SelectedItem != match) return;
                var text = MessageText(messages.ItemContainerGenerator.ContainerFromItem(match));
                if (text == null) return;
                string word = search.Text.Trim();
                int start = text.Text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
                if (start < 0) return;
                text.IsInactiveSelectionHighlightEnabled = true;
                text.Select(start, word.Length);
                text.BringIntoView(text.GetRectFromCharacterIndex(start));
            }));
        }

        async Task CreateBackup()
        {
            var panel = new StackPanel { Margin = new Thickness(24) };
            var dialog = new Window {
                Owner = view, Title = "新建本机备份", Content = panel, Width = 460,
                SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = view.FontFamily, FontSize = 14, Foreground = view.Foreground, ResizeMode = ResizeMode.NoResize
            };
            panel.Children.Add(new TextBlock { Text = "选择备份范围", FontSize = 17, FontWeight = FontWeights.DemiBold });
            var both = new RadioButton { Content = "全部（Codex 和 Claude Code）", IsChecked = true };
            var codexOnly = new RadioButton { Content = "仅 Codex" };
            var claudeOnly = new RadioButton { Content = "仅 Claude Code" };
            foreach (var choice in new[] { both, codexOnly, claudeOnly })
            {
                choice.Margin = new Thickness(0, 14, 0, 0);
                choice.VerticalContentAlignment = VerticalAlignment.Center;
                panel.Children.Add(choice);
            }
            panel.Children.Add(new TextBlock {
                Text = "备份所选来源的全部本机记录，不受搜索、筛选或预览影响。\nZIP 未加密，建议先暂停对话。\n\n保存到：" + Output,
                TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 22, Foreground = Brushes.SlateGray,
                Margin = new Thickness(0, 18, 0, 20)
            });
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var style = (Style)view.FindResource(typeof(Button));
            actions.Children.Add(new Button { Content = "取消", Style = style, IsCancel = true });
            var start = new Button { Content = "开始备份", Style = style, IsDefault = true, Background = Brushes.Teal, Foreground = Brushes.White };
            start.Click += delegate { dialog.DialogResult = true; };
            actions.Children.Add(start);
            panel.Children.Add(actions);
            if (dialog.ShowDialog() != true) return;
            bool claude = both.IsChecked == true || claudeOnly.IsChecked == true;
            bool codex = both.IsChecked == true || codexOnly.IsChecked == true;
            Busy(true, "正在备份所选记录并逐文件校验…");
            try
            {
                string path = await Task.Run(() => Backup(claude, codex));
                Label("Status").Text = "已备份并通过 SHA-256 校验。";
                MessageBox.Show(view, "备份完成，已通过校验。\n\n" + path, "ChatDesk");
            }
            catch (Exception error) { ShowError(error); }
            finally { Busy(false); }
        }

        async Task Recover()
        {
            if (archive == null) return;
            Busy(true, "重新校验备份，检查本机同名文件…");
            try
            {
                string status = await Task.Run(() => RestoreArchive(archive,
                    (projects, home) => view.Dispatcher.Invoke(() => Map(projects, home)),
                    preview => view.Dispatcher.Invoke(() => MessageBox.Show(view, preview + "\n\n将恢复整个 ZIP，不受筛选影响。确认信任该备份并继续？",
                        "确认恢复", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)));
                Label("Status").Text = status;
                MessageBox.Show(view, status + "\n当前仍为 ZIP 预览，单击“本机记录”查看本机。", "ChatDesk");
            }
            catch (Exception error) { ShowError(error); }
            finally { Busy(false); }
        }

        Dictionary<string,string> Map(List<string> projects, string home)
        {
            var map = projects.ToDictionary(key => key, key => key, IgnoreCase);
            if (projects.Count == 0) return map;
            var panel = new StackPanel { Margin = new Thickness(22) };
            var dialog = new Window { Owner = view, Title = "Claude Code  ·  恢复位置", Content = panel,
                Width = 680, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = view.FontFamily, FontSize = 14, ResizeMode = ResizeMode.NoResize };
            panel.Children.Add(new TextBlock { Text = "路径不变可直接继续。选中一个项目后输入新路径，或按旧父目录批量调整。\n只改变 Claude 的存储目录；不改写消息、Codex 工作目录或项目源码。", LineHeight = 24 });
            var list = new ListBox { Height = 218, Margin = new Thickness(0,12,0,10) };
            panel.Children.Add(list);
            Action update = () => list.ItemsSource = projects.Select(key => key == map[key] ? key : key + "  →  " + map[key]).ToArray();
            update();
            var old = new TextBox { Padding = new Thickness(5), Margin = new Thickness(0,5,0,8) };
            var target = new TextBox { Padding = new Thickness(5), Margin = old.Margin };
            panel.Children.Add(new TextBlock { Text = @"旧父目录（如 D:\WorkSpace，单项迁移请留空）" });
            panel.Children.Add(old);
            panel.Children.Add(new TextBlock { Text = @"新项目路径或新父目录（如 E:\Code）" });
            panel.Children.Add(target);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            panel.Children.Add(actions);
            Func<string, Button> add = caption => {
                var button = new Button { Content = caption, Style = (Style)view.FindResource(typeof(Button)) };
                actions.Children.Add(button);
                return button;
            };
            if (home != Key(Home) && projects.Any(key => Under(key, home)))
                add("迁移用户目录").Click += delegate {
                    foreach (var key in projects.Where(key => Under(key, home))) map[key] = Key(Home) + key.Substring(home.Length);
                    update();
                };
            add("应用映射").Click += delegate {
                try
                {
                    string from = old.Text.Trim();
                    string prefix = from == "" ? "" : PathKey(from);
                    string dest = PathKey(target.Text.Trim());
                    var selected = projects.Where((key, index) => from == "" ? index == list.SelectedIndex : Under(key, prefix)).ToList();
                    if (selected.Count == 0) throw new ArgumentException("请选择项目或输入能匹配的旧父目录。");
                    foreach (string key in selected) map[key] = from == "" ? dest : dest + key.Substring(prefix.Length);
                    old.Clear(); target.Clear(); update();
                }
                catch (Exception error) { MessageBox.Show(dialog, error.Message); }
            };
            add("取消").IsCancel = true;
            var submit = add("继续检查");
            submit.Background = Brushes.Teal; submit.Foreground = Brushes.White;
            submit.Click += delegate {
                if (old.Text != "" || target.Text != "") { MessageBox.Show(dialog, "请先应用映射或清空输入框。"); return; }
                if (map.Values.Distinct(IgnoreCase).Count() != map.Count || map.Any(pair => pair.Key != pair.Value && pair.Value.Length > 200))
                { MessageBox.Show(dialog, "映射重复或过长，请重新调整。"); return; }
                dialog.DialogResult = true;
            };
            return dialog.ShowDialog() == true ? map : null;
        }
    }
}
