using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using PRL;
using PRL.Accounts;
using PRL.Content;
using PRL.Core;
using PRL.Game;
using PRL.Update;

namespace PRL.Tests
{
    /// <summary>
    /// 无第三方依赖的最小回归测试。运行：dotnet run --project tests\PRL.Tests -c Release
    /// </summary>
    static class Program
    {
        static int _failed;
        static int _passed;

        static void Check(bool ok, string name, string detail = null)
        {
            if (ok) { _passed++; Console.WriteLine("  OK   " + name); }
            else { _failed++; Console.WriteLine("  FAIL " + name + (detail == null ? "" : "  " + detail)); }
        }

        static void Throws(Action action, string name)
        {
            try { action(); Check(false, name, "没有抛出异常"); }
            catch { Check(true, name); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("PRL 安全 / 可靠性最小测试");

            TestUpdateSource();
            TestDownloadUrl();
            TestCrypto();
            TestPathGuard();
            TestAtomicFile();
            TestVersionMerge();
            TestModpack();
            TestVersionsAndInvite();
            TestOAuthState();
            TestManifest(args.FirstOrDefault());

            Console.WriteLine();
            Console.WriteLine($"通过 {_passed}，失败 {_failed}");
            return _failed == 0 ? 0 : 1;
        }

        static void TestUpdateSource()
        {
            Console.WriteLine("[更新源]");
            Check(Branding.IsOfficialUpdateSource("https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/release/update.json"), "官方 raw 清单");
            Check(!Branding.IsOfficialUpdateSource("https://ghfast.top/https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/release/update.json"), "拒绝第三方代理作为清单源");
            Check(!Branding.IsOfficialUpdateSource("https://gh-proxy.com/https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/release/update.json"), "拒绝 gh-proxy 作为清单源");
            Check(Branding.IsOfficialUpdateSource("https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/release/update.json?t=123"), "官方清单允许缓存查询串");
            Check(!Branding.IsOfficialUpdateSource("https://evil.example/github.com/helloword100/PoorRainLauncher_PRL/update.json"), "拒绝包含官方字符串的恶意域名");
            Check(!Branding.IsOfficialUpdateSource("http://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/update.json"), "拒绝非 HTTPS");
            Check(!Branding.IsOfficialUpdateSource("https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL.evil.example/main/update.json"), "拒绝后缀伪装");
        }

        static void TestDownloadUrl()
        {
            Console.WriteLine("[下载地址]");
            Check(Branding.IsTrustedDownloadUrl("https://github.com/helloword100/PoorRainLauncher_PRL/releases/download/v2.0.5/PRL.exe"), "GitHub Release");
            Check(Branding.IsTrustedDownloadUrl("https://github.com/helloword100/PoorRainLauncher_PRL/releases/latest/download/PRL.exe"), "GitHub latest");
            Check(Branding.IsTrustedDownloadUrl("https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/PRL.exe"), "raw");
            Check(Branding.IsTrustedDownloadUrl("https://ghfast.top/https://raw.githubusercontent.com/helloword100/PoorRainLauncher_PRL/main/PRL.exe"), "ghfast");
            Check(Branding.IsTrustedDownloadUrl("https://ghfast.top/https://github.com/helloword100/PoorRainLauncher_PRL/releases/download/v2.0.5/PRL.exe"), "ghfast Release 镜像");
            Check(!Branding.IsTrustedDownloadUrl("https://evil.example/PRL.exe"), "拒绝未知域名");
            Check(!Branding.IsTrustedDownloadUrl("https://github.com/helloword100/OtherRepo/releases/download/v1/PRL.exe"), "拒绝其他仓库");
        }

        static void TestCrypto()
        {
            Console.WriteLine("[签名]");
            var (priv, pub) = UpdateCrypto.GenerateKey(2048);
            var fp = UpdateCrypto.Fingerprint(pub);
            Check(fp.Length == 64, "完整指纹为 64 位", fp);
            Check(UpdateCrypto.ShortFingerprint(pub) == fp.Substring(0, 16), "短指纹兼容");
            var payload = JNode.Obj().Set("app", "PRL").Set("version", "9.9.9");
            var env = UpdateCrypto.MakeEnvelope(payload, priv, pub);
            var opened = UpdateCrypto.Open(env, new[] { pub });
            Check(opened != null && opened.Value.payload["version"].Str == "9.9.9", "签名验证通过");
            var tampered = JNode.Parse(env.ToJson(false));
            tampered["signatures"][0].Set("sig", Convert.ToBase64String(new byte[256]));
            Check(UpdateCrypto.Open(tampered, new[] { pub }) == null, "篡改签名被拒绝");
            Check(UpdateCrypto.Open(env, new[] { UpdateCrypto.GenerateKey(2048).publicXml }) == null, "不信任的钥匙被拒绝");
        }

        static void TestPathGuard()
        {
            Console.WriteLine("[路径防护]");
            var root = Path.Combine(Path.GetTempPath(), "prl-path-test");
            Check(PathGuard.Resolve(root, "mods/a.jar") != null, "普通相对路径");
            Check(PathGuard.Resolve(root, "..\\evil.txt") == null, "拒绝 ..");
            Check(PathGuard.Resolve(root, "C:\\Windows\\evil.txt") == null, "拒绝盘符");
            Check(PathGuard.Resolve(root, "file.txt:ads") == null, "拒绝备用数据流");
            Check(PathGuard.Resolve(root, "a/../../evil.txt") == null, "拒绝嵌套 ..");
            Check(PathGuard.Resolve(root, "") == null, "拒绝空路径");
        }

        static void TestAtomicFile()
        {
            Console.WriteLine("[原子保存]");
            var dir = Path.Combine(Environment.CurrentDirectory, "prl-atomic-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "config.json");
            try
            {
                AtomicFile.WriteAllText(path, "v1");
                Check(File.ReadAllText(path) == "v1", "首次写入");
            }
            catch (Exception ex)
            {
                Check(false, "原子写异常", ex.GetType().FullName + ": " + ex.Message);
                return;
            }
            AtomicFile.WriteAllText(path, "v2");
            Check(File.ReadAllText(path) == "v2", "覆盖写入");
            Check(File.Exists(path + ".bak") && File.ReadAllText(path + ".bak") == "v1", "保留上一版本备份");
            AtomicFile.WriteAllText(path, "v3");
            File.Delete(path);
            Check(AtomicFile.TryRestoreBackup(path), "目标缺失时可恢复");
            Check(File.ReadAllText(path) == "v2", "恢复的是上一版本");
            var tmpLeft = Directory.GetFiles(dir, "*.tmp");
            Check(tmpLeft.Length == 0, "没有残留临时文件");
            Directory.Delete(dir, true);
        }

        static void TestVersionMerge()
        {
            Console.WriteLine("[版本 JSON 合并]");
            var parent = JNode.Parse(@"{
              ""id"":""1.20.1"",
              ""mainClass"":""old.Main"",
              ""libraries"":[{""name"":""a:b:1""},{""name"":""e:f:1""}],
              ""arguments"":{""game"":[""--old""]}
            }");
            var child = JNode.Parse(@"{
              ""id"":""custom"",
              ""mainClass"":""new.Main"",
              ""libraries"":[{""name"":""a:b:1""},{""name"":""c:d:1""}],
              ""arguments"":{""game"":[""--new""]}
            }");
            var merged = VersionInfo.Merge(child, parent);
            Check(merged["mainClass"].Str == "new.Main", "子版本覆盖 mainClass");
            Check(merged["id"].Str == "custom", "子版本覆盖 id");
            var libs = merged["libraries"].Select(l => l["name"].Str).ToList();
            Check(libs.Count == 3 && libs.Contains("a:b:1") && libs.Contains("e:f:1") && libs.Contains("c:d:1"), "libraries 合并并按 Maven 去重", string.Join(",", libs));
            var args = merged["arguments"]["game"].StrList();
            Check(args.SequenceEqual(new[] { "--old", "--new" }), "arguments 追加", string.Join(" ", args));
        }

        static string MakeMrpack(string indexPath, string json)
        {
            var path = Path.Combine(Environment.CurrentDirectory, "test-" + Guid.NewGuid().ToString("N") + ".mrpack");
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry(indexPath).Open(), new System.Text.UTF8Encoding(false)))
                writer.Write(json);
            return path;
        }

