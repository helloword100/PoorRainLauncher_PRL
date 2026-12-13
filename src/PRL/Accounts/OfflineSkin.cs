using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;
using PRL.Core;
using PRL.Game;

namespace PRL.Accounts
{
    /// <summary>
    /// 离线账号的本地皮肤：头像直接读本地 PNG；进游戏时生成一个只替换默认 Steve/Alex 纹理的资源包，
    /// 并写进 options.txt 的 resourcePacks。这样离线账号也能在单人/离线服看到自己的皮肤。
    /// 这是启动器侧的资源包替换，不会上传皮肤，也不会改变服务器上的皮肤。
    /// </summary>
    public static class OfflineSkin
    {
        public const string PackName = "PRL-Skin.zip";
        const string PackEntry = "file/" + PackName;

        public static string Dir => Paths.Ensure(Path.Combine(Paths.DataDir, "skins"));

        public static string PathFor(Account acc)
        {
            if (acc == null) return null;
            var name = string.IsNullOrWhiteSpace(acc.SkinFile) ? acc.Id + ".png" : Path.GetFileName(acc.SkinFile);
            if (string.IsNullOrWhiteSpace(name)) name = acc.Id + ".png";
            return Path.Combine(Dir, name);
        }

        public static bool HasSkin(Account acc) => acc != null && acc.Type == AccountType.Offline && File.Exists(PathFor(acc));

        /// <summary>校验并保存 PNG；返回错误信息，成功返回 null。</summary>
        public static string Save(Account acc, string sourcePng, bool slim)
        {
            if (acc == null) return "账号为空";
            try
            {
                return SaveBytes(acc, File.ReadAllBytes(sourcePng), slim, "本地文件");
            }
            catch (Exception ex)
            {
                return "皮肤图片无效：" + ex.Message;
            }
        }

        /// <summary>校验并保存 PNG 数据（从 Mojang 下载的皮肤也走这里）；返回错误信息，成功返回 null。</summary>
        public static string SaveBytes(Account acc, byte[] data, bool slim, string source)
        {
            if (acc == null) return "账号为空";
            if (acc.Type != AccountType.Offline) return "只有离线账号支持本地皮肤";
            if (data == null || data.Length == 0) return "皮肤数据是空的";
            if (data.Length > 4 * 1024 * 1024) return "皮肤文件过大（最多 4 MB）";
            try
            {
                var head = Skins.RenderHead(data, 64); // 同时校验 64x32 / 64x64 及高清皮肤
                if (head == null) return "皮肤图片无法读取";
                var path = Path.Combine(Dir, acc.Id + ".png");
                AtomicFile.WriteAllBytes(path, data);
                acc.SkinFile = Path.GetFileName(path);
                acc.SkinSlim = slim;
                acc.SkinSource = source;
                AccountStore.AddOrUpdate(acc);
                Skins.Invalidate(acc);
                return null;
            }
            catch (Exception ex)
            {
                return "皮肤图片无效：" + ex.Message;
            }
        }

        public static void Clear(Account acc)
        {
            if (acc == null) return;
            try { Util.TryDelete(PathFor(acc)); } catch { }
            acc.SkinFile = null;
            acc.SkinSlim = false;
            acc.SkinSource = null;
            AccountStore.AddOrUpdate(acc);
            Skins.Invalidate(acc);
        }

        /// <summary>启动前调用：有皮肤就生成并启用资源包，没有就清理旧资源包。</summary>
        public static void Prepare(Instance inst, Account acc, VersionInfo info)
        {
            if (inst == null || info == null) return;
            var pack = Path.Combine(inst.GameDir, "resourcepacks", PackName);
            bool wanted = HasSkin(acc);
            if (!wanted)
            {
                Util.TryDelete(pack);
                RemoveFromOptions(inst);
                return;
            }

            // 1.13 以前 resourcePacks 的写法不同，先只支持 1.13+，避免破坏老版本 options。
            if (Util.CompareVersion(info.McVersion, "1.13") < 0)
            {
                Log.Warn($"Minecraft {info.McVersion} 不支持 PRL 的离线皮肤资源包，已跳过");
                return;
            }

            var data = File.ReadAllBytes(PathFor(acc));
            BuildPack(pack, data, acc.SkinSlim, info);
            EnableInOptions(inst);
            Log.Info($"已为离线账号 {acc.Name} 应用本地皮肤资源包");
        }

