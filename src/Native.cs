using System;
using System.Runtime.InteropServices;
using System.Text;

namespace TypeOut
{
    /// <summary>Win32 calls: typing keys, the front window, global hotkeys.</summary>
    internal static class Native
    {
        public const int INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;

        public const int VK_TAB = 0x09, VK_RETURN = 0x0D, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12,
                         VK_ESCAPE = 0x1B, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_MASK = 0xE8;

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT { public uint uMsg; public ushort wParamL, wParamH; }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public int type; public InputUnion u; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint uCode, uint uMapType);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static readonly int InputSize = Marshal.SizeOf(typeof(INPUT));

        public static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        public static bool AnyModifierDown()
        {
            return IsDown(VK_SHIFT) || IsDown(VK_CONTROL) || IsDown(VK_MENU) || IsDown(VK_LWIN) || IsDown(VK_RWIN);
        }

        /// <summary>The top-level window that owns keyboard focus (so a child control's hwnd never counts as a switch).</summary>
        public static IntPtr TopForeground()
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return h;
            IntPtr root = GetAncestor(h, 2 /* GA_ROOT */);
            return root == IntPtr.Zero ? h : root;
        }

        public static string WindowTitle(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        static INPUT Key(ushort vk, ushort scan, uint flags)
        {
            var i = new INPUT();
            i.type = INPUT_KEYBOARD;
            i.u.ki.wVk = vk;
            i.u.ki.wScan = scan;
            i.u.ki.dwFlags = flags;
            return i;
        }

        /// <summary>Types text (one character, or a surrogate pair) as Unicode key strokes. Returns false if Windows refused.</summary>
        public static bool SendText(string units)
        {
            var list = new INPUT[units.Length * 2];
            for (int k = 0; k < units.Length; k++)
            {
                list[k * 2] = Key(0, units[k], KEYEVENTF_UNICODE);
                list[k * 2 + 1] = Key(0, units[k], KEYEVENTF_UNICODE | KEYEVENTF_KEYUP);
            }
            return SendInput((uint)list.Length, list, InputSize) == list.Length;
        }

        /// <summary>Presses a real key (Enter, Tab), optionally with Shift held.</summary>
        public static bool SendVk(int vk, bool shift)
        {
            ushort scan = (ushort)MapVirtualKey((uint)vk, 0);
            ushort sh = (ushort)MapVirtualKey(VK_SHIFT, 0);
            INPUT[] list = shift
                ? new[] { Key(VK_SHIFT, sh, 0), Key((ushort)vk, scan, 0), Key((ushort)vk, scan, KEYEVENTF_KEYUP), Key(VK_SHIFT, sh, KEYEVENTF_KEYUP) }
                : new[] { Key((ushort)vk, scan, 0), Key((ushort)vk, scan, KEYEVENTF_KEYUP) };
            return SendInput((uint)list.Length, list, InputSize) == list.Length;
        }

        /// <summary>
        /// A key that does nothing, pressed while Alt is still held after Ctrl+Alt+V,
        /// so that letting go of Alt does not open the app's menu bar.
        /// </summary>
        public static void MaskAltRelease()
        {
            if (!IsDown(VK_MENU) && !IsDown(VK_LWIN) && !IsDown(VK_RWIN)) return;
            var list = new[] { Key(VK_MASK, 0, 0), Key(VK_MASK, 0, KEYEVENTF_KEYUP) };
            SendInput((uint)list.Length, list, InputSize);
        }
    }
}
