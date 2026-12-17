using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Grabber
{
    class SettingsForm : Form
    {
        readonly Settings settings;
        InputBox txtTemplate, txtExtra, txtCookies;
        Dropdown cboChannel;
        Toggle chkAutoUpdate;

        public bool ReinstallRequested;
        public bool ChannelChanged;

        public SettingsForm(Settings settings, Tools tools)
        {
            this.settings = settings;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.5f);
            Text = AppInfo.Name + " settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;

            int pad = Theme.D(24), W = Theme.D(600), iw = W - pad * 2;
            int y = Theme.D(20);

            var title = new Caption("Settings", Theme.Semibold(15f), Theme.Text);
            title.Location = new Point(pad, y);
            Controls.Add(title);
            y += Theme.D(50);

            // card with the text fields
            var card = new Card();
            int P = Theme.D(18), cw = iw - P * 2, cy = P;
            Controls.Add(card);

            var reset = new FlatButton("Reset", ButtonKind.Ghost, null);
            reset.BackColor = Theme.Card;
            txtTemplate = Field(card, "File names", settings.Get("template", ArgBuilder.DefaultTemplate),
                "yt-dlp template for power users. The main window's Custom name switch overrides this when it's on.", P, ref cy, cw, reset);
            reset.Click += delegate { txtTemplate.Text = ArgBuilder.DefaultTemplate; };

            txtExtra = Field(card, "Extra yt-dlp options", settings.Get("extra", ""),
                "Added to every download, for power users. e.g.  --limit-rate 5M   or   --embed-chapters", P, ref cy, cw, null);

            var browse = new FlatButton("Browse", ButtonKind.Secondary, Theme.GBrowse);
            browse.BackColor = Theme.Card;
            txtCookies = Field(card, "cookies.txt file", settings.Get("cookiesFile", ""),
                "Used when 'Sign in via' is set to 'cookies.txt file'.", P, ref cy, cw, browse);
            browse.Click += delegate { BrowseCookies(); };

            var chLbl = new Caption("yt-dlp version", Theme.Ui(9.5f), Theme.Text);
            chLbl.Location = new Point(P, cy);
            card.Controls.Add(chLbl);
            cy += Theme.D(24);
            cboChannel = new Dropdown(new[] { "Stable (recommended)", "Nightly (newest YouTube fixes)" });
            cboChannel.BackColor = Theme.Card;
            cboChannel.SelectedIndex = settings.GetBool("nightly", false) ? 1 : 0;
            cboChannel.SetBounds(P, cy, Theme.D(250), Theme.D(36));
            card.Controls.Add(cboChannel);
            chkAutoUpdate = new Toggle("Check for updates on launch", settings.GetBool("autoUpdate", true));
            chkAutoUpdate.BackColor = Theme.Card;
            chkAutoUpdate.SetBounds(cboChannel.Right + Theme.D(20), cy, cw - Theme.D(270), Theme.D(36));
            card.Controls.Add(chkAutoUpdate);
            cy += Theme.D(36) + P;
            card.SetBounds(pad, y, iw, cy);
            y = card.Bottom + Theme.D(16);

            // tools card
            var tcard = new Card();
            Controls.Add(tcard);
            int ty = P;
            var tl = new Caption("TOOLS", Theme.Semibold(8.5f), Theme.SubText);
            tl.Location = new Point(P, ty + Theme.D(2));
            tcard.Controls.Add(tl);
            int tx = P + Theme.D(70);
            foreach (var pair in new[] {
                new object[] { "yt-dlp", tools.HasYtDlp }, new object[] { "FFmpeg", tools.HasFfmpeg }, new object[] { "Deno", tools.HasDeno } })
            {
                bool ok = (bool)pair[1];
                var chip = new Caption("● " + pair[0] + (ok ? "" : " (missing)"), Theme.Ui(9.5f), ok ? Theme.Success : Theme.Error);
                chip.Location = new Point(tx, ty);
                tcard.Controls.Add(chip);
                tx = chip.Right + Theme.D(18);
            }
            ty += Theme.D(32);
            var reinstall = new FlatButton("Re-download all tools", ButtonKind.Secondary, Theme.GRefresh);
            var openTools = new FlatButton("Open tools folder", ButtonKind.Secondary, Theme.GFolder);
            var docs = new FlatButton("yt-dlp docs", ButtonKind.Ghost, Theme.GLink);
            int bx = P;
            foreach (FlatButton b in new[] { reinstall, openTools, docs })
            {
                b.BackColor = Theme.Card;
                int bw = b.GetPreferredSize(Size.Empty).Width;
                b.SetBounds(bx, ty, bw, Theme.D(34));
                tcard.Controls.Add(b);
                bx += bw + Theme.D(8);
            }
            reinstall.Click += delegate { ReinstallRequested = true; Save(); DialogResult = DialogResult.OK; };
            openTools.Click += delegate { MainForm.OpenFolder(tools.Dir); };
            docs.Click += delegate { try { Process.Start("https://github.com/yt-dlp/yt-dlp#usage-and-options"); } catch { } };
            ty += Theme.D(34) + P;
            tcard.SetBounds(pad, y, iw, ty);
            y = tcard.Bottom + Theme.D(20);

            // save / cancel
            var save = new FlatButton("Save", ButtonKind.Primary, null);
            var cancel = new FlatButton("Cancel", ButtonKind.Secondary, null);
            cancel.DialogResult = DialogResult.Cancel;
            save.Click += delegate { Save(); DialogResult = DialogResult.OK; };
            save.SetBounds(W - pad - Theme.D(110), y, Theme.D(110), Theme.D(40));
            cancel.SetBounds(save.Left - Theme.D(10) - Theme.D(96), y, Theme.D(96), Theme.D(40));
            Controls.Add(save);
            Controls.Add(cancel);
            CancelButton = cancel;

            ClientSize = new Size(W, y + Theme.D(40) + pad);
            ResumeLayout(false);
        }

        InputBox Field(Control parent, string label, string value, string hint, int x, ref int y, int width, FlatButton side)
        {
            var l = new Caption(label, Theme.Ui(9.5f), Theme.Text);
            l.Location = new Point(x, y);
            parent.Controls.Add(l);
            y += Theme.D(24);
            var box = new InputBox(false, "");
            box.Text = value;
            int sideW = 0;
            if (side != null)
            {
                sideW = Math.Max(side.GetPreferredSize(Size.Empty).Width, Theme.D(90));
                side.SetBounds(x + width - sideW, y, sideW, Theme.D(36));
                parent.Controls.Add(side);
                sideW += Theme.D(8);
            }
            box.SetBounds(x, y, width - sideW, Theme.D(36));
            parent.Controls.Add(box);
            y += Theme.D(40);
            var h = new Caption(hint, Theme.Ui(8.5f), Theme.Faint);
            h.Location = new Point(x + Theme.D(2), y);
            parent.Controls.Add(h);
            y += Theme.D(30);
            return box;
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitleBar(this); }

        void Save()
        {
            bool nightly = cboChannel.SelectedIndex == 1;
            ChannelChanged = nightly != settings.GetBool("nightly", false);
            settings.Set("template", txtTemplate.Text.Trim());
            settings.Set("extra", txtExtra.Text.Trim());
            settings.Set("cookiesFile", txtCookies.Text.Trim());
            settings.Set("nightly", nightly);
            settings.Set("autoUpdate", chkAutoUpdate.Checked);
        }

        void BrowseCookies()
        {
            using (var d = new OpenFileDialog())
            {
                d.Filter = "Cookie files (*.txt)|*.txt|All files|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) txtCookies.Text = d.FileName;
            }
        }
    }
}
