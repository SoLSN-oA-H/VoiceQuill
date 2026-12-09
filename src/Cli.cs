using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;

namespace VoiceQuill
{
    // 公式の Claude Code（claude.exe）を見えないコンソールで待機させ、その音声入力を使う。
    //   録音     ：スペースキーの連続入力 ＝ 公式の「長押しで録音」。送るのをやめると録音が終わる
    //   原稿の回収：Ctrl+G ＝ 公式の「外部エディターで下書きを開く」。エディターとしてこの exe 自身を指定し、
    //               下書きの文字を受け取ってから下書きを空に戻す
    // Enter は一切送らないので、下書きが Claude に送信されることはない。
    sealed class Cli : IDisposable
    {
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceQuill");
        public const string PipeVar = "VOICEQUILL_PIPE";
        public static string Dump;   // テストのときだけ：コンソール画面の写しを書き出す先

        ConsoleSession c; string pipe; readonly Stopwatch clock = Stopwatch.StartNew();
        public volatile bool stop, cancel;

        static void Log(string tag, string screen)
        {
            if (Dump != null) File.AppendAllText(Dump, "=== " + tag + " @" + DateTime.Now.ToString("HH:mm:ss.fff") + "\r\n" + screen + "\r\n", Encoding.UTF8);
        }

