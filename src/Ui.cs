using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace TypeOut
{
    /// <summary>Colours, fonts and small builders. Graphite base, one phosphor-lime accent, hairlines.</summary>
    internal static class Theme
    {
        public static readonly Color Bg = C(0x0D, 0x0E, 0x10);
        public static readonly Color Panel = C(0x12, 0x13, 0x16);
        public static readonly Color Field = C(0x16, 0x18, 0x1B);
        public static readonly Color Hover = Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF);
        public static readonly Color Line = Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF);
        public static readonly Color LineStrong = Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF);
        public static readonly Color Text = C(0xEC, 0xED, 0xEF);
        public static readonly Color Dim = C(0xA3, 0xA8, 0xB0);
        public static readonly Color Faint = C(0x74, 0x79, 0x82);
        public static readonly Color Accent = C(0xC9, 0xF6, 0x5B);
        public static readonly Color AccentHover = C(0xD8, 0xFA, 0x83);
        public static readonly Color OnAccent = C(0x0D, 0x0E, 0x10);
        public static readonly Color Warn = C(0xFF, 0xB8, 0x7A);

        public static FontFamily Sans = new FontFamily("Segoe UI");
        public static FontFamily Mono = new FontFamily("Consolas");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        static Color C(byte r, byte g, byte b) { return Color.FromRgb(r, g, b); }

        public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); return b; }
        public static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        public static string G(int code) { return ((char)code).ToString(); }

        public static readonly Duration Fast = new Duration(TimeSpan.FromMilliseconds(160));
        public static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        public static bool Motion { get { return SystemParameters.ClientAreaAnimation; } }

        public static void Fade(SolidColorBrush brush, Color to) { Fade(brush, to, true); }

        public static void Fade(SolidColorBrush brush, Color to, bool animate)
        {
            if (!Motion || !animate) { brush.BeginAnimation(SolidColorBrush.ColorProperty, null); brush.Color = to; return; }
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, Fast) { EasingFunction = Ease });
        }

        public static TextBlock Label(string text)
        {
            return new TextBlock { Text = text.ToUpperInvariant(), FontFamily = Mono, FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = Frozen(Faint), VerticalAlignment = VerticalAlignment.Center };
        }

        public static TextBlock T(string text, double size, Color c, FontWeight w)
        {
            return new TextBlock { Text = text, FontFamily = Sans, FontSize = size, FontWeight = w, Foreground = Frozen(c), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        }

        public static TextBlock Icon(int code, double size, Brush fg)
        {
            return new TextBlock { Text = G(code), FontFamily = Icons, FontSize = size, Foreground = fg, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        /// <summary>A small key cap such as Ctrl / Alt / V / Esc.</summary>
        public static Border Keycap(string key, bool onAccent)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                BorderBrush = Frozen(onAccent ? Color.FromArgb(0x40, 0, 0, 0) : LineStrong),
                Background = Frozen(onAccent ? Color.FromArgb(0x18, 0, 0, 0) : Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF)),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(3, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = key, FontFamily = Mono, FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = Frozen(onAccent ? OnAccent : Dim) }
            };
        }

        public static StackPanel Keys(bool onAccent, params string[] keys)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (string k in keys) p.Children.Add(Keycap(k, onAccent));
            return p;
        }

        /// <summary>A blinking text cursor: the app's mark.</summary>
        public static Rectangle Caret(double height)
        {
            var r = new Rectangle { Width = 2, Height = height, Fill = Frozen(Accent), RadiusX = 1, RadiusY = 1, VerticalAlignment = VerticalAlignment.Center };
            if (Motion)
            {
                var a = new DoubleAnimationUsingKeyFrames { Duration = new Duration(TimeSpan.FromMilliseconds(1060)), RepeatBehavior = RepeatBehavior.Forever };
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(530))));
                r.BeginAnimation(UIElement.OpacityProperty, a);
            }
            return r;
        }

        /// <summary>Thin dark scroll bars for the text box (a template is far shorter in XAML).</summary>
        public static ResourceDictionary ScrollStyles()
        {
            const string xaml =
@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='b' Width='4' Margin='3,4,3,4' CornerRadius='2' Background='#33FFFFFF'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#55FFFFFF'/></Trigger>
                      <Trigger Property='IsDragging' Value='True'><Setter TargetName='b' Property='Background' Value='#77FFFFFF'/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }

    public enum BtnKind { Primary, Ghost, Bare, Chip }

    /// <summary>A button drawn from a Border: hover and press fade in 160 ms, works from the keyboard too.</summary>
    internal sealed class Btn : Border
    {
        public event Action Click;
        readonly BtnKind kind;
        readonly SolidColorBrush bg, line;
        bool selected, hot, pressed;
        public readonly ContentControl Slot = new ContentControl { Focusable = false, IsTabStop = false };

        public Btn(BtnKind kind, object content, string tip)
        {
            this.kind = kind;
            bg = Theme.B(Rest());
            line = Theme.B(RestLine());
            Background = bg;
            BorderBrush = line;
            BorderThickness = new Thickness(kind == BtnKind.Bare || kind == BtnKind.Primary ? 0 : 1);
            CornerRadius = new CornerRadius(kind == BtnKind.Primary ? 10 : kind == BtnKind.Bare ? 6 : 8);
            Cursor = Cursors.Hand;
            Focusable = true;
            FocusVisualStyle = null;
            SnapsToDevicePixels = true;
            Slot.Content = content;
            Slot.HorizontalAlignment = HorizontalAlignment.Center;
            Slot.VerticalAlignment = VerticalAlignment.Center;
            Child = Slot;
            if (!string.IsNullOrEmpty(tip)) ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(this, tip ?? "");

            MouseEnter += (s, e) => { hot = true; Paint(); };
            MouseLeave += (s, e) => { hot = false; pressed = false; Paint(); };
            MouseLeftButtonDown += (s, e) => { pressed = true; Paint(); e.Handled = true; };
            MouseLeftButtonUp += (s, e) => { bool was = pressed; pressed = false; Paint(); if (was && hot) Fire(); e.Handled = true; };
            GotKeyboardFocus += (s, e) => Paint();
            LostKeyboardFocus += (s, e) => Paint();
            KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { Fire(); e.Handled = true; } };
            IsEnabledChanged += (s, e) => { Opacity = IsEnabled ? 1 : 0.4; Cursor = IsEnabled ? Cursors.Hand : Cursors.Arrow; };
        }

        void Fire() { if (!IsEnabled) return; var h = Click; if (h != null) h(); }

        public bool Selected { get { return selected; } set { selected = value; Paint(); } }

        Color Rest()
        {
            switch (kind)
            {
                case BtnKind.Primary: return Theme.Accent;
                case BtnKind.Chip: return selected ? Color.FromArgb(0x14, 0xC9, 0xF6, 0x5B) : Colors.Transparent;
                default: return Colors.Transparent;
            }
        }

        Color RestLine()
        {
            if (kind == BtnKind.Chip && selected) return Color.FromArgb(0x8C, 0xC9, 0xF6, 0x5B);
            return Theme.Line;
        }

        void Paint()
        {
            Color b = Rest(), l = RestLine();
            if (kind == BtnKind.Primary)
            {
                if (hot) b = Theme.AccentHover;
                if (pressed) b = Color.FromRgb(0xB6, 0xE3, 0x48);
            }
            else
            {
                if (hot) b = selected && kind == BtnKind.Chip ? Color.FromArgb(0x22, 0xC9, 0xF6, 0x5B) : Theme.Hover;
                if (pressed) b = Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF);
                if (hot && !(kind == BtnKind.Chip && selected)) l = Theme.LineStrong;
            }
            if (IsKeyboardFocused && kind != BtnKind.Primary) l = Theme.Accent;
            Theme.Fade(bg, b, IsLoaded);
            Theme.Fade(line, l, IsLoaded);
            if (kind == BtnKind.Primary) BorderThickness = new Thickness(IsKeyboardFocused ? 2 : 0);
            if (kind == BtnKind.Primary && IsKeyboardFocused) line.Color = Color.FromArgb(0xFF, 0xF2, 0xFF, 0xD0);
        }

        public void Repaint() { Paint(); }
    }

    /// <summary>On/off switch.</summary>
    internal sealed class Toggle : Border
    {
        public event Action<bool> Changed;
        readonly Ellipse knob = new Ellipse { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        readonly TranslateTransform move = new TranslateTransform();
        readonly SolidColorBrush track = Theme.B(Theme.Field), knobFill = Theme.B(Theme.Dim), edge = Theme.B(Theme.LineStrong);
        bool on;

        public Toggle(bool value, string name)
        {
            Width = 38; Height = 22;
            CornerRadius = new CornerRadius(11);
            Background = track; BorderBrush = edge; BorderThickness = new Thickness(1);
            Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null;
            knob.Fill = knobFill;
            knob.Margin = new Thickness(3, 0, 0, 0);
            knob.RenderTransform = move;
            Child = knob;
            System.Windows.Automation.AutomationProperties.SetName(this, name);
            on = value;
            Paint(false);
            MouseLeftButtonUp += (s, e) => { Set(!on); e.Handled = true; };
            KeyDown += (s, e) => { if (e.Key == Key.Space || e.Key == Key.Enter) { Set(!on); e.Handled = true; } };
            GotKeyboardFocus += (s, e) => Paint(true);
            LostKeyboardFocus += (s, e) => Paint(true);
        }

        public bool Value { get { return on; } }

        void Set(bool v)
        {
            on = v;
            Paint(true);
            var h = Changed;
            if (h != null) h(on);
        }

        void Paint(bool animate)
        {
            double x = on ? 16 : 0;
            Color t = on ? Theme.Accent : Theme.Field;
            Color k = on ? Theme.OnAccent : Theme.Dim;
            Color l = IsKeyboardFocused ? Theme.Accent : on ? Theme.Accent : Theme.LineStrong;
            if (animate && Theme.Motion)
            {
                move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, Theme.Fast) { EasingFunction = Theme.Ease });
                Theme.Fade(track, t); Theme.Fade(knobFill, k); Theme.Fade(edge, l);
            }
            else
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.X = x; track.Color = t; knobFill.Color = k; edge.Color = l;
            }
        }
    }

    /// <summary>A slim slider: hairline track, lime fill, round thumb. Drag, click, arrow keys, wheel.</summary>
    internal sealed class SpeedSlider : Grid
    {
        public event Action<int> Changed;
        readonly int min, max;
        int value;
        readonly Border trackBg = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Frozen(Theme.LineStrong), VerticalAlignment = VerticalAlignment.Center };
        readonly Border fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Frozen(Theme.Accent), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        readonly Ellipse thumb = new Ellipse { Width = 16, Height = 16, Fill = Theme.Frozen(Theme.Text), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        readonly Ellipse ring = new Ellipse { Width = 26, Height = 26, Fill = Theme.Frozen(Color.FromArgb(0x26, 0xC9, 0xF6, 0x5B)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = false };
        readonly TranslateTransform thumbAt = new TranslateTransform(), ringAt = new TranslateTransform();

        public SpeedSlider(int min, int max, int value, string name)
        {
            this.min = min; this.max = max;
            Height = 28;
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null;
            thumb.RenderTransform = thumbAt;
            ring.RenderTransform = ringAt;
            thumb.Stroke = Theme.Frozen(Theme.Bg);
            thumb.StrokeThickness = 3;
            Children.Add(trackBg); Children.Add(fill); Children.Add(ring); Children.Add(thumb);
            System.Windows.Automation.AutomationProperties.SetName(this, name);
            this.value = value;
            SizeChanged += (s, e) => Layout();
            MouseLeftButtonDown += (s, e) => { CaptureMouse(); Focus(); FromX(e.GetPosition(this).X); e.Handled = true; };
            MouseMove += (s, e) => { if (IsMouseCaptured) FromX(e.GetPosition(this).X); };
            MouseLeftButtonUp += (s, e) => { if (IsMouseCaptured) ReleaseMouseCapture(); };
            MouseEnter += (s, e) => ShowRing(true);
            MouseLeave += (s, e) => ShowRing(IsKeyboardFocused);
            GotKeyboardFocus += (s, e) => ShowRing(true);
            LostKeyboardFocus += (s, e) => ShowRing(IsMouseOver);
            MouseWheel += (s, e) => { Set(value + (e.Delta > 0 ? Step() : -Step()), true); e.Handled = true; };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Right || e.Key == Key.Up) { Set(this.value + Step(), true); e.Handled = true; }
                else if (e.Key == Key.Left || e.Key == Key.Down) { Set(this.value - Step(), true); e.Handled = true; }
                else if (e.Key == Key.Home) { Set(this.min, true); e.Handled = true; }
                else if (e.Key == Key.End) { Set(this.max, true); e.Handled = true; }
            };
        }

        int Step() { return value < 100 ? 5 : 10; }

        public int Value { get { return value; } }

        // the scale is gentler at the slow end, where most people stay
        double ToRatio(int v) { return Math.Sqrt((double)(v - min) / (max - min)); }
        int FromRatio(double r) { r = Math.Max(0, Math.Min(1, r)); return (int)Math.Round(min + r * r * (max - min)); }

        void FromX(double x)
        {
            double usable = ActualWidth - thumb.Width;
            if (usable <= 0) return;
            int v = FromRatio((x - thumb.Width / 2) / usable);
            v = v < 100 ? (int)(Math.Round(v / 5.0) * 5) : (int)(Math.Round(v / 10.0) * 10);
            Set(v, true);
        }

        public void Set(int v, bool notify)
        {
            v = Tokens.Clamp(v, min, max);
            if (v == value && notify) return;
            value = v;
            Layout();
            if (notify) { var h = Changed; if (h != null) h(value); }
        }

        void Layout()
        {
            double usable = Math.Max(0, ActualWidth - thumb.Width);
            double x = ToRatio(value) * usable;
            thumbAt.X = x;
            ringAt.X = x - (ring.Width - thumb.Width) / 2;
            fill.Width = x + thumb.Width / 2;
        }

        public void ForceLayout(double width)
        {
            double usable = Math.Max(0, width - thumb.Width);
            double x = ToRatio(value) * usable;
            thumbAt.X = x;
            ringAt.X = x - (ring.Width - thumb.Width) / 2;
            fill.Width = x + thumb.Width / 2;
        }

        void ShowRing(bool show)
        {
            double to = show ? 1 : 0;
            if (Theme.Motion) ring.BeginAnimation(OpacityProperty, new DoubleAnimation(to, Theme.Fast));
            else ring.Opacity = to;
        }
    }

    /// <summary>A thin progress line with a lime fill.</summary>
    internal sealed class Progress : Grid
    {
        readonly Border fill;
        readonly ScaleTransform scale = new ScaleTransform(0, 1);
        public Progress(double height)
        {
            Height = height;
            Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = Theme.Frozen(Theme.Line) });
            fill = new Border { CornerRadius = new CornerRadius(height / 2), Background = Theme.Frozen(Theme.Accent), RenderTransform = scale, RenderTransformOrigin = new Point(0, 0.5) };
            Children.Add(fill);
        }

        public void Set(double ratio, bool paused)
        {
            ratio = Math.Max(0, Math.Min(1, ratio));
            scale.ScaleX = ratio;
            fill.Opacity = paused ? 0.55 : 1;
        }
    }
}
