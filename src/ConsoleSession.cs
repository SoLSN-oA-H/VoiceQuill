using System;
using System.Text;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VoiceQuill
{
    // 見えないコンソールでプログラムを 1 つ動かし、キーを送り、画面の文字を読む。
    // キーはそのコンソールの入力にだけ書き込む（デスクトップ全体へのキー送信は使わない）。
    // このアプリが終了すると、ジョブの仕組みで子プロセスも必ず終了する。
    sealed class ConsoleSession : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Start { public int size; public string reserved, desktop, title; public int x, y, w, h, cols, rows, fill, flags; public short show, cb; public IntPtr p, i, o, e; }
        [StructLayout(LayoutKind.Sequential)] struct Info { public IntPtr proc, thread; public int pid, tid; }
        [StructLayout(LayoutKind.Sequential)] struct XY { public short x, y; }
        [StructLayout(LayoutKind.Sequential)] struct Rect { public short l, t, r, b; }
        [StructLayout(LayoutKind.Sequential)] struct Buffer { public XY size, cursor; public short attr; public Rect window; public XY max; }
        [StructLayout(LayoutKind.Explicit, Size = 20)]
        struct Key
        {
            [FieldOffset(0)] public short tag; [FieldOffset(4)] public int down; [FieldOffset(8)] public short repeat;
            [FieldOffset(10)] public short vk; [FieldOffset(14)] public ushort ch; [FieldOffset(16)] public uint mods;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string exe, StringBuilder args, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string cwd, ref Start si, out Info pi);
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int type, IntPtr p, int size);
        [DllImport("kernel32", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr p);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr p, uint code);
        [DllImport("kernel32")] static extern uint ResumeThread(IntPtr t);
        [DllImport("kernel32")] static extern bool FreeConsole();
        [DllImport("kernel32", SetLastError = true)] static extern bool AttachConsole(int pid);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint access, int share, IntPtr sa, int disp, int attr, IntPtr t);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool WriteConsoleInputW(SafeFileHandle h, Key[] a, int count, out int n);
        [DllImport("kernel32")] static extern bool GetConsoleScreenBufferInfo(SafeFileHandle h, out Buffer b);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool ReadConsoleOutputCharacterW(SafeFileHandle h, [Out] char[] b, int n, XY xy, out int read);

        static void Check(bool ok) { if (!ok) throw new Win32Exception(); }

        IntPtr job; SafeFileHandle input; bool attached;

        public ConsoleSession(string exe, string args, string cwd)
        {
            try
            {
                // ジョブを閉じたら中のプロセスも終了させる（JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE）
                job = CreateJobObject(IntPtr.Zero, null); Check(job != IntPtr.Zero);
                int size = IntPtr.Size == 8 ? 144 : 112; IntPtr lim = Marshal.AllocHGlobal(size);
                try { Marshal.Copy(new byte[size], 0, lim, size); Marshal.WriteInt32(lim, 16, 0x2000); Check(SetInformationJobObject(job, 9, lim, size)); }
                finally { Marshal.FreeHGlobal(lim); }

                // 新しいコンソールを隠した状態で作り、止めたまま起動する（CREATE_NEW_CONSOLE | CREATE_SUSPENDED）
                var si = new Start(); si.size = Marshal.SizeOf(si); si.flags = 1; si.show = 0; Info pi;
                Check(CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0x14, IntPtr.Zero, cwd, ref si, out pi));
                try
                {
                    try { Check(AssignProcessToJobObject(job, pi.proc)); Check(ResumeThread(pi.thread) != 0xffffffff); }
                    catch { TerminateProcess(pi.proc, 1); throw; }
                    FreeConsole();
                    for (int i = 0; i < 80 && !attached; i++) { attached = AttachConsole(pi.pid); if (!attached) System.Threading.Thread.Sleep(25); }
                    Check(attached);
                    input = CreateFile("CONIN$", 0xc0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); Check(!input.IsInvalid);
                }
                finally { CloseHandle(pi.thread); CloseHandle(pi.proc); }
            }
            catch { Dispose(); throw; }
        }

        // いま画面に見えている文字
        public string Screen()
        {
            using (var h = CreateFile("CONOUT$", 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                Buffer b; if (h.IsInvalid || !GetConsoleScreenBufferInfo(h, out b) || b.size.x <= 0 || b.size.x > 1000) return "";
                var text = new StringBuilder();
                for (short y = b.window.t; y <= b.window.b && y < b.window.t + 100; y++)
                {
                    var row = new char[b.size.x]; int got;
                    if (!ReadConsoleOutputCharacterW(h, row, b.size.x, new XY { x = 0, y = y }, out got)) return "";
                    text.AppendLine(new string(row, 0, got).TrimEnd());
                }
                return text.ToString();
            }
        }

        // キーを 1 回押して離す
        public void Keypress(short vk, char ch, uint mods)
        {
            Key k = new Key { tag = 1, down = 1, repeat = 1, vk = vk, ch = ch, mods = mods }; Key up = k; up.down = 0; int n;
            Check(WriteConsoleInputW(input, new[] { k, up }, 2, out n) && n == 2);
        }

        public void Dispose()
        {
            if (input != null) { input.Dispose(); input = null; }
            if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; }
            if (attached) { FreeConsole(); attached = false; }
        }
    }
}
