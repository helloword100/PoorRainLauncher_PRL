using System;
using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using PRL.Accounts;
using PRL.Core;

namespace PRL.UI
{
    /// <summary>
    /// 微软网页登录窗口。成功时 AuthCode 是 OAuth 授权码；取消时为 null。
    /// 内嵌 WebView2 失败时，可以改用系统浏览器并粘贴回调地址。
    /// </summary>
    public partial class MicrosoftLoginWindow : Window
    {
        public string AuthCode { get; private set; }
        readonly string _state = MicrosoftAuth.NewState();

        public MicrosoftLoginWindow()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Closed += (s, e) => { if (AuthCode == null) AuthCode = null; };
        }

        async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                WebView2Bootstrap.EnsureLoader();
                // 单文件模式：WebView2 的用户数据也放到 PRL 自己的数据目录，别在 exe 旁边生文件夹。
                var userData = Path.Combine(Paths.Cache, "webview2", "userdata");
                Directory.CreateDirectory(userData);
                var environment = await CoreWebView2Environment.CreateAsync(null, userData);
                await Browser.EnsureCoreWebView2Async(environment);
                Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
                Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
                Browser.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;
                Browser.CoreWebView2.NavigationStarting += OnNavigationStarting;
                Browser.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
                Browser.CoreWebView2.NewWindowRequested += OnNewWindowRequested;
                LoadingLayer.Visibility = Visibility.Collapsed;
                StatusText.Text = "正在打开微软登录页…";
                Browser.Source = new Uri(MicrosoftAuth.BrowserAuthorizeUrl(_state));
            }
            catch (Exception ex)
            {
                LoadingText.Text = "内嵌登录页无法启动";
                StatusText.Text = "可以点“系统浏览器打开”，登录后把回调地址粘贴到下面。";
                Log.Warn("WebView2 初始化失败：" + ex.Message);
                MessageBox.Show(this,
                    "内嵌的 Microsoft Edge WebView2 无法启动：\n" + ex.Message +
                    "\n\n请点“系统浏览器打开”，登录后把最后跳转的网址粘贴到下方输入框。",
                    "微软登录", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (MicrosoftAuth.IsBrowserRedirect(e.Uri))
            {
                e.Cancel = true;
                var code = ExtractParam(e.Uri, "code");
                var state = ExtractParam(e.Uri, "state");
                if (!string.Equals(state, _state, StringComparison.Ordinal))
                {
                    StatusText.Text = "登录回调的 state 不匹配，已拒绝。请重新打开登录窗口。";
                    return;
                }
                if (!string.IsNullOrEmpty(code)) Finish(code);
                else StatusText.Text = "微软没有返回授权码，请重试。";
            }
        }

        void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (e.IsSuccess) StatusText.Text = "请在微软页面完成登录…";
            else if (Browser.Source != null && !MicrosoftAuth.IsBrowserRedirect(Browser.Source.ToString()))
                StatusText.Text = "页面加载失败，可以试试“系统浏览器打开”。";
        }

        void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            if (e.Uri != null && e.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                e.Handled = true;
                Browser.CoreWebView2.Navigate(e.Uri);
            }
        }

        void OpenExternal_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Util.OpenUrl(MicrosoftAuth.BrowserAuthorizeUrl(_state));
                StatusText.Text = "已在系统浏览器打开。登录后把最后跳转的网址粘贴到下面。";
            }
            catch (Exception ex)
            {
                StatusText.Text = "无法打开浏览器：" + ex.Message;
            }
        }

        void UseCallback_Click(object sender, RoutedEventArgs e)
        {
            var code = ExtractParam(CallbackBox.Text, "code");
            var state = ExtractParam(CallbackBox.Text, "state");
            if (!string.Equals(state, _state, StringComparison.Ordinal))
            {
                StatusText.Text = "回调地址的 state 不匹配，已拒绝。请重新登录。";
                return;
            }
            if (string.IsNullOrWhiteSpace(code))
            {
                StatusText.Text = "没有从这段地址里找到 code。请粘贴以 oauth20_desktop.srf?code= 开头的完整网址。";
                return;
            }
            Finish(code);
        }

        void Cancel_Click(object sender, RoutedEventArgs e)
        {
            AuthCode = null;
            DialogResult = false;
            Close();
        }

        void Finish(string code)
        {
            AuthCode = code;
            DialogResult = true;
            Close();
        }

        static string ExtractParam(string text, string name)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.Trim();
            if (!text.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
            var q = text.IndexOf('?');
            if (q < 0) return null;
            foreach (var part in text.Substring(q + 1).Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                if (string.Equals(part.Substring(0, eq), name, StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(part.Substring(eq + 1));
            }
            return null;
        }
    }
}
