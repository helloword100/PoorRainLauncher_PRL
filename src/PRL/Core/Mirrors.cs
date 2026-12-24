using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace PRL.Core
{
    public class MirrorRule
    {
        /// <summary>game：游戏本体 / 加载器 / Java；mod：社区资源（Modrinth / CurseForge）</summary>
        public string Group { get; set; }
        public string Name { get; set; }
        public string From { get; set; }
        public string To { get; set; }

        public MirrorRule() { }
        public MirrorRule(string group, string name, string from, string to) { Group = group; Name = name; From = from; To = to; }

        public JNode ToJson() => JNode.Obj().Set("group", Group).Set("name", Name).Set("from", From).Set("to", To);
        public static MirrorRule FromJson(JNode n) => new MirrorRule(n["group"].StrOr("game"), n["name"].StrOr("自定义"), n["from"].Str, n["to"].Str);
    }

    /// <summary>
    /// 去中心化下载的核心：每个官方地址都可以映射到任意多个镜像，下载时按设置的顺序逐个尝试，
    /// 失败的主机会被自动降级。镜像表本身可以由用户编辑，也可以随签名更新清单下发。
    /// </summary>
    public static class Mirrors
    {
        public static readonly MirrorRule[] Builtin =
        {
            // BMCLAPI（bangbang93 维护的公益镜像）——长期稳定，排在第一位
            new MirrorRule("game", "BMCLAPI", "https://piston-meta.mojang.com/", "https://bmclapi2.bangbang93.com/"),
            new MirrorRule("game", "BMCLAPI", "https://launchermeta.mojang.com/", "https://bmclapi2.bangbang93.com/"),
            new MirrorRule("game", "BMCLAPI", "https://piston-data.mojang.com/", "https://bmclapi2.bangbang93.com/"),
            new MirrorRule("game", "BMCLAPI", "https://launcher.mojang.com/", "https://bmclapi2.bangbang93.com/"),
            new MirrorRule("game", "BMCLAPI", "https://resources.download.minecraft.net/", "https://bmclapi2.bangbang93.com/assets/"),
            new MirrorRule("game", "BMCLAPI", "https://libraries.minecraft.net/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://maven.minecraftforge.net/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://files.minecraftforge.net/maven/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://maven.neoforged.net/releases/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://meta.fabricmc.net/", "https://bmclapi2.bangbang93.com/fabric-meta/"),
            new MirrorRule("game", "BMCLAPI", "https://maven.fabricmc.net/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://maven.quiltmc.org/repository/release/", "https://bmclapi2.bangbang93.com/maven/"),
            new MirrorRule("game", "BMCLAPI", "https://authlib-injector.yushi.moe/", "https://bmclapi2.bangbang93.com/mirrors/authlib-injector/"),
            // 人民镜像 / 光速镜像（mirror.hkmc.online，社区维护）：时好时坏（会返回 GitHub Pages 404 或 502），
            // 所以排在 BMCLAPI 后面；探测失败或连续失败的会被自动降级到官方源之后
            new MirrorRule("game", "人民镜像", "https://piston-meta.mojang.com/", "https://mirror.hkmc.online/"),
            new MirrorRule("game", "人民镜像", "https://launchermeta.mojang.com/", "https://mirror.hkmc.online/"),
            new MirrorRule("game", "人民镜像", "https://piston-data.mojang.com/", "https://mirror.hkmc.online/"),
            new MirrorRule("game", "人民镜像", "https://launcher.mojang.com/", "https://mirror.hkmc.online/"),
            new MirrorRule("game", "人民镜像", "https://resources.download.minecraft.net/", "https://mirror.hkmc.online/assets/"),
            new MirrorRule("game", "人民镜像", "https://libraries.minecraft.net/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://maven.minecraftforge.net/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://files.minecraftforge.net/maven/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://maven.neoforged.net/releases/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://meta.fabricmc.net/", "https://mirror.hkmc.online/fabric-meta/"),
            new MirrorRule("game", "人民镜像", "https://maven.fabricmc.net/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://maven.quiltmc.org/repository/release/", "https://mirror.hkmc.online/maven/"),
            new MirrorRule("game", "人民镜像", "https://authlib-injector.yushi.moe/", "https://mirror.hkmc.online/mirrors/authlib-injector/"),
            // MCIM（Modrinth / CurseForge 的公益镜像，无需 API Key）
            new MirrorRule("mod", "MCIM", "https://api.modrinth.com/", "https://mod.mcimirror.top/modrinth/"),
            new MirrorRule("mod", "MCIM", "https://cdn.modrinth.com/", "https://mod.mcimirror.top/"),
            new MirrorRule("mod", "MCIM", "https://api.curseforge.com/", "https://mod.mcimirror.top/curseforge/"),
            new MirrorRule("mod", "MCIM", "https://edge.forgecdn.net/", "https://mod.mcimirror.top/"),
            new MirrorRule("mod", "MCIM", "https://mediafilez.forgecdn.net/", "https://mod.mcimirror.top/"),
        };

        static readonly ConcurrentDictionary<string, int> Failures = new ConcurrentDictionary<string, int>();
        static List<MirrorRule> _rules;

        /// <summary>当前生效的镜像表：用户自定义 + 远程下发 + 内置（同名同 From 去重，前者优先）</summary>
        public static List<MirrorRule> Rules
        {
            get
            {
                if (_rules != null) return _rules;
                var list = new List<MirrorRule>();
                foreach (var n in Settings.GetNode("mirror.custom")) list.Add(MirrorRule.FromJson(n));
                foreach (var n in Settings.GetNode("mirror.remote")) list.Add(MirrorRule.FromJson(n));
                list.AddRange(Builtin);
                var disabled = new HashSet<string>(Settings.ExtraList("mirror.disabled"), StringComparer.OrdinalIgnoreCase);
                _rules = list.Where(r => !string.IsNullOrEmpty(r.From) && !string.IsNullOrEmpty(r.To) && !disabled.Contains(r.Name))
                             .GroupBy(r => r.Name + "|" + r.From).Select(g => g.First()).ToList();
                return _rules;
            }
        }

        public static void Reload() => _rules = null;

        public static IEnumerable<string> MirrorNames => Rules.Select(r => r.Name).Distinct();

        /// <summary>把一个官方地址展开成按优先级排好的候选地址列表</summary>
        public static List<string> Expand(string url)
        {
            if (string.IsNullOrEmpty(url)) return new List<string>();
            var rules = Rules;
            var seeds = new List<string> { url };
            // 有些镜像会把版本 JSON / 资源索引里的地址改写成自己的地址（如 mirror.hkmc.online/v1/…、
            // bmclapi2.bangbang93.com/v1/…）。先把它们还原成官方地址，才能继续换到其他镜像或官方源；
            // 否则镜像一旦中途抽风，这个文件就没有别的地方可下了。
            foreach (var r in rules)
            {
                if (url.StartsWith(r.To, StringComparison.OrdinalIgnoreCase) && url.Length > r.To.Length)
                {
                    var official = r.From + url.Substring(r.To.Length);
                    if (!seeds.Any(s => string.Equals(s, official, StringComparison.OrdinalIgnoreCase))) seeds.Add(official);
                }
            }
            var result = new List<string>();
            foreach (var seed in seeds)
                foreach (var c in ExpandCore(seed, rules))
                    if (!result.Any(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase))) result.Add(c);
            // 连续失败过多的主机挪到最后（稳定排序，不打乱同级顺序）
            return result.Select((u, i) => (u, i)).OrderBy(t => Failures.TryGetValue(Host(t.u), out var f) && f >= 3 ? 1 : 0).ThenBy(t => t.i).Select(t => t.u).ToList();
        }

        static List<string> ExpandCore(string url, List<MirrorRule> rules)
        {
            var result = new List<string>();
            var matches = rules.Where(r => url.StartsWith(r.From, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0) { result.Add(url); return result; }

            var mode = matches[0].Group == "mod" ? Settings.ModSource : Settings.GameSource;
            var mirrors = matches.Select(r => r.To + url.Substring(r.From.Length)).Distinct().ToList();
            switch (mode)
            {
                case SourceMode.OfficialOnly: result.Add(url); break;
                case SourceMode.OfficialFirst: result.Add(url); result.AddRange(mirrors); break;
                default: result.AddRange(mirrors); result.Add(url); break;
            }
            return result;
        }

        /// <summary>启动时探测各镜像是否可达，不可达的先排到官方源后面（之后成功一次就恢复）</summary>
        public static async System.Threading.Tasks.Task ProbeAsync()
        {
            // 不能用根路径探测：mirror.hkmc.online/ 本来就会返回 404，只有真正拿一次版本清单才知道它活没活
            var probes = Rules.GroupBy(r => Host(r.To)).Select(g =>
            {
                var manifest = g.FirstOrDefault(r => r.From == "https://piston-meta.mojang.com/");
                return new
                {
                    host = g.Key,
                    url = manifest != null ? manifest.To + "mc/game/version_manifest_v2.json" : g.First().To,
                };
            }).ToList();
            await System.Threading.Tasks.Task.WhenAll(probes.Select(async p =>
            {
                var host = p.host;
                try
                {
                    using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(6)))
                    using (var resp = await Http.Client.SendAsync(new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, p.url),
                               System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false))
                    {
                        if ((int)resp.StatusCode >= 400) throw new Exception("HTTP " + (int)resp.StatusCode);
                    }
                }
                catch (Exception ex)
                {
                    Failures[host] = 3;
                    Log.Info($"镜像 {host} 暂时不可用（{ex.GetBaseException().Message}），本次先优先用其他来源");
                }
            })).ConfigureAwait(false);
        }

        public static void ReportFailure(string url)
        {
            var h = Host(url);
            Failures.AddOrUpdate(h, 1, (_, v) => v + 1);
        }

        public static void ReportSuccess(string url)
        {
            Failures.TryRemove(Host(url), out _);
        }

        public static string Host(string url)
        {
            try { return new Uri(url).Host.ToLowerInvariant(); } catch { return url; }
        }
    }
}
