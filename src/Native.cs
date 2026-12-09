using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VoiceQuill
{
    // Windows API の呼び出しをまとめたもの
    static class W
    {
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] a, int size);
        [DllImport("user32", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc f, IntPtr mod, uint thread);
        [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr w, int id, uint mod, uint vk);
        [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr w, int id);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32")] static extern bool AttachThreadInput(uint a, uint b, bool f);
        [DllImport("kernel32")] static extern uint GetCurrentThreadId();
        [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("imm32")] static extern IntPtr ImmGetDefaultIMEWnd(IntPtr h);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr res);
        [DllImport("user32")] static extern bool GetGUIThreadInfo(uint t, ref GUI g);

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }

        // 64 ビット版の INPUT は 40 バイトで、中身は 8 バイト目から始まる
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct INPUT { [FieldOffset(0)] public int type; [FieldOffset(8)] public KEYBDINPUT ki; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLL { public uint vk, scan, flags, time; public IntPtr extra; }

        [StructLayout(LayoutKind.Sequential)]
        struct GUI { public int size, flags; public IntPtr active, focus, capture, menu, move, caret; public int l, t, r, b; }

        public const int InputSize = 40;

        public static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        public static bool ModifierDown()
        {
            return Down(0x5B) || Down(0x5C) || Down(0x11) || Down(0x12) || Down(0x10);   // Win, Ctrl, Alt, Shift
        }

        public static INPUT Key(ushort vk, ushort scan, uint flags)
        {
            var i = new INPUT(); i.type = 1; i.ki.vk = vk; i.ki.scan = scan; i.ki.flags = flags; return i;
        }

        public static string ProcName(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName.ToLowerInvariant(); }
            catch { return ""; }
        }

        // 対象にするブラウザ（動作を確かめたものだけ）
        public static bool Browser(IntPtr h) { var n = ProcName(h); return n == "chrome" || n == "msedge"; }

        // 日本語入力などの IME の窓口。オンのまま文字を送ると IME が変換し直して文章が崩れるため、入力中だけオフにする
        public static IntPtr ImeOf(IntPtr top)
        {
            uint pid; var g = new GUI(); g.size = Marshal.SizeOf(typeof(GUI));
            GetGUIThreadInfo(GetWindowThreadProcessId(top, out pid), ref g);
            return ImmGetDefaultIMEWnd(g.focus != IntPtr.Zero ? g.focus : top);
        }

        public static bool ImeOpen(IntPtr ime)
        {
            IntPtr r;   // WM_IME_CONTROL / IMC_GETOPENSTATUS
            return ime != IntPtr.Zero && SendMessageTimeout(ime, 0x283, new IntPtr(5), IntPtr.Zero, 2, 500, out r) != IntPtr.Zero && r != IntPtr.Zero;
        }

        public static void ImeSet(IntPtr ime, bool open)
        {
            IntPtr r;   // WM_IME_CONTROL / IMC_SETOPENSTATUS
            SendMessageTimeout(ime, 0x283, new IntPtr(6), new IntPtr(open ? 1 : 0), 2, 500, out r);
        }

        // テスト用：ほかのアプリが前面にいても、指定のウィンドウを前面に出す
        public static void ForceFront(IntPtr h)
        {
            uint pid, me = GetCurrentThreadId(), fg = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            AttachThreadInput(me, fg, true);
            keybd_event(0x12, 0, 0, UIntPtr.Zero); SetForegroundWindow(h); keybd_event(0x12, 0, 2, UIntPtr.Zero);
            AttachThreadInput(me, fg, false);
        }
    }
}
