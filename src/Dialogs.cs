using System;
using System.Drawing;
using System.Windows.Forms;

namespace Grabber
{
    /// <summary>Dark message boxes that match the rest of the app.</summary>
    class Dialogs : Form
    {
        Dialogs(string title, string message, string yes, string no, bool warning)
        {
            Text = AppInfo.Name;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;

            int pad = Theme.D(24), width = Theme.D(460);
            var accent = new Panel();
            accent.BackColor = warning ? Theme.Warn : Theme.Accent;
            accent.SetBounds(pad, pad + Theme.D(4), Theme.D(4), Theme.D(22));
            Controls.Add(accent);

            var t = new Caption(title, Theme.Semibold(13f), Theme.Text);
            t.Location = new Point(pad + Theme.D(14), pad);
            Controls.Add(t);

            var m = new Caption(message, Theme.Ui(9.75f), Theme.SubText);
            m.AutoSize = false;
            Size ms = TextRenderer.MeasureText(message, m.Font, new Size(width - pad * 2, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            m.SetBounds(pad, pad + Theme.D(44), width - pad * 2, ms.Height + Theme.D(4));
            Controls.Add(m);

            int y = m.Bottom + Theme.D(26);
            var ok = new FlatButton(yes, ButtonKind.Primary, null);
            ok.DialogResult = DialogResult.Yes;
            Size os = ok.GetPreferredSize(Size.Empty);
            ok.SetBounds(width - pad - Math.Max(os.Width, Theme.D(110)), y, Math.Max(os.Width, Theme.D(110)), Theme.D(38));
            Controls.Add(ok);
            AcceptButton = ok;

            if (no != null)
            {
                var cancel = new FlatButton(no, ButtonKind.Secondary, null);
                cancel.DialogResult = DialogResult.No;
                Size cs = cancel.GetPreferredSize(Size.Empty);
                int cw = Math.Max(cs.Width, Theme.D(96));
                cancel.SetBounds(ok.Left - Theme.D(10) - cw, y, cw, Theme.D(38));
                Controls.Add(cancel);
                CancelButton = cancel;
            }
            else CancelButton = ok;

            ClientSize = new Size(width, y + Theme.D(38) + pad);
            HandleCreated += delegate { Theme.DarkTitleBar(this); };
            Shown += delegate { ok.Focus(); };
        }

        /// <summary>Yes/No question. Returns true for yes.</summary>
        public static bool Ask(IWin32Window owner, string title, string message, string yes, string no)
        {
            using (var d = new Dialogs(title, message, yes, no, false))
                return d.ShowDialog(owner) == DialogResult.Yes;
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            using (var d = new Dialogs(title, message, "OK", null, false)) d.ShowDialog(owner);
        }

        public static void Warn(IWin32Window owner, string title, string message)
        {
            using (var d = new Dialogs(title, message, "OK", null, true)) d.ShowDialog(owner);
        }
    }
}
