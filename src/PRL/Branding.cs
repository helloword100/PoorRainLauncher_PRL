using System;

namespace PRL
{
    /// <summary>
    /// PRL 的品牌与发布信息。换名字、换仓库时只改这一个文件。
    /// </summary>
    public static class Branding
    {
        public const string AppName = "PRL";
        public const string DisplayName = "PoorRain Launcher";
        public const string ShortName = "PRL";
        public const string Tagline = "PCL 的顺手，OpenLauncher 的自由";

        /// <summary>PCL2 上游项目（界面与交互参考）</summary>
        public const string PclUrl = "https://github.com/Hex-Dragon/PCL2";
        public const string PclReleasesUrl = "https://github.com/Hex-Dragon/PCL2/releases";
        /// <summary>OpenLauncher 上游项目（启动内核）</summary>
        public const string OpenLauncherUrl = "https://honghemc.cn/openlauncher/";

        /// <summary>PRL 自己的 GitHub 仓库（更新与下载镜像的来源）。</summary>
        public const string PrlRepoUrl = "https://github.com/helloword100/PoorRainLauncher_PRL";
        public const string PrlRawUrl = "https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main";
        public const string PrlRawUrlMaster = "https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/master";
        public const string PrlReleasesUrl = PrlRepoUrl + "/releases";
        public const string PrlLatestReleaseUrl = PrlReleasesUrl + "/latest";

        /// <summary>关于页显示的“项目主页”。</summary>
        public const string RepoUrl = PrlRepoUrl;

        /// <summary>
        /// 人民的下载镜像 / 更新地址。
        /// 更新清单可以放在仓库根目录或 release/ 目录；多个入口会并行尝试。
        /// </summary>
        public static readonly string[] DefaultUpdateSources =
        {
            PrlRawUrl + "/release/update.json",
            PrlRawUrl + "/update.json",
            PrlRawUrlMaster + "/release/update.json",
            // 第三方代理（ghfast / gh-proxy）和 jsDelivr 只用于 exe 下载镜像，不能作为清单来源：
            // 它们能改写 JSON，等于把“给所有用户推送任意 exe”的能力交给公共服务。
            // GitHub Release 的 update.json 资产由发布流程保证；如果某次没有上传，不要把它加回这里。
        };

        /// <summary>PRL 自身的下载候选地址（Release 资产 + 国内镜像）。</summary>
        public static string[] ReleaseDownloadUrls(string version)
        {
            var v = (version ?? "").Trim().TrimStart('v', 'V');
            var direct = PrlRepoUrl + "/releases/download/v" + v + "/PRL.exe";
            return new[]
            {
                direct,
                "https://ghfast.top/" + direct,
                "https://gh-proxy.com/" + direct,
                "https://github.com/helloword100/PoorRainLauncher_PRL/releases/latest/download/PRL.exe",
            };
        }

