using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Runtime.InteropServices;

namespace VoiceQuill
{
    // 設定（表示言語・音声の言語・表示の位置）。%LOCALAPPDATA%\VoiceQuill\VoiceQuill.ini
    static class Conf
    {
        public static string Lang, Voice; public static Point Toast = new Point(16, 16);
        static string File_ { get { return Path.Combine(Cli.Home, "VoiceQuill.ini"); } }

        public static void Load()
        {
            try
            {
                foreach (var line in File.ReadAllLines(File_))
                {
                    int i = line.IndexOf('='); if (i < 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    if (k == "lang") Lang = v;
                    else if (k == "voice") Voice = v;
                    else if (k == "toast") { var p = v.Split(','); Toast = new Point(Math.Max(0, int.Parse(p[0])), Math.Max(0, int.Parse(p[1]))); }
                }
            }
            catch { }
            L.Set(Lang); Lang = L.Lang;
            if (L.VoiceIndex(Voice) < 0) Voice = L.DetectVoice();
        }

        public static void Save()
        {
            try { Directory.CreateDirectory(Cli.Home); File.WriteAllText(File_, "lang=" + Lang + "\r\nvoice=" + Voice + "\r\ntoast=" + Toast.X + "," + Toast.Y + "\r\n"); }
            catch { }
        }
    }

    sealed class MainForm : Form
    {
        enum S { Booting, Idle, Starting, Recording, Finishing, Failed }

        volatile S state = S.Booting;
        Cli cli = new Cli();
        readonly Toast toast = new Toast();
        readonly Label status = new Label(), help = new Label(), lblLang = new Label(), lblVoice = new Label();
        readonly ComboBox cboLang = new ComboBox(), cboVoice = new ComboBox();
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer();
        Func<string> statusText = () => "";
        IntPtr hook, target; W.HookProc proc; int away;

