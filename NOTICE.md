# NOTICE / 署名与许可

PoorRain Launcher（PRL）是一个把 PCL2 的界面/交互习惯与 OpenLauncher 的启动内核组合起来的私人构建。

## OpenLauncher（启动内核）

- 上游：https://honghemc.cn/openlauncher/
- 许可：GNU General Public License v3.0（见 `LICENSE`）
- PRL 对 OpenLauncher 源码的修改：
  - 命名空间、程序集名与品牌改为 PRL；
  - 默认数据目录改为 `PRL`；
  - 更新源改为 PRL 自己的固定 GitHub 地址，不使用 OpenLauncher 官方更新源（避免把 PRL 覆盖成上游启动器）；
  - 新增 PCL 风格主界面（标题栏、导航、启动页、雨滴控件）；
  - 新增联机页：服务器列表、Server List Ping、局域网扫描、快速进服；
  - 新增 PCL 配置/游戏目录迁移；
  - 版本设置目录、UI 样式与少量提示文案调整。
- 修改后的完整源码随发布包提供（`PRL-2.0.5-src.zip`），并按 GPL-3.0 授权。

## Plain Craft Launcher 2（界面与交互参考）

- 上游：https://github.com/Hex-Dragon/PCL2
- 作者：龙腾猫跃 / Hex-Dragon 及 PCL 贡献者。
- PRL 没有把 PCL2 的 VB 源码编译进程序，也没有随二进制分发 PCL2 的源码或美术资源；只参考了其公开界面结构、导航方式、文案风格与设置文件格式（用于迁移）。
- PRL 不是 PCL 官方发行版，不代表 PCL 作者。PCL2 的源码与发行受《PCL 分发有限许可》和《PCL 存储库合理使用指南》约束；公开分发 PRL 前请自行确认合规性。

## 第三方服务与项目

BMCLAPI（bangbang93）、MCIM、Modrinth、CurseForge、authlib-injector（yushijinhun）、Fabric、Quilt、Forge、NeoForge、Mojang。

联机房间使用 [EasyTier](https://github.com/EasyTier/EasyTier)（LGPL-3.0），由 PRL 在首次使用时从 exe 内释放，不额外下载。EasyTier 的源码与许可从其上游获取。

微软网页登录使用 Microsoft Edge WebView2（Microsoft.Web.WebView2 SDK）承载微软自己的登录页面。兼容登录使用 Minecraft Java 版公开客户端 ID `00000000402b5328`，不是 PRL 私有的 Azure 应用；请遵守 Microsoft / Mojang 的服务条款，有条件时换用自己的 Azure Client ID。

Minecraft 是 Mojang AB 的商标；PRL 与 Mojang、Microsoft 无关。

## 图标

`src/PRL/Assets/icon.png` 与 `icon.ico` 为 PRL 自制图标（雨云 + 草方块），不包含 PCL2 或 OpenLauncher 的图标资源。
