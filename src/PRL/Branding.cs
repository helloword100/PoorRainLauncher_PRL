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
        /// <summary>关于页显示的"项目主页"，默认打开 PCL2 上游。</summary>
        public const string RepoUrl = PclUrl;

        /// <summary>
        /// PRL 是个人整合发行版，默认不连接任何自动更新源，避免把 PRL 覆盖成上游启动器。
        /// 想启用自更新时，在 设置 → 更新 里手动添加自己的签名清单地址与公钥。
        /// </summary>
        public static readonly string[] DefaultUpdateSources = new string[0];

        /// <summary>没有内置信任公钥；自更新必须由使用者明确添加自己的发布公钥。</summary>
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