        // テスト用（Program.cs の --test）
        public static bool AcceptInjected; public static string TestLog, Fake;
        static void T(string s) { if (TestLog != null) File.AppendAllText(TestLog, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n", Encoding.UTF8); }

        public MainForm()
        {
            Text = "VoiceQuill"; ClientSize = new Size(500, 420); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            status.SetBounds(16, 12, 468, 48); Controls.Add(status);
            lblLang.SetBounds(16, 66, 110, 24); cboLang.SetBounds(128, 63, 130, 24);
            lblVoice.SetBounds(270, 66, 90, 24); cboVoice.SetBounds(362, 63, 122, 24);
            help.SetBounds(16, 100, 468, 312);
            Controls.AddRange(new Control[] { lblLang, cboLang, lblVoice, cboVoice, help });

            cboLang.DropDownStyle = cboVoice.DropDownStyle = ComboBoxStyle.DropDownList;
            cboLang.Items.AddRange(L.Names); cboLang.SelectedIndex = Math.Max(0, Array.IndexOf(L.Codes, L.Lang));
            cboVoice.Items.AddRange(L.Voices.Select(v => v[1]).ToArray()); cboVoice.SelectedIndex = Math.Max(0, L.VoiceIndex(Conf.Voice));
            cboLang.SelectedIndexChanged += delegate
            {
                string code = L.Codes[Math.Max(0, cboLang.SelectedIndex)]; if (code == L.Lang) return;
                L.Set(code); Conf.Lang = code; Conf.Save(); ApplyLang();
            };
            cboVoice.SelectedIndexChanged += delegate
            {
                string code = L.Voices[Math.Max(0, cboVoice.SelectedIndex)][0]; if (code == Conf.Voice) return;
                Conf.Voice = code; Conf.Save();
                var old = cli; cli = new Cli(); old.Dispose(); Boot();   // 音声の言語は Claude Code の起動時に決まるので、起動し直す
            };

            ApplyLang();
            Set(S.Booting, () => L.T("準備中… 音声入力を起動しています"));

            // 録音中に別のウィンドウへ移ったら中止する（一瞬の切り替わりは無視する）
            watch.Interval = 100;
            watch.Tick += delegate
            {
                var fg = W.GetForegroundWindow();
                if ((state == S.Starting || state == S.Recording || state == S.Finishing) && fg != target && fg != IntPtr.Zero)
                {
                    if (++away >= 4 && !cli.cancel) { T("away " + W.ProcName(fg)); cli.cancel = true; }
                }
                else away = 0;
            };
            watch.Start();
        }

        void ApplyLang()
        {
            Font = new Font(L.FontName, 10); status.Font = new Font(L.FontName, 11, FontStyle.Bold);
            lblLang.Text = L.T("表示言語"); lblVoice.Text = L.T("音声の言語"); help.Text = L.Help; status.Text = statusText();
        }

        void Set(S s, Func<string> text)
        {
            state = s; statusText = text; T("state " + s);
            Action a = () => { status.Text = text(); cboVoice.Enabled = s == S.Idle || s == S.Failed; };
            if (IsHandleCreated) BeginInvoke(a); else a();
        }

        void Say(string s, bool sticky) { BeginInvoke((Action)(() => toast.Say(s, sticky))); }

        static string Msg(Exception e) { return e is InvalidOperationException ? e.Message : L.F("内部エラー（{0}）", e.GetType().Name); }

        void Idle() { Set(S.Idle, () => L.T("待機中：ブラウザの入力欄で Win＋H")); }

        // Claude Code を起動して待機させる
        void Boot()
        {
            Set(S.Booting, () => L.T("準備中… 音声入力を起動しています"));
            var c = cli; string voice = Conf.Voice;
            new Thread(() =>
            {
                try { c.Start(voice); Idle(); Say("VoiceQuill: " + L.T("準備できました"), false); }
                catch (Exception ex) { string m = Msg(ex); T("boot-fail " + ex.GetType().Name); Set(S.Failed, () => L.F("起動できません：{0}", m)); }
            }) { IsBackground = true }.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            proc = Hook; hook = W.SetWindowsHookEx(13, proc, W.GetModuleHandle(null), 0);   // WH_KEYBOARD_LL
            W.RegisterHotKey(Handle, 1, 0x4003, 0x78);   // Ctrl+Alt+F9（押しっぱなしの連続入力は無視）
            Boot();
        }

        // ブラウザが前面のときだけ Win+H を横取りする。それ以外は Windows にそのまま渡す
        IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code == 0)
            {
                var k = (W.KBDLL)Marshal.PtrToStructure(l, typeof(W.KBDLL));
                bool real = (k.flags & 0x10) == 0 || AcceptInjected;   // プログラムが送ったキーには反応しない
                if (k.vk == 0x48 && real && (W.Down(0x5B) || W.Down(0x5C)) && !W.Down(0x11) && !W.Down(0x12) && !W.Down(0x10) && W.Browser(W.GetForegroundWindow()))
                {
                    int m = w.ToInt32();
                    if (m == 0x100 || m == 0x104)
                    {
                        // Win キーだけを押したことにならないよう、何もしないキーを 1 つ挟む（スタートメニューが開くのを防ぐ）
                        W.SendInput(2, new[] { W.Key(0xE8, 0, 0), W.Key(0xE8, 0, 2) }, W.InputSize);
                        BeginInvoke((Action)Toggle);
                    }
                    return new IntPtr(1);
                }
            }
            return W.CallNextHookEx(hook, code, w, l);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312 && m.WParam.ToInt32() == 1) { if (W.Browser(W.GetForegroundWindow())) Toggle(); return; }
            base.WndProc(ref m);
        }

        void Toggle()
        {
            T("toggle in " + state);
            if (state == S.Recording) { cli.stop = true; return; }
            if (state == S.Starting) { cli.cancel = true; return; }
            if (state == S.Booting) { toast.Say(L.T("準備中です。数秒待ってください"), false); return; }
            if (state == S.Failed) { toast.Say(L.T("起動に失敗しています。アプリのウィンドウを確認してください"), false); return; }
            if (state != S.Idle) return;
            target = W.GetForegroundWindow(); state = S.Starting;
            new Thread(Session) { IsBackground = true }.Start();
        }

        // いまカーソルのある場所が、書き込める入力欄か（パスワード欄は除く）
        static bool Editable(out string why, int tries)
        {
            why = L.T("入力欄にカーソルを置いてから押してください");
            for (int i = 0; i < tries; i++)
            {
                try
                {
                    var a = AutomationElement.FocusedElement;
                    if (a != null)
                    {
                        if (a.Current.IsPassword) { why = L.T("パスワード欄には入力しません"); return false; }
                        object p; bool ok = false;
                        if (a.TryGetCurrentPattern(ValuePattern.Pattern, out p) && !((ValuePattern)p).Current.IsReadOnly) ok = true;
                        else if (a.TryGetCurrentPattern(TextPattern.Pattern, out p))
                        {
                            var v = ((TextPattern)p).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                            ok = v is bool && !(bool)v;
                        }
                        if (TestLog != null) T("uia " + a.Current.ControlType.ProgrammaticName + " ok=" + ok);
                        if (ok) return true;
                    }
                }
                catch (Exception ex) { T("uia-ex " + ex.GetType().Name); }
                Thread.Sleep(150);   // ブラウザが入力欄の情報を出し始めるまで少し待つことがある
            }
            return false;
        }

