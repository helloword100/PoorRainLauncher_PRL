using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using PRL.Core;
using PRL.Game;

namespace PRL.UI.Pages
{
    public class ServerItem : INotifyPropertyChanged
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public string Note { get; set; }

        string _motd = "";
        string _version = "";
        string _playersText = "—";
        string _latencyText = "未检测";
        bool _online;
        int _onlinePlayers, _maxPlayers, _latency;
        Brush _statusBrush = Brushes.Gray;
        ImageSource _favicon;
        string _error;
        DateTime _checkedAt;

        public string Motd { get => _motd; set { _motd = value ?? ""; OnPropertyChanged(nameof(Motd)); OnPropertyChanged(nameof(MotdShort)); } }
        public string Version { get => _version; set { _version = value ?? ""; OnPropertyChanged(nameof(Version)); } }
        public string PlayersText { get => _playersText; set { _playersText = value; OnPropertyChanged(nameof(PlayersText)); } }
        public string LatencyText { get => _latencyText; set { _latencyText = value; OnPropertyChanged(nameof(LatencyText)); } }
        public bool Online { get => _online; set { _online = value; OnPropertyChanged(nameof(Online)); } }
        public int OnlinePlayers { get => _onlinePlayers; set { _onlinePlayers = value; OnPropertyChanged(nameof(OnlinePlayers)); } }
        public int MaxPlayers { get => _maxPlayers; set { _maxPlayers = value; OnPropertyChanged(nameof(MaxPlayers)); } }
        public int Latency { get => _latency; set { _latency = value; OnPropertyChanged(nameof(Latency)); } }
        public Brush StatusBrush { get => _statusBrush; set { _statusBrush = value; OnPropertyChanged(nameof(StatusBrush)); } }
        public ImageSource Favicon { get => _favicon; set { _favicon = value; OnPropertyChanged(nameof(Favicon)); } }
        public string Error { get => _error; set { _error = value ?? ""; OnPropertyChanged(nameof(Error)); } }
        public DateTime CheckedAt { get => _checkedAt; set { _checkedAt = value; OnPropertyChanged(nameof(CheckedAt)); } }

