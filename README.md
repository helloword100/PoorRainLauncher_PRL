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
- **账号**：离线账号、微软正版网页登录、外置登录（authlib-injector）、皮肤头像；离线账号支持本地皮肤，也可以填正版 ID / UUID 从 Mojang 直接抓取皮肤并自动识别 Steve / Alex 模型。
- **下载**：原版 / 快照 / 远古版，Forge / NeoForge / Fabric / Quilt / OptiFine；Mod、整合包、资源包、光影、数据包；自定义 URL 下载文件。版本下载源：BMCLAPI / MCIM / 人民镜像（光速）。
- **PCL 百宝箱**：PCL 游戏目录导入、内存优化、存档备份、背景音乐、截图目录、日志、PCL2 官方下载入口、下载源体检。
- **联机**：服务器列表、MOTD / 人数 / 延迟、局域网扫描、一键进服；EasyTier 创建 / 加入房间（需要可用共享节点）。
- **界面**：PCL 风格导航、圆角窗口、圆形账号头像、8 套主题色、背景图、雨滴动效。
- **单文件**：`PRL.exe` 内置 WebView2 和 EasyTier 核心，不需要同目录 DLL；首次联机只做本地释放。
- **便携**：配置、账号、日志、缓存都在 exe 旁边的 `PRL` 文件夹，整个目录可以拷走；账号受 Windows DPAPI 绑定，换电脑或换 Windows 用户后需要重新登录。

> 不是 PCL 官方版；没有完整复刻 PCL 的音乐播放器界面、帮助页、主题市场和 EasyTier 房间外的更多 PCL 私有模块。EasyTier 房间依赖双方都能连上的共享节点。

## 截图

| 主页 | 联机 |
|---|---|
| ![主页](docs/screenshots/home.png) | ![联机](docs/screenshots/link.png) |

| 版本选择 | 设置 |
|---|---|
| ![版本选择](docs/screenshots/versions.png) | ![设置](docs/screenshots/settings.png) |

| OpenLauncher 组件主页 |
|---|
| ![组件主页](docs/screenshots/dashboard.png) |

| PCL 百宝箱 |
|---|
| ![百宝箱](docs/screenshots/toolbox.png) |

## 功能

| 模块 | PRL 2.0 |
|---|---|
| 启动 | 一键启动、自动补全文件、自动选 Java、内存自动分配、版本隔离、自定义窗口、启动后最小化 / 隐藏 / 关闭、实时日志、崩溃分析 |
| 账号 | 离线账号（支持本地皮肤 / 从 Mojang 抓取正版皮肤 / 头像）、微软正版（默认网页登录，也可填自己的 Azure Client ID 走设备代码）、外置登录（authlib-injector）、皮肤头像 |
| 下载游戏 | 正式版 / 快照 / 远古版 / 愚人节版，Forge / NeoForge / Fabric / Quilt / OptiFine，实时版本列表 |
| 自定义下载 | URL + 文件名 + 目标目录（PRL 下载目录 / 版本 / mods / 资源包 / 光影 / 自定义），可选 SHA-1，走任务进度 |
| 社区资源 | Modrinth + CurseForge 搜索 Mod / 整合包 / 资源包 / 光影 / 数据包，中文名搜索，自动前置 |
| 整合包 | 导入 `.mrpack` / CurseForge `.zip`，导出 `.mrpack` |
| 联机 | 服务器列表、MOTD / 版本 / 在线人数 / 延迟、服务器图标、局域网世界扫描、快速进服；**EasyTier 房间：创建 / 邀请码加入 / 端口转发** |
| PCL 迁移 | 自动扫描桌面 / 磁盘根目录的 PCL 文件夹，一键读取 `PCL.ini` 当前版本和 `PCL/Setup.ini` 的 Java / JVM / 内存 / 游戏窗口设置 |
| 个性化 | 圆角窗口、PCL / OpenLauncher 双模式、可编排组件主页、壁纸定义（本地路径或 URL）、8 套主题色、雨滴 Hero 动效 |
| 内存优化 | 回收 PRL 托管堆、压缩工作集；管理员模式可清理 Windows standby 缓存，不结束游戏 |
| 音乐 / 存档 | 标题栏背景音乐（PRL\Musics / PCL\Musics），当前版本存档一键打包备份，快捷打开截图目录 |
| PCL 百宝箱 | 下载中心（游戏 / Mod / 资源 / Java / PCL2 官方页 / 源体检）+ PCL 导入、内存优化、存档备份、音乐、截图、日志 |
| 更新 | 官方清单使用内置 PRL 公钥签名，只从 GitHub raw 固定地址读取；exe 从 Release 资产及镜像下载并强制 SHA-256；新版本启动后 20 秒健康检查，失败自动回滚 |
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

