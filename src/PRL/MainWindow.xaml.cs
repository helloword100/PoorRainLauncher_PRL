using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PRL.Core;
using PRL.UI;
using PRL.UI.Pages;
using PRL.Update;

namespace PRL
{
    public partial class MainWindow : Window
    {
        public static MainWindow Current { get; private set; }

        readonly Dictionary<RadioButton, Stack<FrameworkElement>> _stacks = new Dictionary<RadioButton, Stack<FrameworkElement>>();
        RadioButton _tab;
        DispatcherTimer _toastTimer;

        public LaunchPage LaunchPage { get; private set; }
        public HomeDashboardPage DashboardPage { get; private set; }
        public DownloadPage DownloadPage { get; private set; }
        public LinkPage LinkPage { get; private set; }
        public SettingsPage SettingsPage { get; private set; }
        public MorePage MorePage { get; private set; }

        public MainWindow()
        {
            Current = this;
            InitializeComponent();
            PreviewKeyDown += MainWindow_PreviewKeyDown;
            VersionTag.Text = "v" + AppInfo.VersionString;
            MusicPlayer.Refresh();
            MusicPlayer.Changed += () => Dispatcher.BeginInvoke((Action)UpdateMusicButton);
            UpdateMusicButton();
            // WindowChrome 会在布局阶段改窗口区域，等真正显示后再裁一次圆角。
            Loaded += (s, e) =>
            {
                ApplyRoundedRegion();
                Dispatcher.BeginInvoke((Action)ApplyRoundedRegion, DispatcherPriority.ApplicationIdle);
            };
            ContentRendered += (s, e) => ApplyRoundedRegion();
            Closed += (s, e) => { MusicPlayer.Stop(); EasyTierManager.Stop(); };
            TaskList.ItemsSource = TaskManager.Tasks;
            TaskManager.Tasks.CollectionChanged += (s, e) => UpdateTaskBadge();
            TaskManager.Added += t => { t.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(LauncherTask.State)) Dispatcher.BeginInvoke((Action)UpdateTaskBadge); }; UpdateTaskBadge(); };
            TaskManager.Finished += OnTaskFinished;

            LaunchPage = new LaunchPage();
            DashboardPage = new HomeDashboardPage();
            DownloadPage = new DownloadPage();
            LinkPage = new LinkPage();
            SettingsPage = new SettingsPage();
            MorePage = new MorePage();
            _stacks[NavLaunch] = new Stack<FrameworkElement>(new FrameworkElement[] { LaunchPage });
            _stacks[NavDownload] = new Stack<FrameworkElement>(new FrameworkElement[] { DownloadPage });
            _stacks[NavLink] = new Stack<FrameworkElement>(new FrameworkElement[] { LinkPage });
            _stacks[NavSettings] = new Stack<FrameworkElement>(new FrameworkElement[] { SettingsPage });
            _stacks[NavMore] = new Stack<FrameworkElement>(new FrameworkElement[] { MorePage });

            ApplyBackground();
            NavLaunch.IsChecked = true;
            ApplyUiMode();
            OpenStartupPage();

            // 便捷命令行：--import-pcl "D:\PCL" 直接迁移 PCL 目录
            var argv = Environment.GetCommandLineArgs();
            int importIndex = Array.IndexOf(argv, "--import-pcl");
            if (importIndex >= 0 && importIndex + 1 < argv.Length)
            {
                var pclPath = argv[importIndex + 1];
                Dispatcher.BeginInvoke(new Action(async () => await LaunchPage.ImportPclPathAsync(pclPath, false)));
            }

