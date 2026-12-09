using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("VoiceQuill")]
[assembly: AssemblyProduct("VoiceQuill")]
[assembly: AssemblyDescription("Type with Claude Code's voice dictation in any browser text field")]
[assembly: AssemblyCopyright("Copyright (c) 2026 SoLSN-oA-H")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace VoiceQuill
{
    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
            // Claude Code から「外部エディター」として呼ばれたとき（下書きの受け渡し）
            if (a.Length == 1 && Environment.GetEnvironmentVariable(Cli.PipeVar) != null && File.Exists(a[0])) return Cli.Editor(a[0]);

            Conf.Load();

            // --probe <結果ファイル>：マイクを使わずに、Claude Code の起動・下書きの受け取りと消去・起動し直しを確かめる
            if (a.Length >= 2 && a[0] == "--probe") return Probe(a[1]);

            // --toast-test <結果ファイル>：各モニターに置いたウィンドウを前面にし、表示がそのモニターに付いてくるかを記録する
            if (a.Length >= 2 && a[0] == "--toast-test") return ToastTest(a[1]);

            // --test <ログ> [決まった文章]：tools\e2e-test.ps1 用。プログラムが送った Win+H にも反応し、経過をログに書く。
            // 文章を付けると、マイクも Claude Code の音声入力も使わず、その文章を認識結果として扱う
            if (a.Length >= 2 && a[0] == "--test")
            {
                MainForm.TestLog = a[1]; Cli.Dump = a[1] + ".screens.txt"; MainForm.AcceptInjected = true;
                if (a.Length >= 3) MainForm.Fake = a[2];
                Application.EnableVisualStyles(); Application.Run(new MainForm()); return 0;
            }

            bool first;
            using (var mx = new Mutex(true, "VoiceQuill-single", out first))
            {
                if (!first) { MessageBox.Show(L.T("すでに起動しています。"), "VoiceQuill"); return 0; }
                Application.EnableVisualStyles(); Application.Run(new MainForm());
            }
            return 0;
        }

        static int Probe(string outFile)
        {
            Cli.Dump = outFile;
            try
            {
                string want = "あいう abc、テスト。", got, again;
                using (var c = new Cli()) { c.Start("ja"); c.TypeForProbe(want); got = c.Draft(); again = c.Draft(); }
                bool ok = got == want && again == "";
                // 音声の言語を変えたときと同じ「終了 → 起動し直し」
                using (var c = new Cli()) { c.Start("ko"); ok &= c.Draft() == ""; }
                File.AppendAllText(outFile, (ok ? "PROBE-OK" : "PROBE-MISMATCH") + " got=[" + got + "] again=[" + again + "]" + Environment.NewLine, Encoding.UTF8);
                return ok ? 0 : 2;
            }
            catch (Exception e) { File.AppendAllText(outFile, "PROBE-FAIL " + e + Environment.NewLine, Encoding.UTF8); return 1; }
        }

        static int ToastTest(string outFile)
        {
            var toast = new Toast(); var sb = new StringBuilder(); var screens = Screen.AllScreens; int idx = 0; Form helper = null;
            var tm = new System.Windows.Forms.Timer(); tm.Interval = 900;
            tm.Tick += delegate
            {
                if (helper != null)
                {
                    var sc = screens[idx - 1];
                    sb.AppendLine("screen" + idx + " area=" + sc.WorkingArea + " toast=" + toast.Bounds + " inside=" + sc.WorkingArea.Contains(toast.Bounds) + " helperFront=" + (W.GetForegroundWindow() == helper.Handle));
                    helper.Close(); helper = null;
                }
                if (idx >= screens.Length) { File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8); Application.Exit(); return; }
                var b = screens[idx++].WorkingArea;
                helper = new Form(); helper.StartPosition = FormStartPosition.Manual; helper.Bounds = new Rectangle(b.Left + 100, b.Top + 100, 300, 200); helper.Text = "VoiceQuill toast test";
                helper.Show(); W.ForceFront(helper.Handle);
            };
            toast.Say(L.T("● 録音中 ― 話し終えたら Win＋H"), true); tm.Start(); Application.Run(); return 0;
        }
    }
}
