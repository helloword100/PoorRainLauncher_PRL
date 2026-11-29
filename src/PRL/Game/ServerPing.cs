using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PRL.Core;

namespace PRL.Game
{
    public class ServerStatus
    {
        public bool Online { get; set; }
        public string Error { get; set; }
        public string Motd { get; set; } = "";
        public string Version { get; set; } = "";
        public int OnlinePlayers { get; set; }
        public int MaxPlayers { get; set; }
        public int Latency { get; set; }
        public string FaviconData { get; set; }
        public DateTime CheckedAt { get; set; } = DateTime.Now;

        public string PlayersText => Online ? $"{OnlinePlayers}/{MaxPlayers}" : "—";
        public string LatencyText => !Online ? "离线" : Latency <= 0 ? "—" : Latency + " ms";
    }

    /// <summary>Minecraft 服务器列表 ping（Server List Ping 协议）与局域网广播发现。</summary>
    public static class ServerPing
    {
        public class LanServer
        {
            public string Name { get; set; }
            public string Address { get; set; }
            public string Motd { get; set; }
        }

        public static bool TryParseAddress(string text, out string host, out int port)
        {
            host = null; port = 25565;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (text.StartsWith("["))
            {
                int close = text.IndexOf(']');
                if (close < 0) return false;
                host = text.Substring(1, close - 1);
                if (close + 1 < text.Length && text[close + 1] == ':')
                    int.TryParse(text.Substring(close + 2), out port);
                return !string.IsNullOrWhiteSpace(host);
            }
            int colon = text.LastIndexOf(':');
            if (colon > 0 && text.IndexOf(':') == colon && int.TryParse(text.Substring(colon + 1), out var p))
            {
                host = text.Substring(0, colon);
                port = p;
            }
            else host = text;
            if (port < 1 || port > 65535) port = 25565;
            return !string.IsNullOrWhiteSpace(host);
        }

        public static string NormalizeAddress(string host, int port) =>
            (host.Contains(":") ? "[" + host + "]" : host) + ":" + port;

        public static async Task<ServerStatus> QueryAsync(string address, int timeoutMs = 4500)
        {
            var status = new ServerStatus();
            if (!TryParseAddress(address, out var host, out var port))
            {
                status.Error = "服务器地址格式不对";
                return status;
            }
            var watch = Stopwatch.StartNew();
            using (var client = new TcpClient())
            using (var cts = new CancellationTokenSource(timeoutMs))
            {
                try
                {
                    var connect = client.ConnectAsync(host, port);
                    var done = await Task.WhenAny(connect, Task.Delay(timeoutMs)).ConfigureAwait(false);
                    if (done != connect) { status.Error = "连接超时"; return status; }
                    await connect.ConfigureAwait(false);
                    client.NoDelay = true;
                    var stream = client.GetStream();

                    using (var ms = new MemoryStream())
                    {
                        WriteVarInt(ms, 0);
                        WriteVarInt(ms, 47);
                        WriteString(ms, host);
                        ms.WriteByte((byte)(port >> 8));
                        ms.WriteByte((byte)(port & 0xFF));
                        WriteVarInt(ms, 1);
                        await SendPacketAsync(stream, ms.ToArray()).ConfigureAwait(false);
                    }
                    await SendPacketAsync(stream, new byte[] { 0 }).ConfigureAwait(false);
                    var payload = await ReadPacketAsync(stream, cts.Token).ConfigureAwait(false);
                    if (payload == null || payload.Length < 2) { status.Error = "服务器没有返回状态"; return status; }

                    int offset = 0;
                    int packetId = ReadVarInt(payload, ref offset);
                    if (packetId != 0) { status.Error = "服务器返回了意外的数据包"; return status; }
                    var json = ReadString(payload, ref offset);
                    status.Latency = (int)watch.ElapsedMilliseconds;
                    var node = JNode.Parse(json);
                    status.Online = true;
                    status.Version = node["version"]["name"].Str ?? "";
                    status.OnlinePlayers = node["players"]["online"].IsNull ? 0 : node["players"]["online"].Int;
                    status.MaxPlayers = node["players"]["max"].IsNull ? 0 : node["players"]["max"].Int;
                    status.Motd = FlattenDescription(node["description"]);
                    status.FaviconData = node["favicon"].Str;
                    return status;
                }
                catch (Exception ex)
                {
                    status.Error = Friendly(ex);
                    status.Latency = (int)watch.ElapsedMilliseconds;
                    return status;
                }
            }
        }

        static string FlattenDescription(JNode n)
        {
            if (n == null || n.IsNull) return "";
            if (n.IsStr) return System.Text.RegularExpressions.Regex.Replace(n.Str, "§.", "").Trim();
            var sb = new StringBuilder();
            var text = n["text"].Str;
            if (!string.IsNullOrEmpty(text)) sb.Append(text);
            foreach (var part in n["extra"]) sb.Append(FlattenDescription(part));
            var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "§.", "").Replace("\r", "").Trim();
            return string.IsNullOrWhiteSpace(s) ? n.ToJson(false) : s;
        }

