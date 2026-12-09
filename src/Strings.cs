using System;
using System.Collections.Generic;
using System.Globalization;

namespace VoiceQuill
{
    // 画面の文字の翻訳。キーは日本語の原文、値は { 中文（简体）, English, 한국어 }。
    // L.T("原文") / L.F("原文 {0}", 引数) で使う。見つからなければ原文（日本語）をそのまま出す。
    static class L
    {
        public static readonly string[] Codes = { "ja", "zh", "en", "ko" };
        public static readonly string[] Names = { "日本語", "中文（简体）", "English", "한국어" };
        public static string Lang = "ja";

        public static void Set(string code) { Lang = Array.IndexOf(Codes, code) >= 0 ? code : Detect(); }

        // Windows の表示言語から選ぶ（初回だけ）
        public static string Detect()
        {
            string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return two == "ja" ? "ja" : two == "zh" ? "zh" : two == "ko" ? "ko" : "en";
        }

        public static string FontName
        {
            get { return Lang == "zh" ? "Microsoft YaHei UI" : Lang == "ko" ? "Malgun Gothic" : Lang == "en" ? "Segoe UI" : "Yu Gothic UI"; }
        }

        public static string T(string ja)
        {
            string[] v;
            if (Lang == "ja" || ja == null || !Map.TryGetValue(ja, out v)) return ja;
            int i = Lang == "zh" ? 0 : Lang == "en" ? 1 : 2;
            return string.IsNullOrEmpty(v[i]) ? ja : v[i];
        }

        public static string F(string ja, params object[] args)
        {
            try { return string.Format(T(ja), args); }
            catch (FormatException) { return string.Format(ja, args); }
        }

        // 音声の言語：Claude Code の音声入力が対応しているもの（コード, 表示名）
        public static readonly string[][] Voices =
        {
            new[] { "ja", "日本語" }, new[] { "en", "English" }, new[] { "ko", "한국어" },
            new[] { "cs", "Čeština" }, new[] { "da", "Dansk" }, new[] { "de", "Deutsch" }, new[] { "el", "Ελληνικά" },
            new[] { "es", "Español" }, new[] { "fr", "Français" }, new[] { "hi", "हिन्दी" }, new[] { "id", "Bahasa Indonesia" },
            new[] { "it", "Italiano" }, new[] { "nl", "Nederlands" }, new[] { "no", "Norsk" }, new[] { "pl", "Polski" },
            new[] { "pt", "Português" }, new[] { "ru", "Русский" }, new[] { "sv", "Svenska" }, new[] { "tr", "Türkçe" },
            new[] { "uk", "Українська" },
        };

        public static int VoiceIndex(string code)
        {
            for (int i = 0; i < Voices.Length; i++) if (Voices[i][0] == code) return i;
            return -1;
        }

        // 初回の音声の言語：いま選ばれているキーボードの言語 → Windows の表示言語 → 英語 の順で、対応しているもの
        public static string DetectVoice()
        {
            foreach (var c in new[] { System.Windows.Forms.InputLanguage.CurrentInputLanguage.Culture, CultureInfo.CurrentUICulture })
            {
                string two = c.TwoLetterISOLanguageName; if (two == "nb" || two == "nn") two = "no";
                if (VoiceIndex(two) >= 0) return two;
            }
            return "en";
        }

        const string HelpJa = "使い方\r\n\r\n① Chrome か Edge の入力欄をクリックして、カーソルを置く\r\n② Win＋H を押し、「録音中」が出てから話す\r\n③ もう一度 Win＋H を押すと、その位置に文字が入る\r\n\r\n・貼り付けも送信もしません（クリップボードは使いません）\r\n・Win＋H が効かないときは、Ctrl＋Alt＋F9 でも同じ動作です\r\n・別のウィンドウに移ると中止します\r\n・ブラウザ以外では、Win＋H は Windows 標準のままです\r\n・「録音中」の表示は、ドラッグで動かせます\r\n・このウィンドウは最小化して構いません。閉じると終了します\r\n・音声は Claude Code の文字起こしサービス（Anthropic）に送られます";
        public static string Help { get { return T(HelpJa); } }

