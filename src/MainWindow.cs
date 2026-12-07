using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace TypeOut
{
    internal sealed class MainWindow : Window
    {
        const int HK_MAIN = 0x5101, HK_ESC = 0x5102, HK_FASTER = 0x5103, HK_SLOWER = 0x5104;
        const double W = 500;
        static readonly int[] Presets = { 40, 70, 120, 250 };
        static readonly string[] PresetNames = { "Slow", "Steady", "Quick", "Rapid" };

        readonly Engine engine = new Engine();
        readonly Settings settings;
        readonly Hud hud;
        public readonly Grid Root;

        TextBox box;
        TextBlock placeholder, stats, speedValue, statusTitle, statusSub, percent;
        Ellipse dot;
        Progress bar;
        Btn primary, restart;
        Btn[] speedChips, delayChips;
        SpeedSlider slider;
        Toggle switchToggle;

        Token[] tokens = new Token[0];
        Phase phase = Phase.Idle;
        int position, countdown;
        string message, target;
        bool hotkeyOk = true, escOn, speedOn, previewing;
        IntPtr hwnd;
        readonly Stopwatch typingClock = new Stopwatch();
        int typedFrom;

        public MainWindow(Settings settings, Hud hud)
        {
            this.settings = settings;
            this.hud = hud;
            Title = "TypeOut";
            Width = W;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            Root = Build();
            Content = Root;
            engine.Wpm = settings.Wpm;
            engine.Changed += (p, m, s, t) => Dispatcher.BeginInvoke(new Action(() => OnEngine(p, m, s, t)));
            engine.Progressed += pos => Dispatcher.BeginInvoke(new Action(() => OnProgress(pos)));
            UpdateStats();
            Render();
        }

        // ------------------------------------------------------------------ layout

        Grid Build()
        {
            var root = new Grid { Margin = new Thickness(18), Width = W - 36 };
            root.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = Theme.Frozen(Theme.Bg),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 6, Direction = 270, Opacity = 0.55, Color = Colors.Black }
            });
            var card = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = Theme.Frozen(Theme.Bg),
                BorderBrush = Theme.Frozen(Theme.LineStrong),
                BorderThickness = new Thickness(1)
            };
            root.Children.Add(card);

            var dock = new DockPanel { LastChildFill = true };
            card.Child = dock;

            var title = TitleBar();
            DockPanel.SetDock(title, Dock.Top);
            dock.Children.Add(title);
            var hair = new Border { Height = 1, Background = Theme.Frozen(Theme.Line) };
            DockPanel.SetDock(hair, Dock.Top);
            dock.Children.Add(hair);
            var foot = Footer();
            DockPanel.SetDock(foot, Dock.Bottom);
            dock.Children.Add(foot);
            dock.Children.Add(Body());
            return root;
        }

        FrameworkElement TitleBar()
        {
            var g = new Grid { Height = 54, Background = Brushes.Transparent, Margin = new Thickness(18, 0, 10, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 1 && !previewing) { try { DragMove(); } catch (InvalidOperationException) { } } };

            var mark = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(8),
                Background = Theme.Frozen(Theme.Field), BorderBrush = Theme.Frozen(Theme.LineStrong), BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center
            };
            var markRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 0, 0) };
            markRow.Children.Add(new TextBlock { Text = "T", FontFamily = Theme.Sans, FontWeight = FontWeights.SemiBold, FontSize = 15, Foreground = Theme.Frozen(Theme.Text), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 1, 0) });
            markRow.Children.Add(Theme.Caret(14));
            mark.Child = markRow;
            g.Children.Add(mark);

            var name = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(Theme.T("TypeOut", 15, Theme.Text, FontWeights.SemiBold));
            var tag = Theme.Label("types into any app");
            tag.Margin = new Thickness(12, 2, 0, 0);
            name.Children.Add(tag);
            Grid.SetColumn(name, 1);
            g.Children.Add(name);

            var ctl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var min = new Btn(BtnKind.Bare, Theme.Icon(0xE921, 10, Theme.Frozen(Theme.Dim)), "Minimize") { Width = 34, Height = 30 };
            min.Click += () => WindowState = WindowState.Minimized;
            var close = new Btn(BtnKind.Bare, Theme.Icon(0xE8BB, 10, Theme.Frozen(Theme.Dim)), "Close") { Width = 34, Height = 30, Margin = new Thickness(2, 0, 0, 0) };
            close.Click += Close;
            ctl.Children.Add(min);
            ctl.Children.Add(close);
            Grid.SetColumn(ctl, 2);
            g.Children.Add(ctl);
            return g;
        }

        FrameworkElement Body()
        {
            var p = new StackPanel { Margin = new Thickness(22, 18, 22, 22) };

            // ---- text
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(Theme.Label("Your text"));
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            var paste = new Btn(BtnKind.Ghost, IconText(0xE77F, "Paste", 12.5, Theme.Dim), "Paste what you copied") { Height = 28, Padding = new Thickness(10, 0, 11, 0) };
            paste.Click += PasteClipboard;
            var clear = new Btn(BtnKind.Ghost, IconText(0xE74D, "Clear", 12.5, Theme.Dim), "Clear the text") { Height = 28, Padding = new Thickness(10, 0, 11, 0), Margin = new Thickness(6, 0, 0, 0) };
            clear.Click += () => { if (!engine.Running) { box.Clear(); box.Focus(); } };
            tools.Children.Add(paste);
            tools.Children.Add(clear);
            Grid.SetColumn(tools, 1);
            head.Children.Add(tools);
            p.Children.Add(head);

            var field = new Border
            {
                Height = 214, Margin = new Thickness(0, 10, 0, 0), CornerRadius = new CornerRadius(12),
                Background = Theme.Frozen(Theme.Field), BorderThickness = new Thickness(1)
            };
            var fieldLine = Theme.B(Theme.Line);
            field.BorderBrush = fieldLine;
            var fg = new Grid();
            box = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Frozen(Theme.Text),
                CaretBrush = Theme.Frozen(Theme.Accent), SelectionBrush = Theme.Frozen(Theme.Accent), SelectionOpacity = 0.3,
                FontFamily = Theme.Sans, FontSize = 13.5, Padding = new Thickness(12, 11, 8, 11),
                TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, AcceptsTab = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FocusVisualStyle = null
            };
            box.Resources.MergedDictionaries.Add(Theme.ScrollStyles());
            System.Windows.Automation.AutomationProperties.SetName(box, "Text to type");
            box.TextChanged += (s, e) => OnTextChanged();
            box.GotKeyboardFocus += (s, e) => Theme.Fade(fieldLine, Theme.LineStrong);
            box.LostKeyboardFocus += (s, e) => Theme.Fade(fieldLine, Theme.Line);
            fg.Children.Add(box);
            var ph = new StackPanel { Margin = new Thickness(16, 12, 16, 0), IsHitTestVisible = false };
            placeholder = Theme.T("Paste the text you want typed out.", 13.5, Theme.Faint, FontWeights.Normal);
            ph.Children.Add(placeholder);
            var ph2 = Theme.T("Or leave this empty: the shortcut types whatever you last copied.", 12, Theme.Faint, FontWeights.Normal);
            ph2.Opacity = 0.75;
            ph2.Margin = new Thickness(0, 4, 0, 0);
            ph.Children.Add(ph2);
            placeholder.Tag = ph;
            fg.Children.Add(ph);
            field.Child = fg;
            p.Children.Add(field);

            stats = new TextBlock { FontFamily = Theme.Mono, FontSize = 10.5, Foreground = Theme.Frozen(Theme.Faint), Margin = new Thickness(2, 9, 0, 0) };
            p.Children.Add(stats);

            // ---- speed
            var sh = new Grid { Margin = new Thickness(0, 24, 0, 0) };
            sh.ColumnDefinitions.Add(new ColumnDefinition());
            sh.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sh.Children.Add(Theme.Label("Speed"));
            var sv = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            speedValue = new TextBlock { FontFamily = Theme.Mono, FontSize = 14, FontWeight = FontWeights.Medium, Foreground = Theme.Frozen(Theme.Text), VerticalAlignment = VerticalAlignment.Bottom };
            sv.Children.Add(speedValue);
            var unit = Theme.Label("wpm");
            unit.Margin = new Thickness(6, 0, 0, 1);
            unit.VerticalAlignment = VerticalAlignment.Bottom;
            sv.Children.Add(unit);
            Grid.SetColumn(sv, 1);
            sh.Children.Add(sv);
            p.Children.Add(sh);

            slider = new SpeedSlider(Settings.MinWpm, Settings.MaxWpm, settings.Wpm, "Typing speed in words per minute") { Margin = new Thickness(0, 8, 0, 0) };
            slider.Changed += v => SetSpeed(v, false);
            p.Children.Add(slider);

            var chips = new UniformGrid4();
            speedChips = new Btn[Presets.Length];
            for (int i = 0; i < Presets.Length; i++)
            {
                int v = Presets[i];
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(Theme.T(PresetNames[i], 12.5, Theme.Text, FontWeights.Medium));
                var n = new TextBlock { Text = v.ToString(), FontFamily = Theme.Mono, FontSize = 11, Foreground = Theme.Frozen(Theme.Faint), Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(n);
                var b = new Btn(BtnKind.Chip, row, PresetNames[i] + ", " + v + " words per minute") { Height = 32, Margin = new Thickness(i == 0 ? 0 : 4, 0, i == Presets.Length - 1 ? 0 : 4, 0) };
                b.Click += () => SetSpeed(v, true);
                speedChips[i] = b;
                chips.Add(b);
            }
            chips.Margin = new Thickness(0, 8, 0, 0);
            p.Children.Add(chips.Grid);

            // ---- options
            var oh = Theme.Label("Options");
            oh.Margin = new Thickness(0, 24, 0, 4);
            p.Children.Add(oh);

            var delays = new StackPanel { Orientation = Orientation.Horizontal };
            delayChips = new Btn[Settings.Delays.Length];
            for (int i = 0; i < Settings.Delays.Length; i++)
            {
                int d = Settings.Delays[i];
                var b = new Btn(BtnKind.Chip, Theme.T(d == 0 ? "Off" : d + " s", 12.5, Theme.Text, FontWeights.Medium), d == 0 ? "No start delay" : d + " second start delay")
                { Height = 30, MinWidth = 46, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0) };
                b.Click += () => { settings.DelaySeconds = d; Program.Save(settings); PaintChips(); UpdateStats(); };
                delayChips[i] = b;
                delays.Children.Add(b);
            }
            p.Children.Add(OptionRow("Start delay", "Time to get to the right spot after you start.", delays, true));

            switchToggle = new Toggle(settings.PauseOnSwitch, "Pause if I switch windows");
            switchToggle.Changed += v => { settings.PauseOnSwitch = v; Program.Save(settings); };
            p.Children.Add(OptionRow("Pause if I switch windows", "So it never types into the wrong place.", switchToggle, false));

            PaintChips();
            return p;
        }

        static FrameworkElement IconText(int icon, string text, double size, Color c)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal };
            var i = Theme.Icon(icon, 12, Theme.Frozen(c));
            i.Margin = new Thickness(0, 1, 7, 0);
            s.Children.Add(i);
            s.Children.Add(Theme.T(text, size, c, FontWeights.Medium));
            return s;
        }

        FrameworkElement OptionRow(string title, string sub, FrameworkElement control, bool line)
        {
            var g = new Grid { MinHeight = 58 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(Theme.T(title, 13.5, Theme.Text, FontWeights.Medium));
            var s = Theme.T(sub, 12, Theme.Dim, FontWeights.Normal);
            s.Margin = new Thickness(0, 2, 0, 0);
            t.Children.Add(s);
            g.Children.Add(t);
            control.VerticalAlignment = VerticalAlignment.Center;
            control.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            if (!line) return g;
            var wrap = new StackPanel();
            wrap.Children.Add(g);
            wrap.Children.Add(new Border { Height = 1, Background = Theme.Frozen(Theme.Line) });
            return wrap;
        }

        FrameworkElement Footer()
        {
            var outer = new Border { Background = Theme.Frozen(Theme.Panel), BorderBrush = Theme.Frozen(Theme.Line), BorderThickness = new Thickness(0, 1, 0, 0), CornerRadius = new CornerRadius(0, 0, 16, 16) };
            var p = new StackPanel { Margin = new Thickness(22, 16, 22, 20) };
            outer.Child = p;

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dot = new Ellipse { Width = 7, Height = 7, Fill = Theme.B(Theme.Faint), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 7, 10, 0) };
            row.Children.Add(dot);
            var texts = new StackPanel();
            statusTitle = Theme.T("Ready", 14, Theme.Text, FontWeights.SemiBold);
            statusSub = Theme.T("", 12.5, Theme.Dim, FontWeights.Normal);
            statusSub.TextTrimming = TextTrimming.None;
            statusSub.TextWrapping = TextWrapping.Wrap;
            statusSub.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(statusTitle);
            texts.Children.Add(statusSub);
            Grid.SetColumn(texts, 1);
            row.Children.Add(texts);
            percent = new TextBlock { FontFamily = Theme.Mono, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Theme.Frozen(Theme.Dim), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 2, 0, 0) };
            Grid.SetColumn(percent, 2);
            row.Children.Add(percent);
            p.Children.Add(row);

            bar = new Progress(3) { Margin = new Thickness(0, 14, 0, 0) };
            p.Children.Add(bar);

            var buttons = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            buttons.ColumnDefinitions.Add(new ColumnDefinition());
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            primary = new Btn(BtnKind.Primary, null, "Start typing") { Height = 46 };
            primary.Click += OnPrimary;
            buttons.Children.Add(primary);
            restart = new Btn(BtnKind.Ghost, Theme.Icon(0xE72C, 15, Theme.Frozen(Theme.Dim)), "Start over from the beginning") { Width = 46, Height = 46, Margin = new Thickness(10, 0, 0, 0), CornerRadius = new CornerRadius(10) };
            restart.Click += () => { if (engine.Running) return; position = 0; phase = Phase.Idle; message = null; Render(); };
            Grid.SetColumn(restart, 1);
            buttons.Children.Add(restart);
            p.Children.Add(buttons);
            return outer;
        }

        // ------------------------------------------------------------------ state

        void SetSpeed(int v, bool moveSlider)
        {
            settings.Wpm = Tokens.Clamp(v, Settings.MinWpm, Settings.MaxWpm);
            engine.Wpm = settings.Wpm;
            if (moveSlider) slider.Set(settings.Wpm, false);
            Program.Save(settings);
            PaintChips();
            UpdateStats();
        }

        void PaintChips()
        {
            for (int i = 0; i < Presets.Length; i++) speedChips[i].Selected = Presets[i] == settings.Wpm;
            for (int i = 0; i < Settings.Delays.Length; i++) delayChips[i].Selected = Settings.Delays[i] == settings.DelaySeconds;
            speedValue.Text = settings.Wpm.ToString();
        }

        void OnTextChanged()
        {
            string text = box.Text;
            ((FrameworkElement)placeholder.Tag).Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (engine.Running) return;
            tokens = Tokens.Split(text);
            if (position != 0 || phase == Phase.Paused || phase == Phase.Done) { position = 0; phase = Phase.Idle; }
            message = null;
            UpdateStats();
            Render();
        }

        void UpdateStats()
        {
            string text = box.Text;
            if (tokens.Length == 0) { stats.Text = "NOTHING TO TYPE YET"; return; }
            int left = tokens.Length - (phase == Phase.Paused ? position : 0);
            string time = Tokens.Duration(Tokens.Seconds(left, settings.Wpm));
            stats.Text = (Tokens.Thousands(text.Length) + " characters · " + Tokens.Thousands(Tokens.CountWords(text)) + " words · about " + time + (phase == Phase.Paused ? " left" : "")).ToUpperInvariant();
        }

        void PasteClipboard()
        {
            if (engine.Running) return;
            string clip = Program.ReadClipboard();
            if (string.IsNullOrEmpty(clip)) { message = "The clipboard has no text. Copy your text in Word first."; Render(); return; }
            box.Text = Tokens.CleanPasted(clip);
            box.CaretIndex = 0;
            box.ScrollToHome();
        }

        void OnPrimary()
        {
            if (engine.Running) { engine.Stop(null); return; }
            StartTyping(true);
        }

        void StartTyping(bool waitForSwitch)
        {
            if (tokens.Length == 0)
            {
                message = "Paste or type some text first.";
                Render();
                box.Focus();
                return;
            }
            int from = phase == Phase.Paused && position < tokens.Length ? position : 0;
            position = from;
            engine.Wpm = settings.Wpm;
            engine.Start(tokens, from, settings.DelaySeconds, settings.PauseOnSwitch, waitForSwitch);
            if (engine.Running) { phase = waitForSwitch ? Phase.Waiting : Phase.Countdown; message = null; countdown = 0; SetRunning(true); Render(); }
        }

        void OnHotkey(int id)
        {
            if (id == HK_ESC) { engine.Stop(null); return; }
            if (id == HK_FASTER || id == HK_SLOWER)
            {
                // change speed while typing, without TypeOut coming to the front (which would pause it)
                Native.MaskAltRelease();
                int step = settings.Wpm < 100 ? 10 : 20;
                SetSpeed(settings.Wpm + (id == HK_FASTER ? step : -step), true);
                RenderProgress();
                return;
            }
            Native.MaskAltRelease();
            if (engine.Running) { engine.Stop(null); return; }
            if (box.Text.Length == 0)
            {
                string clip = Program.ReadClipboard();
                if (!string.IsNullOrEmpty(clip)) box.Text = Tokens.CleanPasted(clip);
            }
            if (tokens.Length == 0)
            {
                message = "Nothing to type yet. Copy your text, or paste it into TypeOut.";
                Render();
                hud.Note("Nothing to type: copy your text first");
                return;
            }
            uint pid;
            Native.GetWindowThreadProcessId(Native.TopForeground(), out pid);
            bool ownFront = pid == (uint)Process.GetCurrentProcess().Id;
            StartTyping(ownFront);
        }

        void SetRunning(bool on)
        {
            box.IsReadOnly = on;
            box.Opacity = on ? 0.7 : 1;
            if (hwnd == IntPtr.Zero) return;
            if (on && !escOn) escOn = Native.RegisterHotKey(hwnd, HK_ESC, Native.MOD_NOREPEAT, Native.VK_ESCAPE);
            else if (!on && escOn) { Native.UnregisterHotKey(hwnd, HK_ESC); escOn = false; }
            uint ca = Native.MOD_CONTROL | Native.MOD_ALT;
            if (on && !speedOn)
            {
                speedOn = Native.RegisterHotKey(hwnd, HK_FASTER, ca, 0x26);
                speedOn |= Native.RegisterHotKey(hwnd, HK_SLOWER, ca, 0x28);
            }
            else if (!on && speedOn) { Native.UnregisterHotKey(hwnd, HK_FASTER); Native.UnregisterHotKey(hwnd, HK_SLOWER); speedOn = false; }
        }

        void OnEngine(Phase p, string msg, int secs, string title)
        {
            if (p == Phase.Typing && !typingClock.IsRunning) { typingClock.Restart(); typedFrom = engine.Position; }
            phase = p;
            countdown = secs;
            if (title != null) target = title;
            message = msg;
            position = engine.Position;
            bool run = p == Phase.Waiting || p == Phase.Countdown || p == Phase.Typing;
            if (!run) typingClock.Stop();
            SetRunning(run);
            UpdateStats();
            Render();
        }

        void OnProgress(int pos)
        {
            position = pos;
            RenderProgress();
        }

        // ------------------------------------------------------------------ drawing the state

        void Render()
        {
            string t, sub, label;
            int icon;
            string[] keys;
            Color dotColor = Theme.Faint;
            bool showRestart = false;
            int pct = tokens.Length == 0 ? 0 : (int)Math.Floor(position * 100.0 / tokens.Length);
            switch (phase)
            {
                case Phase.Waiting:
                    t = "Click where the text should go";
                    sub = "Typing starts a moment after you click. Esc cancels.";
                    label = "Cancel"; icon = 0xE711; keys = new[] { "Esc" }; dotColor = Theme.Accent;
                    break;
                case Phase.Countdown:
                    t = countdown > 0 ? "Starting in " + countdown : "Getting ready";
                    sub = message ?? "Keep the cursor where the text should go.";
                    label = "Cancel"; icon = 0xE711; keys = new[] { "Esc" }; dotColor = Theme.Accent;
                    break;
                case Phase.Typing:
                    t = "Typing";
                    sub = "Into " + Short(target) + ". Ctrl+Alt+Up / Down changes the speed.";
                    label = "Pause"; icon = 0xE769; keys = new[] { "Esc" }; dotColor = Theme.Accent;
                    break;
                case Phase.Paused:
                    t = "Paused at " + pct + "%";
                    sub = message ?? "Click back where it stopped, then press Ctrl+Alt+V to go on.";
                    label = "Resume"; icon = 0xE768; keys = new[] { "Ctrl", "Alt", "V" }; dotColor = Theme.Warn; showRestart = true;
                    break;
                case Phase.Done:
                    t = "Done";
                    double secs = typingClock.Elapsed.TotalSeconds;
                    sub = message ?? ("Typed " + Tokens.Thousands(Math.Max(0, tokens.Length - typedFrom)) + " characters" + (secs >= 1 ? " in " + Tokens.Duration(secs) : "") + ".");
                    label = "Type it again"; icon = 0xE72C; keys = new[] { "Ctrl", "Alt", "V" }; dotColor = Theme.Accent;
                    break;
                default:
                    t = "Ready";
                    if (message != null) sub = message;
                    else if (!hotkeyOk) sub = "Ctrl+Alt+V is taken by another app, so use the Start button.";
                    else sub = tokens.Length == 0 ? "Paste your text above, or copy it and use the shortcut." : "Click where the text should go, then press Ctrl+Alt+V.";
                    label = "Start typing"; icon = 0xE768; keys = new[] { "Ctrl", "Alt", "V" };
                    break;
            }
            statusTitle.Text = t;
            statusSub.Text = sub;
            ((SolidColorBrush)dot.Fill).Color = dotColor;
            restart.Visibility = showRestart ? Visibility.Visible : Visibility.Collapsed;

            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Theme.Icon(icon, 13, Theme.Frozen(Theme.OnAccent));
            ic.Margin = new Thickness(0, 1, 9, 0);
            content.Children.Add(ic);
            content.Children.Add(Theme.T(label, 14, Theme.OnAccent, FontWeights.SemiBold));
            if (hotkeyOk || keys.Length == 1)
            {
                var k = Theme.Keys(true, keys);
                k.Margin = new Thickness(12, 0, 0, 0);
                content.Children.Add(k);
            }
            primary.Slot.Content = content;
            System.Windows.Automation.AutomationProperties.SetName(primary, label);
            primary.ToolTip = null;
            RenderProgress();
        }

        void RenderProgress()
        {
            double r = tokens.Length == 0 ? 0 : (double)position / tokens.Length;
            bar.Set(r, phase == Phase.Paused);
            bool show = tokens.Length > 0 && (position > 0 || phase == Phase.Typing);
            percent.Text = show ? (int)Math.Floor(r * 100) + "%" : "";
            if (phase == Phase.Paused) statusTitle.Text = "Paused at " + (int)Math.Floor(r * 100) + "%";
            if (!previewing) hud.Show(phase, r, countdown, settings.Wpm);
        }

        static string Short(string title)
        {
            if (string.IsNullOrEmpty(title)) return "the window in front";
            title = title.Trim();
            return title.Length > 46 ? title.Substring(0, 45) + "…" : title;
        }

        // ------------------------------------------------------------------ window plumbing

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            hotkeyOk = Native.RegisterHotKey(hwnd, HK_MAIN, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 'V');
            slider.Set(settings.Wpm, false);
            Render();
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                OnHotkey(wParam.ToInt32());
                handled = true;
            }
            return IntPtr.Zero;
        }

        protected override void OnClosed(EventArgs e)
        {
            engine.Stop(null);
            if (hwnd != IntPtr.Zero)
            {
                Native.UnregisterHotKey(hwnd, HK_MAIN);
                if (escOn) Native.UnregisterHotKey(hwnd, HK_ESC);
                if (speedOn) { Native.UnregisterHotKey(hwnd, HK_FASTER); Native.UnregisterHotKey(hwnd, HK_SLOWER); }
            }
            Program.Save(settings);
            hud.Close();
            base.OnClosed(e);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && engine.Running) { engine.Stop(null); e.Handled = true; }
            base.OnPreviewKeyDown(e);
        }

        // ------------------------------------------------------------------ pictures for checking the design

        public void Preview(Phase p, string text, int pos, string msg, int secs, string title, int elapsedSeconds)
        {
            previewing = true;
            box.Text = text;
            phase = p;
            position = pos;
            message = msg;
            countdown = secs;
            target = title;
            typedFrom = 0;
            if (elapsedSeconds > 0) { typingClock.Reset(); }
            previewElapsed = elapsedSeconds;
            box.Opacity = p == Phase.Typing || p == Phase.Countdown || p == Phase.Waiting ? 0.7 : 1;
            UpdateStats();
            Render();
            if (p == Phase.Done && previewElapsed > 0) statusSub.Text = "Typed " + Tokens.Thousands(tokens.Length) + " characters in " + Tokens.Duration(previewElapsed) + ".";
        }
        int previewElapsed;

        public void LayoutSlider() { slider.ForceLayout(slider.ActualWidth); }
    }

    /// <summary>Four equal columns.</summary>
    internal sealed class UniformGrid4
    {
        public readonly Grid Grid = new Grid();
        public Thickness Margin { set { Grid.Margin = value; } }
        public void Add(UIElement e)
        {
            Grid.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(e, Grid.ColumnDefinitions.Count - 1);
            Grid.Children.Add(e);
        }
    }
}
