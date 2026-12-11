using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PRL.Core
{
    /// <summary>
    /// PCL 风格联机房间：按需下载 EasyTier，房主把 Minecraft 局域网端口映射到虚拟网络，
    /// 加入者在本机开一个本地端口转发到房主。使用 no-tun + smoltcp，普通权限也能跑。
    /// </summary>
    public static class EasyTierManager
    {
        public const string ModuleVersion = "2.6.4";

        public static readonly string[] DefaultPeers =
        {
            "tcp://mc1.easytier.cn:55558",
            "tcp://mc1.easytier.cn:11010",
            "udp://mc1.easytier.cn:11010",
        };

        public class RoomInfo
        {
            public int Version { get; set; } = 1;
            public string NetworkName { get; set; }
            public string NetworkSecret { get; set; }
            public int GamePort { get; set; }
            public List<string> Peers { get; set; } = new List<string>();
            public string HostId { get; set; }
        }

        public static bool IsInstalled =>
            File.Exists(Path.Combine(ModuleDir, "easytier-core.exe")) &&
            File.Exists(Path.Combine(ModuleDir, "wintun.dll"));

        public static bool IsActive => Current != null && !Current.HasExited;
        public static bool IsHost { get; private set; }
        public static RoomInfo CurrentRoom { get; private set; }
        public static int LocalPort { get; private set; }
        public static string LastError { get; private set; }

        static Process Current;
        static readonly object Gate = new object();

        public static string ModuleDir => Path.Combine(Paths.Tools, "easytier", ModuleVersion);

        public static List<string> Peers
        {
            get
            {
                var raw = Settings.Get("link.peers", string.Join("\n", DefaultPeers));
                var list = raw.Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return list.Count > 0 ? list : DefaultPeers.ToList();
            }
        }

        public static void SetPeers(string text) => Settings.Set("link.peers", text ?? "");

        // ---------- 内置模块释放（不再联网下载） ----------
        public static async Task EnsureAsync(LauncherTask task = null)
        {
            if (IsInstalled) return;
            task?.Report(0.05, "联机模块：释放内置文件…");
            await Task.Run(() =>
            {
                Directory.CreateDirectory(ModuleDir);
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var stream = asm.GetManifestResourceStream("PRL.Embedded.EasyTier.zip"))
                {
                    if (stream == null) throw new InvalidOperationException("PRL 里没有内置 EasyTier 联机模块");
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        foreach (var entry in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            var name = Path.GetFileName(entry.Name);
                            if (!new[] { "easytier-core.exe", "wintun.dll", "Packet.dll", "WinDivert64.sys" }
                                .Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                            entry.ExtractToFile(Path.Combine(ModuleDir, name), true);
                        }
                    }
                }
                if (!File.Exists(Path.Combine(ModuleDir, "easytier-core.exe")))
                    throw new InvalidOperationException("内置 EasyTier 模块释放不完整，请重新下载 PRL");
            }).ConfigureAwait(false);
            task?.Report(1, "联机模块：就绪");
        }

        // ---------- 创建 / 加入 ----------
        public static async Task<RoomInfo> StartHostAsync(int gamePort, Action<string> log = null)
        {
            await EnsureAsync().ConfigureAwait(false);
            Stop();
            int listener = FreePort(), rpc = FreePort();
            var room = new RoomInfo
            {
                NetworkName = "prl-" + RandomHex(8),
                NetworkSecret = RandomHex(16),
                GamePort = gamePort,
                Peers = Peers,
                HostId = RandomHex(6),
            };
            var args = BaseArgs(room, listener, rpc, "10.0.0.1", "PRL-Server-" + room.HostId);
            args.Add("--tcp-whitelist=" + gamePort);
            args.Add("--udp-whitelist=" + gamePort);
            lock (Gate)
            {
                IsHost = true;
                CurrentRoom = room;
                LocalPort = 0;
                LastError = null;
            }
            StartCore(args, log);
            await Task.Delay(1000).ConfigureAwait(false);
            if (Current == null || Current.HasExited)
                throw new Exception("联机模块启动失败：\n" + LastError);
            return room;
        }

        public static async Task<int> StartJoinAsync(RoomInfo room, Action<string> log = null)
        {
            await EnsureAsync().ConfigureAwait(false);
            if (room == null || string.IsNullOrWhiteSpace(room.NetworkName)) throw new Exception("邀请码无效");
            Stop();
            int listener = FreePort(), rpc = FreePort();
            int local = FreePort();
            // 加入者不再随机挑 10.114.114.x：DHCP 会自动分配并处理冲突，避免多人房间撞 IP。
            var args = BaseArgs(room, listener, rpc, null, "PRL-Client-" + RandomHex(6));
            args.Add("--dhcp");
            args.Add("true");
            args.Add("--tcp-whitelist=0");
            args.Add("--udp-whitelist=0");
            args.Add("--port-forward=tcp://127.0.0.1:" + local + "/10.0.0.1:" + room.GamePort);
            args.Add("--port-forward=udp://127.0.0.1:" + local + "/10.0.0.1:" + room.GamePort);
            lock (Gate)
            {
                IsHost = false;
                CurrentRoom = room;
                LocalPort = local;
                LastError = null;
            }
            StartCore(args, log);
            // 端口转发只有等虚拟网络连上房主后才会可连接
            for (int i = 0; i < 60; i++)
            {
                if (Current == null || Current.HasExited) throw new Exception("联机模块启动失败：\n" + LastError);
                if (CanConnect(local)) return local;
                await Task.Delay(500).ConfigureAwait(false);
            }
            Stop();
            throw new Exception("连接房主超时。可能原因：\n• 房主已关闭房间\n• 邀请码已过期\n• 共享节点不可用，双方需要在设置里使用同一个共享节点");
        }

        static List<string> BaseArgs(RoomInfo room, int listener, int rpc, string ip, string hostName)
        {
            var args = new List<string>();
            if (!string.IsNullOrEmpty(ip))
            {
                args.Add("-i");
                args.Add(ip);
            }
            args.AddRange(new[]
            {
                "--network-name=" + room.NetworkName,
                "--network-secret=" + room.NetworkSecret,
                "--listeners", "tcp://0.0.0.0:" + listener,
                "--rpc-portal", rpc.ToString(),
                "--hostname=" + hostName,
                "--no-tun", "true",
                "--use-smoltcp", "true",
                "--private-mode", "true",
                "--latency-first", "true",
            });
            foreach (var peer in room.Peers ?? new List<string>())
            {
                args.Add("-p");
                args.Add(peer);
            }
            return args;
        }

        static void StartCore(List<string> args, Action<string> log)
        {
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(ModuleDir, "easytier-core.exe"),
                Arguments = string.Join(" ", args.Select(Quote)),
                WorkingDirectory = ModuleDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) { log?.Invoke(e.Data); Log.Info("[EasyTier] " + e.Data); } };
            p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) { LastError = e.Data; log?.Invoke(e.Data); Log.Warn("[EasyTier] " + e.Data); } };
            p.Exited += (s, e) => { try { Log.Warn("联机模块已退出，代码 " + p.ExitCode); } catch { } };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            lock (Gate) Current = p;
        }

        public static void Stop()
        {
            lock (Gate)
            {
                try
                {
                    if (Current != null && !Current.HasExited) Current.Kill();
                }
                catch { }
                try { Current?.Dispose(); } catch { }
                Current = null;
                IsHost = false;
                CurrentRoom = null;
                LocalPort = 0;
            }
        }

        static string Quote(string s) => s.IndexOf(' ') >= 0 || s.IndexOf('"') >= 0 ? "\"" + s.Replace("\"", "\\\"") + "\"" : s;

        static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        static bool CanConnect(int port)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var t = c.ConnectAsync(IPAddress.Loopback, port);
                    return t.Wait(300) && c.Connected;
                }
            }
            catch { return false; }
        }

        static string RandomHex(int bytes)
        {
            var b = new byte[bytes];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(b);
            return string.Concat(b.Select(x => x.ToString("x2")));
        }

        // ---------- 邀请码 ----------
        public static string InviteCode(RoomInfo room)
        {
            var json = JNode.Obj()
                .Set("v", room.Version)
                .Set("n", room.NetworkName)
                .Set("s", room.NetworkSecret)
                .Set("p", room.GamePort)
                .Set("h", room.HostId)
                .Set("peers", JNode.Arr((room.Peers ?? new List<string>()).Select(p => (JNode)p)))
                .ToJson(false);
            return "PRL1-" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static RoomInfo ParseInviteCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new Exception("邀请码为空");
            code = code.Trim();
            int idx = code.IndexOf("PRL1-", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0) code = code.Substring(idx + 5);
            code = code.Replace('-', '+').Replace('_', '/');
            while (code.Length % 4 != 0) code += "=";
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(code));
            var n = JNode.Parse(json);
            var room = new RoomInfo
            {
                Version = n["v"].IntOr(1),
                NetworkName = n["n"].Str,
                NetworkSecret = n["s"].Str,
                GamePort = n["p"].Int,
                HostId = n["h"].Str,
            };
            foreach (var p in n["peers"]) if (p.Str != null) room.Peers.Add(p.Str);
            if (string.IsNullOrWhiteSpace(room.NetworkName) || room.GamePort < 1 || room.GamePort > 65535)
                throw new Exception("邀请码内容不完整");
            return room;
        }
    }
}
