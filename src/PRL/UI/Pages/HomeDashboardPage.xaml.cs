using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PRL.Accounts;
using PRL.Core;
using PRL.Game;

namespace PRL.UI.Pages
{
    public partial class HomeDashboardPage : UserControl, IPage
    {
        bool _editing;
        List<HomeWidgetConfig> _widgets;

        public HomeDashboardPage()
        {
            InitializeComponent();
        }

        public void OnShown() => Rebuild();

        static Style S(string key) => (Style)Application.Current.FindResource(key);

        void Rebuild()
        {
            _widgets = HomeWidgets.LoadConfig();
            WidgetPanel.Children.Clear();
            EmptyBox.Visibility = _widgets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Subtitle.Text = _editing ? "编辑模式：可以上下移动或删除组件" : "可编排的小组件主页";
            EditButton.Content = _editing ? "完成编辑" : "编辑组件";
            foreach (var cfg in _widgets.ToList()) WidgetPanel.Children.Add(BuildCard(cfg));
        }

        FrameworkElement BuildCard(HomeWidgetConfig cfg)
        {
            var def = HomeWidgets.All.FirstOrDefault(x => string.Equals(x.Type, cfg.Type, StringComparison.OrdinalIgnoreCase));
            var title = string.IsNullOrWhiteSpace(cfg.Title) ? (def?.Name ?? FriendlyName(cfg.Type)) : cfg.Title;
            var card = new Border
            {
                Style = S("CardBox"),
                Width = 330,
                Margin = new Thickness(0, 0, 14, 14),
                Padding = new Thickness(16, 13, 16, 14),
            };
            var root = new StackPanel();
            card.Child = root;

            var head = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            head.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (_editing)
            {
                var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                var up = SmallButton("↑"); up.Click += (s, e) => Move(cfg, -1); tools.Children.Add(up);
                var down = SmallButton("↓"); down.Click += (s, e) => Move(cfg, 1); tools.Children.Add(down);
                var del = SmallButton("×"); del.Foreground = (Brush)Application.Current.FindResource("Danger"); del.Click += (s, e) => Remove(cfg); tools.Children.Add(del);
                head.Children.Add(tools);
            }
            root.Children.Add(head);
            root.Children.Add(BuildBody(cfg));
            return card;
        }

        Button SmallButton(string text)
        {
            var b = new Button { Content = text, Style = S("Ghost"), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(3, 0, 0, 0), MinWidth = 0 };
            return b;
        }

        FrameworkElement BuildBody(HomeWidgetConfig cfg)
        {
            switch ((cfg.Type ?? "").ToLowerInvariant())
            {
                case "account": return AccountBody();
                case "launch": return LaunchBody();
                case "versions": return VersionsBody();
                case "stats": return StatsBody();
                case "links": return LinksBody();
                case "music": return MusicBody();
                default: return CustomLinkBody(cfg);
            }
        }