        static string Friendly(Exception ex)
        {
            var e = ex.GetBaseException();
            if (e is SocketException se)
            {
                switch (se.SocketErrorCode)
                {
                    case SocketError.ConnectionRefused: return "服务器没有开放（连接被拒绝）";
                    case SocketError.HostNotFound: return "找不到这个服务器地址";
                    case SocketError.TimedOut: return "连接超时";
                    case SocketError.NetworkUnreachable: return "网络不可达";
                }
            }
            return e.Message;
        }

        static async Task SendPacketAsync(NetworkStream s, byte[] body)
        {
            using (var ms = new MemoryStream())
            {
                WriteVarInt(ms, body.Length);
                ms.Write(body, 0, body.Length);
                var data = ms.ToArray();
                await s.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
            }
        }

        static async Task<byte[]> ReadPacketAsync(NetworkStream s, CancellationToken token)
        {
            int length = await ReadVarIntAsync(s, token).ConfigureAwait(false);
            if (length <= 0 || length > 2 * 1024 * 1024) return null;
            var data = new byte[length];
            int read = 0;
            while (read < length)
            {
                int n = await s.ReadAsync(data, read, length - read, token).ConfigureAwait(false);
                if (n <= 0) return null;
                read += n;
            }
            return data;
        }

        static async Task<int> ReadVarIntAsync(Stream s, CancellationToken token)
        {
            int value = 0, shift = 0;
            var one = new byte[1];
            while (shift < 35)
            {
                int n = await s.ReadAsync(one, 0, 1, token).ConfigureAwait(false);
                if (n <= 0) throw new EndOfStreamException();
                value |= (one[0] & 0x7F) << shift;
                if ((one[0] & 0x80) == 0) return value;
                shift += 7;
            }
            throw new InvalidDataException("VarInt 太长");
        }

        static void WriteVarInt(Stream s, int value)
        {
            unchecked
            {
                while ((value & ~0x7F) != 0)
                {
                    s.WriteByte((byte)((value & 0x7F) | 0x80));
                    value >>= 7;
                }
                s.WriteByte((byte)value);
            }
        }

        static void WriteString(Stream s, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text ?? "");
            WriteVarInt(s, bytes.Length);
            s.Write(bytes, 0, bytes.Length);
        }

        static int ReadVarInt(byte[] data, ref int offset)
        {
            int value = 0, shift = 0;
            while (shift < 35 && offset < data.Length)
            {
                byte b = data[offset++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
                shift += 7;
            }
            throw new InvalidDataException("VarInt 格式错误");
        }

        static string ReadString(byte[] data, ref int offset)
        {
            int len = ReadVarInt(data, ref offset);
            if (len < 0 || offset + len > data.Length) throw new InvalidDataException("字符串越界");
            var s = Encoding.UTF8.GetString(data, offset, len);
            offset += len;
            return s;
        }

        /// <summary>监听 Minecraft 的局域网广播 224.0.2.60:4445，收 3 秒。</summary>
        public static async Task<List<LanServer>> ScanLanAsync(int seconds = 3)
        {
            var found = new List<LanServer>();
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 4445));
                try { udp.JoinMulticastGroup(IPAddress.Parse("224.0.2.60")); } catch { }
                var until = DateTime.UtcNow.AddSeconds(seconds);
                while (DateTime.UtcNow < until)
                {
                    var receive = udp.ReceiveAsync();
                    var done = await Task.WhenAny(receive, Task.Delay(Math.Max(100, (int)(until - DateTime.UtcNow).TotalMilliseconds))).ConfigureAwait(false);
                    if (done != receive) break;
                    var packet = receive.Result;
                    var text = Encoding.UTF8.GetString(packet.Buffer);
                    int motdStart = text.IndexOf("[MOTD]", StringComparison.OrdinalIgnoreCase);
                    int motdEnd = text.IndexOf("[/MOTD]", StringComparison.OrdinalIgnoreCase);
                    int adStart = text.IndexOf("[AD]", StringComparison.OrdinalIgnoreCase);
                    int adEnd = text.IndexOf("[/AD]", StringComparison.OrdinalIgnoreCase);
                    if (adStart < 0 || adEnd <= adStart) continue;
                    var portText = text.Substring(adStart + 4, adEnd - adStart - 4);
                    if (!int.TryParse(portText, out var port) || port < 1 || port > 65535) continue;
                    var host = packet.RemoteEndPoint.Address.ToString();
                    var address = NormalizeAddress(host, port);
                    if (found.Any(x => x.Address == address)) continue;
                    var motd = motdStart >= 0 && motdEnd > motdStart ? text.Substring(motdStart + 6, motdEnd - motdStart - 6).Trim() : "局域网世界";
                    found.Add(new LanServer { Name = motd, Address = address, Motd = motd });
                }
            }
            catch (Exception ex) { Log.Warn("局域网扫描失败：" + ex.Message); }
            finally { try { udp?.Close(); } catch { } }
            return found;
        }
    }
}
