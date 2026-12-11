using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using PRL.Content;
using PRL.Core;

namespace PRL.UI.Pages
{
    public partial class ToolboxPage : UserControl, IPage
    {
        public ToolboxPage()
        {
            InitializeComponent();
        }

        public void OnShown() { }

        void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Current.Back();

        void Game_Click(object sender, RoutedEventArgs e) => MainWindow.Current.GoTab("download");

        void CustomDownload_Click(object sender, RoutedEventArgs e) => CustomDownloadDialog.Show();

        void Mod_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Current.GoTab("download");
            MainWindow.Current.DownloadPage.OpenContent(ContentType.Mod, LaunchPage.SelectedInstance());
        }

        void Resource_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Current.GoTab("download");
            MainWindow.Current.DownloadPage.OpenContent(ContentType.ResourcePack, LaunchPage.SelectedInstance());
        }

        void Java_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Current.GoTab("settings");
            MainWindow.Current.SettingsPage.ScrollTo("java");
        }

        void PclDownload_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PclReleasesUrl);

        void PrlDownload_Click(object sender, RoutedEventArgs e) => Util.OpenUrl(Branding.PrlLatestReleaseUrl);

        async void Ping_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.LaunchPage.PingSourcesAsync();

        async void Import_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.LaunchPage.ImportPclInteractiveAsync();

        async void Memory_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.LaunchPage.OptimizeMemoryAsync(true);

        async void Backup_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.MorePage.BackupSavesAsync();

        void Music_Click(object sender, RoutedEventArgs e) => MainWindow.Current.MorePage.ToggleMusic();

        async void Screenshots_Click(object sender, RoutedEventArgs e) => await MainWindow.Current.MorePage.OpenScreenshotsAsync();

        void Logs_Click(object sender, RoutedEventArgs e) => Util.OpenFolder(Paths.Logs);
    }
}
