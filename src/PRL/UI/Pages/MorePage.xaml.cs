using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using PRL.Core;
using PRL.Game;

namespace PRL.UI.Pages
{
    public partial class MorePage : UserControl, IPage
    {
        public MorePage()
        {
            InitializeComponent();
            AboutTitle.Text = Branding.DisplayName;
            AboutSub.Text = $"版本 {AppInfo.VersionString} · PCL2 界面 × OpenLauncher 内核";
            AboutSub.ToolTip = "数据目录：" + Paths.DataDir;
        }

        public void OnShown() { }

        void Repo_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PrlRepoUrl);
        void PrlRepo_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PrlRepoUrl);
        void PrlDownload_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PrlLatestReleaseUrl);
        void Pcl_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PclUrl);
        void OpenLauncher_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.OpenLauncherUrl);
        void DataDir_Click(object sender, RoutedEventArgs e) => Util.OpenFolder(Paths.DataDir);

        async void ImportPcl_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.LaunchPage.ImportPclInteractiveAsync();

        async void Memory_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.LaunchPage.OptimizeMemoryAsync(true);

        void Toolbox_Click(object sender, RoutedEventArgs e) => MainWindow.Current.Push(new ToolboxPage());

        void Music_Click(object sender, RoutedEventArgs e) => ToggleMusic();

        public void ToggleMusic()
        {
            if (!MusicPlayer.HasTracks)
            {
                MusicPlayer.OpenFolder();
                Dialogs.Toast("把 mp3 / wav / wma 放进这个文件夹，标题栏就会出现播放按钮");
                return;
            }
            MusicPlayer.Toggle();
            Dialogs.Toast(MusicPlayer.IsPlaying ? "正在播放：" + MusicPlayer.CurrentName : "已暂停背景音乐", MainWindow.ToastKind.Ok);
        }

        async void BackupSaves_Click(object sender, RoutedEventArgs e) => await BackupSavesAsync();

        public async Task BackupSavesAsync()
        {
            var inst = LaunchPage.SelectedInstance();
            if (inst == null) { await Dialogs.Alert("没有版本", "先在启动页选择一个版本。"); return; }
            if (!Directory.Exists(inst.SavesDir)) { await Dialogs.Alert("没有存档", "这个版本还没有 saves 文件夹。"); return; }
            if (Directory.GetDirectories(inst.SavesDir).Length == 0 && Directory.GetFiles(inst.SavesDir).Length == 0)
            { await Dialogs.Alert("没有存档", "saves 文件夹是空的。"); return; }
            if (!await Dialogs.Confirm("备份存档", $"把 {inst.Id} 的 saves 打包到 PRL\\backups？\n\n游戏正在运行时也可以备份，但建议先退出世界。", "开始备份")) return;
            try
            {
                var folder = Path.Combine(Paths.DataDir, "backups", Util.SafeFileName(inst.Id));
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, "saves-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
                await Task.Run(() => ZipFile.CreateFromDirectory(inst.SavesDir, target, CompressionLevel.Optimal, false));
                Dialogs.Toast("存档已备份：" + target, MainWindow.ToastKind.Ok);
                Util.OpenFolder(folder);
            }
            catch (Exception ex) { await Dialogs.Alert("备份失败", ex.Message); }
        }

        async void OpenScreenshots_Click(object sender, RoutedEventArgs e) => await OpenScreenshotsAsync();

        public async Task OpenScreenshotsAsync()
        {
            var inst = LaunchPage.SelectedInstance();
            if (inst == null) { await Dialogs.Alert("没有版本", "先在启动页选择一个版本。"); return; }
            Directory.CreateDirectory(inst.ScreenshotsDir);
            Util.OpenFolder(inst.ScreenshotsDir);
        }

        void Update_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Current.GoTab("settings");
            MainWindow.Current.SettingsPage.ScrollTo("update");
        }

        async void Analyze_Click(object sender, RoutedEventArgs e)
        {
            var f = Pickers.PickFile("选择日志或崩溃报告", "日志|*.log;*.txt|所有文件|*.*");
            if (f == null) return;
            var inst = LaunchPage.SelectedInstance();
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

        async void LauncherLog_Click(object sender, RoutedEventArgs e)
        {
            var r = await Dialogs.Long("启动器日志（最近 500 行）", Log.RecentText(), new[] { "关闭", "打开日志文件夹" });
            if (r == 1) Util.OpenFolder(Paths.Logs);
        }

        async void Clean_Click(object sender, RoutedEventArgs e)
        {
            long size = 0;
            foreach (var d in new[] { Paths.Temp, Path.Combine(Paths.Cache, "icons"), Path.Combine(Paths.Cache, "skins") })
                try { if (Directory.Exists(d)) size += new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(x => x.Length); } catch { }
            if (!await Dialogs.Confirm("清理", $"将删除临时文件和图标缓存，约 {Util.FormatSize(size)}。游戏文件不受影响。", "清理")) return;
            foreach (var d in new[] { Paths.Temp, Path.Combine(Paths.Cache, "icons"), Path.Combine(Paths.Cache, "skins") }) Util.TryDeleteDir(d);
            Dialogs.Toast("已清理", MainWindow.ToastKind.Ok);
        }

        async void Ping_Click(object sender, RoutedEventArgs e)
        {
            var hosts = new List<(string name, string url)>
            {
                ("Mojang 官方", "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"),
            };
            foreach (var g in Mirrors.Rules.GroupBy(r => r.Name))
            {
                var manifest = g.FirstOrDefault(r => r.From == "https://piston-meta.mojang.com/");
                hosts.Add((g.Key, manifest != null ? manifest.To + "mc/game/version_manifest_v2.json" : g.First().To));
            }
            hosts.Add(("Modrinth 官方", "https://api.modrinth.com/v2/tag/loader"));
            hosts.Add(("CurseForge 官方", "https://api.curseforge.com/"));
            hosts.Add(("Fabric 官方", "https://meta.fabricmc.net/v2/versions/loader"));
            hosts.Add(("NeoForge 官方", "https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/neoforge"));
            Dialogs.Toast("正在测试，请稍候…");
            var results = await Task.WhenAll(hosts.Select(async h =>
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10)))
                    using (var resp = await Http.Client.GetAsync(h.url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cts.Token))
                        return $"{h.name,-16} {(int)resp.StatusCode}  {sw.ElapsedMilliseconds} ms";
                }
                catch (Exception ex) { return $"{h.name,-16} 失败  {ex.GetBaseException().Message}"; }
            }));
            await Dialogs.Long("下载源连通性", string.Join("\n", results) + "\n\n（能返回状态码就说明连得上；4xx 对首页地址是正常的）");
        }
    }
}
