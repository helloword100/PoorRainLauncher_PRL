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
            "https://cdn.jsdelivr.net/gh/helloword100/PoorRainLauncher_PRL@main/release/update.json",
            "https://ghfast.top/" + PrlRawUrl + "/release/update.json",
            "https://gh-proxy.com/" + PrlRawUrl + "/release/update.json",
            "https://github.com/helloword100/PoorRainLauncher_PRL/releases/latest/download/update.json",
        };

        /// <summary>PRL 自身的下载候选地址（Release 资产 + 国内镜像）。</summary>
        public static string[] ReleaseDownloadUrls(string version)
        {
            var v = (version ?? "").Trim().TrimStart('v', 'V');
            var direct = PrlRepoUrl + "/releases/download/v" + v + "/PRL.exe";
            var directNoV = PrlRepoUrl + "/releases/download/" + v + "/PRL.exe";
            return new[]
            {
                direct,
                directNoV,
                "https://ghfast.top/" + direct,
                "https://ghfast.top/" + directNoV,
                "https://gh-proxy.com/" + direct,
                "https://github.com/helloword100/PoorRainLauncher_PRL/releases/latest/download/PRL.exe",
            };
        }

        /// <summary>
        /// 只对 PRL 自己的 GitHub 仓库允许无签名清单（HTTPS + SHA-256 校验）。
        /// 其它更新源仍必须使用签名清单。
        /// </summary>
        public static bool IsOfficialUpdateSource(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            var u = url.ToLowerInvariant();
            return (u.Contains("raw.githubusercontent.com/helloword100/poorrainlauncher_prl") ||
                    u.Contains("cdn.jsdelivr.net/gh/helloword100/poorrainlauncher_prl") ||
                    u.Contains("github.com/helloword100/poorrainlauncher_prl") ||
                    u.Contains("ghfast.top/https://raw.githubusercontent.com/helloword100/poorrainlauncher_prl") ||
                    u.Contains("gh-proxy.com/https://raw.githubusercontent.com/helloword100/poorrainlauncher_prl"));
        }

        /// <summary>目前没有内置签名公钥；PRL 官方仓库允许未签名清单，第三方源仍建议配置公钥。</summary>
        public static readonly string[] TrustedKeys = new string[0];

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
