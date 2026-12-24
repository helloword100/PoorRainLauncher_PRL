using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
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
            TestMirrors();
            TestCrypto();
            TestPathGuard();
            TestAtomicFile();
            TestVersionMerge();
            TestModpack();
            TestVersionsAndInvite();
            TestOfflineSkin();
            TestOfflineSkinPack();
            TestMojangSkin();
            if (args.Any(a => a == "--live")) TestMojangSkinLive();
            TestOAuthState();
            TestManifest(args.FirstOrDefault(a => !a.StartsWith("--")));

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

        static void TestMirrors()
        {
            Console.WriteLine("[镜像回退]");
            Mirrors.Reload();
            var manifest = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
            var list = Mirrors.Expand(manifest);
            Check(list.Count > 2, "官方地址展开出多个候选");
            Check(list.Any(x => x.Contains("bmclapi2.bangbang93.com")), "包含 BMCLAPI");
            Check(list.Any(x => x.Contains("mirror.hkmc.online")), "包含人民镜像");
            Check(list[0].Contains("bmclapi2.bangbang93.com"), "BMCLAPI 排在人民镜像前", list[0]);
            Check(list[list.Count - 1] == manifest, "官方源垫底");

            // 镜像改写过的地址（版本 JSON 里的 URL）还原后仍然能换到其他来源
            var rewritten = "https://mirror.hkmc.online/v1/packages/abc123/1.20.1.json";
            var fallback = Mirrors.Expand(rewritten);
            Check(fallback.Any(x => x.StartsWith("https://bmclapi2.bangbang93.com/v1/packages/abc123/1.20.1.json", StringComparison.Ordinal)), "hkmc 改写地址可回退 BMCLAPI");
            Check(fallback.Any(x => x == "https://piston-meta.mojang.com/v1/packages/abc123/1.20.1.json"), "hkmc 改写地址可还原官方");

            var asset = "https://mirror.hkmc.online/assets/ab/abcdef0123";
            Check(Mirrors.Expand(asset).Any(x => x == "https://resources.download.minecraft.net/ab/abcdef0123"), "hkmc 资源地址可还原官方");

            var bmclapi = "https://bmclapi2.bangbang93.com/v1/objects/abc/client.jar";
            Check(Mirrors.Expand(bmclapi).Any(x => x == "https://piston-data.mojang.com/v1/objects/abc/client.jar"), "BMCLAPI 改写地址可还原官方");

            var lib = "https://mirror.hkmc.online/maven/net/fabricmc/fabric-loader/0.15.11/fabric-loader-0.15.11.jar";
            Check(Mirrors.Expand(lib).Any(x => x.StartsWith("https://maven.fabricmc.net/net/fabricmc/fabric-loader/", StringComparison.Ordinal)), "hkmc maven 地址可还原到对应官方 maven");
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
            Check(Branding.IsTrustedDownloadUrl("https://cdn.bbsmc.net/bbsmc/data/abc123/versions/def456/PRL.exe"), "BBSMC CDN");
            Check(!Branding.IsTrustedDownloadUrl("https://cdn.bbsmc.net/other/PRL.exe"), "拒绝 BBSMC CDN 的其他路径");
            Check(!Branding.IsTrustedDownloadUrl("https://bbsmc.net/bbsmc/data/PRL.exe"), "拒绝非 CDN 的 bbsmc 域名");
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

        static void TestOfflineSkin()
        {
            Console.WriteLine("[离线皮肤]");
            var png = Path.Combine(Environment.CurrentDirectory, "test-skin-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (var bmp = new System.Drawing.Bitmap(64, 64))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.SteelBlue);
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                var acc = OfflineAuth.Create("PRLSkinTest");
                var err = OfflineSkin.Save(acc, png, true);
                Check(err == null, "保存离线皮肤", err);
                Check(File.Exists(OfflineSkin.PathFor(acc)), "皮肤文件落在 PRL\\skins");
                Check(acc.SkinSlim && !string.IsNullOrEmpty(acc.SkinFile), "保存皮肤模型");
                var clone = Account.FromJson(acc.ToJson());
                Check(clone != null && clone.SkinFile == acc.SkinFile && clone.SkinSlim, "皮肤字段随账号序列化");
                var head = Skins.GetHeadAsync(acc, 64).GetAwaiter().GetResult();
                Check(head != null && head.PixelWidth == 64 && head.PixelHeight == 64, "离线皮肤渲染头像");
                OfflineSkin.Clear(acc);
                Check(!File.Exists(OfflineSkin.PathFor(acc)), "清除离线皮肤");
                AccountStore.Remove(acc);
            }
            catch (Exception ex) { Check(false, "离线皮肤流程", ex.Message); }
            finally { try { File.Delete(png); } catch { } }
        }

        static void TestOfflineSkinPack()
        {
            Console.WriteLine("[离线皮肤资源包]");
            var root = Path.Combine(Environment.CurrentDirectory, "prl-skin-repo-" + Guid.NewGuid().ToString("N"));
            var png = Path.Combine(root, "skin.png");
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "versions", "test"));
                using (var bmp = new System.Drawing.Bitmap(64, 64))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.IndianRed);
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                var json = @"{""id"":""test"",""mainClass"":""net.minecraft.client.main.Main"",""clientVersion"":""1.20.1"",""releaseTime"":""2023-06-12T00:00:00Z"",""libraries"":[]}";
                File.WriteAllText(Path.Combine(root, "versions", "test", "test.json"), json);
                var repo = new GameRepo(root);
                var inst = new Instance(repo, "test");
                var acc = OfflineAuth.Create("PRLSkinPack");
                var err = OfflineSkin.Save(acc, png, false);
                Check(err == null, "准备离线皮肤");
                OfflineSkin.Prepare(inst, acc, inst.Info);
                var pack = Path.Combine(root, "resourcepacks", OfflineSkin.PackName);
                Check(File.Exists(pack), "生成 PRL-Skin.zip");
                using (var zip = ZipFile.OpenRead(pack))
                {
                    Check(zip.GetEntry("pack.mcmeta") != null, "资源包 pack.mcmeta");
                    Check(zip.GetEntry("assets/minecraft/textures/entity/player/wide/steve.png") != null, "1.20.1 宽手臂纹理");
                }
                var options = File.ReadAllText(Path.Combine(root, "options.txt"));
                Check(options.Contains("file/" + OfflineSkin.PackName), "options.txt 启用资源包");
                OfflineSkin.Clear(acc);
                OfflineSkin.Prepare(inst, acc, inst.Info);
                Check(!File.Exists(pack), "清除皮肤后删除资源包");
                Check(!File.ReadAllText(Path.Combine(root, "options.txt")).Contains("file/" + OfflineSkin.PackName), "options.txt 移除资源包");
                AccountStore.Remove(acc);
            }
            catch (Exception ex) { Check(false, "离线皮肤资源包流程", ex.Message); }
            finally { try { Directory.Delete(root, true); } catch { } }
        }

        static void TestMojangSkin()
        {
            Console.WriteLine("[Mojang 皮肤]");
            Check(MojangSkins.IsUuid("069a79f444e94726a5befca90e38aaf5"), "识别 32 位 UUID");
            Check(MojangSkins.IsUuid("069a79f4-44e9-4726-a5be-fca90e38aaf5"), "识别带横线 UUID");
            Check(!MojangSkins.IsUuid("Notch"), "正版 ID 不是 UUID");
            Check(!MojangSkins.IsUuid(""), "空输入不是 UUID");
            Check(!MojangSkins.IsUuid("hello world"), "乱输入不是 UUID");

            var slimProfile = MojangSkins.ParseProfile(Profile("Notch", "069a79f444e94726a5befca90e38aaf5", "http://textures.minecraft.net/texture/abc", "slim", null));
            Check(slimProfile != null && slimProfile.Name == "Notch", "解析档案名字");
            Check(slimProfile.Uuid == "069a79f444e94726a5befca90e38aaf5", "解析档案 UUID");
            Check(slimProfile.Slim, "解析 slim 细手臂");
            Check(slimProfile.SkinUrl == "http://textures.minecraft.net/texture/abc", "解析皮肤地址");
            Check(string.IsNullOrEmpty(slimProfile.CapeUrl), "没有披风");

            var wideProfile = MojangSkins.ParseProfile(Profile("Steve", null, "https://textures.minecraft.net/texture/def", null, "https://textures.minecraft.net/texture/cape"));
            Check(!wideProfile.Slim, "没有 model 时按粗手臂");
            Check(wideProfile.CapeUrl != null && wideProfile.CapeUrl.EndsWith("/cape"), "解析披风地址");

            var noSkin = MojangSkins.ParseProfile(Profile("Nobody", null, null, null, null));
            Check(noSkin != null && string.IsNullOrEmpty(noSkin.SkinUrl), "没有皮肤时地址为空");

            var broken = JNode.Obj().Set("id", "069a79f444e94726a5befca90e38aaf5").Set("name", "Broken")
                .Set("properties", JNode.Arr(new[] { JNode.Obj().Set("name", "textures").Set("value", "!!!not-base64!!!") }));
            var brokenSkin = MojangSkins.ParseProfile(broken);
            Check(brokenSkin != null && string.IsNullOrEmpty(brokenSkin.SkinUrl), "坏 textures 属性不抛异常");

            // 从 Mojang 拿到的字节直接落盘，不用经过临时文件
            var acc = OfflineAuth.Create("PRLMojangSkin");
            try
            {
                byte[] png;
                using (var bmp = new System.Drawing.Bitmap(64, 64))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                using (var ms = new MemoryStream())
                {
                    g.Clear(System.Drawing.Color.SeaGreen);
                    bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    png = ms.ToArray();
                }
                var err = OfflineSkin.SaveBytes(acc, png, true, "Mojang · Notch");
                Check(err == null, "保存 Mojang 皮肤字节", err);
                Check(File.Exists(OfflineSkin.PathFor(acc)), "Mojang 皮肤写入 PRL\\skins");
                Check(acc.SkinSource == "Mojang · Notch", "记录皮肤来源");
                Check(Account.FromJson(acc.ToJson()).SkinSource == "Mojang · Notch", "皮肤来源随账号序列化");
                Check(OfflineSkin.SaveBytes(acc, new byte[0], false, null) != null, "拒绝空的皮肤数据");
            }
            catch (Exception ex) { Check(false, "Mojang 皮肤保存流程", ex.Message); }
            finally { OfflineSkin.Clear(acc); AccountStore.Remove(acc); }
        }

        /// <summary>联网检查（tests ... --live）：真实查一次 Mojang，确认接口与解析都没变</summary>
        static void TestMojangSkinLive()
        {
            Console.WriteLine("[Mojang 皮肤 · 联网]");
            try
            {
                var skin = MojangSkins.FetchAsync("Notch", System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                Check(skin != null && skin.Name == "Notch", "联网查询正版 ID");
                Check(skin.Png != null && skin.Png.Length > 0, "下载皮肤 PNG");
                Check(Skins.RenderHead(skin.Png, 64) != null, "联网皮肤可以渲染");
                Check(!skin.Slim, "Notch 是粗手臂");

                var byUuid = MojangSkins.FetchAsync("069a79f4-44e9-4726-a5be-fca90e38aaf5", System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                Check(byUuid != null && !string.IsNullOrEmpty(byUuid.SkinUrl), "按 UUID 查询");
            }
            catch (Exception ex) { Check(false, "联网查询 Mojang", ex.Message); }

            try
            {
                MojangSkins.FetchAsync("prl_no_such_player_" + Guid.NewGuid().ToString("N").Substring(0, 6), System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                Check(false, "不存在的正版 ID 会报错");
            }
            catch (AuthException) { Check(true, "不存在的正版 ID 会报错"); }
            catch (Exception ex) { Check(false, "不存在的正版 ID 会报错", ex.GetType().Name + " " + ex.Message); }
        }

        /// <summary>造一个会话服务器档案（textures 属性是 Base64 的 JSON）</summary>
        static JNode Profile(string name, string id, string skin, string model, string cape)
        {
            var textures = JNode.Obj();
            if (skin != null)
            {
                var skinNode = JNode.Obj().Set("url", skin);
                if (model != null) skinNode.Set("metadata", JNode.Obj().Set("model", model));
                textures.Set("SKIN", skinNode);
            }
            if (cape != null) textures.Set("CAPE", JNode.Obj().Set("url", cape));
            var value = Convert.ToBase64String(Encoding.UTF8.GetBytes(JNode.Obj().Set("textures", textures).ToJson(false)));
            return JNode.Obj()
                .Set("id", id)
                .Set("name", name)
                .Set("properties", JNode.Arr(new[] { JNode.Obj().Set("name", "textures").Set("value", value) }));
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
            Check(root["version"].Str == "2.0.7", "版本号", root["version"].Str);
            var sha = root["file"]["sha256"].Str ?? "";
            Check(sha.Length == 64 && sha.All(Uri.IsHexDigit), "SHA-256 格式");
            var urls = root["file"]["urls"].StrList();
            var bad = urls.Where(u => !Branding.IsTrustedDownloadUrl(u)).ToList();
            Check(urls.Count > 0 && bad.Count == 0, "所有下载地址都在信任域名内", string.Join("; ", bad));
            Check(urls.Any(u => u.Contains("/releases/download/v")), "清单包含 GitHub Release 资产");
        }
    }
}
