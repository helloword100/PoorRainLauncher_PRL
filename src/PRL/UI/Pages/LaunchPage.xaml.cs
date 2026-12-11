using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PRL.Accounts;
using PRL.Content;
using PRL.Core;
using PRL.Game;

namespace PRL.UI.Pages
{
    public class RecentItem
    {
        public Instance Instance { get; set; }
        public string Id => Instance.Id;
        public string Desc { get; set; }
        public Brush Badge { get; set; }
        public string BadgeText { get; set; }
        public string TimeText { get; set; }
    }

    public partial class LaunchPage : UserControl, IPage
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);

        LauncherTask _launchTask;
        GameSession _session;
        readonly StringBuilder _pendingLog = new StringBuilder();
        readonly DispatcherTimer _logTimer;
        bool _latestLoaded;
        string _greeting = "欢迎回来";

        public LaunchPage()
        {
            InitializeComponent();
            AccountStore.Changed += () => Dispatcher.BeginInvoke((Action)RefreshAccount);
            _logTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _logTimer.Tick += (s, e) => FlushLog();
            var h = DateTime.Now.Hour;
            _greeting = h < 6 ? "夜深了" : h < 12 ? "早上好" : h < 14 ? "中午好" : h < 18 ? "下午好" : "晚上好";
            Greeting.Text = _greeting;
            HeroSub.Text = "雨落方块，启动你的世界。";
        }

        public void OnShown()
        {
            RefreshAccount();
            RefreshVersion();
            if (!_latestLoaded) _ = LoadLatestAsync();
        }

        // ---------- 账号 ----------
        public async void RefreshAccount()
        {
            var acc = AccountStore.Selected;
            if (acc == null)
            {
                PlayerName.Text = "未登录";
                AccountType.Text = "点击这里添加账号";
                Avatar.Source = null;
                AvatarFallback.Visibility = Visibility.Visible;
                Greeting.Text = _greeting;
                return;
            }
            PlayerName.Text = acc.Name;
            AccountType.Text = acc.TypeText + "账号";
            Avatar.Source = null;
            AvatarFallback.Visibility = Visibility.Visible;
            Greeting.Text = _greeting + "，" + acc.Name;
            try
            {
                var head = await Skins.GetHeadAsync(acc, 64);
                if (head != null && AccountStore.Selected == acc) { Avatar.Source = head; AvatarFallback.Visibility = Visibility.Collapsed; }
            }
            catch (Exception ex) { Log.Warn("获取头像失败：" + ex.Message); }
        }

        void Accounts_Click(object sender, RoutedEventArgs e) => _ = AccountDialogs.ManageAsync();

        // ---------- 版本 ----------
        public static Instance SelectedInstance()
        {
            var repo = GameRepo.Current;
            var id = Settings.SelectedVersion;
            if (!string.IsNullOrEmpty(id) && repo.HasVersion(id)) return new Instance(repo, id);
            var first = repo.ListInstances().Where(i => i.IsValid).OrderByDescending(i => Directory_LastWrite(i.Dir)).FirstOrDefault();
            if (first != null) Settings.SelectedVersion = first.Id;
            return first;
        }

        static DateTime Directory_LastWrite(string dir)
        {
            try { return Directory.GetLastWriteTime(dir); } catch { return DateTime.MinValue; }
        }

        public void RefreshVersion()
        {
            var inst = SelectedInstance();
            GameFolderPath.Text = Settings.SelectedGameFolder;
            LoaderTags.Children.Clear();
            if (inst == null)
            {
                LaunchSub.Text = "还没有安装任何版本";
                VersionTitle.Text = "选择版本";
                VersionMeta.Text = "还没有安装版本";
                VersionIconText.Text = "MC";
                VersionIconText.Foreground = (Brush)FindResource("Accent");
                InstanceCard.Visibility = Visibility.Collapsed;
                RefreshRecent();
                RefreshStats(null);
                return;
            }

            LaunchSub.Text = inst.Id;
            VersionTitle.Text = inst.Id;
            VersionMeta.Text = inst.IsValid ? $"{inst.McVersion} · {LoaderSummary(inst)}" : "版本文件不完整";
            InstanceCard.Visibility = Visibility.Collapsed;
            InstanceDesc.Text = $"{inst.Id}\n{inst.Description}\n游戏目录：{inst.GameDir}" + (inst.Isolated ? "（已开启版本隔离）" : "");

            var (color, shortName) = InstanceItem.BadgeFor(inst.IsValid ? inst.PrimaryLoader : LoaderType.None);
            VersionIconText.Text = inst.IsValid ? shortName : "!";
            try
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(inst.IsValid ? color : "#E5484D"));
                brush.Freeze();
                VersionIconText.Foreground = brush;
            }
            catch { }

            foreach (var text in VersionTags(inst))
            {
                var tag = new Border
                {
                    Style = (Style)FindResource("PillTag"),
                    Background = new SolidColorBrush(Color.FromArgb(0xE6, 0xEA, 0xF2, 0xFE)),
                };
                tag.Child = new TextBlock { Text = text, FontSize = 10.5, Foreground = (Brush)FindResource("Accent"), TextWrapping = TextWrapping.NoWrap };
                LoaderTags.Children.Add(tag);
            }

            JavaHint.Text = !string.IsNullOrEmpty(inst.GetSetting("java"))
                ? Path.GetFileName(inst.GetSetting("java"))
                : "自动选择" + (inst.IsValid ? $" · Java {inst.Info.JavaMajor}" : "");
            var (total, avail) = Util.Memory();
            MemoryHint.Text = Settings.MemoryAuto ? $"自动 · 空闲 {avail / 1024.0:0.#} GB" : $"{Settings.MemoryMb} MB";
            SourceHint.Text = Settings.GameSource switch
            {
                SourceMode.OfficialFirst => "官方优先",
                SourceMode.OfficialOnly => "仅官方源",
                _ => "镜像优先",
            };
            HeroSub.Text = $"雨落方块，启动你的世界。当前目录有 {GameRepo.Current.ListInstances().Count(i => i.IsValid)} 个版本。";
            RefreshRecent();
            RefreshStats(inst);
        }

        static string LoaderSummary(Instance inst)
        {
            if (inst.Loaders.Count == 0) return "原版";
            return string.Join(" + ", inst.Loaders.Select(l => l.ToString()));
        }

        static IEnumerable<string> VersionTags(Instance inst)
        {
            if (!inst.IsValid) { yield return "文件不完整"; yield break; }
            yield return inst.IsModded ? "Modded" : "Vanilla";
            foreach (var l in inst.Loaders) yield return l.ToString();
            if (inst.Isolated) yield return "版本隔离";
            if (inst.Info.JavaMajor > 0) yield return $"Java {inst.Info.JavaMajor}";
        }

        void RefreshStats(Instance inst)
        {
            var repo = GameRepo.Current;
            int count = 0;
            try { count = repo.ListInstances().Count(i => i.IsValid); } catch { }
            VersionCountText.Text = count.ToString();
            var (total, avail) = Util.Memory();
            MemorySummary.Text = $"{avail / 1024.0:0.#} GB";
            MemorySummary.ToolTip = $"总内存 {total / 1024.0:0.#} GB，当前空闲 {avail / 1024.0:0.#} GB";
            JavaSummary.Text = !string.IsNullOrEmpty(Settings.JavaPath)
                ? (Path.GetFileName(Settings.JavaPath).Length > 12 ? "已指定" : Path.GetFileNameWithoutExtension(Settings.JavaPath))
                : inst != null && inst.IsValid ? "Java " + inst.Info.JavaMajor : "自动";
        }

        void RefreshRecent()
        {
            var repo = GameRepo.Current;
            var items = new List<RecentItem>();
            try
            {
                foreach (var inst in repo.ListInstances())
                {
                    var (color, shortName) = InstanceItem.BadgeFor(inst.IsValid ? inst.PrimaryLoader : LoaderType.None);
                    var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(inst.IsValid ? color : "#E5484D"));
                    brush.Freeze();
                    var played = Settings.LastPlayed(inst.Id, repo.Root);
                    var when = played > DateTime.MinValue ? played : Directory_LastWrite(inst.Dir);
                    items.Add(new RecentItem
                    {
                        Instance = inst,
                        Desc = inst.IsValid ? $"{inst.McVersion} · {LoaderSummary(inst)}" : "版本文件不完整",
                        Badge = brush,
                        BadgeText = inst.IsValid ? shortName : "!",
                        TimeText = played > DateTime.MinValue ? played.ToString("MM-dd HH:mm") : (when > DateTime.MinValue ? when.ToString("MM-dd") : "未启动"),
                    });
                }
            }
            catch (Exception ex) { Log.Warn("读取最近版本失败：" + ex.Message); }
            var ordered = items.OrderByDescending(i => Settings.LastPlayed(i.Id, repo.Root))
                .ThenByDescending(i => Directory_LastWrite(i.Instance.Dir)).Take(5).ToList();
            RecentList.ItemsSource = ordered;
            NoRecent.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void SelectVersion(Instance inst)
        {
            if (inst == null) return;
            Settings.SelectedVersion = inst.Id;
            RefreshVersion();
        }

        void Versions_Click(object sender, RoutedEventArgs e) => MainWindow.Current.Push(new VersionsPage());

        void VersionSettings_Click(object sender, RoutedEventArgs e)
        {
            var inst = SelectedInstance();
            if (inst == null) { Dialogs.Toast("先选择或安装一个版本"); return; }
            MainWindow.Current.Push(new InstancePage(inst));
        }

        void ManageMods_Click(object sender, RoutedEventArgs e)
        {
            var inst = SelectedInstance();
            if (inst != null) MainWindow.Current.Push(new InstancePage(inst, "mods"));
        }

        void DownloadMods_Click(object sender, RoutedEventArgs e)
        {
            var inst = SelectedInstance();
            MainWindow.Current.GoTab("download");
            MainWindow.Current.DownloadPage.OpenContent(ContentType.Mod, inst);
        }

        void OpenGameDir_Click(object sender, RoutedEventArgs e)
        {
            var inst = _session?.Instance ?? SelectedInstance();
            if (inst != null) Util.OpenFolder(inst.GameDir);
        }

        void OpenGameFolder_Click(object sender, RoutedEventArgs e) => Util.OpenFolder(Settings.SelectedGameFolder);

        void GoDownload_Click(object sender, RoutedEventArgs e) => MainWindow.Current.GoTab("download");

        void RecentRow_Click(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is RecentItem item) SelectVersion(item.Instance);
        }

        void RecentLaunch_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is RecentItem item)
            {
                SelectVersion(item.Instance);
                _ = LaunchAsync(item.Instance);
            }
        }

        async Task LoadLatestAsync()
        {
            try
            {
                var list = await Task.Run(() => VersionList.GetMinecraftAsync());
                _latestLoaded = true;
                var rel = list.FirstOrDefault(v => v.Type == "release");
                var snap = list.FirstOrDefault(v => v.Type == "snapshot" && !v.IsAprilFools);
                var repo = GameRepo.Current;
                if (rel != null)
                {
                    LatestRelease.Content = repo.HasVersion(rel.Id) ? $"最新正式版 {rel.Id}（已安装）" : $"安装最新正式版 {rel.Id}";
                    LatestRelease.Tag = rel.Id;
                    LatestRelease.IsEnabled = !repo.HasVersion(rel.Id);
                    LatestRelease.Visibility = Visibility.Visible;
                }
                if (snap != null && list.IndexOf(snap) < list.IndexOf(rel))
                {
                    LatestSnapshot.Content = $"最新快照 {snap.Id}";
                    LatestSnapshot.Tag = snap.Id;
                    LatestSnapshot.IsEnabled = !repo.HasVersion(snap.Id);
                    LatestSnapshot.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex) { Log.Warn("获取最新版本失败：" + ex.Message); }
        }

        void InstallLatest_Click(object sender, RoutedEventArgs e)
        {
            var id = (string)((Button)sender).Tag;
            if (string.IsNullOrEmpty(id)) return;
            ((Button)sender).IsEnabled = false;
            var repo = GameRepo.Current;
            TaskManager.Start($"安装 {id}", async t =>
            {
                var name = await Installer.InstallAsync(new InstallRequest { Repo = repo, McVersion = id }, t);
                Settings.SelectedVersion = name;
                TaskManager.OnUi(RefreshVersion);
            });
            MainWindow.Current.ToggleTasks(true);
        }

        // ---------- 启动 ----------
        void Launch_Click(object sender, RoutedEventArgs e) => _ = LaunchAsync();

        public async Task LaunchAsync(Instance inst = null, string joinServer = null)
        {
            if (_launchTask != null && _launchTask.IsActive) return;
            var running = LaunchService.GetRunning();
            if (running != null)
            {
                var go = await Dialogs.Confirm("已有游戏在运行",
                    $"《{running.Instance.Id}》还在运行。为了保证日志和退出状态不串线，同一时间只允许启动一个游戏。\n\n要切回正在运行的游戏吗？",
                    "切回运行窗口");
                if (go) ShowRunningSession(running);
                return;
            }
            inst = inst ?? SelectedInstance();
            if (inst == null)
            {
                if (await Dialogs.Confirm("还没有版本", "当前游戏目录里没有可启动的版本。现在去下载一个？", "去下载"))
                    MainWindow.Current.GoTab("download");
                return;
            }
            var acc = AccountStore.Selected;
            if (acc == null)
            {
                await AccountDialogs.ManageAsync();
                acc = AccountStore.Selected;
                if (acc == null) return;
            }

            LaunchButton.IsEnabled = false;
            LaunchProgressPanel.Visibility = Visibility.Visible;
            LaunchStep.Text = string.IsNullOrEmpty(joinServer) ? "准备启动…" : $"准备加入 {joinServer}…";
            LaunchBar.Value = 0;

            var tcs = new TaskCompletionSource<GameSession>();
            _launchTask = TaskManager.Start($"启动 {inst.Id}", async t =>
            {
                try { tcs.TrySetResult(await LaunchService.LaunchAsync(inst, acc, t, joinServer)); }
                catch (Exception ex) { tcs.TrySetException(ex); throw; }
            });
            _launchTask.PropertyChanged += (s, e2) => Dispatcher.BeginInvoke((Action)(() =>
            {
                if (_launchTask == null) return;
                LaunchStep.Text = _launchTask.Detail;
                LaunchBar.IsIndeterminate = _launchTask.Indeterminate;
                if (!_launchTask.Indeterminate) LaunchBar.Value = _launchTask.Progress;
            }));

            try
            {
                var session = await tcs.Task;
                Settings.MarkPlayed(inst.Id, inst.Repo.Root);
                AttachSession(session);
                RefreshRecent();
            }
            catch (OperationCanceledException) { Dialogs.Toast("已取消启动"); }
            catch (Exception ex)
            {
                await Dialogs.ShowAsync("启动失败", Dialogs.Text(TaskManager.Flatten(ex)), new[] { "知道了" });
            }
            finally
            {
                LaunchButton.IsEnabled = true;
                LaunchProgressPanel.Visibility = Visibility.Collapsed;
                _launchTask = null;
            }
        }

        void CancelLaunch_Click(object sender, RoutedEventArgs e) => _launchTask?.Cancel();

        void ShowRunningSession(GameSession s)
        {
            if (s == null) return;
            _session = s;
            RunningCard.Visibility = Visibility.Visible;
            RunningTitle.Text = $"游戏运行中：{s.Instance.Id}";
            MainWindow.Current.Show();
            if (MainWindow.Current.WindowState == WindowState.Minimized)
                MainWindow.Current.WindowState = WindowState.Normal;
            MainWindow.Current.Activate();
            RunningCard.BringIntoView();
            try
            {
                if (s.Process != null && s.Process.MainWindowHandle != IntPtr.Zero)
                    SetForegroundWindow(s.Process.MainWindowHandle);
            }
            catch { }
        }

        void AttachSession(GameSession s)
        {
            if (s == null || _session == s) return;
            _session = s;
            RunningCard.Visibility = Visibility.Visible;
            RunningTitle.Text = $"游戏运行中：{s.Instance.Id}";
            GameLog.Clear();
            lock (_pendingLog) _pendingLog.Clear();
            _logTimer.Start();
            s.Line += line => { lock (_pendingLog) _pendingLog.AppendLine(line); };
            var early = s.Output;
            if (!string.IsNullOrEmpty(early)) GameLog.Text = early + "\n";
            s.WindowAppeared += () => Dispatcher.BeginInvoke((Action)(() =>
            {
                Dialogs.Toast("游戏窗口已打开，玩得开心！", MainWindow.ToastKind.Ok);
                switch (Settings.AfterLaunch)
                {
                    case "minimize": MainWindow.Current.WindowState = WindowState.Minimized; break;
                    case "hide": MainWindow.Current.Hide(); break;
                    case "close": Application.Current.Shutdown(); break;
                }
            }));
            s.Exited += code => Dispatcher.BeginInvoke((Action)(() => OnGameExit(s, code)));
        }

        void FlushLog()
        {
            string add;
            lock (_pendingLog)
            {
                if (_pendingLog.Length == 0) return;
                add = _pendingLog.ToString();
                _pendingLog.Clear();
            }
            GameLog.AppendText(add);
            if (GameLog.Text.Length > 200_000) GameLog.Text = GameLog.Text.Substring(GameLog.Text.Length - 100_000);
            GameLog.ScrollToEnd();
        }

        async void OnGameExit(GameSession s, int code)
        {
            if (_session != s) return;
            FlushLog();
            _logTimer.Stop();
            _session = null;
            RunningCard.Visibility = Visibility.Collapsed;
            if (!MainWindow.Current.IsVisible) MainWindow.Current.Show();
            if (MainWindow.Current.WindowState == WindowState.Minimized && (code != 0 || !s.WindowShown)) MainWindow.Current.WindowState = WindowState.Normal;

            if (s.KilledByUser) { Dialogs.Toast("游戏已结束"); return; }
            if (code == 0 && s.WindowShown) return;
            await CrashDialog.ShowAsync(s, code);
        }

        void KillGame_Click(object sender, RoutedEventArgs e) => _session?.Kill();

        // ---------- PCL 工具 ----------
        async void OptimizeMemory_Click(object sender, RoutedEventArgs e) => await OptimizeMemoryAsync(true);

        /// <summary>PRL 自己的内存优化；首页和更多页共用。</summary>
        public async Task OptimizeMemoryAsync(bool confirm)
        {
            var before = MemoryOptimizer.AvailableMb();
            var admin = MemoryOptimizer.IsAdmin();
            var text = $"当前可用物理内存：{before / 1024.0:0.##} GB。\n\n" +
                       "会回收 PRL 的托管堆、压缩启动器工作集；" +
                       (admin ? "并以管理员权限清理 Windows standby 缓存。" : "普通权限下只处理 PRL 自己；以管理员身份运行才能清理系统 standby 缓存。") +
                       "\n\n不会结束游戏或 Java 进程，可能会让启动器短暂卡顿一下。";
            if (confirm && !await Dialogs.Confirm("内存优化", text, "开始优化")) return;

            Dialogs.Toast("正在优化内存…");
            var r = await MemoryOptimizer.OptimizeAsync(admin);
            var lines = new StringBuilder();
            lines.AppendLine($"优化前可用：{r.BeforeMb / 1024.0:0.##} GB");
            lines.AppendLine($"优化后可用：{r.AfterMb / 1024.0:0.##} GB");
            lines.AppendLine($"释放约：{r.FreedMb} MB");
            lines.AppendLine("PRL 工作集：" + (r.TrimmedSelf ? "已压缩" : "未压缩"));
            lines.AppendLine("系统 standby 缓存：" + (r.PurgedStandby ? "已清理" : (r.IsAdmin ? "未清理（调用失败）" : "未清理（需要管理员）")));
            if (!string.IsNullOrEmpty(r.Error)) lines.AppendLine("错误：" + r.Error);
            await Dialogs.Long("内存优化完成", lines.ToString(), new[] { "关闭" }, 480);
        }

        async void ImportPcl_Click(object sender, RoutedEventArgs e) => await ImportPclInteractiveAsync();

        public async Task ImportPclInteractiveAsync()
        {
            // 先自动找 PCL；找不到再让用户选目录。
            var found = await Task.Run(() => PclImport.FindCandidates());
            string folder = null;
            if (found.Count == 1)
            {
                if (await Dialogs.Confirm("发现 PCL 游戏目录",
                        $"在 {found[0].GameDir} 找到 {found[0].Versions} 个版本" +
                        (found[0].SelectedVersion != null ? $"，PCL 当前版本是 {found[0].SelectedVersion}。" : "。") +
                        "\n\n要一键导入吗？", "导入"))
                    folder = found[0].GameDir;
            }
            else if (found.Count > 1)
            {
                var idx = await Dialogs.Choose("选择 PCL 游戏目录", "找到多个 PCL 目录，选择要导入的那个：", found.Select(x => x.Display).ToList());
                if (idx >= 0) folder = found[idx].GameDir;
            }
            if (folder == null) folder = Pickers.PickFolder("选择 PCL 文件夹或 .minecraft 游戏目录");
            if (folder == null) return;
            await ImportPclPathAsync(folder, true);
        }

        /// <summary>导入 PCL 目录；也供 --import-pcl 命令行使用。confirm=false 时直接导入。</summary>
        public async Task ImportPclPathAsync(string folder, bool confirm)
        {
            var probe = PclImport.Inspect(folder);
            if (probe.Error != null)
            {
                await Dialogs.Alert("没有找到 PCL 游戏目录", probe.Error);
                return;
            }
            var lines = new List<string>
            {
                "游戏目录：" + probe.GameDir,
                "可识别版本：" + probe.Versions + " 个",
                probe.SelectedVersion != null ? "PCL 当前版本：" + probe.SelectedVersion : "PCL 当前版本：未记录",
                "",
                "导入只读取 PCL 的配置，不会改动 PCL 的文件。",
            };
            if (confirm && !await Dialogs.Confirm("从 PCL 导入", string.Join(Environment.NewLine, lines), "导入")) return;
            var r = PclImport.Import(folder);
            if (r.Error != null) { await Dialogs.Alert("导入失败", r.Error); return; }
            Settings.SaveNow();
            RefreshVersion();
            RefreshAccount();
            Dialogs.Toast(r.Imported.Count > 0 ? "已从 PCL 导入：" + string.Join("、", r.Imported) : "游戏目录已在列表里", MainWindow.ToastKind.Ok);
            if (_latestLoaded) _latestLoaded = false;
        }

        async void Analyze_Click(object sender, RoutedEventArgs e)
        {
            var f = Pickers.PickFile("选择日志或崩溃报告", "日志|*.log;*.txt|所有文件|*.*");
            if (f == null) return;
            var inst = SelectedInstance();
            if (inst == null) { await Dialogs.Alert("需要一个版本", "崩溃分析需要知道是哪个版本（用来查看 Mod 列表），先选一个版本。"); return; }
            string text;
            try { text = File.ReadAllText(f, Encoding.UTF8); }
            catch (Exception ex) { await Dialogs.Alert("读取失败", ex.Message); return; }
            var r = await Task.Run(() => CrashAnalyzer.Analyze(inst, text, 1, DateTime.MinValue, null));
            var sb = new StringBuilder();
            sb.AppendLine("可能的原因：");
            foreach (var x in r.Reasons) sb.AppendLine("  • " + x);
            if (r.Suggestions.Count > 0) { sb.AppendLine("\n建议："); foreach (var x in r.Suggestions) sb.AppendLine("  • " + x); }
            if (r.SuspectMods.Count > 0) { sb.AppendLine("\n可疑的 Mod："); foreach (var x in r.SuspectMods) sb.AppendLine("  • " + x); }
            if (!string.IsNullOrWhiteSpace(r.KeyLines)) { sb.AppendLine("\n关键日志："); sb.AppendLine(r.KeyLines); }
            await Dialogs.Long("分析结果：" + Path.GetFileName(f), sb.ToString());
        }

        async void PingSources_Click(object sender, RoutedEventArgs e) => await PingSourcesAsync();

        public async Task PingSourcesAsync()
        {
            var hosts = new List<(string name, string url)>
            {
                ("Mojang 官方", "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"),
                ("BMCLAPI", "https://bmclapi2.bangbang93.com/"),
                ("Modrinth", "https://api.modrinth.com/v2/tag/loader"),
                ("Fabric", "https://meta.fabricmc.net/v2/versions/loader"),
                ("NeoForge", "https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/neoforge"),
                ("MCIM", "https://mod.mcimirror.top/"),
            };
            Dialogs.Toast("正在测试下载源，请稍候…");
            var results = await Task.WhenAll(hosts.Select(async h =>
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8)))
                    using (var resp = await Http.Client.GetAsync(h.url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cts.Token))
                        return $"{h.name,-12} {(int)resp.StatusCode}  {sw.ElapsedMilliseconds} ms";
                }
                catch (Exception ex) { return $"{h.name,-12} 失败  {ex.GetBaseException().Message}"; }
            }));
            await Dialogs.Long("下载源体检", string.Join("\n", results) + "\n\n能返回状态码就说明连得上；4xx 对首页地址是正常的。");
        }

        void OpenLogs_Click(object sender, RoutedEventArgs e) => Util.OpenFolder(Paths.Logs);

        void OpenToolbox_Click(object sender, RoutedEventArgs e) => MainWindow.Current.Push(new ToolboxPage());
    }
}