            // PCL 那种“窗口从下方轻轻浮起”的启动感（Window 本身不能设 RenderTransform，动内容根节点）
            Root.Opacity = 0;
            var intro = new TranslateTransform(0, 12);
            Root.RenderTransform = intro;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            intro.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
#if DEBUG
            if (DemoCapture.Active)
            {
                ShowActivated = false;
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = -6000; Top = 100;
                Loaded += async (s, e) => await DemoCapture.RunAsync();
                return;
            }
#endif
            Loaded += async (s, e) => await StartupChecksAsync();
        }

        // ---------- 导航 ----------
        bool _syncingLayout;

        void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            string tab = e.Key switch
            {
                Key.D1 => "launch",
                Key.D2 => "download",
                Key.D3 => "link",
                Key.D4 => "settings",
                Key.D5 => "more",
                _ => null
            };
            if (tab == null) return;
            GoTab(tab);
            e.Handled = true;
        }

        void Nav_Checked(object sender, RoutedEventArgs e)
        {
            _tab = (RadioButton)sender;
            Show(_stacks[_tab].Peek());
            if (!_syncingLayout)
            {
                _syncingLayout = true;
                try
                {
                    var rail = RailFor(TabName(_tab));
                    if (rail != null) rail.IsChecked = true;
                }
                finally { _syncingLayout = false; }
            }
        }

        void Rail_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingLayout || !(sender is RadioButton rb)) return;
            _syncingLayout = true;
            try { GoTab((string)rb.Tag); }
            finally { _syncingLayout = false; }
        }

        static string TabName(RadioButton rb)
        {
            if (rb == null) return "launch";
            if (rb.Name == "NavDownload") return "download";
            if (rb.Name == "NavLink") return "link";
            if (rb.Name == "NavSettings") return "settings";
            if (rb.Name == "NavMore") return "more";
            return "launch";
        }

        RadioButton RailFor(string name) => name switch
        {
            "download" => RailDownload,
            "link" => RailLink,
            "settings" => RailSettings,
            "more" => RailMore,
            _ => RailLaunch
        };

        public void ApplyUiMode()
        {
            bool open = string.Equals(Settings.UiMode, "open", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Settings.UiMode, "classic", StringComparison.OrdinalIgnoreCase);
            TopNav.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            NavRail.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (ModeTag != null) ModeTag.Text = open ? "OpenLauncher" : "PCL";
            if (open)
            {
                _syncingLayout = true;
                try { var rail = RailFor(TabName(_tab)); if (rail != null) rail.IsChecked = true; }
                finally { _syncingLayout = false; }
            }
            ApplyHomeMode(open);
        }

        public void ApplyHomeMode() => ApplyHomeMode(string.Equals(Settings.UiMode, "open", StringComparison.OrdinalIgnoreCase) ||
                                                     string.Equals(Settings.UiMode, "classic", StringComparison.OrdinalIgnoreCase));

        void ApplyHomeMode(bool open)
        {
            bool dashboard = open || string.Equals(Settings.HomeMode, "dashboard", StringComparison.OrdinalIgnoreCase);
            var root = dashboard ? (FrameworkElement)DashboardPage : LaunchPage;
            _stacks[NavLaunch] = new Stack<FrameworkElement>(new FrameworkElement[] { root });
            if (_tab == NavLaunch) Show(root);
            if (dashboard) DashboardPage.OnShown();
        }

        void Show(FrameworkElement page)
        {
            PageHost.Content = page;
            page.Opacity = 0;
            var tt = new TranslateTransform(0, 10);
            page.RenderTransform = tt;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            (page as IPage)?.OnShown();
        }

        /// <summary>在当前标签页里打开子页面（有返回）</summary>
        public void Push(FrameworkElement page)
        {
            _stacks[_tab].Push(page);
            Show(page);
        }

        public void Back()
        {
            var st = _stacks[_tab];
            if (st.Count > 1) st.Pop();
            Show(st.Peek());
        }

        public void GoTab(string name, FrameworkElement sub = null)
        {
            var rb = name switch { "download" => NavDownload, "link" => NavLink, "settings" => NavSettings, "more" => NavMore, _ => NavLaunch };
            var st = _stacks[rb];
            while (st.Count > 1) st.Pop();
            if (rb.IsChecked == true) Show(st.Peek()); else rb.IsChecked = true;
            if (sub != null) Push(sub);
        }

        /// <summary>命令行 --page download|settings|more|versions|mods|modsearch 直接打开某页（快捷方式 / 测试用）</summary>
        void OpenStartupPage()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--page");
            if (i < 0 || i + 1 >= args.Length) return;
            switch (args[i + 1])
            {
                case "download": GoTab("download"); break;
                case "settings": GoTab("settings"); break;
                case "more": GoTab("more"); break;
                case "link": GoTab("link"); break;
                case "toolbox": Push(new ToolboxPage()); break;
                case "versions": Push(new VersionsPage()); break;
                case "instance":
                    var inst = LaunchPage.SelectedInstance();
                    if (inst != null) Push(new InstancePage(inst, i + 2 < args.Length ? args[i + 2] : null));
                    break;
                case "modsearch":
                    GoTab("download");
                    DownloadPage.OpenContent(global::PRL.Content.ContentType.Mod, LaunchPage.SelectedInstance());
                    break;
            }
        }

        // ---------- 标题栏 ----------
        void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        void Max_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        void Close_Click(object sender, RoutedEventArgs e) => Close();

        // 自定义无边框窗口在最大化时会溢出工作区，这里把最大化尺寸压回任务栏上方。
        const int WM_GETMINMAXINFO = 0x0024, MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct MINMAXINFO
        {
            public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor, rcWork;
            public uint dwFlags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var handle = new WindowInteropHelper(this).Handle;
            var source = HwndSource.FromHwnd(handle);
            source?.AddHook(WndProc);
            TryRoundCorners(handle);
            Dispatcher.BeginInvoke((Action)ApplyRoundedRegion, DispatcherPriority.Loaded);
            SizeChanged += (s, a) => Dispatcher.BeginInvoke((Action)ApplyRoundedRegion, DispatcherPriority.Background);
        }

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr hObject);

        /// <summary>无边框窗口没有系统圆角，用窗口区域裁出四角；最大化时恢复矩形。</summary>
        void ApplyRoundedRegion()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                if (WindowState == WindowState.Maximized)
                {
                    SetWindowRgn(hwnd, IntPtr.Zero, true);
                    return;
                }
                var dpi = VisualTreeHelper.GetDpi(this);
                int w = (int)Math.Round(ActualWidth * dpi.DpiScaleX);
                int h = (int)Math.Round(ActualHeight * dpi.DpiScaleY);
                if (w <= 0 || h <= 0) return;
                int radius = (int)Math.Round(24 * dpi.DpiScaleX);
                var rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, radius, radius);
                if (rgn == IntPtr.Zero) return;
                if (SetWindowRgn(hwnd, rgn, true) == 0) DeleteObject(rgn);
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Windows 11 的原生圆角；Windows 10 会安全地忽略。</summary>
        static void TryRoundCorners(IntPtr hwnd)
        {
            try
            {
                const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
                const int DWMWCP_ROUND = 2;
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                var info = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
                var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref mi))
                {
                    info.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
                    info.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
                    info.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
                    info.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
                    info.ptMaxTrackSize.X = info.ptMaxSize.X;
                    info.ptMaxTrackSize.Y = info.ptMaxSize.Y;
                    Marshal.StructureToPtr(info, lParam, true);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        void Window_StateChanged(object sender, EventArgs e)
        {
            // 给 WindowChrome 的隐形边框留一点内边距，避免内容被切掉
            Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            MaxButton.Content = WindowState == WindowState.Maximized ? "" : "";
            Dispatcher.BeginInvoke((Action)ApplyRoundedRegion, DispatcherPriority.Background);
        }

        // ---------- 背景音乐 ----------
        void UpdateMusicButton()
        {
            if (MusicButton == null) return;
            MusicButton.Visibility = MusicPlayer.HasTracks ? Visibility.Visible : Visibility.Collapsed;
            MusicGlyph.Text = MusicPlayer.IsPlaying ? "" : "";
            MusicButton.ToolTip = MusicPlayer.HasTracks
                ? (MusicPlayer.IsPlaying ? "正在播放：" : "背景音乐：") + MusicPlayer.CurrentName
                : "背景音乐（把 mp3 / wav 放进 PRL\\Musics）";
            if (MusicPlayItem != null) MusicPlayItem.Header = MusicPlayer.IsPlaying ? "暂停" : "播放";
        }

        void Music_Click(object sender, RoutedEventArgs e)
        {
            MusicPlayer.Toggle();
            UpdateMusicButton();
        }

        void MusicPlay_Click(object sender, RoutedEventArgs e) => Music_Click(sender, e);
        void MusicNext_Click(object sender, RoutedEventArgs e) { MusicPlayer.Next(); UpdateMusicButton(); }
        void MusicPrevious_Click(object sender, RoutedEventArgs e) { MusicPlayer.Previous(); UpdateMusicButton(); }
        void MusicFolder_Click(object sender, RoutedEventArgs e) => MusicPlayer.OpenFolder();

        // ---------- 任务 ----------
        void Tasks_Click(object sender, RoutedEventArgs e) => ToggleTasks(TaskLayer.Visibility != Visibility.Visible);
        void TaskLayer_MouseDown(object sender, MouseButtonEventArgs e) => ToggleTasks(false);
        void ClearTasks_Click(object sender, RoutedEventArgs e) => TaskManager.ClearFinished();
        void CancelTask_Click(object sender, RoutedEventArgs e) => ((sender as FrameworkElement)?.DataContext as LauncherTask)?.Cancel();

        public void ToggleTasks(bool show)
        {
            TaskLayer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            NoTasks.Visibility = TaskManager.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateTaskBadge()
        {
            int running = TaskManager.Tasks.Count(t => t.IsActive);
            TaskCount.Text = running > 0 ? running.ToString() : "";
            NoTasks.Visibility = TaskManager.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void OnTaskFinished(LauncherTask t)
        {
            UpdateTaskBadge();
            if (t.Title.StartsWith("启动 ")) return; // 启动页自己会提示（窗口出现 / 失败对话框）
            if (t.State == TaskState.Done) Toast($"{t.Title}：完成", ToastKind.Ok);
            else if (t.State == TaskState.Failed) Toast($"{t.Title}：失败（点右上角任务查看原因）", ToastKind.Error);
        }

        // ---------- 提示 ----------
        public enum ToastKind { Info, Ok, Error }

        public void Toast(string text, ToastKind kind = ToastKind.Info)
        {
            ToastText.Text = text;
            ToastIcon.Text = kind == ToastKind.Ok ? "" : kind == ToastKind.Error ? "" : "";
            ToastBox.Visibility = Visibility.Visible;
            ToastBox.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            _toastTimer?.Stop();
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(kind == ToastKind.Error ? 5 : 3) };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                var anim = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(250));
                anim.Completed += (s2, e2) => ToastBox.Visibility = Visibility.Collapsed;
                ToastBox.BeginAnimation(OpacityProperty, anim);
            };
            _toastTimer.Start();
        }

        // ---------- 对话框 ----------
        readonly Stack<object> _dialogStack = new Stack<object>();

        internal void ShowDialogContent(FrameworkElement content)
        {
            if (DialogHost.Content != null) _dialogStack.Push(DialogHost.Content);
            DialogHost.Content = content;
            DialogLayer.Visibility = Visibility.Visible;
            content.Opacity = 0;
            var st = new ScaleTransform(0.96, 0.96);
            content.RenderTransformOrigin = new Point(0.5, 0.5);
            content.RenderTransform = st;
            content.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(160)));
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(160)));
        }

        internal void CloseDialogContent(FrameworkElement content)
        {
            if (DialogHost.Content != content) return;
            if (_dialogStack.Count > 0) DialogHost.Content = _dialogStack.Pop();
            else { DialogHost.Content = null; DialogLayer.Visibility = Visibility.Collapsed; }
        }

        // ---------- 背景 ----------
        public async void ApplyBackground()
        {
            var path = await WallpaperStore.ResolveAsync(Settings.BackgroundImage);
            var img = Theme.LoadImage(path, 1920);
            BgImage.Source = img;
            BgImage.Opacity = Settings.BackgroundOpacity / 100.0;
            BgImage.Visibility = img == null ? Visibility.Collapsed : Visibility.Visible;
        }

        // ---------- 启动时 ----------
        async Task StartupChecksAsync()
        {
            _ = Task.Run(() => Mirrors.ProbeAsync());
            if (Environment.GetCommandLineArgs().Contains("--updated"))
                Toast($"已更新到 {AppInfo.VersionString}", ToastKind.Ok);

            if (Settings.AutoCheckUpdate)
            {
                try
                {
                    await Task.Delay(1500);
                    var info = await Task.Run(() => Updater.CheckAsync());
                    if (info != null && info.IsNewer) await Dialogs.ShowUpdateAsync(info);
                }
                catch (Exception ex) { Log.Warn("自动检查更新失败：" + ex.Message); }
            }
        }
    }

    /// <summary>页面显示时回调（刷新数据用）</summary>
    public interface IPage
    {
        void OnShown();
    }
}
