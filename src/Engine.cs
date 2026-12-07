using System;
using System.Diagnostics;
using System.Threading;

namespace TypeOut
{
    public enum Phase { Idle, Waiting, Countdown, Typing, Paused, Done }

    /// <summary>
    /// Types a list of key strokes into whichever window is in front, on a background thread.
    /// Events are raised on that thread: the window marshals them to its own.
    /// </summary>
    public sealed class Engine
    {
        /// <summary>phase, message (may be null), seconds left in a countdown, title of the window being typed into.</summary>
        public event Action<Phase, string, int, string> Changed;
        public event Action<int> Progressed;

        volatile bool running, stopRequested;
        volatile int position;
        volatile int wpm = 70;
        string stopMessage;
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;

        public bool Running { get { return running; } }
        public int Position { get { return position; } }
        public int Wpm { get { return wpm; } set { wpm = Tokens.Clamp(value, Settings.MinWpm, Settings.MaxWpm); } }

        /// <param name="waitForSwitch">true when started from TypeOut's own button: first wait until the person clicks into another window.</param>
        public void Start(Token[] tokens, int from, int delaySeconds, bool pauseOnSwitch, bool waitForSwitch)
        {
            if (running || tokens == null || tokens.Length == 0) return;
            running = true;
            stopRequested = false;
            stopMessage = null;
            position = Tokens.Clamp(from, 0, tokens.Length);
            var t = new Thread(() => Run(tokens, delaySeconds, pauseOnSwitch, waitForSwitch));
            t.IsBackground = true;
            t.Name = "TypeOut typing";
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
        }

        public void Stop(string message)
        {
            if (!running) return;
            stopMessage = message;
            stopRequested = true;
        }

        /// <summary>Only for the built-in typing test, which types into a window of TypeOut's own.</summary>
        public bool AllowOwnWindow;

        bool IsOwn(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || AllowOwnWindow) return false;
            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            return pid == ownPid;
        }

        void Report(Phase p, string msg, int secondsLeft, string target)
        {
            var h = Changed;
            if (h != null) h(p, msg, secondsLeft, target);
        }

        void ReportProgress()
        {
            var h = Progressed;
            if (h != null) h(position);
        }

        void Finish(int total, string message)
        {
            Phase p = position >= total ? Phase.Done : position > 0 ? Phase.Paused : Phase.Idle;
            running = false;
            ReportProgress();
            Report(p, message, 0, null);
        }

