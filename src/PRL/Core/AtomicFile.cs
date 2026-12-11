using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace PRL.Core
{
    /// <summary>
    /// 原子写文件：唯一临时文件 → 刷盘 → File.Replace 原子替换，绝不在替换前删除旧文件。
    /// 这样即使进程在保存过程中崩溃，目标文件要么是旧版本，要么是新版本，不会凭空消失。
    /// </summary>
    public static class AtomicFile
    {
        public static void WriteAllText(string path, string text, Encoding encoding = null)
            => WriteAllBytes(path, (encoding ?? new UTF8Encoding(false)).GetBytes(text ?? ""));

        public static void WriteAllBytes(string path, byte[] bytes)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = Path.Combine(dir ?? ".", Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                RestrictToCurrentUser(tmp);
                if (File.Exists(path))
                {
                    var backup = path + ".bak";
                    Util.TryDelete(backup);
                    File.Replace(tmp, path, backup, true);
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            finally
            {
                Util.TryDelete(tmp);
            }
        }

        /// <summary>临时文件只给当前 Windows 用户访问；含令牌或账户数据的文件不应被同机其他用户读取。</summary>
        public static void RestrictToCurrentUser(string path)
        {
            try
            {
                var user = WindowsIdentity.GetCurrent().User;
                if (user == null) return;
                var security = new FileSecurity();
                security.SetOwner(user);
                security.SetAccessRuleProtection(true, false);
                security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, AccessControlType.Allow));
                File.SetAccessControl(path, security);
            }
            catch (Exception ex)
            {
                Log.Warn("设置文件 ACL 失败：" + ex.Message);
            }
        }

        /// <summary>目标缺失但上次替换留下了 .bak 时，用备份恢复。</summary>
        public static bool TryRestoreBackup(string path)
        {
            try
            {
                var backup = path + ".bak";
                if (File.Exists(path) || !File.Exists(backup)) return false;
                File.Copy(backup, path, false);
                Log.Warn("目标文件缺失，已从备份恢复：" + Path.GetFileName(path));
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("从备份恢复失败：" + ex.Message);
                return false;
            }
        }
    }
}
