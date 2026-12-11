using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace PRL.Core
{
    /// <summary>
    /// 壁纸定义：本地路径或 http(s) 图片地址。
    /// 远程图片缓存到 PRL\cache\wallpapers，之后离线也能用。
    /// </summary>
    public static class WallpaperStore
    {
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };

        public static async Task<string> ResolveAsync(string source)
        {
            source = (source ?? "").Trim();
            if (source.Length == 0) return null;

            if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var dir = Path.Combine(Paths.Cache, "wallpapers");
                    Directory.CreateDirectory(dir);
                    var key = Hash(source);
                    var cached = Path.Combine(dir, key + ".img");
                    if (File.Exists(cached)) return cached;

                    var bytes = await Http.GetByteArrayAsync(source).ConfigureAwait(false);
                    if (bytes == null || bytes.Length == 0 || bytes.Length > 40 * 1024 * 1024)
                        throw new Exception("图片为空或超过 40 MB");
                    var tmp = cached + ".tmp";
                    File.WriteAllBytes(tmp, bytes);
                    if (File.Exists(cached)) File.Delete(cached);
                    File.Move(tmp, cached);
                    return cached;
                }
                catch (Exception ex)
                {
                    Log.Warn("壁纸下载失败：" + source + "：" + ex.Message);
                    return null;
                }
            }

            return File.Exists(source) ? source : null;
        }

        static string Hash(string text)
        {
            using (var sha = SHA1.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
