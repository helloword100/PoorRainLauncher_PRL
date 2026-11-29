using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace PRL.UI
{
    /// <summary>
    /// 一小片会下雨的夜空。放在 Hero 卡片里当装饰，纯绘制、不抢鼠标。
    /// </summary>
    public class RainOverlay : FrameworkElement
    {
        class RainDrop
        {
            public double X, Y, Speed, Length, Alpha, Thickness;
        }

        readonly List<RainDrop> _drops = new List<RainDrop>();
        readonly Random _random = new Random(20261128);
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly Pen[] _pens = BuildPens();
        double _lastSeconds;
        bool _hooked;

        public static readonly DependencyProperty DensityProperty = DependencyProperty.Register(
            nameof(Density), typeof(int), typeof(RainOverlay),
            new PropertyMetadata(54, (d, e) => ((RainOverlay)d).Reset()));

        /// <summary>雨滴数量。窗口越小可以适当减小。</summary>
        public int Density
        {
            get => (int)GetValue(DensityProperty);
            set => SetValue(DensityProperty, value);
        }

        public RainOverlay()
        {
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
            Loaded += (s, e) => Hook(true);
            Unloaded += (s, e) => Hook(false);
            SizeChanged += (s, e) => Reset();
        }

        static Pen[] BuildPens()
        {
            var pens = new Pen[12];
            for (int i = 0; i < pens.Length; i++)
            {
                byte alpha = (byte)(26 + i * 7);
                var b = new SolidColorBrush(Color.FromArgb(alpha, 226, 241, 255));
                b.Freeze();
                var p = new Pen(b, i < 6 ? 0.9 : 1.4);
                p.Freeze();
                pens[i] = p;
            }
            return pens;
        }

        void Hook(bool on)
        {
            if (on == _hooked) return;
            _hooked = on;
            if (on) CompositionTarget.Rendering += OnFrame;
            else CompositionTarget.Rendering -= OnFrame;
        }

        void Reset()
        {
            _drops.Clear();
            double w = Math.Max(1, ActualWidth), h = Math.Max(1, ActualHeight);
            int count = Math.Max(12, Density);
            for (int i = 0; i < count; i++)
            {
                _drops.Add(new RainDrop
                {
                    X = _random.NextDouble() * (w + 180) - 90,
                    Y = _random.NextDouble() * h,
                    Speed = 260 + _random.NextDouble() * 420,
                    Length = 10 + _random.NextDouble() * 30,
                    Alpha = 0.10 + _random.NextDouble() * 0.30,
                    Thickness = 0.7 + _random.NextDouble() * 0.8,
                });
            }
            InvalidateVisual();
        }

        void OnFrame(object sender, EventArgs e)
        {
            if (!IsVisible || ActualWidth <= 0 || ActualHeight <= 0) return;
            double now = _clock.Elapsed.TotalSeconds;
            double dt = _lastSeconds <= 0 ? 0.016 : Math.Min(0.05, now - _lastSeconds);
            _lastSeconds = now;
            if (_drops.Count == 0) Reset();

            double w = ActualWidth, h = ActualHeight;
            foreach (var d in _drops)
            {
                d.Y += d.Speed * dt;
                d.X -= d.Speed * 0.18 * dt;
                if (d.Y > h + 50 || d.X < -70)
                {
                    d.X = _random.NextDouble() * (w + 180) - 60;
                    d.Y = -20 - _random.NextDouble() * h * 0.4;
                }
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (_drops.Count == 0) return;
            foreach (var d in _drops)
            {
                int tier = Math.Max(0, Math.Min(_pens.Length - 1, (int)(d.Alpha * 28)));
                dc.DrawLine(_pens[tier], new Point(d.X, d.Y), new Point(d.X + d.Length * 0.18, d.Y - d.Length));
            }
        }
    }
}
