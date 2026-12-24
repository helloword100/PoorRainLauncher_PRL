using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PRL.Accounts;
using PRL.Core;

namespace PRL.UI
{
    public static class AccountDialogs
    {
        static Style S(string k) => (Style)Application.Current.FindResource(k);

        public static async Task ManageAsync()
        {
            while (true)
            {
                var panel = new StackPanel();
                var list = new ListBox { Style = S("CardList"), MaxHeight = 260 };
                // 空状态提示一直存在，删光账号时直接显示，不用重开窗口
                var emptyHint = new TextBlock
                {
                    Text = "还没有账号。离线账号可以玩单人和离线服务器；正版需要微软账号；也支持 LittleSkin 等外置登录。",
                    Style = S("Body"),
                    Margin = new Thickness(0, 0, 0, 10),
                    TextWrapping = TextWrapping.Wrap,
                };
                foreach (var a in AccountStore.All)
                {
                    var row = new Grid { Tag = a };
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var info = new StackPanel();
                    info.Children.Add(new TextBlock { Text = a.Name, FontWeight = FontWeights.SemiBold, FontSize = 14 });
                    info.Children.Add(new TextBlock { Text = a.TypeText + (a.Type == AccountType.Yggdrasil ? " · " + a.LoginName : ""), Style = S("Sub") });
                    row.Children.Add(info);
                    var skin = new Button
                    {
                        Style = S("Ghost"),
                        Content = "皮肤",
                        ToolTip = a.Type == AccountType.Offline && OfflineSkin.HasSkin(a)
                            ? "当前皮肤：" + (string.IsNullOrEmpty(a.SkinSource) ? "本地文件" : a.SkinSource)
                            : "选择或从 Mojang 获取皮肤（仅离线账号）",
                        Margin = new Thickness(0, 0, 6, 0),
                        Visibility = a.Type == AccountType.Offline ? Visibility.Visible : Visibility.Collapsed
                    };
                    skin.Click += async (s, e) =>
                    {
                        e.Handled = true;
                        await PickOfflineSkinAsync(a);
                    };
                    Grid.SetColumn(skin, 1);
                    row.Children.Add(skin);
                    var del = new Button { Style = S("Ghost"), ToolTip = "删除这个账号", Content = new TextBlock { Text = "", Style = S("Icon") } };
                    del.Click += async (s, e) =>
                    {
                        e.Handled = true;
                        if (await Dialogs.Confirm("删除账号", $"确定删除账号 {a.Name}（{a.TypeText}）？", "删除", danger: true))
                        {
                            AccountStore.Remove(a);
                            list.Items.Remove(list.Items.Cast<object>().FirstOrDefault(x => (x as Grid)?.Tag == a));
                            if (AccountStore.All.Count == 0)
                            {
                                list.Visibility = Visibility.Collapsed;
                                emptyHint.Visibility = Visibility.Visible;
                            }
                        }
                    };
                    Grid.SetColumn(del, 2);
                    row.Children.Add(del);
                    list.Items.Add(row);
                    if (a == AccountStore.Selected) list.SelectedItem = row;
                }
                bool empty = AccountStore.All.Count == 0;
                emptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                panel.Children.Add(emptyHint);
                list.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                panel.Children.Add(list);
                list.SelectionChanged += (s, e) =>
                {
                    if ((list.SelectedItem as Grid)?.Tag is Account sel) AccountStore.Selected = sel;
                };

                panel.Children.Add(new TextBlock { Text = "添加账号", Style = S("Sub"), Margin = new Thickness(0, 12, 0, 6) });
                var r = await Dialogs.ShowAsync("账号", panel, new[] { "完成", "离线", "微软正版", "外置登录" }, primary: 0, width: 500);
                switch (r)
                {
                    case 1: await AddOfflineAsync(); break;
                    case 2: await AddMicrosoftAsync(); break;
                    case 3: await AddYggdrasilAsync(); break;
                    default: return;
                }
            }
        }

        static async Task AddOfflineAsync()
        {
            var name = await Dialogs.Prompt("添加离线账号", "玩家名（3~16 个英文字母、数字或下划线）", "", "Steve");
            if (string.IsNullOrWhiteSpace(name)) return;
            if (!OfflineAuth.IsValidName(name, out var reason)) { await Dialogs.Alert("名字不行", reason); return; }
            if (!string.IsNullOrEmpty(reason) && !await Dialogs.Confirm("名字可能有问题", reason + "\n\n仍然使用这个名字？")) return;
            var acc = OfflineAuth.Create(name);
            AccountStore.AddOrUpdate(acc);
            AccountStore.Selected = acc;
            Dialogs.Toast($"已添加离线账号 {name}", MainWindow.ToastKind.Ok);
            if (await Dialogs.Confirm("离线皮肤", "要现在为这个离线账号设置皮肤吗？\n可以选本地 PNG，也可以按正版 ID 从 Mojang 下载。设置后启动游戏会自动启用资源包。", "设置皮肤"))
                await PickOfflineSkinAsync(acc);
        }

