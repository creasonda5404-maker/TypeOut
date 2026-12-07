using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TypeOut
{
    internal static class Program
    {
        static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TypeOut");
        static readonly string FontDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TypeOut", "fonts");
        static bool saving = true;

        [STAThread]
        static int Main(string[] args)
        {
            string selftest = Arg(args, "--selftest="), snapshot = Arg(args, "--snapshot="), typetest = Arg(args, "--typetest=");
            if (selftest != null) return SelfTest.Run(selftest);
            if (typetest != null) { saving = false; return TypeTest.Run(typetest, Arg(args, "--wpm=")); }

            LoadFonts();
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };

            if (snapshot != null)
            {
                saving = false;
                Snapshot.Run(snapshot);
                return 0;
            }

            bool fresh;
            using (var single = new Mutex(true, "TypeOut.SingleInstance." + Environment.UserName, out fresh))
            {
                if (!fresh)
                {
                    IntPtr other = Native.FindWindow(null, "TypeOut");
                    if (other != IntPtr.Zero)
                    {
                        if (Native.IsIconic(other)) Native.ShowWindow(other, 9);
                        Native.SetForegroundWindow(other);
                    }
                    return 0;
                }
                var hud = new Hud();
                var w = new MainWindow(LoadSettings(), hud);
                w.Icon = AppIcon();
                app.Run(w);
            }
            return 0;
        }

        static string Arg(string[] args, string prefix)
        {
            foreach (string a in args) if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return a.Substring(prefix.Length).Trim('"');
            return null;
        }

        public static ImageSource AppIcon()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TypeOut.icon.png"))
            {
                if (s == null) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = s;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
        }

        /// <summary>The fonts travel inside the exe; Windows needs them as files, so they are put in %LOCALAPPDATA%\TypeOut\fonts.</summary>
        static void LoadFonts()
        {
            try
            {
                Directory.CreateDirectory(FontDir);
                var asm = Assembly.GetExecutingAssembly();
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (!name.StartsWith("TypeOut.fonts.", StringComparison.Ordinal)) continue;
                    string file = Path.Combine(FontDir, name.Substring("TypeOut.fonts.".Length));
                    using (var s = asm.GetManifestResourceStream(name))
                    {
                        if (File.Exists(file) && new FileInfo(file).Length == s.Length) continue;
                        using (var f = File.Create(file)) s.CopyTo(f);
                    }
                }
                var baseUri = new Uri(FontDir.TrimEnd('\\') + "\\");
                Theme.Sans = new FontFamily(baseUri, "./#IBM Plex Sans, Segoe UI Variable Text, Segoe UI");
                Theme.Mono = new FontFamily(baseUri, "./#IBM Plex Mono, Cascadia Mono, Consolas");
            }
            catch (Exception)
            {
                Theme.Sans = new FontFamily("Segoe UI Variable Text, Segoe UI");
                Theme.Mono = new FontFamily("Cascadia Mono, Consolas");
            }
        }

        static Settings LoadSettings()
        {
            try
            {
                string f = Path.Combine(DataDir, "settings.txt");
                return File.Exists(f) ? Settings.Parse(File.ReadAllText(f)) : new Settings();
            }
            catch (Exception) { return new Settings(); }
        }

        public static void Save(Settings s)
        {
            if (!saving) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(Path.Combine(DataDir, "settings.txt"), s.Serialize());
            }
            catch (Exception) { }
        }

        /// <summary>Reads text from the clipboard, retrying briefly if another app has it open.</summary>
        public static string ReadClipboard()
        {
            for (int i = 0; i < 5; i++)
            {
                try { return Clipboard.ContainsText() ? Clipboard.GetText(TextDataFormat.UnicodeText) : null; }
                catch (COMException) { Thread.Sleep(60); }
                catch (ExternalException) { Thread.Sleep(60); }
            }
            return null;
        }
    }

    /// <summary>Checks the text logic without typing anything: TypeOut.exe --selftest=out.txt</summary>
    internal static class SelfTest
    {
        static int fails, passes;
        static StringBuilder log = new StringBuilder();

        static void Eq(object want, object got, string what)
        {
            if (Equals(want, got)) { passes++; return; }
            fails++;
            log.Append("FAIL ").Append(what).Append(": want [").Append(want).Append("] got [").Append(got).Append("]\r\n");
        }

        static string Show(Token[] t)
        {
            var sb = new StringBuilder();
            foreach (var x in t) sb.Append(x.ToString());
            return sb.ToString();
        }

        public static int Run(string outFile)
        {
            Eq("Hi there", Show(Tokens.Split("Hi there")), "plain text");
            Eq("a<Enter>b<Enter>c<Enter>d", Show(Tokens.Split("a\r\nb\nc\rd")), "every line break style is one Enter");
            Eq("a<Enter><Enter>b", Show(Tokens.Split("a\r\n\r\nb")), "blank line kept");
            Eq("a<SoftBreak>b", Show(Tokens.Split("a\vb")), "Word manual line break = Shift+Enter");
            Eq("a<SoftBreak>b<Enter>c", Show(Tokens.Split("a" + (char)0x2028 + "b" + (char)0x2029 + "c")), "unicode line/paragraph separators");
            Eq("1.<Tab>Item", Show(Tokens.Split("1.\tItem")), "tab");
            Eq("cooperate", Show(Tokens.Split("co" + (char)0xAD + "operate")), "soft hyphen dropped");
            Eq("ab", Show(Tokens.Split("a" + (char)7 + (char)0 + "b")), "control characters dropped");
            Eq("a<Enter>b", Show(Tokens.Split("a\fb")), "page break = Enter");
            Eq(" ", Show(Tokens.Split(" ")), "space stays a space");
            Eq(3, Tokens.Split("“A”").Length, "smart quotes are single strokes");
            var emoji = Tokens.Split("x\U0001F600y");
            Eq(3, emoji.Length, "emoji (surrogate pair) is one stroke");
            Eq("\U0001F600", emoji[1].Text, "emoji kept whole");
            Eq(0, Tokens.Split("" + (char)0xD800).Length, "lone surrogate dropped");
            Eq(0, Tokens.Split(null).Length, "null text");
            Eq("Para one", Tokens.CleanPasted("Para one\r\n"), "trailing paragraph mark from Word removed");
            Eq("a\r\n\r\nb", Tokens.CleanPasted("a\r\n\r\nb\r\n\r\n"), "only trailing breaks removed");
            Eq(3, Tokens.CountWords("  one two\nthree "), "word count");
            Eq(0, Tokens.CountWords(""), "word count empty");
            Eq(200.0, Tokens.IntervalMs(60), "60 wpm = 5 chars/s = 200 ms");
            Eq(24.0, Tokens.IntervalMs(500), "500 wpm = 24 ms");
            Eq(60.0, Tokens.Seconds(300, 60), "300 strokes at 60 wpm = 60 s");
            Eq("45 s", Tokens.Duration(45), "duration seconds");
            Eq("3 min 20 s", Tokens.Duration(200), "duration minutes");
            Eq("2 min", Tokens.Duration(120), "duration whole minutes");
            Eq("1 h 5 min", Tokens.Duration(3900), "duration hours");
            Eq("under 1 s", Tokens.Duration(0.2), "duration tiny");
            Eq("1,284", Tokens.Thousands(1284), "thousands");

            var s = Settings.Parse("wpm=120\r\ndelay=3\r\npauseOnSwitch=0\r\n");
            Eq(120, s.Wpm, "settings wpm");
            Eq(3, s.DelaySeconds, "settings delay");
            Eq(false, s.PauseOnSwitch, "settings pause");
            var r = Settings.Parse(s.Serialize());
            Eq(s.Serialize(), r.Serialize(), "settings round trip");
            Eq(Settings.MaxWpm, Settings.Parse("wpm=99999").Wpm, "wpm clamped high");
            Eq(Settings.MinWpm, Settings.Parse("wpm=-3").Wpm, "wpm clamped low");
            Eq(0, Settings.Parse("delay=4").DelaySeconds, "unknown delay falls back to off");
            Eq(70, Settings.Parse("garbage\nwpm=abc").Wpm, "bad lines ignored");

            Eq(40, Marshal.SizeOf(typeof(Native.INPUT)) == 40 || IntPtr.Size == 4 ? 40 : -1, "INPUT struct is 40 bytes on 64-bit");

            log.Insert(0, "passed " + passes + ", failed " + fails + "\r\n");
            File.WriteAllText(outFile, log.ToString());
            return fails;
        }
    }

    /// <summary>Draws the window in several states into PNG files without showing anything: TypeOut.exe --snapshot=DIR</summary>
    internal static class Snapshot
    {
        const string Sample = "The Industrial Revolution changed more than how goods were made. It reshaped where people lived, how families spent their days, and what counted as a normal working life.\r\n\r\nIn this essay I argue that the biggest change was not the machines themselves but the clock: for the first time, work was measured in hours instead of tasks.";

        public static void Run(string dir)
        {
            Directory.CreateDirectory(dir);
            var w = new MainWindow(new Settings(), new Hud());
            w.Content = null;
            var root = w.Root;
            Shot(w, root, Path.Combine(dir, "1-empty.png"), Phase.Idle, "", 0, null, 0, null, 0);
            Shot(w, root, Path.Combine(dir, "2-ready.png"), Phase.Idle, Sample, 0, null, 0, null, 0);
            Shot(w, root, Path.Combine(dir, "3-countdown.png"), Phase.Countdown, Sample, 0, null, 3, null, 0);
            Shot(w, root, Path.Combine(dir, "4-typing.png"), Phase.Typing, Sample, 170, null, 0, "History essay - Google Docs - Google Chrome", 0);
            Shot(w, root, Path.Combine(dir, "5-paused.png"), Phase.Paused, Sample, 260, "Paused because a different window came to the front. Click back where it stopped, then press Ctrl+Alt+V.", 0, null, 0);
            Shot(w, root, Path.Combine(dir, "6-done.png"), Phase.Done, Sample, Tokens.Split(Sample).Length, null, 0, null, 74);

            var hud = new Hud();
            hud.Content = null;
            HudShot(hud, Path.Combine(dir, "7-hud-typing.png"), Phase.Typing, 0.42, 0);
            HudShot(hud, Path.Combine(dir, "8-hud-paused.png"), Phase.Paused, 0.63, 0);
            HudShot(hud, Path.Combine(dir, "9-hud-countdown.png"), Phase.Countdown, 0, 3);
        }

        static void Shot(MainWindow w, FrameworkElement root, string file, Phase p, string text, int pos, string msg, int secs, string title, int elapsed)
        {
            w.Preview(p, text, pos, msg, secs, title, elapsed);
            Save(root, file, 500, () => w.LayoutSlider());
        }

        static void HudShot(Hud hud, string file, Phase p, double ratio, int secs)
        {
            hud.Fill(p, ratio, secs, 120);
            Save(hud.Root, file, double.PositiveInfinity, null);
        }

        static void Dirty(DependencyObject d)
        {
            var u = d as UIElement;
            if (u != null) u.InvalidateMeasure();
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Dirty(VisualTreeHelper.GetChild(d, i));
        }

        static void Save(FrameworkElement root, string file, double width, Action afterLayout)
        {
            Dirty(root);
            var size = new Size(width, double.PositiveInfinity);
            root.Measure(size);
            double w = double.IsInfinity(width) ? root.DesiredSize.Width : width;
            root.Arrange(new Rect(0, 0, w, root.DesiredSize.Height));
            root.UpdateLayout();
            if (afterLayout != null) { afterLayout(); root.UpdateLayout(); }
            const double scale = 2;
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(w * scale), (int)Math.Ceiling(root.DesiredSize.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            // a desktop-ish backdrop so the shadow and rounded corners show
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x2B, 0x2F, 0x36)), null, new Rect(0, 0, w, root.DesiredSize.Height));
            bmp.Render(dv);
            bmp.Render(root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(file)) enc.Save(f);
        }
    }
}

