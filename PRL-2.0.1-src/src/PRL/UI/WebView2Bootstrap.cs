using System;
using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;
using PRL.Core;

namespace PRL.UI
{
    /// <summary>
    /// 单文件模式：WebView2 的托管 DLL 由 AssemblyResolve 从 exe 资源加载；
    /// 原生 WebView2Loader.dll 需要落盘，再告诉 WebView2 去哪个目录找。
    /// </summary>
    public static class WebView2Bootstrap
    {
        const string LoaderVersion = "1.0.3351.48";
        static bool _ready;

        public static void EnsureLoader()
        {
            if (_ready) return;
            lock (typeof(WebView2Bootstrap))
            {
                if (_ready) return;
                bool x64 = Environment.Is64BitProcess;
                var dir = Path.Combine(Paths.Cache, "webview2", LoaderVersion, x64 ? "x64" : "x86");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, "WebView2Loader.dll");
                var resource = "PRL.Embedded.WebView2Loader." + (x64 ? "x64" : "x86") + ".dll";
                if (!File.Exists(file) || new FileInfo(file).Length == 0)
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                    {
                        if (s == null) throw new InvalidOperationException("PRL 里没有内置 WebView2Loader.dll");
                        using (var fs = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
                            s.CopyTo(fs);
                    }
                }
                CoreWebView2Environment.SetLoaderDllFolderPath(dir);
                _ready = true;
            }
        }
    }
}