        // 署名済みの Claude Code を探す（PATH、デスクトップアプリ同梱、単体インストール）。新しいものを優先
        public static string Find()
        {
            var list = new List<string>();
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try { var f = Path.Combine(d.Trim('"'), "claude.exe"); if (Path.IsPathRooted(f) && File.Exists(f)) list.Add(f); } catch { }
            }
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roam = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var root in new[] { Path.Combine(local, @"Claude-3p\claude-code"), Path.Combine(local, @"Claude\claude-code"), Path.Combine(roam, @"Claude\claude-code"), Path.Combine(home, @".local\bin") })
            {
                try { if (Directory.Exists(root)) list.AddRange(Directory.GetFiles(root, "claude.exe", SearchOption.AllDirectories)); } catch { }
            }
            foreach (var f in list.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => File.GetLastWriteTimeUtc(x)))
            {
                try
                {
                    var v = FileVersionInfo.GetVersionInfo(f); Version ver;
                    if (v.ProductName != "Claude Code" || !Version.TryParse(v.FileVersion, out ver) || ver < new Version(2, 1, 333)) continue;
                    if (X509Certificate.CreateFromSignedFile(f).Subject.IndexOf("Anthropic", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    return f;
                }
                catch { }
            }
            throw new InvalidOperationException(L.T("Claude Code（2.1.333 以降）が見つかりません。Claude デスクトップアプリか Claude Code を入れてから起動し直してください。"));
        }

        void Wait(Func<bool> test, int ms, string msg)
        {
            long end = clock.ElapsedMilliseconds + ms;
            while (!test()) { if (clock.ElapsedMilliseconds > end) throw new InvalidOperationException(msg); Thread.Sleep(40); }
        }

        // 画面の文字から状態を読む
        static bool Prompt(string s) { return Regex.IsMatch(s, @"(?m)^\s*[❯›>]\s*$") || Regex.IsMatch(s, @"(?m)^[│\s]*[❯›>]\s"); }
        static bool Trust(string s) { return Regex.IsMatch(s, @"(?i)trust") && Regex.IsMatch(s, @"(?i)enter to confirm|yes,"); }
        static bool Listening(string s) { return Regex.IsMatch(s, @"(?i)listening"); }
        static bool Busy(string s) { return Regex.IsMatch(s, @"(?i)listening|keep holding|transcrib|processing|finaliz"); }

        // voice：音声の言語（Claude Code の language 設定に渡す言語コード）
        public void Start(string voice)
        {
            var exe = Find();
            Directory.CreateDirectory(Home); var work = Path.Combine(Home, "work"); Directory.CreateDirectory(work);

            // 別の Claude の中から起動された場合でも、普段のログインで動くように関係する環境変数を外す
            foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            {
                var n = (string)e.Key;
                if (Regex.IsMatch(n, "^(ANTHROPIC_|CLAUDE_|CLAUDECODE$|OTEL_|MCP_|NODE_OPTIONS$)", RegexOptions.IgnoreCase)) Environment.SetEnvironmentVariable(n, null);
            }

            // 長押しで録音・自動送信なし。フック、プラグイン、ツール、MCP、ユーザー設定は読み込まない
            var settings = Path.Combine(Home, "settings.json");
            File.WriteAllText(settings, "{\"voice\":{\"enabled\":true,\"mode\":\"hold\",\"autoSubmit\":false},\"language\":\"" + voice + "\",\"disableAllHooks\":true,\"enabledPlugins\":{},\"autoMemoryEnabled\":false,\"prefersReducedMotion\":true}", new UTF8Encoding(false));

            var me = System.Reflection.Assembly.GetExecutingAssembly().Location;
            pipe = "voicequill-" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(PipeVar, pipe);
            Environment.SetEnvironmentVariable("PATH", Path.GetDirectoryName(me) + ";" + Environment.GetEnvironmentVariable("PATH"));
            var ed = Path.GetFileName(me); if (ed.Contains(" ")) ed = "\"" + ed + "\"";
            Environment.SetEnvironmentVariable("VISUAL", ed); Environment.SetEnvironmentVariable("EDITOR", ed);
            Environment.SetEnvironmentVariable("DISABLE_AUTOUPDATER", "1");

            c = new ConsoleSession(exe, "--setting-sources \"\" --strict-mcp-config --tools \"\" --no-chrome --settings \"" + settings + "\"", work);
            bool trusted = false; string last = "";
            try
            {
                Wait(() =>
                {
                    last = c.Screen();
                    // 初回だけ出る「このフォルダーを信頼しますか」には、このアプリ専用の空フォルダーなので Enter で答える
                    if (!trusted && Trust(last)) { Log("trust", last); trusted = true; c.Keypress(0x0D, '\r', 0); Thread.Sleep(800); return false; }
                    return Prompt(last) && !Trust(last);
                }, 45000, L.T("Claude Code の入力待ちを確認できません。Claude Code にログインしているか確認してください。"));
            }
            catch { Log("boot-fail", last); throw; }
            Thread.Sleep(600); Log("boot", c.Screen());
            Draft();   // 下書きを空にしておく
        }

        // 下書きの文字を受け取り、下書きを空に戻す
        public string Draft()
        {
            using (var srv = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                var ar = srv.BeginWaitForConnection(null, null);
                c.Keypress(0x47, '\a', 8);   // Ctrl+G
                try { Wait(() => ar.IsCompleted, 8000, L.T("Claude Code から原稿を受け取れません。")); }
                catch { Log("draft-fail", c.Screen()); throw; }
                srv.EndWaitForConnection(ar);
                var r = new BinaryReader(srv); int n = r.ReadInt32();
                if (n < 0 || n > 64000) throw new InvalidOperationException(L.T("原稿が長すぎます。"));
                var b = r.ReadBytes(n); srv.WriteByte(1); srv.Flush();
                try { srv.WaitForPipeDrain(); } catch { }
                Thread.Sleep(350);
                return Encoding.UTF8.GetString(b);
            }
        }

        // Claude Code から「外部エディター」として呼ばれたときの処理：下書きを本体に渡し、ファイルを空にして返す
        public static int Editor(string file)
        {
            try
            {
                if (new FileInfo(file).Length > 64000) return 3;
                var bytes = Encoding.UTF8.GetBytes(File.ReadAllText(file, Encoding.UTF8));
                using (var cl = new NamedPipeClientStream(".", Environment.GetEnvironmentVariable(PipeVar), PipeDirection.InOut))
                {
                    cl.Connect(3000); var w = new BinaryWriter(cl); w.Write(bytes.Length); w.Write(bytes); w.Flush();
                    if (cl.ReadByte() != 1) return 5;
                }
                File.WriteAllText(file, ""); return 0;
            }
            catch { return 6; }
        }

        // 録音する。stop か cancel が立つまで戻らない。録音が始まったら listening を 1 回呼ぶ
        public void Record(Action listening)
        {
            stop = cancel = false; long t0 = clock.ElapsedMilliseconds, shot = 0; bool heard = false;
            while (!stop && !cancel)
            {
                c.Keypress(0x20, ' ', 0); Thread.Sleep(30);
                if (clock.ElapsedMilliseconds - shot > 120)
                {
                    shot = clock.ElapsedMilliseconds; var s = c.Screen();
                    if (!heard && Listening(s)) { heard = true; Log("listening", s); listening(); }
                }
                if (!heard && clock.ElapsedMilliseconds - t0 > 7000)
                {
                    Log("no-listen", c.Screen()); Abort();
                    throw new InvalidOperationException(L.T("録音を開始できません。マイクの設定と、Claude の音声入力が使えるログイン（claude.ai アカウント）かを確認してください。"));
                }
            }
            if (!heard) { Abort(); throw new OperationCanceledException(); }
        }

        // 録音を終えたあと、文字起こしが落ち着くのを待って原稿を受け取る
        public string Finish()
        {
            Thread.Sleep(500); string old = ""; long quiet = clock.ElapsedMilliseconds;
            Wait(() =>
            {
                var s = c.Screen();
                if (s != old || Busy(s)) { old = s; quiet = clock.ElapsedMilliseconds; }
                return clock.ElapsedMilliseconds - quiet > 600;
            }, 20000, L.T("文字起こしが終わりません。"));
            Log("final", old);
            return Draft();
        }

        // 録音を取り消し（Esc）、下書きを空に戻す
        public void Abort()
        {
            try { Thread.Sleep(200); c.Keypress(0x1B, (char)27, 0); Thread.Sleep(700); Draft(); } catch { }
        }

        // テスト用：下書きに文字を打つ
        public void TypeForProbe(string s)
        {
            foreach (var ch in s) { c.Keypress(ch == ' ' ? (short)0x20 : (short)0, ch, 0); Thread.Sleep(25); }
            Thread.Sleep(500); Log("typed", c.Screen());
        }

        public void Dispose() { if (c != null) { c.Dispose(); c = null; } }
    }
}
