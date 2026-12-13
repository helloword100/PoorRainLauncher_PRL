using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PRL.Core;

namespace PRL.Accounts
{
    /// <summary>从 Mojang 公开接口取到的一个正版皮肤</summary>
    public class MojangSkin
    {
        /// <summary>32 位十六进制，无横线</summary>
        public string Uuid { get; set; }
        public string Name { get; set; }
        public string SkinUrl { get; set; }
        public string CapeUrl { get; set; }
        /// <summary>true = Alex 细手臂，false = Steve 粗手臂</summary>
        public bool Slim { get; set; }
        /// <summary>皮肤 PNG 原始数据</summary>
        public byte[] Png { get; set; }
    }

    /// <summary>
    /// 按正版 ID 或 UUID 从 Mojang 拉取皮肤：
    /// 名字 → UUID（minecraftservices 查询，失败时退回 api.mojang.com）→ 会话服务器档案 →
    /// textures 属性（Base64 JSON）里的 SKIN 地址 → 下载 PNG。
    /// 只读取公开数据，不需要登录，也不会上传任何东西。
    /// </summary>
    public static class MojangSkins
    {
        const string LookupService = "https://api.minecraftservices.com/minecraft/profile/lookup/name/";
        const string LookupLegacy = "https://api.mojang.com/users/profiles/minecraft/";
        const string SessionServer = "https://sessionserver.mojang.com/session/minecraft/profile/";

        /// <summary>输入是不是 UUID（带不带横线都行）</summary>
        public static bool IsUuid(string input)
        {
            var s = (input ?? "").Trim().Replace("-", "");
            if (!AccountUtil.IsHex32(s)) return false;
            // 纯数字/纯字母的名字也可能刚好 32 位，但 32 位十六进制几乎只可能是 UUID
            return true;
        }

        /// <summary>查名字拿 UUID；返回 null 表示这个名字不存在</summary>
        public static async Task<(string uuid, string name)> LookupAsync(string name, CancellationToken ct)
        {
            var q = Uri.EscapeDataString((name ?? "").Trim());
            if (q.Length == 0) return (null, null);
            foreach (var url in new[] { LookupService + q, LookupLegacy + q })
            {
                try
                {
                    var node = await Http.GetJsonAsync(url, ct, null, mirror: false, timeoutSec: 15).ConfigureAwait(false);
                    var id = AccountUtil.NormalizeUuid(node["id"].Str);
                    if (!AccountUtil.IsHex32(id)) continue;
                    var nick = node["name"].Str;
                    return (id, string.IsNullOrWhiteSpace(nick) ? (name ?? "").Trim() : nick);
                }
                catch (HttpStatusException ex) when (ex.Status == 404 || ex.Status == 400)
                {
                    Log.Info($"Mojang 找不到正版 ID {name}（{url}）");
                }
            }
            return (null, null);
        }

        /// <summary>按正版 ID / UUID 取皮肤。找不到或没有皮肤时抛出可直接展示的中文异常。</summary>
        public static async Task<MojangSkin> FetchAsync(string input, CancellationToken ct)
        {
            var q = (input ?? "").Trim();
            if (q.Length == 0) throw new AuthException("请输入正版 ID 或 UUID");

            string uuid, name = null;
            if (IsUuid(q)) uuid = AccountUtil.NormalizeUuid(q);
            else
            {
                var found = await LookupAsync(q, ct).ConfigureAwait(false);
                if (found.uuid == null)
                    throw new AuthException($"Mojang 里没有找到正版 ID「{q}」。\n确认拼写正确（正版 ID 区分大小写），或者直接填 32 位 UUID。");
                uuid = found.uuid;
                name = found.name;
            }

            JNode profile;
            try
            {
                profile = await Http.GetJsonAsync(SessionServer + uuid, ct, null, mirror: false, timeoutSec: 15).ConfigureAwait(false);
            }
            catch (HttpStatusException ex) when (ex.Status == 404 || ex.Status == 204)
            {
                throw new AuthException("Mojang 会话服务器里没有这个 UUID 的档案，可能填错了。");
            }
            catch (HttpStatusException ex) when (ex.Status == 429)
            {
                throw new AuthException("Mojang 接口被查得太频繁了，等几十秒再试。");
            }

            var skin = ParseProfile(profile);
            if (skin == null || string.IsNullOrEmpty(skin.SkinUrl))
                throw new AuthException($"{skin?.Name ?? name ?? q} 没有设置皮肤（用的是默认皮肤），没有可以下载的内容。");
            if (string.IsNullOrEmpty(skin.Uuid)) skin.Uuid = uuid;
            if (string.IsNullOrEmpty(skin.Name)) skin.Name = name ?? q;

            var url = skin.SkinUrl;
            if (url.StartsWith("http://textures.minecraft.net/", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url.Substring("http://".Length);

            skin.Png = await DownloadAsync(url, ct).ConfigureAwait(false);
            if (Skins.RenderHead(skin.Png, 64) == null)
                throw new AuthException("Mojang 返回的皮肤图片无法识别。");
            Log.Info($"已从 Mojang 获取 {skin.Name} 的皮肤（{(skin.Slim ? "Alex" : "Steve")}，{skin.Png.Length} 字节）");
            return skin;
        }

        /// <summary>解析会话服务器档案里的 textures 属性；没有皮肤时返回的对象 SkinUrl 为空</summary>
        public static MojangSkin ParseProfile(JNode profile)
        {
            if (profile == null || !profile.IsObj) return null;
            var result = new MojangSkin
            {
                Uuid = AccountUtil.NormalizeUuid(profile["id"].Str),
                Name = profile["name"].Str,
            };
            foreach (var prop in profile["properties"])
            {
                if (prop["name"].Str != "textures") continue;
                var b64 = prop["value"].Str;
                if (string.IsNullOrEmpty(b64)) continue;
                JNode tex;
                try { tex = JNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b64))); }
                catch (Exception ex) { Log.Warn("textures 属性解析失败：" + AccountUtil.Short(ex)); continue; }
                var textures = tex["textures"];
                var skinNode = textures["SKIN"];
                result.SkinUrl = skinNode["url"].Str;
                result.Slim = string.Equals(skinNode["metadata"]["model"].Str, "slim", StringComparison.OrdinalIgnoreCase);
                result.CapeUrl = textures["CAPE"]["url"].Str;
                break;
            }
            return result;
        }

        static async Task<byte[]> DownloadAsync(string url, CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(20));
                using (var resp = await Http.Client.GetAsync(url, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        throw new AuthException($"皮肤文件下载失败（HTTP {(int)resp.StatusCode}）。");
                    var data = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    if (data.Length == 0) throw new AuthException("皮肤文件是空的。");
                    if (data.Length > 4 * 1024 * 1024) throw new AuthException("皮肤文件过大（超过 4 MB）。");
                    return data;
                }
            }
        }
    }
}