namespace TypeOut
{
    /// <summary>
    /// Real typing test: TypeOut.exe --typetest=out.txt [--wpm=N]. Opens a small window, types a sample into it,
    /// reads it back. Takes focus for a moment; types nothing unless its own window is in front.
    /// </summary>
    internal static class TypeTest
    {
        public static int Run(string outFile, string wpmArg)
        {
            int wpm = 300;
            if (wpmArg != null) int.TryParse(wpmArg, out wpm);
            string emoji = char.ConvertFromUtf32(0x1F600);
            string head = "Hello, " + (char)0x201C + "world" + (char)0x201D + " " + (char)0x2014 + " caf" + (char)0xE9 + " " + (char)0x2713 + " " + emoji + " (a+b)*c {x} ~^%$#@!";
            string sample = head + NL + "Line two" + TAB + "Tabbed" + (char)0x0B + "Soft break";
            string expect = head + NL + "Line two" + TAB + "Tabbed" + NL + "Soft break";
            var app = new System.Windows.Application();
            var tb = new System.Windows.Controls.TextBox { AcceptsReturn = true, AcceptsTab = true, FontSize = 14 };
            var w = new System.Windows.Window { Title = "TypeOut typing test", Width = 520, Height = 160, Left = 40, Top = 40, Topmost = true, Content = tb, ShowInTaskbar = false };
            var result = new StringBuilder();
            int code = 1;
            var engine = new Engine { AllowOwnWindow = true, Wpm = wpm };
            var clock = new System.Diagnostics.Stopwatch();
            Token[] tokens = Tokens.Split(sample);
            bool switchTest = Environment.GetCommandLineArgs().Length > 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "--switch") >= 0;
            System.Windows.Window other = null;
            bool switched = false;
            engine.Progressed += pos => w.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!switchTest || switched || pos < tokens.Length / 2) return;
                switched = true;
                other = new System.Windows.Window { Title = "TypeOut switch test", Width = 300, Height = 120, Left = 600, Top = 40, Topmost = true, ShowInTaskbar = false };
                other.Show();
                other.Activate();
            }));
            engine.Changed += (p, m, s, t) => w.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (p == Phase.Typing) clock.Start();
                if (p == Phase.Done || p == Phase.Paused || p == Phase.Idle)
                {
                    clock.Stop();
                    double want = Tokens.Seconds(tokens.Length, wpm);
                    bool same = tb.Text == expect;
                    result.Append(same ? "MATCH" : "MISMATCH").Append(" phase=").Append(p).Append(" msg=").Append(m ?? "-").Append(NL);
                    result.Append("typed ").Append(tokens.Length).Append(" strokes in ").Append(clock.Elapsed.TotalSeconds.ToString("0.00")).Append(" s (planned ").Append(want.ToString("0.00")).Append(" s at ").Append(wpm).Append(" wpm)").Append(NL);
                    if (!same) result.Append("got:    ").Append(Escape(tb.Text)).Append(NL).Append("expect: ").Append(Escape(expect)).Append(NL);
                    if (switchTest)
                    {
                        bool prefix = tb.Text.Length > 0 && expect.StartsWith(tb.Text, StringComparison.Ordinal) && tb.Text.Length < expect.Length;
                        result.Append("switch test: ").Append(p == Phase.Paused && prefix ? "PAUSED CORRECTLY" : "FAILED").Append(" after ").Append(engine.Position).Append(" of ").Append(tokens.Length).Append(NL);
                        code = p == Phase.Paused && prefix ? 0 : 4;
                        if (other != null) other.Close();
                        w.Close();
                        return;
                    }
                    code = same && p == Phase.Done ? 0 : 2;
                    w.Close();
                }
            }));
            w.ContentRendered += (s, e) =>
            {
                w.Activate();
                tb.Focus();
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                t.Tick += (s2, e2) =>
                {
                    t.Stop();
                    IntPtr me = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                    if (Native.TopForeground() != me)
                    {
                        result.Append("SKIPPED: the test window could not come to the front, so nothing was typed.").Append(NL);
                        code = 3;
                        w.Close();
                        return;
                    }
                    engine.Start(tokens, 0, 0, true, false);
                };
                t.Start();
            };
            app.Run(w);
            File.WriteAllText(outFile, result.ToString());
            return code;
        }

        const string NL = "\r\n";
        static readonly string TAB = ((char)9).ToString();

        static string Escape(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c >= 32 && c <= 126) sb.Append(c);
                else sb.Append("<").Append(((int)c).ToString("X4")).Append(">");
            }
            return sb.ToString();
        }
    }
}
