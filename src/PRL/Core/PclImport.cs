using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PRL.Core
{
    /// <summary>
    /// 读取 PCL2 的游戏目录与启动设置。只读，不改 PCL 自己的文件。
    /// PCL 的设置分散在 PCL/Setup.ini 和游戏目录里的 PCL.ini，这里做一个温和的迁移。
    /// </summary>
    public static class PclImport
    {
        public class Result
        {
            public string GameDir { get; set; }
            public int Versions { get; set; }
            public string SelectedVersion { get; set; }
            public bool AddedGameFolder { get; set; }
            public List<string> Imported { get; } = new List<string>();
            public string Error { get; set; }
        }

        public class Candidate
        {
            public string Root { get; set; }
            public string GameDir { get; set; }
            public int Versions { get; set; }
            public string SelectedVersion { get; set; }
            public int Score { get; set; }
            public string Display => $"{GameDir}（{Versions} 个版本）";
        }

        /// <summary>
        /// 在 exe 附近、桌面和各个磁盘根目录找常见的 PCL 文件夹，不需要用户先手选。
        /// 只做浅层扫描，不会去遍历整个硬盘。
        /// </summary>
        public static List<Candidate> FindCandidates()
        {
            var roots = new List<string>();
            void add(string p)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p)) roots.Add(Path.GetFullPath(p));
                }
                catch { }
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            add(baseDir);
            try { add(Path.GetDirectoryName(baseDir.TrimEnd('\\'))); } catch { }
            try { add(Path.GetDirectoryName(Path.GetDirectoryName(baseDir.TrimEnd('\\')))); } catch { }
            add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            add(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));

            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    add(Path.Combine(drive.RootDirectory.FullName, "PCL"));
                    add(Path.Combine(drive.RootDirectory.FullName, "PCL2"));
                    add(Path.Combine(drive.RootDirectory.FullName, "Plain Craft Launcher 2"));
                    // 只扫磁盘根目录下名字像 PCL 的文件夹，避免遍历用户目录
                    foreach (var dir in Directory.GetDirectories(drive.RootDirectory.FullName))
                    {
                        var name = Path.GetFileName(dir);
                        if (name.IndexOf("PCL", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Plain Craft", StringComparison.OrdinalIgnoreCase) >= 0)
                            add(dir);
                    }
                }
            }
            catch { }

            var list = new List<Candidate>();
            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var game = ResolveGameDir(root);
                if (game == null) continue;
                var candidate = Inspect(game);
                if (candidate.Error != null || candidate.Versions <= 0) continue;
                var c = new Candidate
                {
                    Root = root,
                    GameDir = candidate.GameDir,
                    Versions = candidate.Versions,
                    SelectedVersion = candidate.SelectedVersion,
                };
                c.Score = c.Versions + (c.SelectedVersion != null ? 50 : 0) +
                          (File.Exists(Path.Combine(game, "PCL.ini")) ? 20 : 0);
                if (!list.Any(x => string.Equals(x.GameDir, c.GameDir, StringComparison.OrdinalIgnoreCase)))
                    list.Add(c);
            }
            return list.OrderByDescending(x => x.Score).ThenByDescending(x => x.Versions).ToList();
        }

        public static Result Inspect(string chosenPath)
        {
            var result = new Result();
            string gameDir = ResolveGameDir(chosenPath);
            if (gameDir == null)
            {
                result.Error = "没有在这个位置找到 .minecraft（或带 versions 文件夹的游戏目录）。";
                return result;
            }
            result.GameDir = gameDir;
            try
            {
                if (Directory.Exists(Path.Combine(gameDir, "versions")))
                    result.Versions = Directory.GetDirectories(Path.Combine(gameDir, "versions"))
                        .Count(d => File.Exists(Path.Combine(d, Path.GetFileName(d) + ".json")));
                var pclIni = Path.Combine(gameDir, "PCL.ini");
                if (File.Exists(pclIni))
                {
                    var ini = ReadIni(pclIni);
                    if (ini.TryGetValue("Version", out var v) && Directory.Exists(Path.Combine(gameDir, "versions", v)))
                        result.SelectedVersion = v;
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            return result;
        }

        public static Result Import(string chosenPath)
        {
            var result = Inspect(chosenPath);
            if (result.Error != null) return result;
            var gameDir = result.GameDir;

            // 1. 加入游戏目录列表
            var folders = Settings.GameFolders;
            var existing = folders.FirstOrDefault(f => string.Equals(Normalize(f.Path), Normalize(gameDir), StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                string name = new DirectoryInfo(gameDir).Name;
                if (string.Equals(name, ".minecraft", StringComparison.OrdinalIgnoreCase))
                    name = new DirectoryInfo(Path.GetDirectoryName(gameDir) ?? gameDir).Name;
                if (string.IsNullOrWhiteSpace(name) || string.Equals(name, "PCL", StringComparison.OrdinalIgnoreCase))
                    name = "PCL 游戏目录";
                else if (!name.StartsWith("PCL", StringComparison.OrdinalIgnoreCase))
                    name = "PCL · " + name;
                folders.Add(new GameFolder { Name = name, Path = gameDir });
                Settings.GameFolders = folders;
                result.AddedGameFolder = true;
                result.Imported.Add("游戏目录");
            }
            Settings.SelectedGameFolder = gameDir;

            // 2. 选中的版本
            if (!string.IsNullOrEmpty(result.SelectedVersion))
            {
                Settings.SelectedVersion = result.SelectedVersion;
                result.Imported.Add("当前版本 " + result.SelectedVersion);
            }

            // 3. 安全的启动设置（只认确实存在的路径和合法数字）
            var ini = FindPclSetup(chosenPath, gameDir);
            if (ini != null)
            {
                var s = ReadIni(ini);
                // PCL 的 Java 选择存在 LaunchArgumentJavaSelect（可能是空字符串 = 自动）
                if (s.TryGetValue("LaunchArgumentJavaSelect", out var java) &&
                    !string.IsNullOrWhiteSpace(java) && File.Exists(java.Trim('"')))
                {
                    Settings.JavaPath = java.Trim('"');
                    result.Imported.Add("Java 路径");
                }
                // PCL 的 JVM / 游戏参数键名与 OpenLauncher 不同
                if (s.TryGetValue("LaunchAdvanceJvm", out var jvm) && !string.IsNullOrWhiteSpace(jvm))
                {
                    Settings.JvmArgs = jvm.Trim();
                    result.Imported.Add("JVM 参数");
                }
                if (s.TryGetValue("LaunchAdvanceGame", out var gameArgs) && !string.IsNullOrWhiteSpace(gameArgs))
                {
                    Settings.GameArgs = gameArgs.Trim();
                    result.Imported.Add("游戏参数");
                }
                // LaunchRamType: 0 = 自动，1 = 手动。LaunchRamCustom 是 PCL 的非线性滑杆档位，不是 MB。
                if (s.TryGetValue("LaunchRamType", out var ramType) && ramType.Trim() == "1" &&
                    s.TryGetValue("LaunchRamCustom", out var ram) && int.TryParse(ram.Trim(), out var slot))
                {
                    int mb = (int)Math.Round(PclRamGb(slot) * 1024);
                    if (mb >= 512 && mb <= 262144)
                    {
                        Settings.MemoryAuto = false;
                        Settings.MemoryMb = mb;
                        result.Imported.Add($"内存约 {mb / 1024.0:0.#} GB");
                    }
                }
                // LaunchArgumentWindowWidth/Height 才是游戏窗口；WindowWidth/Height 是 PCL 启动器自己的窗口，PRL 不导入。
                if (s.TryGetValue("LaunchArgumentWindowWidth", out var w) && int.TryParse(w, out var width) && width >= 320 && width <= 10000)
                {
                    Settings.WindowWidth = width;
                    result.Imported.Add("游戏窗口宽度");
                }
                if (s.TryGetValue("LaunchArgumentWindowHeight", out var h) && int.TryParse(h, out var height) && height >= 240 && height <= 10000)
                {
                    Settings.WindowHeight = height;
                    result.Imported.Add("游戏窗口高度");
                }
            }

            return result;
        }

        /// <summary>PCL 的内存滑杆是分段线性档位，不是 MB。换算成 GB。</summary>
        static double PclRamGb(int slot)
        {
            if (slot < 0) return 2;
            if (slot <= 12) return slot * 0.1 + 0.3;
            if (slot <= 25) return (slot - 12) * 0.5 + 1.5;
            if (slot <= 33) return (slot - 25) * 1.0 + 8.0;
            return (slot - 33) * 2.0 + 16.0;
        }

        static string ResolveGameDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return null;
            path = Path.GetFullPath(path);
            if (Directory.Exists(Path.Combine(path, "versions")) && Directory.Exists(Path.Combine(path, "libraries")))
                return path;
            var sub = Path.Combine(path, ".minecraft");
            if (Directory.Exists(sub)) return sub;
            var nested = Path.Combine(path, "PCL", ".minecraft");
            if (Directory.Exists(nested)) return nested;
            if (string.Equals(Path.GetFileName(path.TrimEnd('\\', '/')), ".minecraft", StringComparison.OrdinalIgnoreCase))
                return path;
            return null;
        }

        static string FindPclSetup(string chosenPath, string gameDir)
        {
            var candidates = new List<string>();
            void addBase(string root)
            {
                if (string.IsNullOrEmpty(root)) return;
                candidates.Add(Path.Combine(root, "PCL", "Setup.ini"));
                candidates.Add(Path.Combine(root, "Setup.ini"));
            }
            addBase(chosenPath);
            if (Directory.Exists(chosenPath)) addBase(Path.GetFullPath(chosenPath));
            try { addBase(Path.GetDirectoryName(gameDir)); } catch { }
            addBase(gameDir);
            return candidates.FirstOrDefault(File.Exists);
        }

        static Dictionary<string, string> ReadIni(string file)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[")) continue;
                int i = line.IndexOf(':');
                if (i <= 0) i = line.IndexOf('=');
                if (i <= 0) continue;
                map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
            return map;
        }

        static string Normalize(string p)
        {
            try { return Path.GetFullPath(p).TrimEnd('\\', '/'); } catch { return p; }
        }
    }
}
