using System;
using System.Drawing;
using System.Windows.Forms;

namespace VoiceQuill
{
    // 画面の隅に出る小さな表示（「録音中」など）。フォーカスを奪わない。
    // 入力先のウィンドウがあるモニターに出て、ドラッグで動かせる。
    sealed class Toast : Form
    {
        readonly Label label = new Label();
        readonly Timer hide = new Timer(), follow = new Timer();
        Point off, grab; bool drag;

        public Toast()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 51, 47); Cursor = Cursors.SizeAll;
            label.ForeColor = Color.White; label.AutoSize = true; label.Location = new Point(14, 9); Controls.Add(label);
            hide.Tick += delegate { hide.Stop(); Hide(); };
            off = Conf.Toast;

            // 離した位置を「画面の右下からの距離」として覚え、どのモニターでも同じ位置に出す
            MouseEventHandler down = (s, e) => { if (e.Button == MouseButtons.Left) { drag = true; grab = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top); } };
            MouseEventHandler move = (s, e) => { if (drag) Location = new Point(Cursor.Position.X - grab.X, Cursor.Position.Y - grab.Y); };
            MouseEventHandler up = (s, e) =>
            {
                if (!drag) return; drag = false;
                var a = Screen.FromPoint(new Point(Left + Width / 2, Top + Height / 2)).WorkingArea;
                off = new Point(Math.Max(0, a.Right - Right), Math.Max(0, a.Bottom - Bottom));
                Conf.Toast = off; Conf.Save();
            };
            foreach (Control c in new Control[] { this, label }) { c.MouseDown += down; c.MouseMove += move; c.MouseUp += up; }

            follow.Interval = 250; follow.Tick += delegate { if (Visible && !drag) Place(); }; follow.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST
            get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x8; return p; }
        }

        // いま前面にあるウィンドウ（＝入力先）と同じモニターに置く
        void Place()
        {
            var h = W.GetForegroundWindow();
            var a = (h != IntPtr.Zero && h != Handle ? Screen.FromHandle(h) : Screen.PrimaryScreen).WorkingArea;
            var pt = new Point(Math.Max(a.Left, Math.Min(a.Right - Width, a.Right - Width - off.X)),
                               Math.Max(a.Top, Math.Min(a.Bottom - Height, a.Bottom - Height - off.Y)));
            if (Location != pt) Location = pt;
        }

        // sticky：次の表示が来るまで出したままにする
        public void Say(string s, bool sticky)
        {
            label.Font = new Font(L.FontName, 11); label.Text = s;
            Size = new Size(label.PreferredWidth + 28, label.PreferredHeight + 18);
            if (!drag) Place();
            hide.Stop(); if (!Visible) Show();
            if (!sticky) { hide.Interval = 3500; hide.Start(); }
        }
    }
}
