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