        static async Task AddMicrosoftAsync()
        {
            // 没有自己的 Client ID 时，优先用微软网页登录（Minecraft 公开客户端），
            // 这样用户不需要先去 Azure 注册应用就能“直接登录”。
            if (!MicrosoftAuth.HasClientId)
            {
                await AddMicrosoftBrowserAsync();
                return;
            }

            var cts = new CancellationTokenSource();
            DeviceCodeInfo info;
            try { info = await MicrosoftAuth.StartAsync(cts.Token); }
            catch (Exception ex) { await Dialogs.Alert("微软登录失败", ex.Message); return; }

            try { Clipboard.SetText(info.UserCode); } catch { }
            Util.OpenUrl(info.VerificationUri);

            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "浏览器已经打开微软登录页，输入下面的代码（已复制到剪贴板）：", Style = S("Body") });
            panel.Children.Add(new TextBox { Text = info.UserCode, IsReadOnly = true, FontSize = 28, FontWeight = FontWeights.Bold, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 8), FontFamily = new FontFamily("Consolas") });
            var status = new TextBlock { Text = "等待你在浏览器里完成登录…", Style = S("Sub") };
            panel.Children.Add(status);
            var linkBtn = new Button { Content = "没打开？点这里", Style = S("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 6, 0, 0) };
            linkBtn.Click += (s, e) => Util.OpenUrl(info.VerificationUri);
            panel.Children.Add(linkBtn);

            var dialog = Dialogs.ShowAsync("微软登录", panel, new[] { "取消" }, primary: 0);
            var login = MicrosoftAuth.CompleteAsync(info, cts.Token);
            var done = await Task.WhenAny(dialog, login);
            if (done == dialog) { cts.Cancel(); return; }

            // 登录流程结束，关掉等待框
            CloseTop();
            try
            {
                var acc = await login;
                AccountStore.AddOrUpdate(acc);
                AccountStore.Selected = acc;
                Dialogs.Toast($"已登录 {acc.Name}", MainWindow.ToastKind.Ok);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { await Dialogs.Alert("微软登录失败", ex.Message); }
        }

        static async Task AddMicrosoftBrowserAsync()
        {
            MicrosoftLoginWindow win;
            try
            {
                win = new MicrosoftLoginWindow { Owner = MainWindow.Current };
            }
            catch (Exception ex)
            {
                Log.Error("创建微软登录窗口失败", ex);
                await Dialogs.Alert("微软登录窗口无法打开", ex.GetBaseException().Message);
                return;
            }
            if (win.ShowDialog() != true || string.IsNullOrWhiteSpace(win.AuthCode)) return;
            Dialogs.Toast("微软登录成功，正在验证 Minecraft 正版…");
            try
            {
                var acc = await MicrosoftAuth.CompleteBrowserAsync(win.AuthCode, CancellationToken.None);
                AccountStore.AddOrUpdate(acc);
                AccountStore.Selected = acc;
                Dialogs.Toast($"已登录 {acc.Name}（微软正版）", MainWindow.ToastKind.Ok);
            }
            catch (AuthException ex)
            {
                await Dialogs.Alert("微软登录失败", ex.Message);
            }
            catch (Exception ex)
            {
                await Dialogs.Alert("微软登录失败", ex.Message);
            }
        }

        static async Task AddYggdrasilAsync()
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "认证服务器（皮肤站）地址", Style = S("Sub") });
            var server = new TextBox { Text = Settings.Get("account.lastYggdrasil", "littleskin.cn"), Margin = new Thickness(0, 4, 0, 10) };
            panel.Children.Add(server);
            panel.Children.Add(new TextBlock { Text = "邮箱 / 用户名", Style = S("Sub") });
            var user = new TextBox { Margin = new Thickness(0, 4, 0, 10) };
            panel.Children.Add(user);
            panel.Children.Add(new TextBlock { Text = "密码", Style = S("Sub") });
            var pass = new PasswordBox { Margin = new Thickness(0, 4, 0, 0) };
            panel.Children.Add(pass);
            panel.Children.Add(new TextBlock { Text = "使用 authlib-injector，支持 LittleSkin、Blessing Skin 等 Yggdrasil 皮肤站。密码只发给你填的服务器，不会保存。", Style = S("Sub"), Margin = new Thickness(0, 10, 0, 0) });
            user.Loaded += (s, e) => user.Focus();

            if (await Dialogs.ShowAsync("外置登录", panel, new[] { "取消", "登录" }, primary: 1, width: 460) != 1) return;
            try
            {
                var api = await YggdrasilAuth.ResolveApiAsync(server.Text.Trim(), CancellationToken.None);
                Settings.Set("account.lastYggdrasil", server.Text.Trim());
                var accounts = await YggdrasilAuth.LoginAsync(api, user.Text.Trim(), pass.Password, CancellationToken.None);
                if (accounts.Count == 0) { await Dialogs.Alert("登录失败", "这个账号下没有角色，先去皮肤站创建一个角色吧。"); return; }
                var acc = accounts[0];
                if (accounts.Count > 1)
                {
                    var idx = await Dialogs.Choose("选择角色", "这个账号有多个角色：", accounts.Select(a => a.Name).ToList());
                    if (idx < 0) return;
                    acc = accounts[idx];
                    if (string.IsNullOrEmpty(acc.AccessToken) || accounts.Count > 1)
                        acc = await YggdrasilAuth.SelectProfileAsync(acc, acc.Uuid, acc.Name, CancellationToken.None);
                }
                AccountStore.AddOrUpdate(acc);
                AccountStore.Selected = acc;
                Dialogs.Toast($"已登录 {acc.Name}（{acc.TypeText}）", MainWindow.ToastKind.Ok);
            }
            catch (Exception ex) { await Dialogs.Alert("外置登录失败", ex.Message); }
        }

        static async Task PickOfflineSkinAsync(Account acc)
        {
            if (acc == null || acc.Type != AccountType.Offline) return;
            bool has = OfflineSkin.HasSkin(acc);
            var options = new System.Collections.Generic.List<string>
            {
                "选择本地 PNG 文件",
                "从 Mojang 正版 ID 获取",
            };
            if (has) options.Add("清除当前皮肤");
            var text = has
                ? "当前皮肤：" + (string.IsNullOrEmpty(acc.SkinSource) ? "本地文件" : acc.SkinSource)
                : "支持 64×32 / 64×64 PNG，也可以按正版 ID 从 Mojang 下载。";
            var idx = await Dialogs.Choose("离线皮肤", text, options);
            if (idx < 0) return;
            if (idx == 0) { await PickLocalSkinAsync(acc); return; }
            if (idx == 1) { await FetchMojangSkinAsync(acc); return; }
            OfflineSkin.Clear(acc);
            Dialogs.Toast("已清除皮肤", MainWindow.ToastKind.Ok);
        }

        static async Task PickLocalSkinAsync(Account acc)
        {
            var file = Pickers.PickFile("选择离线皮肤", "皮肤图片|*.png|所有文件|*.*");
            if (string.IsNullOrEmpty(file)) return;
            var model = await Dialogs.Choose("皮肤模型", "这个皮肤是粗手臂还是细手臂？", new[] { "Steve（粗手臂）", "Alex（细手臂）" });
            if (model < 0) return;
            var error = OfflineSkin.Save(acc, file, model == 1);
            if (error != null) { await Dialogs.Alert("皮肤没有保存", error); return; }
            Dialogs.Toast("离线皮肤已保存，启动游戏时会自动生成资源包", MainWindow.ToastKind.Ok);
        }

        /// <summary>按正版 ID / UUID 从 Mojang 拉取皮肤，先预览再保存</summary>
        static async Task FetchMojangSkinAsync(Account acc)
        {
            var input = await Dialogs.Prompt("从 Mojang 获取皮肤", "正版 ID（如 Notch）或 32 位 UUID：", "", "Notch");
            if (string.IsNullOrWhiteSpace(input)) return;

            Dialogs.Toast("正在向 Mojang 查询皮肤…");
            MojangSkin skin;
            try
            {
                skin = await MojangSkins.FetchAsync(input, CancellationToken.None);
            }
            catch (AuthException ex) { await Dialogs.Alert("没有获取到皮肤", ex.Message); return; }
            catch (Exception ex)
            {
                Log.Warn("从 Mojang 获取皮肤失败：" + ex);
                await Dialogs.Alert("没有获取到皮肤", "连接 Mojang 失败：" + ex.Message);
                return;
            }

            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(new Image
            {
                Source = Skins.RenderHead(skin.Png, 96),
                Width = 96,
                Height = 96,
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Top,
            });
            var info = new StackPanel { MaxWidth = 290 };
            info.Children.Add(new TextBlock { Text = skin.Name, FontWeight = FontWeights.SemiBold, FontSize = 15 });
            info.Children.Add(new TextBlock
            {
                Text = (skin.Slim ? "Alex（细手臂）" : "Steve（粗手臂）") + (string.IsNullOrEmpty(skin.CapeUrl) ? "" : " · 带披风"),
                Style = S("Sub"),
                Margin = new Thickness(0, 4, 0, 0),
            });
            info.Children.Add(new TextBlock { Text = "UUID " + AccountUtil.Dashed(skin.Uuid), Style = S("Sub") });
            info.Children.Add(new TextBlock
            {
                Text = "皮肤会保存到本地，只替换离线游戏里的默认模型；不会上传，服务器下发的皮肤仍然优先。",
                Style = S("Sub"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0),
            });
            panel.Children.Add(info);

            if (await Dialogs.ShowAsync("使用这个皮肤？", panel, new[] { "取消", "使用" }, primary: 1, width: 500) != 1) return;
            var error = OfflineSkin.SaveBytes(acc, skin.Png, skin.Slim, "Mojang · " + skin.Name);
            if (error != null) { await Dialogs.Alert("皮肤没有保存", error); return; }
            Dialogs.Toast($"已保存 {skin.Name} 的皮肤，启动游戏时会自动生成资源包", MainWindow.ToastKind.Ok);
        }

        static void CloseTop()
        {
            if (MainWindow.Current.DialogHost.Content is FrameworkElement fe) MainWindow.Current.CloseDialogContent(fe);
        }
    }
}