        /// <summary>Sleeps in small slices; false if a stop was asked for meanwhile.</summary>
        bool Nap(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (stopRequested) return false;
                long left = ms - sw.ElapsedMilliseconds;
                Thread.Sleep(left > 15 ? 15 : (int)Math.Max(1, left));
            }
            return !stopRequested;
        }

        void Run(Token[] tokens, int delaySeconds, bool pauseOnSwitch, bool waitForSwitch)
        {
            Native.timeBeginPeriod(1);
            try { RunCore(tokens, delaySeconds, pauseOnSwitch, waitForSwitch); }
            catch (Exception ex)
            {
                stopMessage = "Something went wrong: " + ex.Message;
                Finish(tokens.Length, stopMessage);
            }
            finally
            {
                Native.timeEndPeriod(1);
                running = false;
            }
        }

        void RunCore(Token[] tokens, int delaySeconds, bool pauseOnSwitch, bool waitForSwitch)
        {
            int total = tokens.Length;

            // 1. Started from the button: wait for a click into the window that should get the text.
            if (waitForSwitch)
            {
                Report(Phase.Waiting, null, 0, null);
                var wait = Stopwatch.StartNew();
                while (true)
                {
                    if (stopRequested) { Finish(total, stopMessage); return; }
                    IntPtr fg = Native.TopForeground();
                    if (fg != IntPtr.Zero && !IsOwn(fg)) break;
                    if (wait.Elapsed.TotalSeconds > 90) { Finish(total, "Stopped waiting. Press Start again when you are ready."); return; }
                    Thread.Sleep(30);
                }
                // let the click finish before anything is typed
                var up = Stopwatch.StartNew();
                while (Native.IsDown(0x01) && up.ElapsedMilliseconds < 3000) { if (!Nap(20)) { Finish(total, stopMessage); return; } }
            }

            // 2. Keys still held from the shortcut would turn letters into shortcuts: wait until they are let go.
            var hold = Stopwatch.StartNew();
            bool told = false;
            while (Native.AnyModifierDown())
            {
                if (!told && hold.ElapsedMilliseconds > 400) { Report(Phase.Countdown, "Let go of Ctrl, Alt and Shift to start.", 0, null); told = true; }
                if (hold.Elapsed.TotalSeconds > 15) { Finish(total, "Ctrl, Alt or Shift stayed held down, so nothing was typed."); return; }
                if (!Nap(20)) { Finish(total, stopMessage); return; }
            }

            // 3. Countdown.
            int ms = Math.Max(delaySeconds * 1000, waitForSwitch ? 1000 : 120);
            var cd = Stopwatch.StartNew();
            int shown = -1;
            while (cd.ElapsedMilliseconds < ms)
            {
                int left = (int)Math.Ceiling((ms - cd.ElapsedMilliseconds) / 1000.0);
                if (left != shown && (delaySeconds > 0 || waitForSwitch)) { shown = left; Report(Phase.Countdown, null, left, null); }
                if (!Nap(20)) { Finish(total, stopMessage); return; }
            }

            // 4. The window in front now is the one that gets the text.
            IntPtr target = Native.TopForeground();
            if (target == IntPtr.Zero || IsOwn(target))
            {
                Finish(total, "TypeOut itself was in front. Click where the text should go, then press Ctrl+Alt+V.");
                return;
            }
            string title = Native.WindowTitle(target);
            Report(Phase.Typing, null, 0, title);

            // 5. Type, keeping an even pace against a clock (no drift, no bursts after a hiccup).
            var clock = Stopwatch.StartNew();
            double due = 0;
            long lastReport = -1000;
            for (int i = position; i < total; i++)
            {
                if (stopRequested) { Finish(total, stopMessage); return; }

                IntPtr fg = Native.TopForeground();
                if (IsOwn(fg) || (pauseOnSwitch && fg != target))
                {
                    Finish(total, "Paused because a different window came to the front. Click back where it stopped, then press Ctrl+Alt+V.");
                    return;
                }

                while (true)
                {
                    double left = due - clock.Elapsed.TotalMilliseconds;
                    if (left <= 0.5 || stopRequested) break;
                    Thread.Sleep(left > 15 ? 15 : Math.Max(1, (int)left));
                }
                if (stopRequested) { Finish(total, stopMessage); return; }

                // the person is holding Ctrl/Alt/Shift/Win: letters would become shortcuts, so wait
                if (Native.AnyModifierDown())
                {
                    while (Native.AnyModifierDown()) { if (!Nap(15)) { Finish(total, stopMessage); return; } }
                    due = clock.Elapsed.TotalMilliseconds;
                }

                Token t = tokens[i];
                bool ok;
                switch (t.Kind)
                {
                    case TokenKind.Enter: ok = Native.SendVk(Native.VK_RETURN, false); break;
                    case TokenKind.SoftBreak: ok = Native.SendVk(Native.VK_RETURN, true); break;
                    case TokenKind.Tab: ok = Native.SendVk(Native.VK_TAB, false); break;
                    default: ok = Native.SendText(t.Text); break;
                }
                if (!ok)
                {
                    Finish(total, "Windows refused the key strokes. If that app runs as administrator, TypeOut has to run as administrator too.");
                    return;
                }
                position = i + 1;

                long now = clock.ElapsedMilliseconds;
                if (now - lastReport >= 33) { lastReport = now; ReportProgress(); }

                due += Tokens.IntervalMs(wpm);
                if (clock.Elapsed.TotalMilliseconds - due > 250) due = clock.Elapsed.TotalMilliseconds;
            }
            Finish(total, null);
        }
    }
}