        /// <summary>
        /// 只对 DefaultUpdateSources 里完全固定的官方 URL 允许无签名清单。
        /// 不能使用 Contains 判断：像 https://evil.example/github.com/helloword100/... 这样的地址
        /// 也能包含官方仓库字符串，但主机并不是 GitHub。
        /// 允许附加查询串（缓存时间戳），但协议、主机、端口和路径必须与内置地址一致。
        /// </summary>
        public static bool IsOfficialUpdateSource(string url)
        {
            if (!TryParseHttps(url, out var uri)) return false;
            foreach (var candidate in DefaultUpdateSources)
            {
                if (!TryParseHttps(candidate, out var official)) continue;
                if (string.Equals(uri.Host, official.Host, StringComparison.OrdinalIgnoreCase) &&
                    uri.Port == official.Port &&
                    string.Equals(uri.AbsolutePath, official.AbsolutePath, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 更新程序本身的下载地址白名单：GitHub Release、仓库 raw、jsDelivr、两个已验证的加速入口，以及 BBSMC 的 CDN。
        /// SHA-256 只证明文件没损坏；unsigned 清单下还必须保证文件确实来自 PRL 的发布位置。
        /// </summary>
        public static bool IsTrustedDownloadUrl(string url)
        {
            if (!TryParseHttps(url, out var uri)) return false;
            var host = uri.Host.ToLowerInvariant();
            var path = uri.AbsolutePath.ToLowerInvariant();
            if (host == "github.com")
                return path.StartsWith("/helloword100/poorrainlauncher_prl/releases/download/", StringComparison.Ordinal) ||
                       path.StartsWith("/helloword100/poorrainlauncher_prl/releases/latest/download/", StringComparison.Ordinal);
            if (host == "raw.githubusercontent.com")
                return path.StartsWith("/helloword100/poorrainlauncher_prl/", StringComparison.Ordinal);
            if (host == "cdn.jsdelivr.net")
                return path.StartsWith("/gh/helloword100/poorrainlauncher_prl@", StringComparison.Ordinal);
            if (host == "ghfast.top" || host == "gh-proxy.com")
                return path.StartsWith("/https://raw.githubusercontent.com/helloword100/poorrainlauncher_prl/", StringComparison.Ordinal) ||
                       path.StartsWith("/https://github.com/helloword100/poorrainlauncher_prl/releases/download/", StringComparison.Ordinal);
            // BBSMC（Modrinth 分支）软件资源镜像：文件托管在 cdn.bbsmc.net 的 /bbsmc/data/ 下
            if (host == "cdn.bbsmc.net")
                return path.StartsWith("/bbsmc/data/", StringComparison.Ordinal);
            return false;
        }

        public static bool IsHttpsUrl(string url) => TryParseHttps(url, out _);

        static bool TryParseHttps(string url, out Uri uri)
        {
            uri = null;
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed)) return false;
            if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(parsed.UserInfo)) return false;
            uri = parsed;
            return true;
        }

        /// <summary>
        /// PRL 官方发布公钥（指纹 B563E7B21D154FF79B77EF930D02B2CB0B092D1C80E428E2DC7AC5F9625ACFF9）。
        /// 私钥存放在仓库外的离线目录，绝不能提交；轮换时用旧钥匙签名 keys.add。
        /// </summary>
        public static readonly string[] TrustedKeys =
        {
            "<RSAKeyValue><Modulus>wAXb8Qr9kE5OyXkNlWiO+UdV11TprcYqASYflQyLAgr3qAJn6RGWWdh+nqnlQGrAcJKt8BZWPDhvyYdPzINqcxXB4yBmu3/f4dhlFlHP6MgvkzXTAa6K06LW4VPYT8XlEkFzqLZiv8yq+uFtdPk832mlVA3winC1yLX8H3iGr/45tPhtamvWrTQE2b5xoZYxECkJYwLGS2tdcP3UVmUuu/Qz8I9t9ncghRsZHak8mp/pIJcHgg+9cwQ+Hqk1e19FDfp5B+5wtwXipoCR3dJengGOxFlwHiaqyNbJH4u4D6KjiYv5oIm382YBlv6hEiknrfq3jcT+FhKn8J01tFe0YDbBrcnDRtq8I3jovGhKGXCjYbpdg01GQxpm8cYu5HVAjJUCwGUyBPg9lfl/eenjosqqV/QWp0CJPlQD8iK1/hL6hpj1DTpNNTWDBX4t77SbybCxv1xGVFWBIFHR7B9+SWWkiB9Hfmku8I4XtyaezW44jcLZxd0g7q3PdVBWTqRJ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>"
        };

        /// <summary>
        /// 微软正版登录的 Azure Client ID。留空时 PRL 会使用网页兼容登录；
        /// 填了自己的 Azure Client ID 后会自动改用设备代码流程。
        /// </summary>
        public const string DefaultMicrosoftClientId = "";

        /// <summary>
        /// 兼容网页登录使用的 Minecraft Java 版公开客户端 ID（不是 PRL 私有的 Azure 应用）。
        /// 这是社区启动器长期使用的公开 ID，仍可能被微软调整；有条件请换用自己的 Azure Client ID。
        /// </summary>
        public const string CompatMicrosoftClientId = "00000000402b5328";

        /// <summary>CurseForge API Key（可选）。</summary>
        public const string DefaultCurseForgeApiKey = "";
    }
}