        static void BuildPack(string path, byte[] skin, bool slim, VersionInfo info)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    var meta = JNode.Obj().Set("pack", JNode.Obj()
                        .Set("pack_format", PackFormat(info))
                        .Set("description", "PRL 离线皮肤")
                        .Set("supported_formats", JNode.Obj().Set("min_inclusive", 1).Set("max_inclusive", 99)));
                    WriteEntry(zip, "pack.mcmeta", Encoding.UTF8.GetBytes(meta.ToJson(true)));

                    var model = slim ? "slim" : "wide";
                    if (Util.CompareVersion(info.McVersion, "1.19.3") >= 0)
                    {
                        foreach (var name in new[] { "alex", "ari", "efe", "kai", "makena", "noor", "steve", "sunny", "zuri" })
                            WriteEntry(zip, $"assets/minecraft/textures/entity/player/{model}/{name}.png", skin);
                    }
                    else
                    {
                        WriteEntry(zip, "assets/minecraft/textures/entity/" + (slim ? "alex.png" : "steve.png"), skin);
                    }
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            finally { Util.TryDelete(tmp); }
        }

        static int PackFormat(VersionInfo info)
        {
            var declared = info.Json["pack_version"]["resource"].IntOr(0);
            if (declared > 0) return declared;
            var mc = info.McVersion ?? "";
            if (Util.CompareVersion(mc, "1.9") < 0) return 1;
            if (Util.CompareVersion(mc, "1.11") < 0) return 2;
            if (Util.CompareVersion(mc, "1.13") < 0) return 3;
            if (Util.CompareVersion(mc, "1.15") < 0) return 4;
            if (Util.CompareVersion(mc, "1.16.2") < 0) return 5;
            if (Util.CompareVersion(mc, "1.17") < 0) return 6;
            if (Util.CompareVersion(mc, "1.18") < 0) return 7;
            if (Util.CompareVersion(mc, "1.19") < 0) return 8;
            if (Util.CompareVersion(mc, "1.19.3") < 0) return 9;
            if (Util.CompareVersion(mc, "1.20") < 0) return 12;
            if (Util.CompareVersion(mc, "1.20.2") < 0) return 15;
            if (Util.CompareVersion(mc, "1.20.3") < 0) return 18;
            if (Util.CompareVersion(mc, "1.20.5") < 0) return 22;
            if (Util.CompareVersion(mc, "1.21") < 0) return 32;
            if (Util.CompareVersion(mc, "1.21.2") < 0) return 34;
            if (Util.CompareVersion(mc, "1.21.4") < 0) return 42;
            if (Util.CompareVersion(mc, "1.21.5") < 0) return 46;
            if (Util.CompareVersion(mc, "1.21.6") < 0) return 55;
            return 63;
        }

        static void WriteEntry(ZipArchive zip, string name, byte[] data)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = e.Open()) s.Write(data, 0, data.Length);
        }

        static string OptionsPath(Instance inst) => Path.Combine(inst.GameDir, "options.txt");

        static void EnableInOptions(Instance inst)
        {
            var path = OptionsPath(inst);
            var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
            int idx = lines.FindIndex(l => l.StartsWith("resourcePacks:", StringComparison.Ordinal));
            var list = idx >= 0 ? ParsePacks(lines[idx].Substring("resourcePacks:".Length)) : new List<string>();
            list.RemoveAll(x => string.Equals(x, PackEntry, StringComparison.OrdinalIgnoreCase) || string.Equals(x, PackName, StringComparison.OrdinalIgnoreCase));
            list.Add(PackEntry);
            var value = "resourcePacks:" + JNode.Arr(list.Select(x => (JNode)x)).ToJson(false);
            if (idx >= 0) lines[idx] = value; else lines.Add(value);
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }

        static void RemoveFromOptions(Instance inst)
        {
            var path = OptionsPath(inst);
            if (!File.Exists(path)) return;
            var lines = File.ReadAllLines(path, Encoding.UTF8).ToList();
            int idx = lines.FindIndex(l => l.StartsWith("resourcePacks:", StringComparison.Ordinal));
            if (idx < 0) return;
            var list = ParsePacks(lines[idx].Substring("resourcePacks:".Length));
            int removed = list.RemoveAll(x => string.Equals(x, PackEntry, StringComparison.OrdinalIgnoreCase) || string.Equals(x, PackName, StringComparison.OrdinalIgnoreCase));
            if (removed == 0) return;
            lines[idx] = "resourcePacks:" + JNode.Arr(list.Select(x => (JNode)x)).ToJson(false);
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }

        static List<string> ParsePacks(string text)
        {
            var list = new List<string>();
            try
            {
                var node = JNode.Parse(text);
                foreach (var n in node) if (n.Str != null) list.Add(n.Str);
            }
            catch { }
            return list;
        }
    }
}