        static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>
        {
            { HelpJa, new[] {
                "使用方法\r\n\r\n① 点击 Chrome 或 Edge 的输入框，放好光标\r\n② 按 Win＋H，出现“录音中”后再说话\r\n③ 再按一次 Win＋H，文字就会输入到光标位置\r\n\r\n・不粘贴，也不发送（不使用剪贴板）\r\n・Win＋H 不起作用时，可以用 Ctrl＋Alt＋F9\r\n・切换到其他窗口会取消\r\n・在浏览器以外，Win＋H 仍是 Windows 自带的功能\r\n・“录音中”的提示可以拖动\r\n・这个窗口可以最小化。关闭即退出\r\n・语音会发送到 Claude Code 的转写服务（Anthropic）",
                "How to use\r\n\r\n1. Click a text field in Chrome or Edge to place the cursor\r\n2. Press Win+H and speak after \"Recording\" appears\r\n3. Press Win+H again: the text is typed at the cursor\r\n\r\n- Nothing is pasted or submitted (the clipboard is not used)\r\n- If Win+H doesn't respond, Ctrl+Alt+F9 does the same\r\n- Switching to another window cancels\r\n- Outside browsers, Win+H stays the Windows default\r\n- The \"Recording\" badge can be dragged\r\n- You can minimize this window. Closing it exits\r\n- Audio is sent to Claude Code's transcription service (Anthropic)",
                "사용 방법\r\n\r\n① Chrome 또는 Edge의 입력란을 클릭해 커서를 둡니다\r\n② Win＋H를 누르고 \"녹음 중\"이 나온 뒤에 말합니다\r\n③ Win＋H를 한 번 더 누르면 그 위치에 글자가 입력됩니다\r\n\r\n・붙여넣기도 전송도 하지 않습니다(클립보드를 쓰지 않습니다)\r\n・Win＋H가 듣지 않으면 Ctrl＋Alt＋F9도 같은 동작입니다\r\n・다른 창으로 옮기면 취소합니다\r\n・브라우저 밖에서는 Win＋H가 Windows 기본 그대로입니다\r\n・\"녹음 중\" 표시는 드래그해서 옮길 수 있습니다\r\n・이 창은 최소화해도 됩니다. 닫으면 종료합니다\r\n・음성은 Claude Code의 받아쓰기 서비스(Anthropic)로 전송됩니다" } },
            { "表示言語", new[] { "显示语言", "Display language", "표시 언어" } },
            { "音声の言語", new[] { "语音语言", "Speech language", "음성 언어" } },
            { "準備中… 音声入力を起動しています", new[] { "准备中… 正在启动语音输入", "Starting… launching voice input", "준비 중… 음성 입력을 시작하고 있습니다" } },
            { "待機中：ブラウザの入力欄で Win＋H", new[] { "待机中：在浏览器的输入框中按 Win＋H", "Ready: press Win+H in a browser text field", "대기 중: 브라우저 입력란에서 Win＋H" } },
            { "準備できました", new[] { "已准备好", "Ready", "준비되었습니다" } },
            { "起動できません：{0}", new[] { "无法启动：{0}", "Can't start: {0}", "시작할 수 없습니다: {0}" } },
            { "内部エラー（{0}）", new[] { "内部错误（{0}）", "Internal error ({0})", "내부 오류({0})" } },
            { "準備中です。数秒待ってください", new[] { "正在准备，请稍等几秒", "Still starting. Wait a few seconds", "준비 중입니다. 몇 초만 기다려 주세요" } },
            { "起動に失敗しています。アプリのウィンドウを確認してください", new[] { "启动失败。请查看应用窗口", "Startup failed. Check the app window", "시작에 실패했습니다. 앱 창을 확인해 주세요" } },
            { "入力欄にカーソルを置いてから押してください", new[] { "请先把光标放在输入框中再按", "Put the cursor in a text field first", "입력란에 커서를 둔 다음 눌러 주세요" } },
            { "パスワード欄には入力しません", new[] { "不会输入到密码框", "Password fields are skipped", "비밀번호 입력란에는 입력하지 않습니다" } },
            { "準備中…（まだ話さないでください）", new[] { "准备中…（请先不要说话）", "Starting… (don't speak yet)", "준비 중… (아직 말하지 마세요)" } },
            { "● 録音中 ― 話し終えたら Win＋H", new[] { "● 录音中 ― 说完后按 Win＋H", "● Recording — press Win+H when done", "● 녹음 중 ― 말을 마치면 Win＋H" } },
            { "中止しました", new[] { "已取消", "Cancelled", "취소했습니다" } },
            { "入力先が変わったため中止しました", new[] { "输入位置已改变，已取消", "Cancelled: the target window changed", "입력 대상이 바뀌어 취소했습니다" } },
            { "認識中…", new[] { "识别中…", "Transcribing…", "인식 중…" } },
            { "音声を認識できませんでした", new[] { "未能识别到语音", "No speech was recognized", "음성을 인식하지 못했습니다" } },
            { "入力先が変わったため、入力せず破棄しました", new[] { "输入位置已改变，未输入并已丢弃", "Discarded without typing: the target changed", "입력 대상이 바뀌어 입력하지 않고 버렸습니다" } },
            { "入力先が変わったため途中で止めました", new[] { "输入位置已改变，已中途停止", "Stopped midway: the target window changed", "입력 대상이 바뀌어 도중에 멈췄습니다" } },
            { "入力を Windows に拒否されました", new[] { "Windows 拒绝了输入", "Windows refused the input", "Windows가 입력을 거부했습니다" } },
            { "入力しました", new[] { "已输入", "Typed", "입력했습니다" } },
            { "すでに起動しています。", new[] { "已经在运行。", "Already running.", "이미 실행 중입니다." } },
            { "Claude Code（2.1.333 以降）が見つかりません。Claude デスクトップアプリか Claude Code を入れてから起動し直してください。", new[] { "找不到 Claude Code（2.1.333 或更高版本）。请先安装 Claude 桌面应用或 Claude Code，再重新启动。", "Claude Code (2.1.333 or later) was not found. Install the Claude desktop app or Claude Code, then start again.", "Claude Code(2.1.333 이상)를 찾을 수 없습니다. Claude 데스크톱 앱이나 Claude Code를 설치한 뒤 다시 시작해 주세요." } },
            { "Claude Code の入力待ちを確認できません。Claude Code にログインしているか確認してください。", new[] { "无法确认 Claude Code 已就绪。请确认已登录 Claude Code。", "Claude Code didn't become ready. Check that you are signed in to Claude Code.", "Claude Code가 준비되지 않았습니다. Claude Code에 로그인했는지 확인해 주세요." } },
            { "Claude Code から原稿を受け取れません。", new[] { "无法从 Claude Code 取得文字。", "Couldn't get the text from Claude Code.", "Claude Code에서 글을 받아오지 못했습니다." } },
            { "原稿が長すぎます。", new[] { "文字太长。", "The text is too long.", "글이 너무 깁니다." } },
            { "録音を開始できません。マイクの設定と、Claude の音声入力が使えるログイン（claude.ai アカウント）かを確認してください。", new[] { "无法开始录音。请检查麦克风设置，并确认登录的是可以使用 Claude 语音输入的账户（claude.ai 账户）。", "Recording didn't start. Check your microphone settings and that you are signed in with an account that can use Claude voice dictation (a claude.ai account).", "녹음을 시작할 수 없습니다. 마이크 설정과, Claude 음성 입력을 쓸 수 있는 로그인(claude.ai 계정)인지 확인해 주세요." } },
            { "文字起こしが終わりません。", new[] { "转写没有结束。", "Transcription didn't finish.", "받아쓰기가 끝나지 않습니다." } },
        };
    }
}
