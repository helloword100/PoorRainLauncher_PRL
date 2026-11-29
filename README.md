# PoorRain Launcher

**PCL 的顺手 · OpenLauncher 的自由**

把 PCL2 的界面与交互习惯，接到 OpenLauncher 的完整启动内核上。

![PoorRain Launcher 主页](docs/screenshots/home.png)

> **PRL 是一个私人整合构建，不是 PCL 官方发行版，也不是 OpenLauncher 官方发行版。**
> 项目只用于个人学习与自用；公开分发前请自行确认 PCL2 的《PCL 分发有限许可》与 OpenLauncher 的 GPL-3.0 义务。详见 [NOTICE.md](NOTICE.md)。

---

## 这是什么

桌面上同时放着 [PCL2](https://github.com/Hex-Dragon/PCL2) 和 [OpenLauncher](https://honghemc.cn/openlauncher/) 的源码。PCL2 的界面成熟、交互顺手，但它依赖的 `MeloongCore` 子模块没有随源码包提供，整包无法直接编译；OpenLauncher 则是完整的、可编译的 C# 启动器内核。

所以 PRL 的做法是：

- **外壳向 PCL2 学**：蓝色标题栏、顶部「启动 / 下载 / 联机 / 设置 / 更多」导航、左侧账号与版本栏、版本卡片、PCL 工具箱、窗口浮起动效、雨滴背景。
- **内核用 OpenLauncher**：版本 JSON 合并、原版 / Forge / NeoForge / Fabric / Quilt / OptiFine 安装、微软 / 离线 / 外置账号、Modrinth / CurseForge、整合包导入导出、崩溃分析、镜像下载、签名更新。
- **两侧都没有的功能自己补**：PCL 配置与游戏目录迁移、服务器列表 + Minecraft Server List Ping、局域网世界扫描、快速进服、雨滴装饰控件。

没有把 PCL2 的代码直接塞进编译产物；PCL2 是 VB/WPF + 缺失子模块的工程，PRL 只借用了它的设计语言与交互结构。`docs/合并说明.md` 记录了具体边界。

## 功能一览

- **启动**：一键启动，自动补全文件、选择 Java、分配内存；版本隔离；启动后最小化 / 隐藏 / 关闭；实时日志和崩溃分析。
- **账号**：离线账号、微软正版网页登录、外置登录（authlib-injector）、皮肤头像。
- **下载**：原版 / 快照 / 远古版，Forge / NeoForge / Fabric / Quilt / OptiFine；Mod、整合包、资源包、光影、数据包；自定义 URL 下载文件。
- **PCL 百宝箱**：PCL 游戏目录导入、内存优化、存档备份、背景音乐、截图目录、日志、PCL2 官方下载入口、下载源体检。
- **联机**：服务器列表、MOTD / 人数 / 延迟、局域网扫描、一键进服；EasyTier 创建 / 加入房间（需要可用共享节点）。
- **界面**：PCL 风格导航、圆角窗口、圆形账号头像、8 套主题色、背景图、雨滴动效。
- **单文件**：`PRL.exe` 内置 WebView2 和 EasyTier 核心，不需要同目录 DLL；首次联机只做本地释放。
- **便携**：配置、账号、日志、缓存都在 exe 旁边的 `PRL` 文件夹，整个目录可以拷走。

> 不是 PCL 官方版；没有完整复刻 PCL 的音乐播放器界面、帮助页、主题市场和 EasyTier 房间外的更多 PCL 私有模块。EasyTier 房间依赖双方都能连上的共享节点。

## 截图

| 主页 | 联机 |
|---|---|
| ![主页](docs/screenshots/home.png) | ![联机](docs/screenshots/link.png) |

| 版本选择 | 设置 |
|---|---|
| ![版本选择](docs/screenshots/versions.png) | ![设置](docs/screenshots/settings.png) |


| PCL 百宝箱 |
|---|
| ![百宝箱](docs/screenshots/toolbox.png) |

## 功能

| 模块 | PRL 2.0 |
|---|---|
| 启动 | 一键启动、自动补全文件、自动选 Java、内存自动分配、版本隔离、自定义窗口、启动后最小化 / 隐藏 / 关闭、实时日志、崩溃分析 |
| 账号 | 离线账号、微软正版（默认网页登录，也可填自己的 Azure Client ID 走设备代码）、外置登录（authlib-injector）、皮肤头像 |
| 下载游戏 | 正式版 / 快照 / 远古版 / 愚人节版，Forge / NeoForge / Fabric / Quilt / OptiFine，实时版本列表 |
| 自定义下载 | URL + 文件名 + 目标目录（PRL 下载目录 / 版本 / mods / 资源包 / 光影 / 自定义），可选 SHA-1，走任务进度 |
| 社区资源 | Modrinth + CurseForge 搜索 Mod / 整合包 / 资源包 / 光影 / 数据包，中文名搜索，自动前置 |
| 整合包 | 导入 `.mrpack` / CurseForge `.zip`，导出 `.mrpack` |
| 联机 | 服务器列表、MOTD / 版本 / 在线人数 / 延迟、服务器图标、局域网世界扫描、快速进服；**EasyTier 房间：创建 / 邀请码加入 / 端口转发** |
| PCL 迁移 | 自动扫描桌面 / 磁盘根目录的 PCL 文件夹，一键读取 `PCL.ini` 当前版本和 `PCL/Setup.ini` 的 Java / JVM / 内存 / 游戏窗口设置 |
| 个性化 | 圆角窗口、PCL 蓝主题、8 套主题色、背景图、雨滴 Hero 动效 |
| 内存优化 | 回收 PRL 托管堆、压缩工作集；管理员模式可清理 Windows standby 缓存，不结束游戏 |
| 音乐 / 存档 | 标题栏背景音乐（PRL\Musics / PCL\Musics），当前版本存档一键打包备份，快捷打开截图目录 |
| PCL 百宝箱 | 下载中心（游戏 / Mod / 资源 / Java / PCL2 官方页 / 源体检）+ PCL 导入、内存优化、存档备份、音乐、截图、日志 |
| 更新 | 继承 OpenLauncher 的签名清单更新机制，但 **默认不连接任何更新源**，避免把 PRL 覆盖成上游启动器 |
| 正版登录 | 内嵌 Microsoft Edge WebView2 登录页，登录后自动回到 PRL；WebView2 不可用时可在系统浏览器登录后粘贴回调地址 |

## 运行

发布包是**单个 `PRL.exe`**，Windows 10 / 11 自带 .NET Framework 4.8；微软网页登录需要系统里有 Microsoft Edge WebView2 Runtime（Win10/11 通常已随 Edge 安装）。

```text
PRL.exe        ← 只带这一个文件就能运行
README.md      ← 可选
LICENSE        ← 可选
NOTICE.md      ← 可选
```

把 `PRL.exe` 放到任意可写目录，双击即可。游戏文件默认在 exe 旁边的 `.minecraft`；配置、账号、日志和 WebView2 缓存都在 exe 旁边的 `PRL` 文件夹里。

> 单文件里已经嵌入了 WebView2 的托管 DLL 和原生 Loader。第一次打开微软登录时，Loader 会释放到 `PRL\cache\webview2\`；系统里仍需有 WebView2 Runtime。

### 从 PCL 导入

首页 → **PCL 工具箱 → 从 PCL 导入游戏目录**，选择 PCL 文件夹（里面含 `.minecraft`）或 `.minecraft` 本身。

也可以直接用命令行：

```powershell
.\PRL.exe --import-pcl "E:\PCL"
```

会：

- 把 `E:\PCL\.minecraft` 加进游戏目录列表；
- 读取 `PCL.ini` 的 `Version:`，选中对应版本；
- 如果存在 `PCL\Setup.ini`，导入其中确实有效的 Java 路径、JVM 参数、窗口宽高；
- 不修改 PCL 自己的任何文件。

### 命令行

```text
PRL.exe --page launch|download|link|settings|more
PRL.exe --page versions
PRL.exe --page toolbox
PRL.exe --page instance [子页]
PRL.exe --page modsearch
PRL.exe --import-pcl "E:\PCL"
```

## 微软正版登录

PRL 默认不要求你先去 Azure 注册应用：

- 账号 → 微软正版，会打开一个内嵌的 Microsoft Edge WebView2 登录页；
- 在微软页面完成登录后，PRL 自动接住回调并走 Xbox → Minecraft 验证；
- 如果你的机器没有 WebView2，或微软页面拒绝嵌入环境，可以点“系统浏览器打开”，登录后把最后跳转的 `https://login.live.com/oauth20_desktop.srf?code=...` 地址粘贴回 PRL；
- 这条兼容链路使用 Minecraft Java 版的公开客户端 ID（`00000000402b5328`），不是 PRL 私有的 Azure 应用，未来可能被微软调整；
- 如果你有自己的 Azure Client ID，填到 设置 → 账户，PRL 会自动改用设备代码流程，刷新令牌也更稳定。

PRL 不会接触你的微软密码；密码只输入在微软自己的页面里。账号刷新令牌使用 Windows DPAPI 加密保存在本机。

## 编译

需要 [.NET SDK](https://dotnet.microsoft.com/download)（8 或更新；本项目用 10.0.402 验证），不需要 Visual Studio。

```powershell
.\build.ps1
```

输出：

```text
dist\PRL\PRL.exe
dist\PRL-2.0.1-win-x64.zip
```

只编译主程序：

```powershell
dotnet build .\src\PRL\PRL.csproj -c Release
```

## 目录

```text
src/PRL/
  Core/        JSON、HTTP、镜像、下载器、设置、路径、PCL 导入
  Game/        版本 JSON、安装器、启动参数、Java、崩溃分析、服务器 Ping / 局域网扫描
  Accounts/    离线 / 微软 / 外置账号、皮肤
  Content/     Modrinth / CurseForge、本地 Mod、整合包
  Update/      签名清单与自更新
  UI/          PCL 风格壳、Styles、RainOverlay、各页面
  UI/Pages/    Launch / Download / Link / Settings / More / Versions / Instance ...
docs/          合并说明、使用说明、上游发布与微软登录文档
tools/Release/ 上游 OpenLauncher 的发布工具（PRL 默认未配置签名钥匙）
```

## 已知边界

- **EasyTier 房间依赖共享节点**：PRL 会在首次创建/加入房间时释放内置 EasyTier 2.6.4；房主和加入者需要能连到同一个共享节点。默认填的是 PCL 社区节点，失效时在“联机 → 共享节点设置”换成你自己的。
- **没有导入 PCL 的账号令牌**：PCL 的账号存储格式与 OpenLauncher 不兼容，也不适合在不了解格式的情况下强行读取；请在 PRL 里重新添加离线 / 微软 / 外置账号。
- **PCL2 源码本身不可直接构建**：`MeloongCore` 子模块在提供的 zip 里是空目录，因此 PRL 没有链接 PCL2 程序集。
- **默认关闭自动更新**：PRL 没有内置发布公钥。需要更新时，在 设置 → 更新 里添加你自己的签名清单地址与公钥。

## 版本

- **2.0.1**：自定义下载文件（URL + 文件名 + 目录 + 可选 SHA-1）。
- **2.0.0**：圆形账号头像；单文件 exe 内置 WebView2 与 EasyTier 2.6.4；EasyTier 创建/加入房间；PCL 百宝箱与下载中心；背景音乐、存档备份、截图目录；内存优化；PCL 一键迁移。
- **1.0.0**：PCL 风格主界面、OpenLauncher 启动内核、服务器列表 / 局域网扫描、基础 PCL 迁移。

## 许可与致谢

- 启动内核：[OpenLauncher](https://honghemc.cn/openlauncher/)，GPL-3.0。PRL 的修改与源码按 GPL-3.0 提供。
- 界面与交互参考：[Plain Craft Launcher 2 (PCL2)](https://github.com/Hex-Dragon/PCL2)，版权归龙腾猫跃 / Hex-Dragon。PRL 不是 PCL 官方发行版；PCL2 源码不随 PRL 二进制再分发，公开分发前请阅读 PCL 的《PCL 分发有限许可》与《存储库合理使用指南》。
- 下载与账号生态：BMCLAPI（bangbang93）、MCIM、Modrinth、CurseForge、authlib-injector（yushijinhun）、Fabric、Quilt、Forge、NeoForge、Mojang。
- 联机房间：[EasyTier](https://github.com/EasyTier/EasyTier)（LGPL-3.0），首次使用时从 exe 内释放，不额外下载。
- 本启动器与 Mojang、Microsoft 无关；Minecraft 是 Mojang AB 的商标。

雨一直下，方块一直在。

PoorRain Launcher
The convenience of PCL · The freedom of OpenLauncher

Bringing PCL2's interface and interaction habits onto OpenLauncher's complete launch core.

https://docs/screenshots/home.png

PRL is a private integrated build. It is not an official PCL release, nor an official OpenLauncher release.
The project is intended for personal learning and personal use only; before public distribution, please verify PCL2's "PCL Distribution Limited License" and OpenLauncher's GPL-3.0 obligations yourself. See NOTICE.md for details.

What This Is
The source code of PCL2 and OpenLauncher sit side by side on the desktop. PCL2's interface is mature and its interactions are smooth, but the MeloongCore submodule it depends on is not provided with the source package, so the whole package cannot be compiled directly. OpenLauncher, on the other hand, is a complete, compilable C# launcher core.

So PRL's approach is:

Learn the shell from PCL2: blue title bar, top navigation "Launch / Download / Multiplayer / Settings / More", left-side account and version bar, version cards, PCL toolbox, floating window animations, raindrop background.

Use OpenLauncher as the core: version JSON merging, Vanilla / Forge / NeoForge / Fabric / Quilt / OptiFine installation, Microsoft / offline / external accounts, Modrinth / CurseForge, modpack import/export, crash analysis, mirror downloads, signed updates.

Add features neither side has: PCL config and game directory migration, server list + Minecraft Server List Ping, LAN world scanning, quick server join, raindrop decorative controls.

PCL2's code was not directly stuffed into the compiled output; PCL2 is a VB/WPF project with missing submodules, and PRL only borrows its design language and interaction structure. docs/合并说明.md records the specific boundaries.

Screenshots
Home	Multiplayer
https://docs/screenshots/home.png	https://docs/screenshots/link.png
Version Selection	Settings
https://docs/screenshots/versions.png	https://docs/screenshots/settings.png
PCL Toolbox
https://docs/screenshots/toolbox.png
Features
Module	PRL 2.0
Launch	One-click launch, automatic file completion, automatic Java selection, automatic memory allocation, version isolation, custom window, minimize / hide / close after launch, real-time logs, crash analysis
Accounts	Offline accounts, Microsoft premium (web login by default, or use your own Azure Client ID for device code flow), external login (authlib-injector), skin avatars
Game Download	Release / Snapshot / Ancient / April Fools versions, Forge / NeoForge / Fabric / Quilt / OptiFine, real-time version list
Custom Download	URL + filename + target directory (PRL download directory / version / mods / resource packs / shaders / custom), optional SHA-1, with task progress
Community Resources	Search Mods / Modpacks / Resource Packs / Shaders / Data Packs on Modrinth + CurseForge, Chinese name search, automatic dependency resolution
Modpacks	Import .mrpack / CurseForge .zip, export .mrpack
Multiplayer	Server list, MOTD / version / online player count / latency, server icons, LAN world scanning, quick server join; EasyTier rooms: create / join via invite code / port forwarding
PCL Migration	Automatically scan PCL folders on the desktop / disk root, one-click read of the current version from PCL.ini and Java / JVM / memory / game window settings from PCL/Setup.ini
Personalization	Rounded windows, PCL blue theme, 8 theme colors, background images, raindrop Hero animation
Memory Optimization	Reclaim PRL managed heap, compress working set; admin mode can clean Windows standby cache without terminating the game
Music / Saves	Title bar background music (PRL\Musics / PCL\Musics), one-click packaged backup of the current version's saves, quick open of the screenshot directory
PCL Toolbox	Download center (games / mods / resources / Java / PCL2 official page / source health check) + PCL import, memory optimization, save backup, music, screenshots, logs
Updates	Inherits OpenLauncher's signed manifest update mechanism, but does not connect to any update source by default, to avoid overwriting PRL with the upstream launcher
Premium Login	Embedded Microsoft Edge WebView2 login page, automatically returns to PRL after login; if WebView2 is unavailable, log in via the system browser and paste the callback address
Running
The release package is a single PRL.exe. Windows 10 / 11 comes with .NET Framework 4.8; Microsoft web login requires Microsoft Edge WebView2 Runtime on the system (Win10/11 usually already has it installed with Edge).

text
PRL.exe        ← Only this one file is needed to run
README.md      ← Optional
LICENSE        ← Optional
NOTICE.md      ← Optional
Place PRL.exe in any writable directory and double-click it. Game files are by default in .minecraft next to the exe; configs, accounts, logs, and WebView2 cache are all in the PRL folder next to the exe.

The single file already embeds WebView2's managed DLLs and native Loader. The first time Microsoft login is opened, the Loader will be extracted to PRL\cache\webview2\; WebView2 Runtime is still required on the system.

Importing from PCL
Home → PCL Toolbox → Import Game Directory from PCL, select the PCL folder (which contains .minecraft) or .minecraft itself.

You can also use the command line directly:

powershell
.\PRL.exe --import-pcl "E:\PCL"
This will:

Add E:\PCL\.minecraft to the game directory list;

Read Version: from PCL.ini and select the corresponding version;

If PCL\Setup.ini exists, import the valid Java path, JVM arguments, and window width/height from it;

Not modify any of PCL's own files.

Command Line
text
PRL.exe --page launch|download|link|settings|more
PRL.exe --page versions
PRL.exe --page toolbox
PRL.exe --page instance [subpage]
PRL.exe --page modsearch
PRL.exe --import-pcl "E:\PCL"
Microsoft Premium Login
PRL does not require you to register an Azure app first by default:

Accounts → Microsoft Premium opens an embedded Microsoft Edge WebView2 login page;

After completing login on the Microsoft page, PRL automatically catches the callback and goes through Xbox → Minecraft verification;

If your machine does not have WebView2, or the Microsoft page refuses to be embedded, you can click "Open in System Browser", log in, and paste the final redirect address https://login.live.com/oauth20_desktop.srf?code=... back into PRL;

This compatibility chain uses the public client ID of Minecraft Java Edition (00000000402b5328), not a PRL-private Azure app, and may be adjusted by Microsoft in the future;

If you have your own Azure Client ID, fill it in under Settings → Account, and PRL will automatically switch to the device code flow, making token refresh more stable.

PRL does not touch your Microsoft password; the password is only entered on Microsoft's own page. Account refresh tokens are encrypted and stored locally using Windows DPAPI.

Building
Requires .NET SDK (8 or newer; this project was verified with 10.0.402). Visual Studio is not required.

powershell
.\build.ps1
Output:

text
dist\PRL\PRL.exe
dist\PRL-2.0.1-win-x64.zip
Build only the main program:

powershell
dotnet build .\src\PRL\PRL.csproj -c Release
Directory
text
src/PRL/
  Core/        JSON, HTTP, mirrors, downloader, settings, paths, PCL import
  Game/        Version JSON, installers, launch arguments, Java, crash analysis, server Ping / LAN scanning
  Accounts/    Offline / Microsoft / external accounts, skins
  Content/     Modrinth / CurseForge, local mods, modpacks
  Update/      Signed manifests and self-update
  UI/          PCL-style shell, Styles, RainOverlay, pages
  UI/Pages/    Launch / Download / Link / Settings / More / Versions / Instance ...
docs/          Merge notes, usage instructions, upstream release and Microsoft login docs
tools/Release/ Upstream OpenLauncher release tools (PRL has no signing key configured by default)
Known Boundaries
EasyTier rooms depend on shared nodes: PRL will extract the bundled EasyTier 2.6.4 on first room creation/join; the host and joiners need to be able to connect to the same shared node. The default is the PCL community node; if it fails, change it to your own under "Multiplayer → Shared Node Settings".

PCL account tokens are not imported: PCL's account storage format is incompatible with OpenLauncher, and it is not appropriate to force-read it without understanding the format; please re-add offline / Microsoft / external accounts in PRL.

PCL2 source itself cannot be built directly: the MeloongCore submodule is an empty directory in the provided zip, so PRL does not link against PCL2 assemblies.

Auto-update is disabled by default: PRL has no built-in release public key. To update, add your own signed manifest address and public key under Settings → Updates.

Versions
2.0.1: Custom download files (URL + filename + directory + optional SHA-1).

2.0.0: Circular account avatars; single-file exe with embedded WebView2 and EasyTier 2.6.4; EasyTier create/join rooms; PCL Toolbox and download center; background music, save backup, screenshot directory; memory optimization; one-click PCL migration.

1.0.0: PCL-style main interface, OpenLauncher launch core, server list / LAN scanning, basic PCL migration.

License and Acknowledgements
Launch core: OpenLauncher, GPL-3.0. PRL's modifications and source code are provided under GPL-3.0.

Interface and interaction reference: Plain Craft Launcher 2 (PCL2), copyright belongs to 龙腾猫跃 / Hex-Dragon. PRL is not an official PCL release; PCL2 source code is not redistributed with PRL binaries. Before public distribution, please read PCL's "PCL Distribution Limited License" and "Repository Fair Use Guidelines".

Download and account ecosystem: BMCLAPI (bangbang93), MCIM, Modrinth, CurseForge, authlib-injector (yushijinhun), Fabric, Quilt, Forge, NeoForge, Mojang.

Multiplayer rooms: EasyTier (LGPL-3.0), extracted from the exe on first use, no additional download required.

This launcher is not affiliated with Mojang or Microsoft; Minecraft is a trademark of Mojang AB.

The rain keeps falling, the blocks keep going.