        public string MotdShort
        {
            get
            {
                var s = (Motd ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (string.IsNullOrEmpty(s)) s = "还没有读取到 MOTD";
                return s.Length > 48 ? s.Substring(0, 47) + "…" : s;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class LinkPage : UserControl, IPage
    {
        readonly ObservableCollection<ServerItem> _servers = new ObservableCollection<ServerItem>();
        ICollectionView _view;
        ServerItem _selected;
        bool _loaded;
        bool _busy;

        public LinkPage()
        {
            InitializeComponent();
            _view = CollectionViewSource.GetDefaultView(_servers);
            _view.Filter = FilterServer;
            ServerList.ItemsSource = _view;
            EmptyServers.Visibility = Visibility.Visible;
            UpdateRoomStatus();
        }

        public void OnShown()
        {
            if (!_loaded) LoadServers();
            UpdateDetail();
            UpdateRoomStatus();
        }

        // ---------- EasyTier 联机房间 ----------
        async Task<bool> EnsureModuleAsync()
        {
            if (EasyTierManager.IsInstalled) return true;
            var tcs = new TaskCompletionSource<bool>();
            TaskManager.Start("准备联机模块", async t =>
            {
                try { await EasyTierManager.EnsureAsync(t); tcs.TrySetResult(true); }
                catch (Exception ex) { tcs.TrySetException(ex); throw; }
            });
            MainWindow.Current.ToggleTasks(true);
            try { await tcs.Task; return true; }
            catch (Exception ex)
            {
                await Dialogs.Alert("联机模块不可用", ex.GetBaseException().Message);
                return false;
            }
        }

        async void CreateRoom_Click(object sender, RoutedEventArgs e)
        {
            if (EasyTierManager.IsActive)
            {
                await Dialogs.Alert("房间正在运行", "先结束当前房间，再创建新房间。");
                return;
            }
            var portText = await Dialogs.Prompt("创建联机房间",
                "先在 Minecraft 单人游戏里按 Esc → 对局域网开放，然后把端口填到这里。",
                "25565", "例如 54321");
            if (portText == null) return;
            if (!int.TryParse(portText.Trim(), out var port) || port < 1024 || port > 65535)
            {
                await Dialogs.Alert("端口不对", "请输入 1024–65535 之间的端口号。");
                return;
            }
            if (!await EnsureModuleAsync()) return;

            Dialogs.Toast("正在创建联机房间…");
            try
            {
                var room = await EasyTierManager.StartHostAsync(port);
                var code = EasyTierManager.InviteCode(room);
                try { Clipboard.SetText(code); } catch { }
                UpdateRoomStatus();

                var panel = new StackPanel { Width = 440 };
                panel.Children.Add(new TextBlock { Text = "房间已创建。邀请码已复制到剪贴板：", Style = (Style)FindResource("Body") });
                panel.Children.Add(new TextBox
                {
                    Text = code, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas"),
                    FontSize = 11, Margin = new Thickness(0, 8, 0, 8), MaxHeight = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                });
                panel.Children.Add(new TextBlock { Text = "把邀请码发给朋友。朋友在“联机 → 加入房间”粘贴即可。\n邀请码包含房间密钥，请不要公开转发或截图。\n房间会一直运行，直到你点“结束房间”或关闭启动器。", Style = (Style)FindResource("Sub") });
                var r = await Dialogs.ShowAsync("联机房间", panel, new[] { "关闭房间", "完成" }, primary: 1, width: 500);
                if (r == 0) EasyTierManager.Stop();
                UpdateRoomStatus();
            }
            catch (Exception ex)
            {
                EasyTierManager.Stop();
                UpdateRoomStatus();
                await Dialogs.Alert("创建房间失败", ex.Message);
            }
        }

        async void JoinRoom_Click(object sender, RoutedEventArgs e)
        {
            if (EasyTierManager.IsActive &&
                !await Dialogs.Confirm("当前房间还在运行", "加入新房间会结束当前联机房间，确定继续吗？", "继续")) return;
            var codeText = await Dialogs.Prompt("加入联机房间", "粘贴房主发来的邀请码", "", "PRL1-…");
            if (string.IsNullOrWhiteSpace(codeText)) return;
            EasyTierManager.RoomInfo room;
            try { room = EasyTierManager.ParseInviteCode(codeText); }
            catch (Exception ex) { await Dialogs.Alert("邀请码无效", ex.Message); return; }
            if (!await EnsureModuleAsync()) return;

            Dialogs.Toast("正在连接房主…");
            try
            {
                int local = await EasyTierManager.StartJoinAsync(room);
                UpdateRoomStatus();
                var address = "127.0.0.1:" + local;
                var item = _servers.FirstOrDefault(x => string.Equals(x.Address, address, StringComparison.OrdinalIgnoreCase));
                if (item == null)
                {
                    item = new ServerItem { Name = "联机房间 · " + (room.HostId ?? "房主"), Address = address, Note = "EasyTier 房间" };
                    _servers.Add(item);
                    SaveServers();
                    _view.Refresh();
                    ServerCountText.Text = $"{_servers.Count} 个服务器";
                    EmptyServers.Visibility = Visibility.Collapsed;
                }
                ServerList.SelectedItem = item;
                await QueryOneAsync(item);
                Dialogs.Toast("已加入房间，点“加入服务器”启动游戏", MainWindow.ToastKind.Ok);
            }
            catch (Exception ex)
            {
                EasyTierManager.Stop();
                UpdateRoomStatus();
                await Dialogs.Alert("加入房间失败", ex.Message);
            }
        }

        async void StopRoom_Click(object sender, RoutedEventArgs e)
        {
            if (!EasyTierManager.IsActive) return;
            if (!await Dialogs.Confirm("结束联机", "确定结束当前联机房间吗？所有玩家都需要重新加入。", "结束", danger: true)) return;
            EasyTierManager.Stop();
            UpdateRoomStatus();
            Dialogs.Toast("联机房间已结束");
        }

        async void PeerSettings_Click(object sender, RoutedEventArgs e)
        {
            var panel = new StackPanel { Width = 440 };
            panel.Children.Add(new TextBlock { Text = "EasyTier 共享节点（每行一个，tcp:// 或 udp://）", Style = (Style)FindResource("Sub") });
            var box = new TextBox
            {
                Text = string.Join(Environment.NewLine, EasyTierManager.Peers),
                AcceptsReturn = true,
                Height = 90,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 6, 0, 6),
            };
            panel.Children.Add(box);
            panel.Children.Add(new TextBlock
            {
                Text = "房主和加入者必须能连到同一个共享节点。官方公共节点可能变化；也可以填你自己搭建的 EasyTier 公共节点。修改后需要重新创建/加入房间。",
                Style = (Style)FindResource("Sub"),
            });
            if (await Dialogs.ShowAsync("共享节点", panel, new[] { "取消", "保存" }, primary: 1, width: 500) == 1)
            {
                EasyTierManager.SetPeers(box.Text);
                Dialogs.Toast("共享节点已保存");
            }
        }

        void UpdateRoomStatus()
        {
            if (!EasyTierManager.IsActive)
            {
                RoomBadge.Text = "未创建";
                RoomStatus.Text = "用 EasyTier 把单人世界变成房间，朋友输入邀请码即可进服。";
                StopRoomButton.Visibility = Visibility.Collapsed;
                return;
            }
            RoomBadge.Text = EasyTierManager.IsHost ? "房主" : "已加入";
            StopRoomButton.Visibility = Visibility.Visible;
            if (EasyTierManager.IsHost)
                RoomStatus.Text = "房间运行中 · 房主局域网端口 " + EasyTierManager.CurrentRoom?.GamePort;
            else
                RoomStatus.Text = "已连接房主 · 本地进服地址 127.0.0.1:" + EasyTierManager.LocalPort;
        }

        bool FilterServer(object o)
        {
            var s = o as ServerItem;
            if (s == null) return false;
            var q = (SearchBox.Text ?? "").Trim();
            if (q.Length == 0) return true;
            return (s.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                || (s.Address ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                || (s.Motd ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                || (s.Note ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void LoadServers()
        {
            _loaded = true;
            _servers.Clear();
            var node = Settings.GetNode("link.servers");
            foreach (var n in node)
            {
                var address = n["address"].Str;
                if (string.IsNullOrWhiteSpace(address)) continue;
                _servers.Add(new ServerItem
                {
                    Name = n["name"].Str ?? address,
                    Address = address,
                    Note = n["note"].Str ?? "",
                    LatencyText = "未检测",
                });
            }
            ServerCountText.Text = $"{_servers.Count} 个服务器";
            EmptyServers.Visibility = _servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_servers.Count > 0)
            {
                ServerList.SelectedIndex = 0;
                _ = PingAllAsync();
            }
            UpdateDetail();
        }

        void SaveServers()
        {
            var arr = JNode.Arr();
            foreach (var s in _servers)
                arr.Add(JNode.Obj()
                    .Set("name", s.Name ?? "")
                    .Set("address", s.Address ?? "")
                    .Set("note", s.Note ?? ""));
            Settings.Set("link.servers", arr);
        }

        void Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            _view?.Refresh();
        }

        async void AddServer_Click(object sender, RoutedEventArgs e)
        {
            var item = new ServerItem { Name = "", Address = "", Note = "" };
            if (!await ShowEditDialog(item, true)) return;
            _servers.Add(item);
            SaveServers();
            _view.Refresh();
            ServerList.SelectedItem = item;
            EmptyServers.Visibility = Visibility.Collapsed;
            ServerCountText.Text = $"{_servers.Count} 个服务器";
            await QueryOneAsync(item);
        }

        async void EditServer_Click(object sender, RoutedEventArgs e)
        {
            var item = ItemOf(sender);
            if (item == null) return;
            if (!await ShowEditDialog(item, false)) return;
            SaveServers();
            _view.Refresh();
            UpdateDetail();
            await QueryOneAsync(item);
        }

        async Task<bool> ShowEditDialog(ServerItem item, bool isNew)
        {
            var name = new TextBox { Text = item.Name ?? "", Margin = new Thickness(0, 0, 0, 10) };
            var address = new TextBox { Text = item.Address ?? "", Margin = new Thickness(0, 0, 0, 10) };
            var note = new TextBox { Text = item.Note ?? "" };
            var panel = new StackPanel { Width = 380 };
            panel.Children.Add(new TextBlock { Text = "名称", Style = (Style)FindResource("Sub") });
            panel.Children.Add(name);
            panel.Children.Add(new TextBlock { Text = "地址（域名或 IP，可带端口，默认 25565）", Style = (Style)FindResource("Sub") });
            panel.Children.Add(address);
            panel.Children.Add(new TextBlock { Text = "备注（可选）", Style = (Style)FindResource("Sub") });
            panel.Children.Add(note);
            panel.Children.Add(new TextBlock
            {
                Text = "示例：mc.example.com:25565 或 [::1]:25565",
                Style = (Style)FindResource("Sub"),
                Margin = new Thickness(0, 8, 0, 0),
            });
            name.Loaded += (s, e) => name.Focus();
            var r = await Dialogs.ShowAsync(isNew ? "添加服务器" : "编辑服务器", panel, new[] { "取消", "保存" }, primary: 1);
            if (r != 1) return false;

            if (!ServerPing.TryParseAddress(address.Text, out var host, out var port))
            {
                await Dialogs.Alert("地址不对", "请输入服务器域名或 IP，例如 mc.example.com 或 127.0.0.1:25565。");
                return false;
            }
            var normalized = ServerPing.NormalizeAddress(host, port);
            if (_servers.Any(x => !ReferenceEquals(x, item) && string.Equals(x.Address, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                await Dialogs.Alert("已经添加过了", "这个服务器地址已经在列表里了。");
                return false;
            }
            item.Address = normalized;
            item.Name = string.IsNullOrWhiteSpace(name.Text) ? host : name.Text.Trim();
            item.Note = note.Text.Trim();
            return true;
        }

        static ServerItem ItemOf(object sender)
        {
            var fe = sender as FrameworkElement;
            if (fe?.DataContext is ServerItem item) return item;
            return null;
        }

        void ServerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selected = ServerList.SelectedItem as ServerItem;
            UpdateDetail();
            if (_selected != null && _selected.CheckedAt == default(DateTime)) _ = QueryOneAsync(_selected);
        }

        void ServerList_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_selected != null && !_busy) JoinServer_Click(sender, e);
        }

        void UpdateDetail()
        {
            if (_selected == null)
            {
                DetailPanel.Visibility = Visibility.Collapsed;
                EmptyDetail.Visibility = Visibility.Visible;
                return;
            }
            EmptyDetail.Visibility = Visibility.Collapsed;
            DetailPanel.Visibility = Visibility.Visible;

            ServerName.Text = string.IsNullOrWhiteSpace(_selected.Name) ? _selected.Address : _selected.Name;
            ServerAddress.Text = _selected.Address;
            ServerAddressDetail.Text = _selected.Address;
            ServerMotd.Text = string.IsNullOrEmpty(_selected.Motd) ? "还没有读取到服务器描述" : _selected.Motd;
            ServerDetailMotd.Text = string.IsNullOrEmpty(_selected.Motd) ? "还没有读取到服务器描述。" : _selected.Motd;
            ServerNote.Text = string.IsNullOrWhiteSpace(_selected.Note) ? "—" : _selected.Note;
            ServerCheckedAt.Text = _selected.CheckedAt == default(DateTime) ? "" : _selected.CheckedAt.ToString("HH:mm:ss") + " 检测";

            StatStatus.Text = _selected.Online ? "在线" : (_selected.CheckedAt == default(DateTime) ? "—" : "离线");
            StatPlayers.Text = _selected.PlayersText;
            StatLatency.Text = _selected.LatencyText;
            var versionText = string.IsNullOrEmpty(_selected.Version) ? "—" : _selected.Version;
            StatVersion.Text = versionText.Length > 16 ? versionText.Substring(0, 15) + "…" : versionText;
            StatVersion.ToolTip = versionText;
            ServerStatusText.Text = _selected.Online ? "在线" : (_selected.CheckedAt == default(DateTime) ? "未检测" : "离线");
            ServerStatusDot.Fill = _selected.StatusBrush;
            QueryError.Text = _selected.Online
                ? "选一个版本，点加入服务器即可自动补全文件并直接进服。"
                : (string.IsNullOrEmpty(_selected.Error) ? "点“刷新状态”读取服务器信息。" : _selected.Error);

            ServerFavicon.Source = _selected.Favicon;
            FaviconFallback.Visibility = _selected.Favicon == null ? Visibility.Visible : Visibility.Collapsed;

            var inst = LaunchPage.SelectedInstance();
            SelectedVersionText.Text = inst == null ? "启动版本：未选择（去下载一个版本）" : "启动版本：" + inst.Id;
        }

        async Task QueryOneAsync(ServerItem item)
        {
            if (item == null) return;
            item.LatencyText = "…";
            item.StatusBrush = BrushOf("#9AA7B8");
            if (ReferenceEquals(item, _selected)) UpdateDetail();
            ServerStatus st;
            try { st = await ServerPing.QueryAsync(item.Address); }
            catch (Exception ex) { st = new ServerStatus { Error = ex.Message }; }

            item.Online = st.Online;
            item.Error = st.Error ?? "";
            item.Motd = st.Motd;
            item.Version = st.Version;
            item.OnlinePlayers = st.OnlinePlayers;
            item.MaxPlayers = st.MaxPlayers;
            item.Latency = st.Latency;
            item.PlayersText = st.Online ? $"{st.OnlinePlayers}/{st.MaxPlayers}" : "—";
            item.LatencyText = st.Online ? (st.Latency + " ms") : "离线";
            item.CheckedAt = DateTime.Now;
            item.StatusBrush = BrushOf(st.Online ? (st.Latency < 130 ? "#22A06B" : st.Latency < 260 ? "#E08A00" : "#E5484D") : "#B44040");
            if (!string.IsNullOrEmpty(st.FaviconData))
            {
                try
                {
                    var b64 = st.FaviconData;
                    int comma = b64.IndexOf(',');
                    if (b64.StartsWith("data:image", StringComparison.OrdinalIgnoreCase) && comma > 0) b64 = b64.Substring(comma + 1);
                    item.Favicon = UI.Theme.LoadImage(Convert.FromBase64String(b64), 64);
                }
                catch { }
            }
            if (ReferenceEquals(item, _selected)) UpdateDetail();
        }

        async Task PingAllAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                var gate = new SemaphoreSlim(4);
                var tasks = _servers.Select(async s =>
                {
                    await gate.WaitAsync();
                    try { await QueryOneAsync(s); }
                    finally { gate.Release(); }
                }).ToList();
                await Task.WhenAll(tasks);
            }
            catch (Exception ex) { Log.Warn("批量刷新服务器失败：" + ex.Message); }
            finally { _busy = false; }
        }

        async void PingServer_Click(object sender, RoutedEventArgs e)
        {
            var item = ItemOf(sender) ?? _selected;
            if (item != null) await QueryOneAsync(item);
        }

        async void ScanLan_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) { Dialogs.Toast("正在扫描，稍等一下"); return; }
            ScanButton.IsEnabled = false;
            ScanButton.Content = "扫描中…";
            try
            {
                Dialogs.Toast("正在监听局域网广播，最多 3 秒…");
                var list = await ServerPing.ScanLanAsync(3);
                int added = 0;
                foreach (var lan in list)
                {
                    if (_servers.Any(x => string.Equals(x.Address, lan.Address, StringComparison.OrdinalIgnoreCase))) continue;
                    var item = new ServerItem { Name = lan.Name, Address = lan.Address, Note = "局域网自动发现" };
                    _servers.Add(item);
                    added++;
                    if (_servers.Count == 1) ServerList.SelectedItem = item;
                }
                if (added > 0)
                {
                    SaveServers();
                    _view.Refresh();
                    EmptyServers.Visibility = Visibility.Collapsed;
                    ServerCountText.Text = $"{_servers.Count} 个服务器";
                    Dialogs.Toast($"发现 {added} 个局域网世界", MainWindow.ToastKind.Ok);
                    _ = PingAllAsync();
                }
                else Dialogs.Toast("没有发现局域网世界。确认游戏里已经“对局域网开放”，并允许启动器访问网络。");
            }
            catch (Exception ex) { Dialogs.Toast("扫描失败：" + ex.Message, MainWindow.ToastKind.Error); }
            finally
            {
                ScanButton.IsEnabled = true;
                ScanButton.Content = "扫描局域网";
            }
        }

        void JoinServer_Click(object sender, RoutedEventArgs e)
        {
            var item = ItemOf(sender) ?? _selected;
            if (item == null) return;
            var inst = LaunchPage.SelectedInstance();
            if (inst == null)
            {
                Dialogs.Toast("先在启动页选择或安装一个版本");
                MainWindow.Current.GoTab("download");
                return;
            }
            MainWindow.Current.GoTab("launch");
            _ = MainWindow.Current.LaunchPage.LaunchAsync(inst, item.Address);
        }

        async void DeleteServer_Click(object sender, RoutedEventArgs e)
        {
            var item = ItemOf(sender) ?? _selected;
            if (item == null) return;
            if (!await Dialogs.Confirm("删除服务器", $"从列表里移除“{item.Name}”？", "删除", danger: true)) return;
            _servers.Remove(item);
            SaveServers();
            _view.Refresh();
            ServerCountText.Text = $"{_servers.Count} 个服务器";
            if (_servers.Count == 0) EmptyServers.Visibility = Visibility.Visible;
            UpdateDetail();
        }

        void CopyServer_Click(object sender, RoutedEventArgs e)
        {
            var item = ItemOf(sender) ?? _selected;
            if (item == null) return;
            try { Clipboard.SetText(item.Address); Dialogs.Toast("地址已复制：" + item.Address, MainWindow.ToastKind.Ok); }
            catch (Exception ex) { Dialogs.Toast("复制失败：" + ex.Message, MainWindow.ToastKind.Error); }
        }

        void VersionSettings_Click(object sender, RoutedEventArgs e)
        {
            var inst = LaunchPage.SelectedInstance();
            if (inst == null) { Dialogs.Toast("先在启动页选择或安装一个版本"); return; }
            MainWindow.Current.Push(new InstancePage(inst));
        }

        void GoDownload_Click(object sender, RoutedEventArgs e) => MainWindow.Current.GoTab("download");

        static Brush BrushOf(string hex)
        {
            try
            {
                var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                b.Freeze();
                return b;
            }
            catch { return Brushes.Gray; }
        }
    }
}
