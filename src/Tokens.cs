using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TypeOut
{
    public enum TokenKind { Text, Enter, SoftBreak, Tab }

    /// <summary>One thing to type: a character (maybe a surrogate pair), Enter, Shift+Enter or Tab.</summary>
    public struct Token
    {
        public TokenKind Kind;
        public string Text;
        public Token(TokenKind kind, string text) { Kind = kind; Text = text; }
        public override string ToString() { return Kind == TokenKind.Text ? Text : "<" + Kind + ">"; }
    }

    /// <summary>Pure text logic (no Windows calls), so it can be tested.</summary>
    public static class Tokens
    {
        /// <summary>Splits text into key strokes. Line breaks of any style become one Enter; Word's manual
        /// line break (vertical tab) becomes Shift+Enter; invisible control characters and soft hyphens are dropped.</summary>
        public static Token[] Split(string text)
        {
            var list = new List<Token>(text == null ? 0 : text.Length);
            if (string.IsNullOrEmpty(text)) return list.ToArray();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                    list.Add(new Token(TokenKind.Enter, null));
                }
                else if (c == '\n' || c == '\f' || c == (char)0x2029) list.Add(new Token(TokenKind.Enter, null));
                else if (c == '\v' || c == (char)0x2028) list.Add(new Token(TokenKind.SoftBreak, null));
                else if (c == '\t') list.Add(new Token(TokenKind.Tab, null));
                else if (c == (char)0xAD) { }
                else if (c < 0x20 || c == 0x7F) { }
                else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    list.Add(new Token(TokenKind.Text, text.Substring(i, 2)));
                    i++;
                }
                else if (char.IsSurrogate(c)) { }
                else list.Add(new Token(TokenKind.Text, c.ToString()));
            }
            return list.ToArray();
        }

        /// <summary>Text taken from the clipboard: Word adds a paragraph mark at the end of a copy; drop trailing line breaks.</summary>
        public static string CleanPasted(string text)
        {
            if (text == null) return "";
            return text.TrimEnd('\r', '\n', '\v', '\f');
        }

        public static int CountWords(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            bool inWord = false;
            foreach (char c in text)
            {
                bool w = !char.IsWhiteSpace(c);
                if (w && !inWord) n++;
                inWord = w;
            }
            return n;
        }

        /// <summary>Milliseconds between key strokes at a speed in words per minute (a word = 5 characters).</summary>
        public static double IntervalMs(double wpm)
        {
            if (wpm < 1) wpm = 1;
            return 60000.0 / (wpm * 5.0);
        }

        public static double Seconds(int keystrokes, double wpm)
        {
            return keystrokes * IntervalMs(wpm) / 1000.0;
        }

        public static string Duration(double seconds)
        {
            if (seconds < 1) return "under 1 s";
            int s = (int)Math.Round(seconds);
            if (s < 60) return s + " s";
            int m = s / 60, r = s % 60;
            if (m < 60) return r == 0 ? m + " min" : m + " min " + r + " s";
            int h = m / 60;
            m = m % 60;
            return h + " h " + m + " min";
        }

        public static string Thousands(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }

    /// <summary>Settings kept between runs in %APPDATA%\TypeOut\settings.txt (key=value lines).</summary>
    public sealed class Settings
    {
        public int Wpm = 70;
        public int DelaySeconds = 0;
        public bool PauseOnSwitch = true;

        public const int MinWpm = 10, MaxWpm = 500;
        public static readonly int[] Delays = { 0, 3, 5 };

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("wpm=").Append(Wpm).Append("\r\n");
            sb.Append("delay=").Append(DelaySeconds).Append("\r\n");
            sb.Append("pauseOnSwitch=").Append(PauseOnSwitch ? "1" : "0").Append("\r\n");
            return sb.ToString();
        }

        public static Settings Parse(string text)
        {
            var s = new Settings();
            if (text == null) return s;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                int n;
                if (k == "wpm" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Wpm = Tokens.Clamp(n, MinWpm, MaxWpm);
                else if (k == "delay" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.DelaySeconds = Array.IndexOf(Delays, n) >= 0 ? n : 0;
                else if (k == "pauseOnSwitch") s.PauseOnSwitch = v != "0";
            }
            return s;
        }
    }
}