        // 録音 → 文字起こし → 入力 の 1 回分
        void Session()
        {
            string end = "error";
            try
            {
                string why;
                if (!Editable(out why, 20)) { Say(why, false); end = "not-editable"; return; }
                Say(L.T("準備中…（まだ話さないでください）"), true);
                Action listening = () => { state = S.Recording; T("state Recording"); Say(L.T("● 録音中 ― 話し終えたら Win＋H"), true); };

                string text;
                if (Fake != null)
                {
                    // テスト用：マイクも Claude Code も使わず、決まった文章を認識結果として扱う
                    cli.stop = cli.cancel = false; listening();
                    while (!cli.stop && !cli.cancel) Thread.Sleep(40);
                    if (cli.cancel) { Say(L.T("入力先が変わったため中止しました"), false); end = "cancel"; return; }
                    text = Fake;
                }
                else
                {
                    try { cli.Record(listening); }
                    catch (OperationCanceledException) { Say(L.T("中止しました"), false); end = "cancel"; return; }
                    if (cli.cancel) { cli.Abort(); Say(L.T("入力先が変わったため中止しました"), false); end = "cancel"; return; }
                    state = S.Finishing; Say(L.T("認識中…"), true);
                    text = cli.Finish();
                }

                // 改行は空白に変える（Enter を送らないため）
                text = Regex.Replace(text ?? "", @"[\r\n\t]+", " "); text = Regex.Replace(text, @"[\x00-\x1f\x7f]", "").Trim();
                if (text.Length == 0) { Say(L.T("音声を認識できませんでした"), false); end = "no-speech"; return; }

                // 押したままのキーが離れるのを待ち、入力先をもう一度確かめる
                for (int i = 0; i < 75 && W.ModifierDown(); i++) Thread.Sleep(40);
                if (cli.cancel || W.GetForegroundWindow() != target || !Editable(out why, 5))
                {
                    Say(L.T("入力先が変わったため、入力せず破棄しました"), false); end = "discard"; return;
                }

                // IME がオンなら、入力する間だけオフにする
                var ime = W.ImeOf(target);
                bool imeWasOn = Environment.GetEnvironmentVariable("VOICEQUILL_NOIMEFIX") == null && W.ImeOpen(ime);
                T("ime on=" + W.ImeOpen(ime));
                if (imeWasOn) { W.ImeSet(ime, false); Thread.Sleep(120); }
                try
                {
                    // 文字そのものをキー入力として送る（KEYEVENTF_UNICODE）。クリップボードは使わない
                    for (int i = 0; i < text.Length; i += 16)
                    {
                        if (W.GetForegroundWindow() != target) { Say(L.T("入力先が変わったため途中で止めました"), false); end = "stopped"; return; }
                        var part = text.Substring(i, Math.Min(16, text.Length - i)); var inp = new W.INPUT[part.Length * 2];
                        for (int j = 0; j < part.Length; j++) { inp[2 * j] = W.Key(0, part[j], 4); inp[2 * j + 1] = W.Key(0, part[j], 6); }
                        if (W.SendInput((uint)inp.Length, inp, W.InputSize) != inp.Length) { Say(L.T("入力を Windows に拒否されました"), false); end = "refused"; return; }
                        Thread.Sleep(12);
                    }
                }
                finally { if (imeWasOn) { Thread.Sleep(250 + text.Length * 3); W.ImeSet(ime, true); } }
                T("typed " + text.Length); end = "ok";
                Say(L.T("入力しました"), false);
            }
            catch (Exception ex) { T("session-ex " + ex.GetType().Name); Say(Msg(ex), false); }
            finally { T("session-end " + end); if (state != S.Failed) Idle(); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (hook != IntPtr.Zero) W.UnhookWindowsHookEx(hook);
            W.UnregisterHotKey(Handle, 1);
            cli.Dispose();
            base.OnFormClosed(e);
        }
    }
}