## 更新与下载镜像

- 项目仓库：https://github.com/helloword100/PoorRainLauncher_PRL
- 更新清单（只从 raw 读取，已签名）：
  - `https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/release/update.json`
  - `https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/update.json`
- 发布资产：`https://github.com/helloword100/PoorRainLauncher_PRL/releases`
- exe 国内镜像：`ghfast.top` / `gh-proxy.com` / jsDelivr（只用于下载 exe，不用于清单）

更新清单放在 `release/update.json`，由内置的 PRL 发布公钥签名。启动器只从 `raw.githubusercontent.com` 的固定清单地址拉取；ghfast / gh-proxy / jsDelivr 只作为 exe 下载镜像，不能改写清单。清单里的 `urls` 只指向 GitHub Release 资产及其镜像，不再从 main 分支下载 exe。发布时把 `PRL.exe` 和 `update.json` 都作为 GitHub Release 资产上传。

## 编译

需要 [.NET SDK](https://dotnet.microsoft.com/download)（8 或更新；本项目用 10.0.402 验证），不需要 Visual Studio。

```powershell
.\build.ps1
```

输出：

```text
dist\PRL\PRL.exe
dist\PRL-2.0.7-win-x64.zip
```

只编译主程序：

```powershell
dotnet build .\src\PRL\PRL.csproj -c Release
```

## 测试

```powershell
dotnet run --project tests\PRL.Tests\PRL.Tests.csproj -c Release
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1 -SkipNetwork
```

测试覆盖更新源白名单、签名 / 指纹、PathGuard 路径穿越、原子保存恢复和发布清单格式；`verify-release.ps1` 去掉 `-SkipNetwork` 会逐个检查清单里的下载 URL。

## 目录

```text
src/PRL/
  Core/        JSON、HTTP、镜像、下载器、设置、路径、PCL 导入
  Game/        版本 JSON、安装器、启动参数、Java、崩溃分析、服务器 Ping / 局域网扫描
  Accounts/    离线 / 微软 / 外置账号、皮肤
  Content/     Modrinth / CurseForge、本地 Mod、整合包
  Update/      签名清单 / 官方未签名清单与自更新
  UI/          PCL 风格壳、Styles、RainOverlay、各页面
  UI/Pages/    Launch / Download / Link / Settings / More / Versions / Instance ...
docs/          合并说明、使用说明、上游发布与微软登录文档
tools/Release/ 上游 OpenLauncher 的发布工具（PRL 默认未配置签名钥匙）
```

## 已知边界

- **EasyTier 房间依赖共享节点**：PRL 会在首次创建/加入房间时释放内置 EasyTier 2.6.4；房主和加入者需要能连到同一个共享节点。默认填的是 PCL 社区节点，失效时在“联机 → 共享节点设置”换成你自己的。
- **没有导入 PCL 的账号令牌**：PCL 的账号存储格式与 OpenLauncher 不兼容，也不适合在不了解格式的情况下强行读取；请在 PRL 里重新添加离线 / 微软 / 外置账号。
- **PCL2 源码本身不可直接构建**：`MeloongCore` 子模块在提供的 zip 里是空目录，因此 PRL 没有链接 PCL2 程序集。
- **更新使用签名清单**：内置 PRL 发布公钥已启用，官方 `update.json` 使用 RSA-SHA256 签名；无签名官方清单只作为过渡，且只匹配内置固定 URL。exe 只从 GitHub Release 资产及其镜像下载并校验 SHA-256；新版本启动后有 20 秒健康检查，失败自动回滚。第三方源仍必须配置签名公钥。

## 版本

- **2.0.7**：修复账号管理里删掉最后一个账号后不显示空状态提示的问题。
- **2.0.6**：离线账号支持本地皮肤（Steve / Alex），也可以按正版 ID / UUID 从 Mojang 抓取皮肤（自动识别模型、保存前预览）；启动时自动生成并启用 `PRL-Skin.zip` 资源包，头像同步显示。
- **2.0.5**：安全与可靠性更新：官方清单 RSA 签名、清单源白名单收紧、安装器 SHA-1 校验、原子保存、单游戏会话、启动令牌临时文件清理、EasyTier DHCP、默认并发 12。
- **2.0.4**：新增壁纸定义、PCL / OpenLauncher 双模式、可编排组件主页（可加新组件）；“人民镜像 / 光速镜像”版本下载优先走国内镜像。
- **2.0.3**：仓库地址修正为 `helloword100/PoorRainLauncher_PRL`。
- **2.0.2**：GitHub 仓库 + jsDelivr / ghfast / gh-proxy 更新源与下载镜像；未签名官方清单支持。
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
