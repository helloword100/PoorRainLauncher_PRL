using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PRL.Core;
using PRL.Game;
using PRL.UI.Pages;

namespace PRL.UI
{
    /// <summary>
    /// PCL2 的“自定义下载文件”替代实现：URL + 文件名 + 目标目录。
    /// 直接走 Downloader（带任务进度、镜像关闭、内容类型检查），不执行下载的文件。
    /// </summary>
    public static class CustomDownloadDialog
    {
        static Style S(string k) => (Style)Application.Current.FindResource(k);

        public static async void Show()
        {
            var inst = LaunchPage.SelectedInstance();
            var panel = new StackPanel { Width = 480 };
            panel.Children.Add(new TextBlock { Text = "下载地址（只支持 http / https）", Style = S("Sub") });
            var url = new TextBox { Margin = new Thickness(0, 4, 0, 9), Tag = "https://example.com/file.jar" };
            panel.Children.Add(url);

            panel.Children.Add(new TextBlock { Text = "保存文件名（留空则用网址最后一段）", Style = S("Sub") });
            var name = new TextBox { Margin = new Thickness(0, 4, 0, 9), Tag = "例如 my-mod.jar" };
            panel.Children.Add(name);

            panel.Children.Add(new TextBlock { Text = "保存到", Style = S("Sub") });
            var target = new ComboBox { Margin = new Thickness(0, 4, 0, 7) };
            target.Items.Add(new ComboBoxItem { Content = "PRL 下载目录（推荐）", Tag = "downloads" });
            target.Items.Add(new ComboBoxItem { Content = "当前版本文件夹", Tag = "version" });
            target.Items.Add(new ComboBoxItem { Content = "当前游戏目录（.minecraft）", Tag = "game" });
            target.Items.Add(new ComboBoxItem { Content = "mods 文件夹", Tag = "mods" });
            target.Items.Add(new ComboBoxItem { Content = "resourcepacks 文件夹", Tag = "resourcepacks" });
            target.Items.Add(new ComboBoxItem { Content = "shaderpacks 文件夹", Tag = "shaderpacks" });
            target.Items.Add(new ComboBoxItem { Content = "自定义文件夹…", Tag = "custom" });
            target.SelectedIndex = 0;
            panel.Children.Add(target);

            var customRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            customRow.ColumnDefinitions.Add(new ColumnDefinition());
            customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var custom = new TextBox { Tag = "选择或输入文件夹路径", IsEnabled = false };
            customRow.Children.Add(custom);
            var browse = new Button { Content = "浏览…", Margin = new Thickness(8, 0, 0, 0), IsEnabled = false };
            Grid.SetColumn(browse, 1);
            customRow.Children.Add(browse);
            panel.Children.Add(customRow);

            var sha = new TextBox { Margin = new Thickness(0, 9, 0, 0), Tag = "可选：SHA-1 校验值" };
            panel.Children.Add(sha);
            panel.Children.Add(new TextBlock
            {
                Text = "只下载文件，不会执行它。请确认来源可信；目标文件已存在时会先确认。",
                Style = S("Sub"),
                Margin = new Thickness(0, 8, 0, 0),
            });

            target.SelectionChanged += (s, e) =>
            {
                bool customMode = (target.SelectedItem as ComboBoxItem)?.Tag as string == "custom";
                custom.IsEnabled = browse.IsEnabled = customMode;
            };
            browse.Click += (s, e) =>
            {
                var folder = Pickers.PickFolder("选择保存文件夹");
                if (folder != null) custom.Text = folder;
            };
            url.Loaded += (s, e) => url.Focus();

            if (await Dialogs.ShowAsync("自定义下载文件", panel, new[] { "取消", "开始下载" }, primary: 1, width: 540) != 1) return;

            var rawUrl = (url.Text ?? "").Trim();
            if (!rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                await Dialogs.Alert("地址不对", "只支持以 http:// 或 https:// 开头的网址。");
                return;
            }

            string fileName = (name.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(fileName))
            {
                try { fileName = Path.GetFileName(new Uri(rawUrl).AbsolutePath); } catch { }
            }
            if (string.IsNullOrWhiteSpace(fileName))
            {
                await Dialogs.Alert("需要文件名", "这个网址没有文件名，请手动填一个。");
                return;
            }
            fileName = Util.SafeFileName(fileName);
            if (string.IsNullOrWhiteSpace(fileName)) { await Dialogs.Alert("文件名无效", "请换一个文件名。"); return; }

            var tag = (target.SelectedItem as ComboBoxItem)?.Tag as string;
            string folder;
            switch (tag)
            {
                case "downloads":
                    folder = Path.Combine(Paths.DataDir, "Downloads");
                    break;
                case "version":
                    if (inst == null) { await Dialogs.Alert("没有版本", "当前没有选中版本，请先选择版本，或改存到游戏目录。"); return; }
                    folder = inst.Dir;
                    break;
                case "game":
                    folder = inst?.GameDir ?? Settings.SelectedGameFolder;
                    break;
                case "mods":
                    if (inst == null) { await Dialogs.Alert("没有版本", "当前没有选中版本。"); return; }
                    folder = inst.ModsDir;
                    break;
                case "resourcepacks":
                    if (inst == null) { await Dialogs.Alert("没有版本", "当前没有选中版本。"); return; }
                    folder = inst.ResourcePacksDir;
                    break;
                case "shaderpacks":
                    if (inst == null) { await Dialogs.Alert("没有版本", "当前没有选中版本。"); return; }
                    folder = inst.ShaderPacksDir;
                    break;
                case "custom":
                    folder = (custom.Text ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(folder)) { await Dialogs.Alert("没有文件夹", "请选择一个自定义文件夹。"); return; }
                    break;
                default:
                    folder = Settings.SelectedGameFolder;
                    break;
            }
            try { Directory.CreateDirectory(folder); }
            catch (Exception ex) { await Dialogs.Alert("文件夹不可用", ex.Message); return; }

            if (!CanWrite(folder))
            {
                var downloads = Path.Combine(Paths.DataDir, "Downloads");
                if (string.Equals(folder, downloads, StringComparison.OrdinalIgnoreCase))
                {
                    await Dialogs.Alert("下载目录不可写", "PRL 的下载目录也无法写入，请检查磁盘权限或换一个位置。");
                    return;
                }
                if (!await Dialogs.Confirm("目标目录不可写", "这个目录当前无法写入：\n" + folder + "\n\n改存到 PRL 下载目录吗？", "改存")) return;
                folder = downloads;
                Directory.CreateDirectory(folder);
            }

            var path = Path.Combine(folder, fileName);
            if (File.Exists(path) && !await Dialogs.Confirm("文件已存在", path + "\n\n要覆盖它吗？", "覆盖", danger: true)) return;

            var item = new DownloadItem
            {
                Url = rawUrl,
                Path = path,
                Sha1 = string.IsNullOrWhiteSpace(sha.Text) ? null : sha.Text.Trim(),
                UseMirror = false,
            };
            TaskManager.Start("自定义下载 " + fileName, async t =>
            {
                await Downloader.DownloadFileAsync(item, t, 0, 1);
            });
            MainWindow.Current.ToggleTasks(true);
            Dialogs.Toast("已开始下载：" + fileName + "（可在右上角任务里看进度）", MainWindow.ToastKind.Ok);
            Util.OpenFolder(folder);
        }

        static bool CanWrite(string folder)
        {
            try
            {
                var probe = Path.Combine(folder, ".prl_write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }
    }
}
