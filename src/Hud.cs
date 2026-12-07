using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace TypeOut
{
    /// <summary>
    /// A small pill above the taskbar while typing. It never takes focus and clicks pass through it,
    /// so the text keeps going where the cursor is.
    /// </summary>
    internal sealed class Hud : Window
    {
        public readonly Grid Root;
        readonly TextBlock text;
        readonly Progress bar;
        readonly ContentControl mark = new ContentControl { Width = 12, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly ContentControl keys = new ContentControl { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly DispatcherTimer hideLater = new DispatcherTimer();
        Phase shownPhase = (Phase)(-1);
        bool visible;

        public Hud()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Title = "TypeOut status";
            UseLayoutRounding = true;

            Root = new Grid { Margin = new Thickness(16) };
            Root.Children.Add(new Border { CornerRadius = new CornerRadius(19), Background = Theme.Frozen(Theme.Bg), Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.5 } });
            var pill = new Border
            {
                CornerRadius = new CornerRadius(19), Height = 38, Padding = new Thickness(14, 0, 8, 0),
                Background = Theme.Frozen(Color.FromArgb(0xF5, 0x0D, 0x0E, 0x10)), BorderBrush = Theme.Frozen(Theme.LineStrong), BorderThickness = new Thickness(1)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(mark);
            text = Theme.T("", 12.5, Theme.Text, FontWeights.Medium);
            text.TextTrimming = TextTrimming.None;
            row.Children.Add(text);
            bar = new Progress(3) { Width = 72, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(bar);
            row.Children.Add(keys);
            pill.Child = row;
            Root.Children.Add(pill);
            Content = Root;

            hideLater.Tick += (s, e) => { hideLater.Stop(); FadeOut(); };
            SizeChanged += (s, e) => Place();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr h = new WindowInteropHelper(this).Handle;
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            Native.SetWindowLong(h, Native.GWL_EXSTYLE, ex | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW);
        }

        void Place()
        {
            Rect wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = wa.Bottom - ActualHeight - 12;
        }

        static FrameworkElement Hint(string word, params string[] k)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal };
            s.Children.Add(Theme.Keys(false, k));
            var t = Theme.T(word, 11.5, Theme.Faint, FontWeights.Normal);
            t.Margin = new Thickness(6, 0, 4, 0);
            s.Children.Add(t);
            return s;
        }

        /// <summary>Sets what the pill says. Returns true if it should be on screen.</summary>
        public bool Fill(Phase p, double ratio, int countdown, int wpm)
        {
            int pct = (int)Math.Floor(ratio * 100);
            bar.Set(ratio, p == Phase.Paused);
            bar.Visibility = p == Phase.Typing || p == Phase.Paused ? Visibility.Visible : Visibility.Collapsed;
            if (p != shownPhase)
            {
                shownPhase = p;
                if (p == Phase.Paused) mark.Content = Theme.Icon(0xE769, 11, Theme.Frozen(Theme.Warn));
                else if (p == Phase.Done) mark.Content = Theme.Icon(0xE73E, 12, Theme.Frozen(Theme.Accent));
                else mark.Content = Theme.Caret(14);
                if (p == Phase.Paused) keys.Content = Hint("resume", "Ctrl", "Alt", "V");
                else if (p == Phase.Done) keys.Content = null;
                else if (p == Phase.Typing)
                {
                    var both = new StackPanel { Orientation = Orientation.Horizontal };
                    both.Children.Add(Hint("speed", "Ctrl", "Alt", Theme.G(0x2191) + Theme.G(0x2193)));
                    both.Children.Add(Hint("pause", "Esc"));
                    keys.Content = both;
                }
                else keys.Content = Hint("cancel", "Esc");
            }
            switch (p)
            {
                case Phase.Waiting: text.Text = "Click where the text should go"; return true;
                case Phase.Countdown: text.Text = countdown > 0 ? "Starting in " + countdown : "Getting ready"; return true;
                case Phase.Typing: text.Text = "Typing  " + pct + "%  ·  " + wpm + " wpm"; return true;
                case Phase.Paused: text.Text = "Paused  " + pct + "%"; return true;
                case Phase.Done: text.Text = "Done"; return true;
                default: return false;
            }
        }

        public void Show(Phase p, double ratio, int countdown, int wpm)
        {
            bool on = Fill(p, ratio, countdown, wpm);
            hideLater.Stop();
            if (!on) { FadeOut(); return; }
            FadeIn();
            if (p == Phase.Done) { hideLater.Interval = TimeSpan.FromSeconds(2.5); hideLater.Start(); }
            else if (p == Phase.Paused) { hideLater.Interval = TimeSpan.FromSeconds(8); hideLater.Start(); }
        }

        /// <summary>A short note (e.g. nothing to type), gone after a few seconds.</summary>
        public void Note(string note)
        {
            shownPhase = (Phase)(-1);
            mark.Content = Theme.Icon(0xE946, 12, Theme.Frozen(Theme.Warn));
            keys.Content = null;
            bar.Visibility = Visibility.Collapsed;
            text.Text = note;
            FadeIn();
            hideLater.Stop();
            hideLater.Interval = TimeSpan.FromSeconds(3);
            hideLater.Start();
        }

        void FadeIn()
        {
            if (!visible)
            {
                visible = true;
                Opacity = Theme.Motion ? 0 : 1;
                base.Show();
                Place();
            }
            if (Theme.Motion) BeginAnimation(OpacityProperty, new DoubleAnimation(1, Theme.Fast) { EasingFunction = Theme.Ease });
            else Opacity = 1;
        }

        void FadeOut()
        {
            if (!visible) return;
            visible = false;
            if (!Theme.Motion) { Hide(); return; }
            var a = new DoubleAnimation(0, new Duration(TimeSpan.FromMilliseconds(140)));
            a.Completed += (s, e) => { if (!visible) Hide(); };
            BeginAnimation(OpacityProperty, a);
        }
    }
}