        static void TestModpack()
        {
            Console.WriteLine("[整合包清单]");
            var valid = @"{
              ""formatVersion"":1,""game"":""minecraft"",""versionId"":""1.0"",""name"":""Test Pack"",
              ""dependencies"":{""minecraft"":""1.20.1"",""fabric-loader"":""0.15.0""},
              ""files"":[{""path"":""mods/a.jar"",""hashes"":{""sha1"":""0123456789012345678901234567890123456789""},""downloads"":[""https://example.com/a.jar""],""fileSize"":1}]
            }";
            var good = MakeMrpack("modrinth.index.json", valid);
            try
            {
                var info = ModpackImporter.ReadInfo(good);
                Check(info.Format == ModpackFormat.Modrinth && info.McVersion == "1.20.1" && info.Files.Count == 1, "解析 .mrpack 清单");
            }
            catch (Exception ex) { Check(false, "解析 .mrpack 清单", ex.Message); }
            finally { File.Delete(good); }

            var bad = valid.Replace("mods/a.jar", "../evil.jar");
            var evil = MakeMrpack("modrinth.index.json", bad);
            Throws(() => ModpackImporter.ReadInfo(evil), "拒绝整合包路径穿越");
            File.Delete(evil);
        }

        static void TestVersionsAndInvite()
        {
            Console.WriteLine("[版本比较 / 邀请码]");
            Check(Util.CompareVersion("1.20.5", "1.20.4") > 0, "1.20.5 > 1.20.4");
            Check(Util.CompareVersion("1.20.5-pre1", "1.20.5") < 0, "预发布版小于正式版");
            Check(Util.CompareVersion("26.3", "1.21.11") > 0, "新版本号大于旧版本号");
            var room = new EasyTierManager.RoomInfo
            {
                Version = 1,
                NetworkName = "prl-test",
                NetworkSecret = "secret",
                GamePort = 25565,
                HostId = "abc123",
            };
            room.Peers.Add("tcp://hub.example:11010");
            var code = EasyTierManager.InviteCode(room);
            var parsed = EasyTierManager.ParseInviteCode(code);
            Check(parsed.NetworkName == room.NetworkName && parsed.NetworkSecret == room.NetworkSecret && parsed.GamePort == 25565, "邀请码往返");
            Check(parsed.Peers.Count == 1 && parsed.Peers[0] == "tcp://hub.example:11010", "邀请码保留共享节点");
        }

        static void TestOAuthState()
        {
            Console.WriteLine("[OAuth state]");
            var a = MicrosoftAuth.NewState();
            var b = MicrosoftAuth.NewState();
            Check(a.Length == 32 && a != b, "state 随机且长度足够");
            Check(MicrosoftAuth.BrowserAuthorizeUrl(a).Contains("state=" + a), "授权 URL 带 state");
        }

        static void TestManifest(string manifest)
        {
            Console.WriteLine("[发布清单]");
            var path = manifest;
            if (string.IsNullOrEmpty(path))
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "release", "update.json"))) dir = dir.Parent;
                if (dir != null) path = Path.Combine(dir.FullName, "release", "update.json");
            }
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Check(false, "找到 release/update.json", path);
                return;
            }
            var root = JNode.ParseFile(path);
            if (root["payload"].Str != null)
            {
                var opened = UpdateCrypto.Open(root, Branding.TrustedKeys);
                Check(opened != null, "官方清单签名有效（内置公钥）");
                if (opened == null) return;
                root = opened.Value.payload;
            }
            Check(root["version"].Str == "2.0.5", "版本号", root["version"].Str);
            var sha = root["file"]["sha256"].Str ?? "";
            Check(sha.Length == 64 && sha.All(Uri.IsHexDigit), "SHA-256 格式");
            var urls = root["file"]["urls"].StrList();
            var bad = urls.Where(u => !Branding.IsTrustedDownloadUrl(u)).ToList();
            Check(urls.Count > 0 && bad.Count == 0, "所有下载地址都在信任域名内", string.Join("; ", bad));
            Check(urls.Any(u => u.Contains("/releases/download/v")), "清单包含 GitHub Release 资产");
        }
    }
}