        FrameworkElement AccountBody()
        {
            var p = new StackPanel();
            var acc = AccountStore.Selected;
            p.Children.Add(new TextBlock { Text = acc?.Name ?? "未登录", FontSize = 22, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(new TextBlock { Text = acc == null ? "添加账号后可以启动正版 / 外置登录" : acc.TypeText + " 账号", Style = S("Sub"), Margin = new Thickness(0, 3, 0, 10) });
            var b = new Button { Content = "切换 / 管理账号", Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += async (s, e) => await AccountDialogs.ManageAsync();
            p.Children.Add(b);
            return p;
        }

        FrameworkElement LaunchBody()
        {
            var p = new StackPanel();
            var inst = LaunchPage.SelectedInstance();
            p.Children.Add(new TextBlock { Text = inst?.Id ?? "未选择版本", FontSize = 18, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(new TextBlock { Text = inst?.Description ?? "去“版本选择”里挑一个版本", Style = S("Sub"), Margin = new Thickness(0, 3, 0, 11) });
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var launch = new Button { Content = "启动游戏", Style = S("Primary"), Padding = new Thickness(20, 7, 20, 7) };
            launch.Click += async (s, e) => await MainWindow.Current.LaunchPage.LaunchAsync(inst);
            row.Children.Add(launch);
            var pick = new Button { Content = "版本选择", Style = S("Ghost"), Margin = new Thickness(7, 0, 0, 0) };
            pick.Click += (s, e) => MainWindow.Current.Push(new VersionsPage());
            row.Children.Add(pick);
            p.Children.Add(row);
            return p;
        }

        FrameworkElement VersionsBody()
        {
            var p = new StackPanel();
            var list = new List<Instance>();
            try { list = GameRepo.Current.ListInstances().Where(i => i.IsValid).Take(4).ToList(); } catch { }
            if (list.Count == 0) p.Children.Add(new TextBlock { Text = "还没有安装版本", Style = S("Sub") });
            foreach (var inst in list)
            {
                var b = new Button { Style = S("Ghost"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 4, 0, 4) };
                var g = new Grid();
                g.Children.Add(new TextBlock { Text = inst.Id, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 36, 0) });
                g.Children.Add(new TextBlock { Text = "启动", Style = S("Sub"), HorizontalAlignment = HorizontalAlignment.Right });
                b.Content = g;
                b.Click += async (s, e) => await MainWindow.Current.LaunchPage.LaunchAsync(inst);
                p.Children.Add(b);
            }
            var all = new Button { Content = "浏览全部版本", Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) };
            all.Click += (s, e) => MainWindow.Current.Push(new VersionsPage());
            p.Children.Add(all);
            return p;
        }

        FrameworkElement StatsBody()
        {
            var p = new StackPanel();
            int count = 0;
            try { count = GameRepo.Current.ListInstances().Count(i => i.IsValid); } catch { }
            var (_, avail) = Util.Memory();
            var line = new TextBlock { Style = S("Sub"), TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
            line.Inlines.Add(new System.Windows.Documents.Run($"已安装版本：{count}") { FontWeight = FontWeights.SemiBold });
            line.Inlines.Add(new System.Windows.Documents.LineBreak());
            line.Inlines.Add(new System.Windows.Documents.Run($"空闲内存：{avail / 1024.0:0.#} GB"));
            line.Inlines.Add(new System.Windows.Documents.LineBreak());
            line.Inlines.Add(new System.Windows.Documents.Run(Settings.JavaPath == "" ? "Java：自动选择" : "Java：已指定"));
            p.Children.Add(line);
            return p;
        }

        FrameworkElement LinksBody()
        {
            var p = new StackPanel();
            var row = new WrapPanel();
            void Add(string text, Action act)
            {
                var b = new Button { Content = text, Style = S("Ghost"), Margin = new Thickness(0, 0, 5, 0) };
                b.Click += (s, e) => act();
                row.Children.Add(b);
            }
            Add("下载", () => MainWindow.Current.GoTab("download"));
            Add("联机", () => MainWindow.Current.GoTab("link"));
            Add("百宝箱", () => MainWindow.Current.Push(new ToolboxPage()));
            p.Children.Add(row);
            return p;
        }

        FrameworkElement MusicBody()
        {
            var p = new StackPanel();
            p.Children.Add(new TextBlock { Text = MusicPlayer.HasTracks ? MusicPlayer.CurrentName : "没有找到音乐", Style = S("Body"), TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(new TextBlock { Text = MusicPlayer.HasTracks ? (MusicPlayer.IsPlaying ? "正在播放" : "已暂停") : "把 mp3 放进 PRL\\Musics", Style = S("Sub"), Margin = new Thickness(0, 3, 0, 8) });
            var b = new Button { Content = MusicPlayer.HasTracks ? (MusicPlayer.IsPlaying ? "暂停" : "播放") : "打开音乐目录", Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (s, e) =>
            {
                if (!MusicPlayer.HasTracks) { MusicPlayer.OpenFolder(); return; }
                MusicPlayer.Toggle();
                Rebuild();
            };
            p.Children.Add(b);
            return p;
        }

        FrameworkElement CustomLinkBody(HomeWidgetConfig cfg)
        {
            var p = new StackPanel();
            p.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(cfg.Url) ? "这个组件没有配置链接" : cfg.Url, Style = S("Sub"), TextWrapping = TextWrapping.Wrap, MaxHeight = 56 });
            if (!string.IsNullOrWhiteSpace(cfg.Url))
            {
                var b = new Button { Content = "打开", Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
                b.Click += (s, e) => Util.OpenUrl(cfg.Url);
                p.Children.Add(b);
            }
            return p;
        }

        async void Add_Click(object sender, RoutedEventArgs e)
        {
            var configs = HomeWidgets.LoadConfig();
            var panel = new StackPanel();
            var boxes = new List<(HomeWidgetDef def, CheckBox box)>();
            foreach (var def in HomeWidgets.All)
            {
                var cb = new CheckBox { Content = def.Name + "  —  " + def.Desc, IsChecked = configs.Any(c => c.Type == def.Type), Margin = new Thickness(0, 6, 0, 0) };
                boxes.Add((def, cb));
                panel.Children.Add(cb);
            }
            var hint = new TextBlock { Text = "勾选要显示的组件；保存后可在“编辑组件”里排序或删除。", Style = S("Sub"), Margin = new Thickness(0, 10, 0, 0) };
            panel.Children.Add(hint);
            var r = await Dialogs.ShowAsync("添加主页组件", panel, new[] { "取消", "保存" }, primary: 1, width: 460);
            if (r != 1) return;

            var next = new List<HomeWidgetConfig>();
            foreach (var (def, box) in boxes)
            {
                if (box.IsChecked == true)
                {
                    var old = configs.FirstOrDefault(c => c.Type == def.Type);
                    next.Add(old ?? new HomeWidgetConfig { Type = def.Type });
                }
            }
            // 保留已有的自定义链接组件
            next.AddRange(configs.Where(c => HomeWidgets.All.All(d => d.Type != c.Type)));
            HomeWidgets.SaveConfig(next);
            Rebuild();
        }

        async void Link_Click(object sender, RoutedEventArgs e)
        {
            var panel = new StackPanel();
            var name = new TextBox { Margin = new Thickness(0, 4, 0, 8), Tag = "组件标题" };
            var url = new TextBox { Margin = new Thickness(0, 4, 0, 0), Tag = "https://..." };
            panel.Children.Add(new TextBlock { Text = "标题", Style = S("Sub") });
            panel.Children.Add(name);
            panel.Children.Add(new TextBlock { Text = "链接", Style = S("Sub") });
            panel.Children.Add(url);
            if (await Dialogs.ShowAsync("自定义链接组件", panel, new[] { "取消", "添加" }, primary: 1, width: 460) != 1) return;
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(url.Text)) { Dialogs.Toast("标题和链接都要填", MainWindow.ToastKind.Error); return; }
            var list = HomeWidgets.LoadConfig();
            list.Add(new HomeWidgetConfig { Type = "link", Title = name.Text.Trim(), Url = url.Text.Trim() });
            HomeWidgets.SaveConfig(list);
            Rebuild();
        }

        void Edit_Click(object sender, RoutedEventArgs e) { _editing = !_editing; Rebuild(); }

        void Move(HomeWidgetConfig cfg, int delta)
        {
            var i = _widgets.IndexOf(cfg);
            var j = i + delta;
            if (i < 0 || j < 0 || j >= _widgets.Count) return;
            (_widgets[i], _widgets[j]) = (_widgets[j], _widgets[i]);
            HomeWidgets.SaveConfig(_widgets);
            Rebuild();
        }

        void Remove(HomeWidgetConfig cfg)
        {
            _widgets.Remove(cfg);
            HomeWidgets.SaveConfig(_widgets);
            Rebuild();
        }

        static string FriendlyName(string type) => type switch
        {
            "account" => "账号",
            "launch" => "启动",
            "versions" => "最近版本",
            "stats" => "状态",
            "links" => "快捷入口",
            "music" => "音乐",
            _ => "自定义组件"
        };
    }
}
