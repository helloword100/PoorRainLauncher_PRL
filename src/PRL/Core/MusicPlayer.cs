using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace PRL.Core
{
    /// <summary>
    /// 轻量背景音乐：扫描 PRL/Musics 与 PCL/Musics，用 WPF MediaPlayer 播放。
    /// 不自动播放，只有用户点播放器时才出声。
    /// </summary>
    public static class MusicPlayer
    {
        static readonly string[] Extensions = { ".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac" };
        static readonly List<string> Tracks = new List<string>();
        static MediaPlayer _player;
        static int _index = -1;
        static bool _playing;

        public static event Action Changed;

        public static bool HasTracks => Tracks.Count > 0;
        public static bool IsPlaying => _playing;
        public static string CurrentName => _index >= 0 && _index < Tracks.Count ? Path.GetFileNameWithoutExtension(Tracks[_index]) : "";
        public static string CurrentPath => _index >= 0 && _index < Tracks.Count ? Tracks[_index] : null;
        public static int Count => Tracks.Count;

        public static string MusicFolder
        {
            get
            {
                var data = Path.Combine(Paths.DataDir, "Musics");
                var pcl = Path.Combine(Paths.ExeDir, "PCL", "Musics");
                if (Directory.Exists(pcl) && (!Directory.Exists(data) || Directory.GetFiles(pcl).Length > 0)) return pcl;
                return data;
            }
        }

        public static void Refresh()
        {
            var old = CurrentPath;
            Tracks.Clear();
            foreach (var dir in new[] { Path.Combine(Paths.DataDir, "Musics"), Path.Combine(Paths.ExeDir, "PCL", "Musics") }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var f in Directory.GetFiles(dir).Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase))
                        if (!Tracks.Contains(f, StringComparer.OrdinalIgnoreCase)) Tracks.Add(f);
                }
                catch (Exception ex) { Log.Warn("扫描音乐失败：" + ex.Message); }
            }
            if (Tracks.Count == 0) { _index = -1; _playing = false; }
            else if (old != null && Tracks.Contains(old, StringComparer.OrdinalIgnoreCase)) _index = Tracks.FindIndex(x => string.Equals(x, old, StringComparison.OrdinalIgnoreCase));
            else if (_index < 0) _index = 0;
            Changed?.Invoke();
        }

        public static void Toggle()
        {
            Refresh();
            if (Tracks.Count == 0) return;
            if (_player == null) CreatePlayer();
            if (_playing) { _player.Pause(); _playing = false; Changed?.Invoke(); return; }
            PlayCurrent();
        }

        public static void Next()
        {
            Refresh();
            if (Tracks.Count == 0) return;
            _index = (_index + 1) % Tracks.Count;
            PlayCurrent();
        }

        public static void Previous()
        {
            Refresh();
            if (Tracks.Count == 0) return;
            _index = (_index - 1 + Tracks.Count) % Tracks.Count;
            PlayCurrent();
        }

        public static void Stop()
        {
            try { _player?.Stop(); } catch { }
            _playing = false;
            Changed?.Invoke();
        }

        static void CreatePlayer()
        {
            _player = new MediaPlayer();
            _player.Volume = 0.55;
            _player.MediaEnded += (s, e) => Next();
            _player.MediaFailed += (s, e) =>
            {
                Log.Warn("背景音乐播放失败：" + e.ErrorException?.Message);
                _playing = false;
                Changed?.Invoke();
            };
        }

        static void PlayCurrent()
        {
            if (_index < 0 || _index >= Tracks.Count) return;
            if (_player == null) CreatePlayer();
            try
            {
                _player.Open(new Uri(Tracks[_index], UriKind.Absolute));
                _player.Play();
                _playing = true;
            }
            catch (Exception ex)
            {
                Log.Warn("打开音乐失败：" + ex.Message);
                _playing = false;
            }
            Changed?.Invoke();
        }

        public static void OpenFolder()
        {
            var dir = MusicFolder;
            try { Directory.CreateDirectory(dir); } catch { }
            Util.OpenFolder(dir);
        }
    }
}
