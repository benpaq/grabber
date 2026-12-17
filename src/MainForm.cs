using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Grabber
{
    class MainForm : Form
    {
        enum Busy { None, Installing, Updating, Downloading, AppUpdating }

        readonly string appDir;
        readonly Settings settings;
        readonly Tools tools;

        // controls
        Logo logo;
        Caption title, subtitle, linksCaption, logCaption, cookieLbl, cookieHint, saveLbl, lblStatus, nameHint, namePreview, varsCaption;
        Card linksCard, optionsCard, logCard;
        InputBox urlsBox, outBox, nameBox;
        Toggle chkCustomName, chkVideo, chkAudio, chkThumb, chkSubs, chkTags, chkPlaylist, chkSponsor;
        Dropdown cboVideoFmt, cboRes, cboAudioFmt, cboAudioQ, cboCookies;
        FlatButton btnDownload, btnCancel, btnSettings, btnUpdate, btnAppUpdate, btnPaste, btnClear, btnBrowse, btnOpen, btnClearLog;
        Divider divider;
        SlimProgress progress;
        RichTextBox rtbLog;
        readonly List<VarChip> chips = new List<VarChip>();
        ToolTip tip;

        TextBox txtUrls { get { return urlsBox.Box; } }

        // state
        Busy busy = Busy.None;
        readonly Proc proc = new Proc();
        volatile bool cancelRequested;
        int errorCount, passIndex, passCount, availableBuild;
        string passName = "", itemText = "", lastOutDir = "";
        readonly List<string> hints = new List<string>();

        public MainForm()
        {
            appDir = DataDir();
            settings = new Settings(Path.Combine(appDir, AppInfo.Name + ".settings.ini"));
            tools = new Tools(Path.Combine(appDir, "tools"));
            BuildUi();
            LoadSettings();
            LoadIcon();
        }

        /// <summary>
        /// Where tools and settings live: %LOCALAPPDATA%\Grabber, so the downloaded exe can sit anywhere.
        /// Portable mode: if a tools folder, settings file or portable.txt is next to the exe, use that folder instead.
        /// </summary>
        static string DataDir()
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            if (Directory.Exists(Path.Combine(exeDir, "tools")) ||
                File.Exists(Path.Combine(exeDir, AppInfo.Name + ".settings.ini")) ||
                File.Exists(Path.Combine(exeDir, "portable.txt")))
                return exeDir;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name);
            try { Directory.CreateDirectory(dir); } catch { return exeDir; }
            return dir;
        }

        void LoadIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Grabber.ico"))
                    if (s != null) { Icon = new Icon(s); return; }
            }
            catch { }
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }

        // ------------------------------------------------------------------ UI

        void BuildUi()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None; // we scale everything ourselves with Theme.D()
            DoubleBuffered = true;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.5f);
            Text = AppInfo.Name;
            StartPosition = FormStartPosition.CenterScreen;
            tip = Theme.MakeToolTip();

            // header
            logo = new Logo();
            title = new Caption(AppInfo.Name, Theme.Semibold(17f), Theme.Text);
            subtitle = new Caption("Videos and music from YouTube and 1,000+ other sites", Theme.Ui(9.5f), Theme.SubText);
            btnSettings = new FlatButton("Settings", ButtonKind.Ghost, Theme.GSettings);
            btnUpdate = new FlatButton("Update yt-dlp", ButtonKind.Ghost, Theme.GRefresh);
            btnSettings.Click += delegate { ShowSettings(); };
            btnUpdate.Click += delegate { StartUpdate(); };
            tip.SetToolTip(btnUpdate, "YouTube changes things often. If downloads start failing, update first.");
            btnAppUpdate = new FlatButton("Check for updates", ButtonKind.Ghost, Theme.GUpdate);
            btnAppUpdate.Click += delegate { AppUpdateClicked(); };
            tip.SetToolTip(btnAppUpdate, "Check for a newer version of " + AppInfo.Name + " and install it.");
            Controls.AddRange(new Control[] { logo, title, subtitle, btnAppUpdate, btnSettings, btnUpdate });

            // links card
            linksCard = new Card();
            linksCaption = new Caption("LINKS", Theme.Semibold(8.5f), Theme.SubText);
            btnPaste = new FlatButton("Paste", ButtonKind.Secondary, Theme.GPaste);
            btnClear = new FlatButton("Clear", ButtonKind.Ghost, null);
            btnPaste.Click += delegate { PasteClipboard(); };
            btnClear.Click += delegate { txtUrls.Clear(); txtUrls.Focus(); };
            urlsBox = new InputBox(true, "Paste YouTube links here, one per line. You can also drag them in from your browser.");
            txtUrls.AllowDrop = true;
            txtUrls.DragEnter += UrlsDragEnter;
            txtUrls.DragDrop += UrlsDragDrop;
            txtUrls.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; StartDownload(); }
                if (e.Control && e.KeyCode == Keys.A) { e.SuppressKeyPress = true; txtUrls.SelectAll(); }
            };
            tip.SetToolTip(txtUrls, "Ctrl+Enter starts the download.");
            linksCard.Controls.AddRange(new Control[] { linksCaption, btnPaste, btnClear, urlsBox });
            Controls.Add(linksCard);

            // options card
            optionsCard = new Card();
            chkVideo = CardToggle("Video", true);
            chkAudio = CardToggle("Audio", true);
            chkVideo.Font = chkAudio.Font = Theme.Semibold(10f);
            cboVideoFmt = CardDropdown(ArgBuilder.VideoFormats);
            cboRes = CardDropdown(ArgBuilder.Resolutions);
            cboAudioFmt = CardDropdown(ArgBuilder.AudioFormatNames);
            cboAudioQ = CardDropdown(ArgBuilder.AudioQualityNames);
            chkTags = CardToggle("Cover art + title/artist tags in audio files", true);
            divider = new Divider();
            chkThumb = CardToggle("Thumbnail (PNG)", true);
            chkSubs = CardToggle("Subtitles (.srt)", false);
            chkPlaylist = CardToggle("Whole playlist", false);
            chkSponsor = CardToggle("Skip sponsors", false);
            cookieLbl = new Caption("Sign in via", Theme.Ui(9.5f), Theme.Text);
            cboCookies = CardDropdown(ArgBuilder.CookieNames);
            cookieHint = new Caption("Only for age-restricted or members-only videos", Theme.Ui(8.75f), Theme.Faint);
            saveLbl = new Caption("Save to", Theme.Ui(9.5f), Theme.Text);
            outBox = new InputBox(false, "Pick a folder...");
            btnBrowse = new FlatButton("Browse", ButtonKind.Secondary, Theme.GBrowse);
            btnOpen = new FlatButton("Open", ButtonKind.Secondary, Theme.GFolder);
            btnBrowse.Click += delegate { BrowseOutput(); };
            btnOpen.Click += delegate { OpenFolder(outBox.Text); };
            chkCustomName = CardToggle("Custom name", false);
            nameHint = new Caption("Files are named after the video title.", Theme.Ui(9.5f), Theme.Faint);
            nameBox = new InputBox(false, "e.g. " + FileNamer.DefaultCustom);
            nameBox.Box.TextChanged += delegate { UpdateNamePreview(); };
            nameBox.Box.AllowDrop = true;
            nameBox.Box.DragEnter += NameDragOver;
            nameBox.Box.DragOver += NameDragOver;
            nameBox.Box.DragDrop += NameDragDrop;
            // the box's padding around the text accepts drops too
            nameBox.AllowDrop = true;
            nameBox.DragEnter += NameDragOver;
            nameBox.DragOver += NameDragOver;
            nameBox.DragDrop += NameDragDrop;
            varsCaption = new Caption("Drag these into the box, or click one to add it at the cursor:", Theme.Ui(8.75f), Theme.Faint);
            foreach (FileNamer.Variable v in FileNamer.Variables)
            {
                var chip = new VarChip(v.Name);
                chip.Picked += delegate(object sender, EventArgs e) { InsertVariable(((VarChip)sender).Text); };
                tip.SetToolTip(chip, "{" + v.Name + "}  " + v.Description + "\nRick Roll: " +
                    (v.Example.Length == 0 ? "(blank, it isn't in a playlist)" : v.Example));
                chips.Add(chip);
            }
            namePreview = new Caption("", Theme.Ui(8.75f), Theme.SubText);
            namePreview.AutoSize = false;
            namePreview.AutoEllipsis = true;
            chkCustomName.CheckedChanged += delegate
            {
                if (chkCustomName.Checked && nameBox.Text.Trim().Length == 0) nameBox.Text = FileNamer.DefaultCustom;
                UpdateNamePreview();
                DoLayoutNow();
                if (chkCustomName.Checked && Visible) nameBox.Box.Focus();
            };
            tip.SetToolTip(chkCustomName,
                "Off: files are named after the video title, like before.\n" +
                "On: build your own name from variables like {CHANNEL} - {TITLE}.");
            optionsCard.Controls.AddRange(new Control[] {
                chkVideo, cboVideoFmt, cboRes, chkAudio, cboAudioFmt, cboAudioQ, chkTags, divider,
                chkThumb, chkSubs, chkPlaylist, chkSponsor, cookieLbl, cboCookies, cookieHint, saveLbl, outBox, btnBrowse, btnOpen,
                chkCustomName, nameHint, nameBox, namePreview, varsCaption });
            optionsCard.Controls.AddRange(chips.ToArray());
            Controls.Add(optionsCard);

            tip.SetToolTip(cboVideoFmt,
                "H.264 MP4: opens in every player and video editor (Vegas, Premiere, phones).\n" +
                "Highest resolution: goes to 4K/8K but may be AV1/VP9, which some editors dislike.\n" +
                "MKV: keeps YouTube's streams exactly as they are.");
            tip.SetToolTip(cboRes, "Highest resolution to grab. If it isn't available you get the closest one below it.");
            tip.SetToolTip(cboAudioQ, "Only used for MP3 and M4A. 'Best (VBR)' is the highest quality MP3 setting (V0).");
            tip.SetToolTip(chkPlaylist, "Off: a link like watch?v=...&list=... grabs just that one video.\nOn: grabs every video in the playlist.");
            tip.SetToolTip(chkSponsor, "Uses SponsorBlock to cut sponsor reads out of the video and audio.");
            tip.SetToolTip(chkSubs, "English subtitles, including auto-generated ones, saved as .srt next to the video.");
            tip.SetToolTip(cboCookies,
                "Lets yt-dlp use your browser's YouTube login.\n" +
                "Firefox works best: log into YouTube in Firefox once and pick it here.\n" +
                "Chrome/Edge lock their cookies on Windows, so they usually fail.");

            // action row
            btnDownload = new FlatButton("Download", ButtonKind.Primary, Theme.GDownload);
            btnCancel = new FlatButton("Stop", ButtonKind.Secondary, Theme.GStop);
            btnCancel.Enabled = false;
            btnDownload.Click += delegate { StartDownload(); };
            btnCancel.Click += delegate { CancelWork(); };
            lblStatus = new Caption("Ready.", Theme.Ui(9.5f), Theme.SubText);
            lblStatus.AutoSize = false;
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            progress = new SlimProgress();
            Controls.AddRange(new Control[] { btnDownload, btnCancel, lblStatus, progress });

            // activity log
            logCard = new Card();
            logCaption = new Caption("ACTIVITY", Theme.Semibold(8.5f), Theme.SubText);
            btnClearLog = new FlatButton("Clear", ButtonKind.Ghost, null);
            btnClearLog.Click += delegate { rtbLog.Clear(); };
            rtbLog = new RichTextBox();
            rtbLog.ReadOnly = true;
            rtbLog.BorderStyle = BorderStyle.None;
            rtbLog.BackColor = Theme.Card;
            rtbLog.ForeColor = Theme.LogText;
            rtbLog.Font = Theme.Mono(8.75f);
            rtbLog.WordWrap = true;
            rtbLog.DetectUrls = false;
            rtbLog.ScrollBars = RichTextBoxScrollBars.Vertical;
            Theme.DarkScrollbars(rtbLog);
            logCard.Controls.AddRange(new Control[] { logCaption, btnClearLog, rtbLog });
            Controls.Add(logCard);

            chkVideo.CheckedChanged += delegate { UpdateEnabled(); UpdateNamePreview(); };
            chkAudio.CheckedChanged += delegate { UpdateNamePreview(); };
            cboVideoFmt.SelectedIndexChanged += delegate { UpdateNamePreview(); };
            cboAudioFmt.SelectedIndexChanged += delegate { UpdateNamePreview(); };
            chkAudio.CheckedChanged += delegate { UpdateEnabled(); };
            cboAudioFmt.SelectedIndexChanged += delegate { UpdateEnabled(); };
            cboCookies.UserChanged += delegate
            {
                if (CookieCode() == "file" && !File.Exists(settings.Get("cookiesFile", ""))) PickCookiesFile();
            };

            foreach (FlatButton b in new[] { btnPaste, btnClear, btnBrowse, btnOpen, btnClearLog }) b.BackColor = Theme.Card;

            // size: comfortable by default, but never bigger than the screen
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Theme.D(880), wa.Width - 40), Math.Min(Theme.D(920), wa.Height - 60));
            MinimumSize = new Size(Math.Min(Theme.D(760), wa.Width), Math.Min(Theme.D(770), wa.Height));

            ResumeLayout(false);
            DoLayoutNow();
        }

        Toggle CardToggle(string text, bool on)
        {
            var t = new Toggle(text, on);
            t.BackColor = Theme.Card;
            return t;
        }

        Dropdown CardDropdown(string[] items)
        {
            var d = new Dropdown(items);
            d.BackColor = Theme.Card;
            return d;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); DoLayoutNow(); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitleBar(this); }

        /// <summary>Places everything. All numbers are at 100% scaling; Theme.D() scales them for the screen.</summary>
        void DoLayoutNow()
        {
            if (logCard == null) return;
            int M = Theme.D(24), P = Theme.D(18), gap = Theme.D(10);
            int W = ClientSize.Width - M * 2;
            int y;

            // header
            logo.SetBounds(M, Theme.D(22), Theme.D(38), Theme.D(38));
            title.Location = new Point(logo.Right + Theme.D(12), Theme.D(15));
            subtitle.Location = new Point(logo.Right + Theme.D(14), title.Bottom - Theme.D(3));
            int bw = btnUpdate.GetPreferredSize(Size.Empty).Width;
            btnUpdate.SetBounds(M + W - bw, Theme.D(24), bw, Theme.D(34));
            bw = btnSettings.GetPreferredSize(Size.Empty).Width;
            btnSettings.SetBounds(btnUpdate.Left - Theme.D(4) - bw, Theme.D(24), bw, Theme.D(34));
            bw = btnAppUpdate.GetPreferredSize(Size.Empty).Width;
            btnAppUpdate.SetBounds(btnSettings.Left - Theme.D(4) - bw, Theme.D(24), bw, Theme.D(34));
            subtitle.Visible = subtitle.Right < btnAppUpdate.Left - Theme.D(8);
            y = Theme.D(80);

            // links card
            int iw = W - P * 2;
            linksCard.SetBounds(M, y, W, Theme.D(16) + Theme.D(32) + Theme.D(8) + Theme.D(74) + P);
            linksCaption.Location = new Point(P, Theme.D(16) + (Theme.D(30) - linksCaption.Height) / 2);
            bw = Math.Max(btnClear.GetPreferredSize(Size.Empty).Width, Theme.D(64));
            btnClear.SetBounds(P + iw - bw, Theme.D(14), bw, Theme.D(30));
            int pw = btnPaste.GetPreferredSize(Size.Empty).Width;
            btnPaste.SetBounds(btnClear.Left - Theme.D(6) - pw, Theme.D(14), pw, Theme.D(30));
            urlsBox.SetBounds(P, Theme.D(16) + Theme.D(32) + Theme.D(8), iw, Theme.D(74));
            y = linksCard.Bottom + Theme.D(12);

            // options card
            int col = Theme.D(140);               // width of the left label column
            int qw = Theme.D(170), rowH = Theme.D(36);
            int fx = P + col, fw = iw - col - qw - gap;
            int r = Theme.D(16);
            chkVideo.SetBounds(P, r, col - gap, rowH);
            cboVideoFmt.SetBounds(fx, r, fw, rowH);
            cboRes.SetBounds(fx + fw + gap, r, qw, rowH);
            r += rowH + Theme.D(8);
            chkAudio.SetBounds(P, r, col - gap, rowH);
            cboAudioFmt.SetBounds(fx, r, fw, rowH);
            cboAudioQ.SetBounds(fx + fw + gap, r, qw, rowH);
            r += rowH + Theme.D(6);
            chkTags.SetBounds(fx, r, iw - col, Theme.D(28));
            r += Theme.D(28) + Theme.D(12);
            divider.SetBounds(P, r, iw, 1);
            r += Theme.D(12);
            int tw = iw / 4;
            chkThumb.SetBounds(P, r, tw - gap, Theme.D(28));
            chkSubs.SetBounds(P + tw, r, tw - gap, Theme.D(28));
            chkPlaylist.SetBounds(P + tw * 2, r, tw - gap, Theme.D(28));
            chkSponsor.SetBounds(P + tw * 3, r, tw - gap, Theme.D(28));
            r += Theme.D(28) + Theme.D(14);
            cookieLbl.Location = new Point(P, r + (rowH - cookieLbl.Height) / 2);
            cboCookies.SetBounds(fx, r, Theme.D(220), rowH);
            cookieHint.Location = new Point(cboCookies.Right + Theme.D(12), r + (rowH - cookieHint.Height) / 2);
            cookieHint.Visible = cookieHint.Right < P + iw;
            r += rowH + Theme.D(10);
            saveLbl.Location = new Point(P, r + (rowH - saveLbl.Height) / 2);
            int ow = Math.Max(btnOpen.GetPreferredSize(Size.Empty).Width, Theme.D(96));
            int brw = Math.Max(btnBrowse.GetPreferredSize(Size.Empty).Width, Theme.D(104));
            btnOpen.SetBounds(P + iw - ow, r, ow, rowH);
            btnBrowse.SetBounds(btnOpen.Left - Theme.D(8) - brw, r, brw, rowH);
            outBox.SetBounds(fx, r, btnBrowse.Left - Theme.D(8) - fx, rowH);
            r += rowH + Theme.D(10);
            chkCustomName.SetBounds(P, r, col - gap, rowH);
            bool custom = chkCustomName.Checked;
            nameHint.Visible = !custom;
            nameBox.Visible = namePreview.Visible = varsCaption.Visible = custom;
            foreach (VarChip c in chips) c.Visible = custom;
            nameHint.Location = new Point(fx + Theme.D(2), r + (rowH - nameHint.Height) / 2);
            nameBox.SetBounds(fx, r, P + iw - fx, rowH);
            if (custom)
            {
                r += rowH + Theme.D(6);
                namePreview.SetBounds(fx + Theme.D(2), r, P + iw - fx - Theme.D(2), Theme.D(20));
                r += Theme.D(20) + Theme.D(8);
                varsCaption.Location = new Point(fx + Theme.D(2), r);
                r += varsCaption.Height + Theme.D(6);
                // chips wrap onto as many lines as they need
                int cx = fx, ch = Theme.D(28), cgap = Theme.D(6);
                foreach (VarChip c in chips)
                {
                    int cw = c.GetPreferredSize(Size.Empty).Width;
                    if (cx + cw > P + iw && cx > fx) { cx = fx; r += ch + cgap; }
                    c.SetBounds(cx, r, cw, ch);
                    cx += cw + cgap;
                }
                r += ch;
            }
            else r += rowH;
            r += P;
            optionsCard.SetBounds(M, y, W, r);
            y = optionsCard.Bottom + Theme.D(16);

            // action row
            int ah = Theme.D(46);
            btnDownload.SetBounds(M, y, Theme.D(196), ah);
            btnCancel.SetBounds(btnDownload.Right + Theme.D(10), y, Theme.D(96), ah);
            int sx = btnCancel.Right + Theme.D(20);
            lblStatus.SetBounds(sx, y + Theme.D(2), M + W - sx, Theme.D(24));
            progress.SetBounds(sx, y + ah - Theme.D(14), M + W - sx, Theme.D(6));
            y += ah + Theme.D(16);

            // activity
            int lh = Math.Max(Theme.D(90), ClientSize.Height - y - M);
            logCard.SetBounds(M, y, W, lh);
            logCaption.Location = new Point(P, Theme.D(14) + (Theme.D(28) - logCaption.Height) / 2);
            bw = Math.Max(btnClearLog.GetPreferredSize(Size.Empty).Width, Theme.D(64));
            btnClearLog.SetBounds(P + iw - bw, Theme.D(12), bw, Theme.D(28));
            rtbLog.SetBounds(P, Theme.D(48), iw + Theme.D(6), lh - Theme.D(48) - Theme.D(12));
        }

        // ------------------------------------------------------------------ custom file names

        void UpdateNamePreview()
        {
            if (namePreview == null) return;
            string ext = chkVideo.Checked ? (cboVideoFmt.SelectedIndex == 2 ? "mkv" : "mp4")
                       : chkAudio.Checked ? ArgBuilder.AudioFormatCodes[cboAudioFmt.SelectedIndex] : "png";
            string name = FileNamer.Preview(nameBox.Text, ext);
            if (name.Length == 0)
            {
                namePreview.Text = "Empty name - files will be named after the video title.";
                namePreview.ForeColor = Theme.Warn;
            }
            else
            {
                namePreview.Text = "The Rick Roll would save as:  " + name.Replace("/", "  \u203A  ");
                namePreview.ForeColor = Theme.SubText;
            }
            tip.SetToolTip(namePreview, namePreview.Text);
        }

        /// <summary>While a chip is dragged over the name box, move the caret to where it would land.</summary>
        void NameDragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.UnicodeText) && !e.Data.GetDataPresent(DataFormats.Text)) { e.Effect = DragDropEffects.None; return; }
            e.Effect = DragDropEffects.Copy;
            TextBox b = nameBox.Box;
            if (!b.Focused) b.Focus();
            b.SelectionStart = DropIndex(b, b.PointToClient(new Point(e.X, e.Y)));
            b.SelectionLength = 0;
        }

        void NameDragDrop(object sender, DragEventArgs e)
        {
            string t = e.Data.GetData(DataFormats.UnicodeText) as string ?? e.Data.GetData(DataFormats.Text) as string;
            if (string.IsNullOrEmpty(t)) return;
            TextBox b = nameBox.Box;
            int at = DropIndex(b, b.PointToClient(new Point(e.X, e.Y)));
            t = t.Replace("\r", "").Replace("\n", " ");
            b.Text = b.Text.Insert(at, t);
            b.SelectionStart = at + t.Length;
            b.SelectionLength = 0;
            b.Focus();
        }

        /// <summary>Character position under a point in a single-line text box: the gap between letters closest to x.</summary>
        static int DropIndex(TextBox b, Point p)
        {
            string t = b.Text;
            if (t.Length == 0 || p.X <= 0) return 0;
            int x0 = b.GetPositionFromCharIndex(0).X; // negative when the text is scrolled sideways
            int best = t.Length, bestDist = int.MaxValue;
            for (int i = 0; i <= t.Length; i++)
            {
                int x = x0 + (i == 0 ? 0 : TextRenderer.MeasureText(t.Substring(0, i), b.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width);
                int d = Math.Abs(x - p.X);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return OutsideVariable(t, best);
        }

        /// <summary>Never land inside an existing {VARIABLE}: snap to whichever edge of it is closer.</summary>
        static int OutsideVariable(string t, int at)
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t, @"\{[^{}]*\}"))
                if (at > m.Index && at < m.Index + m.Length)
                    return at - m.Index < m.Length / 2.0 ? m.Index : m.Index + m.Length;
            return at;
        }

        void InsertVariable(string name)
        {
            TextBox b = nameBox.Box;
            b.Focus();
            if (b.SelectionLength == 0) b.SelectionStart = OutsideVariable(b.Text, b.SelectionStart);
            b.SelectedText = "{" + name + "}";
            UpdateNamePreview();
        }

        void UpdateEnabled()
        {
            cboVideoFmt.Enabled = cboRes.Enabled = chkVideo.Checked;
            cboAudioFmt.Enabled = chkTags.Enabled = chkAudio.Checked;
            string af = ArgBuilder.AudioFormatCodes[cboAudioFmt.SelectedIndex];
            cboAudioQ.Enabled = chkAudio.Checked && (af == "mp3" || af == "m4a");
        }

        // ------------------------------------------------------------------ settings

        void LoadSettings()
        {
            string defOut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), AppInfo.Name);
            outBox.Text = settings.Get("out", defOut);
            chkVideo.Checked = settings.GetBool("video", true);
            chkAudio.Checked = settings.GetBool("audio", true);
            chkThumb.Checked = settings.GetBool("thumb", true);
            chkSubs.Checked = settings.GetBool("subs", false);
            chkTags.Checked = settings.GetBool("tags", true);
            chkPlaylist.Checked = settings.GetBool("playlist", false);
            chkSponsor.Checked = settings.GetBool("sponsor", false);
            cboVideoFmt.SelectedIndex = settings.GetInt("vfmt", 0);
            cboRes.SelectedIndex = settings.GetInt("res", 0);
            cboAudioFmt.SelectedIndex = settings.GetInt("afmt", 0);
            cboAudioQ.SelectedIndex = settings.GetInt("aq", 0);
            cboCookies.SelectedIndex = settings.GetInt("cookies", 0);
            nameBox.Text = settings.Get("customNameText", FileNamer.DefaultCustom);
            chkCustomName.Checked = settings.GetBool("customName", false);
            UpdateNamePreview();
            int w = settings.GetInt("winW", 0), h = settings.GetInt("winH", 0);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (w >= MinimumSize.Width && h >= MinimumSize.Height && w <= wa.Width && h <= wa.Height) Size = new Size(w, h);
            UpdateEnabled();
        }

        void SaveSettings()
        {
            settings.Set("out", outBox.Text.Trim());
            settings.Set("video", chkVideo.Checked);
            settings.Set("audio", chkAudio.Checked);
            settings.Set("thumb", chkThumb.Checked);
            settings.Set("subs", chkSubs.Checked);
            settings.Set("tags", chkTags.Checked);
            settings.Set("playlist", chkPlaylist.Checked);
            settings.Set("sponsor", chkSponsor.Checked);
            settings.Set("vfmt", cboVideoFmt.SelectedIndex);
            settings.Set("res", cboRes.SelectedIndex);
            settings.Set("afmt", cboAudioFmt.SelectedIndex);
            settings.Set("aq", cboAudioQ.SelectedIndex);
            settings.Set("cookies", cboCookies.SelectedIndex);
            settings.Set("customName", chkCustomName.Checked);
            settings.Set("customNameText", nameBox.Text);
            if (WindowState == FormWindowState.Normal) { settings.Set("winW", Width); settings.Set("winH", Height); }
            settings.Save();
        }

        string CookieCode() { return ArgBuilder.CookieCodes[cboCookies.SelectedIndex]; }
        bool Nightly { get { return settings.GetBool("nightly", false); } }

        void ShowSettings()
        {
            using (var f = new SettingsForm(settings, tools))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                settings.Save();
                if (f.ReinstallRequested) StartInstall(true, true, true);
                else if (f.ChannelChanged) StartUpdate();
            }
        }

        void PickCookiesFile()
        {
            using (var d = new OpenFileDialog())
            {
                d.Title = "Pick a cookies.txt file (Netscape format)";
                d.Filter = "Cookie files (*.txt)|*.txt|All files|*.*";
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    settings.Set("cookiesFile", d.FileName);
                    settings.Save();
                }
                else cboCookies.SelectedIndex = 0;
            }
        }

        // ------------------------------------------------------------------ startup

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Log(AppInfo.Name + " " + AppInfo.Version + " is ready. Paste a link to get started.", Theme.Faint);
            // First thing: is there a newer Grabber? The rest of startup (tools prompt, yt-dlp update) waits for
            // the answer so two pop-ups never land on top of each other.
            if (settings.GetBool("autoUpdate", true)) CheckForAppUpdate(true, ContinueStartup);
            else ContinueStartup();
        }

        void ContinueStartup()
        {
            if (IsDisposed) return;
            if (!tools.AllPresent)
            {
                var missing = new List<string>();
                if (!tools.HasYtDlp) missing.Add("yt-dlp - the downloader (~18 MB)");
                if (!tools.HasFfmpeg) missing.Add("FFmpeg - merges and converts video/audio (~180 MB)");
                if (!tools.HasDeno) missing.Add("Deno - runs YouTube's JavaScript checks (~45 MB)");
                bool yes = Dialogs.Ask(this, "One-time setup",
                    AppInfo.Name + " needs a few free tools before it can download anything:\n\n   •  " +
                    string.Join("\n   •  ", missing.ToArray()) +
                    "\n\nThey're kept in " + tools.Dir + " and nothing is installed system-wide.",
                    "Download tools", "Not now");
                if (yes) StartInstall(!tools.HasYtDlp, !tools.HasFfmpeg, !tools.HasDeno);
                else SetStatus("Tools are missing. Open Settings and choose 'Re-download all tools' when you're ready.", Theme.Warn);
            }
            else if (settings.GetBool("autoUpdate", true)) StartUpdate();
            else ShowVersion();
        }

        void ShowVersion()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string v = tools.HasYtDlp ? Tools.Quick(tools.YtDlp, "--version") : null;
                string app = Updater.CurrentBuild > 0 ? AppInfo.Name + " build " + Updater.CurrentBuild : AppInfo.Name + " (local build)";
                Ui(delegate
                {
                    if (busy != Busy.None) return;
                    SetStatus("Ready  \u00B7  " + app + (v != null ? "  \u00B7  yt-dlp " + v : ""));
                });
            });
        }

        // ------------------------------------------------------------------ installing / updating tools

        void StartInstall(bool ytdlp, bool ffmpeg, bool deno)
        {
            if (busy != Busy.None) return;
            SetBusy(Busy.Installing);
            bool nightly = Nightly;
            var t = new Thread(delegate()
            {
                try
                {
                    tools.Install(ytdlp, ffmpeg, deno, nightly,
                        delegate(string msg) { Ui(delegate { Log(msg, Theme.Info); }); },
                        delegate(string label, long done, long total) { Ui(delegate { ShowTransfer(label, done, total); }); });
                    Ui(delegate
                    {
                        SetBusy(Busy.None);
                        Log("All tools are ready. Paste a link and hit Download!", Theme.Success);
                        progress.Value = 0;
                        ShowVersion();
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate
                    {
                        SetBusy(Busy.None);
                        progress.Value = 0;
                        if (cancelRequested)
                        {
                            Log("Tool download cancelled.", Theme.Warn);
                            SetStatus("Tool download cancelled.", Theme.Warn);
                            return;
                        }
                        Log("Tool download failed: " + ex.Message, Theme.Error);
                        SetStatus("Couldn't download the tools.", Theme.Error);
                        Dialogs.Warn(this, "Couldn't download the tools", ex.Message +
                            "\n\nCheck your internet connection, then try again from Settings > Re-download all tools.");
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void ShowTransfer(string label, long done, long total)
        {
            if (total > 0)
            {
                progress.Indeterminate = false;
                progress.Value = (int)Math.Min(1000, done * 1000 / total);
                SetStatus("Downloading " + label + "  ·  " + Mb(done) + " of " + Mb(total));
            }
            else
            {
                progress.Indeterminate = true;
                SetStatus(done >= 0 ? "Downloading " + label + "  ·  " + Mb(done) : label + "...");
            }
        }

        void StartUpdate()
        {
            if (busy != Busy.None) return;
            if (!tools.HasYtDlp) { StartInstall(true, !tools.HasFfmpeg, !tools.HasDeno); return; }
            SetBusy(Busy.Updating);
            progress.Indeterminate = true;
            SetStatus("Checking for yt-dlp updates...");
            var args = new List<string> { "--ignore-config", "--update-to", Nightly ? "nightly" : "stable" };
            var t = new Thread(delegate()
            {
                try
                {
                    proc.Run(tools.YtDlp, args, tools.Dir, delegate(string line)
                    {
                        Color c = line.StartsWith("ERROR:") ? Theme.Error : line.StartsWith("WARNING:") ? Theme.Warn : Theme.Info;
                        Ui(delegate { Log(line, c); });
                    });
                }
                catch (Exception ex) { Ui(delegate { Log("Update check failed: " + ex.Message, Theme.Warn); }); }
                Ui(delegate
                {
                    SetBusy(Busy.None);
                    progress.Indeterminate = false;
                    progress.Value = 0;
                    ShowVersion();
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        // ------------------------------------------------------------------ updating Grabber itself

        void AppUpdateClicked()
        {
            if (busy != Busy.None) return;
            if (availableBuild > Updater.CurrentBuild) OfferAppUpdate(availableBuild);
            else CheckForAppUpdate(false, null);
        }

        /// <summary>
        /// Asks GitHub for the newest build. Launch check (atLaunch): pops up only when an update exists and stays
        /// silent otherwise, then runs 'then' unless the update started. Button check: always reports back.
        /// </summary>
        void CheckForAppUpdate(bool atLaunch, MethodInvoker then)
        {
            bool quiet = atLaunch;
            btnAppUpdate.Enabled = false;
            btnAppUpdate.Text = "Checking...";
            DoLayoutNow();
            if (atLaunch) SetStatus("Checking for updates...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                int latest = -1;
                string error = null;
                try { latest = Updater.LatestBuild(atLaunch ? 6000 : 15000); }
                catch (Exception ex) { error = ex.Message; }
                Ui(delegate
                {
                    btnAppUpdate.Enabled = busy == Busy.None;
                    btnAppUpdate.Text = "Check for updates";
                    DoLayoutNow();
                    if (error != null)
                    {
                        if (quiet)
                        {
                            Log("Couldn't check for " + AppInfo.Name + " updates: " + error, Theme.Faint);
                            if (then != null) then();
                            return;
                        }
                        if (Dialogs.Ask(this, "Couldn't check for updates", error +
                            "\n\nYou can always get the newest version from the downloads page.", "Open downloads page", "Close"))
                            OpenUrl(Updater.Website);
                        return;
                    }
                    int current = Updater.CurrentBuild;
                    if (latest > current && !(quiet && current == 0))
                    {
                        availableBuild = latest;
                        btnAppUpdate.Text = "Update available";
                        btnAppUpdate.Kind = ButtonKind.Primary;
                        btnAppUpdate.Invalidate();
                        DoLayoutNow();
                        Log(AppInfo.Name + " build " + latest + " is available.", Theme.Info);
                        if (OfferAppUpdate(latest)) return; // updating: Grabber restarts, skip the rest of startup
                        Log("Click 'Update available' at the top whenever you want it.", Theme.Info);
                    }
                    else if (!quiet)
                    {
                        Dialogs.Info(this, "You're up to date", "This is the newest version of " + AppInfo.Name +
                            (current > 0 ? " (build " + current + ")." : "."));
                    }
                    if (then != null) then();
                });
            });
        }

        /// <summary>Shows the "update available" pop-up. Returns true if the update was started.</summary>
        bool OfferAppUpdate(int build)
        {
            string have = Updater.CurrentBuild > 0 ? "You have build " + Updater.CurrentBuild + "." : "You're running a local build.";
            if (Dialogs.Ask(this, "Update " + AppInfo.Name + "?",
                AppInfo.Name + " build " + build + " is available. " + have +
                "\n\nIt downloads in a few seconds, then " + AppInfo.Name + " closes, updates and opens again. Your settings and tools stay as they are.",
                "Update and restart", "Later"))
            {
                StartAppUpdate(build);
                return busy == Busy.AppUpdating;
            }
            return false;
        }

        void StartAppUpdate(int build)
        {
            if (busy != Busy.None) return;
            SetBusy(Busy.AppUpdating);
            Log("Downloading " + AppInfo.Name + " build " + build + "...", Theme.Info);
            var t = new Thread(delegate()
            {
                Exception err = null;
                try
                {
                    Updater.Download(tools, build,
                        delegate(string label, long done, long total) { Ui(delegate { ShowTransfer(label, done, total); }); });
                }
                catch (Exception ex) { err = ex; }
                Ui(delegate
                {
                    if (err == null)
                    {
                        try
                        {
                            SaveSettings();
                            Updater.ApplyAndRestart();
                            SetBusy(Busy.None);
                            Close();
                            return;
                        }
                        catch (Exception ex) { err = ex; }
                    }
                    bool cancelled = cancelRequested;
                    SetBusy(Busy.None);
                    progress.Indeterminate = false;
                    progress.Value = 0;
                    if (cancelled) { Log("Update cancelled.", Theme.Warn); SetStatus("Update cancelled.", Theme.Warn); return; }
                    Log("Update failed: " + err.Message, Theme.Error);
                    SetStatus("Update failed.", Theme.Error);
                    bool noAccess = err is UnauthorizedAccessException || err is IOException;
                    if (Dialogs.Ask(this, "Couldn't update " + AppInfo.Name,
                        (noAccess ? AppInfo.Name + " can't replace itself in this folder (" + Path.GetDirectoryName(Application.ExecutablePath) + ")."
                                  : err.Message) +
                        "\n\nYou can download the newest version from the downloads page instead.", "Open downloads page", "Close"))
                        OpenUrl(Updater.Website);
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(url); } catch { }
        }

        // ------------------------------------------------------------------ downloading

        void StartDownload()
        {
            if (busy != Busy.None) return;

            if (txtUrls.Text.Trim().Length == 0) PasteClipboardIfUrl(); // empty box + link on clipboard = just go
            var urls = new List<string>();
            foreach (string raw in txtUrls.Lines)
            {
                string u = raw.Trim();
                if (u.Length == 0 || u.StartsWith("#")) continue;
                if (!urls.Contains(u)) urls.Add(u);
            }
            if (urls.Count == 0)
            {
                Dialogs.Info(this, "No link yet", "Paste a video or playlist link into the box first.");
                txtUrls.Focus();
                return;
            }

            if (!tools.HasYtDlp || !tools.HasFfmpeg)
            {
                if (Dialogs.Ask(this, "Tools needed", "yt-dlp and FFmpeg need to be downloaded first. Do that now?", "Download tools", "Cancel"))
                    StartInstall(!tools.HasYtDlp, !tools.HasFfmpeg, !tools.HasDeno);
                return;
            }

            string outDir = outBox.Text.Trim();
            if (outDir.Length == 0) { BrowseOutput(); outDir = outBox.Text.Trim(); if (outDir.Length == 0) return; }
            try { Directory.CreateDirectory(outDir); }
            catch (Exception ex)
            {
                Dialogs.Warn(this, "Can't use that folder", ex.Message);
                return;
            }

            var o = new DownloadOptions();
            o.Urls = urls;
            o.Video = chkVideo.Checked;
            o.Audio = chkAudio.Checked;
            o.Thumbnail = chkThumb.Checked;
            o.Subtitles = chkSubs.Checked;
            o.AudioTags = chkTags.Checked;
            o.Playlist = chkPlaylist.Checked;
            o.SponsorBlock = chkSponsor.Checked;
            o.VideoFormat = cboVideoFmt.SelectedIndex;
            o.MaxHeight = ArgBuilder.ResolutionHeights[cboRes.SelectedIndex];
            o.AudioFormat = ArgBuilder.AudioFormatCodes[cboAudioFmt.SelectedIndex];
            o.AudioQuality = ArgBuilder.AudioQualityCodes[cboAudioQ.SelectedIndex];
            o.Cookies = CookieCode();
            o.CookiesFile = settings.Get("cookiesFile", "");
            o.OutputDir = outDir;
            string customTemplate = chkCustomName.Checked ? FileNamer.ToTemplate(nameBox.Text) : null;
            o.FileTemplate = customTemplate ?? settings.Get("template", ArgBuilder.DefaultTemplate);
            o.ExtraArgs = settings.Get("extra", "");

            var passes = ArgBuilder.Build(o, tools);
            if (passes.Count == 0)
            {
                Dialogs.Info(this, "Nothing to download", "Switch on at least one of Video, Audio, Thumbnail or Subtitles.");
                return;
            }
            SaveSettings();

            errorCount = 0;
            hints.Clear();
            passCount = passes.Count;
            lastOutDir = outDir;
            SetBusy(Busy.Downloading);
            progress.State = BarState.Normal;
            Log("", Theme.LogText);
            Log(DateTime.Now.ToString("HH:mm") + "  —  " + urls.Count + (urls.Count == 1 ? " link" : " links") + "  →  " + outDir, Theme.Text, true);

            var t = new Thread(delegate()
            {
                for (int i = 0; i < passes.Count && !cancelRequested; i++)
                {
                    Pass p = passes[i];
                    int idx = i;
                    Ui(delegate
                    {
                        passIndex = idx + 1;
                        passName = p.Name;
                        itemText = "";
                        progress.Indeterminate = true;
                        Log(p.Name, Theme.Info, true);
                        SetStatus(PassPrefix() + "starting...");
                    });
                    try
                    {
                        if (p.MoveFrom != null)
                        {
                            Directory.CreateDirectory(p.MoveFrom);
                            if (Tools.IsWindows) File.SetAttributes(p.MoveFrom, FileAttributes.Directory | FileAttributes.Hidden);
                        }
                        proc.Run(tools.YtDlp, p.Args, outDir, delegate(string line) { Ui(delegate { HandleLine(line); }); });
                        if (p.MoveFrom != null && !cancelRequested) MoveFinished(p);
                    }
                    catch (Exception ex) { Ui(delegate { Log("Couldn't run yt-dlp: " + ex.Message, Theme.Error); errorCount++; }); }
                }
                Ui(DownloadFinished);
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>Moves finished audio files out of the temp folder (keeps any sub-folders from the file name template).</summary>
        void MoveFinished(Pass p)
        {
            foreach (string f in Directory.GetFiles(p.MoveFrom, "*", SearchOption.AllDirectories))
            {
                if (!f.EndsWith(p.MoveExt, StringComparison.OrdinalIgnoreCase)) continue;
                string rel = f.Substring(p.MoveFrom.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string dest = Path.Combine(p.MoveTo, rel);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(f, dest);
                    string shown = dest;
                    Ui(delegate { Log("Saved " + shown, Theme.Success); });
                }
                catch (Exception ex)
                {
                    string msg = ex.Message, src = f;
                    Ui(delegate { Log("Couldn't move " + src + ": " + msg, Theme.Error); errorCount++; });
                }
            }
            // Clean up only if nothing unfinished is left behind (keeps .part files so downloads can resume).
            try
            {
                if (Directory.GetFiles(p.MoveFrom, "*.part", SearchOption.AllDirectories).Length == 0)
                    Directory.Delete(p.MoveFrom, true);
            }
            catch { }
        }

        string PassPrefix()
        {
            string s = passCount > 1 ? passName + " (" + passIndex + "/" + passCount + ")" : passName;
            if (itemText.Length > 0) s += "  ·  " + itemText;
            return s + "  ·  ";
        }

        static readonly string[] ProcessingTags =
        {
            "[Merger]", "[ExtractAudio]", "[VideoConvertor]", "[VideoRemuxer]", "[EmbedThumbnail]", "[Metadata]",
            "[ThumbnailsConvertor]", "[SponsorBlock]", "[ModifyChapters]", "[FixupM3u8]", "[FixupM4a]", "[SubtitlesConvertor]"
        };

        void HandleLine(string line)
        {
            if (line.StartsWith(ArgBuilder.ProgressPrefix)) { HandleProgress(line.Substring(ArgBuilder.ProgressPrefix.Length)); return; }

            if (line.StartsWith("ERROR:"))
            {
                errorCount++;
                Log(line, Theme.Error);
                AddHints(line);
                return;
            }
            if (line.StartsWith("WARNING:"))
            {
                Log(line, Theme.Warn);
                AddHints(line);
                return;
            }

            Log(line, Theme.LogText);

            const string item = "[download] Downloading item ";
            if (line.StartsWith(item)) { itemText = "item " + line.Substring(item.Length); return; }

            const string dest = "[download] Destination: ";
            if (line.StartsWith(dest)) { SetStatus(PassPrefix() + Path.GetFileName(line.Substring(dest.Length))); return; }

            if (line.StartsWith("[download]") && line.EndsWith("has already been downloaded"))
            {
                progress.Indeterminate = false;
                progress.Value = 1000;
                SetStatus(PassPrefix() + "already downloaded, skipping");
                return;
            }

            foreach (string tag in ProcessingTags)
            {
                if (line.StartsWith(tag))
                {
                    progress.Indeterminate = true;
                    string what = tag == "[ExtractAudio]" ? "converting audio"
                                : tag == "[Merger]" ? "merging video + audio"
                                : tag == "[VideoConvertor]" ? "converting video (this can take a while)"
                                : tag == "[SponsorBlock]" || tag == "[ModifyChapters]" ? "cutting sponsor segments"
                                : "finishing up";
                    SetStatus(PassPrefix() + what + "...");
                    return;
                }
            }
        }

        void HandleProgress(string data)
        {
            // downloaded|total|estimate|speed|eta|title
            string[] f = data.Split(new[] { '|' }, 6);
            if (f.Length < 6) return;
            double done = Num(f[0]), total = Num(f[1]);
            if (total <= 0) total = Num(f[2]);
            double speed = Num(f[3]), eta = Num(f[4]);
            string title = f[5];

            string s = PassPrefix();
            if (total > 0 && done >= 0)
            {
                double pct = Math.Min(100.0, done * 100.0 / total);
                progress.Indeterminate = false;
                progress.Value = (int)(pct * 10);
                s += pct.ToString("0", CultureInfo.InvariantCulture) + "% of " + Mb((long)total);
            }
            else
            {
                progress.Indeterminate = true;
                if (done > 0) s += Mb((long)done);
            }
            if (speed > 0) s += "  ·  " + Mb((long)speed) + "/s";
            if (eta >= 0 && total > 0) s += "  ·  " + FormatEta(eta) + " left";
            if (title.Length > 0 && title != "NA") s += "  ·  " + title;
            SetStatus(s);
        }

        static string FormatEta(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Round(seconds));
            return t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00")
                                     : t.Minutes + ":" + t.Seconds.ToString("00");
        }

        static double Num(string s)
        {
            double d;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1;
        }

        static string Mb(long bytes)
        {
            if (bytes >= 1L << 30) return (bytes / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (bytes >= 1L << 20) return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            return (bytes / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
        }

        void AddHints(string line)
        {
            string l = line.ToLowerInvariant();
            if (l.Contains("sign in to confirm") || l.Contains("age-restricted") || l.Contains("members-only") || l.Contains("login required"))
                Hint("YouTube wants a login for this one. Log into YouTube in Firefox, then set 'Sign in via' to Firefox.");
            if (l.Contains("cookie") && (l.Contains("could not copy") || l.Contains("decrypt") || l.Contains("database")))
                Hint("Chrome/Edge lock their cookies on Windows. Use Firefox instead (or fully close the browser and retry).");
            if (l.Contains("requested format is not available") || l.Contains("unable to extract") || l.Contains("http error 403")
                || l.Contains("challenge") || l.Contains("signature") || l.Contains("javascript runtime"))
                Hint("Click 'Update yt-dlp' and try again - YouTube changes things often. Still failing? Switch to Nightly in Settings.");
            if (l.Contains("ffmpeg") && (l.Contains("not found") || l.Contains("not installed")))
                Hint("FFmpeg seems to be missing. Open Settings and click 'Re-download all tools'.");
            if (l.Contains("unable to download video subtitles") || l.Contains("429"))
                Hint("YouTube is rate-limiting you (HTTP 429). Wait a bit, or switch off Subtitles.");
        }

        void Hint(string h) { if (!hints.Contains(h)) hints.Add(h); }

        void DownloadFinished()
        {
            bool cancelled = cancelRequested;
            SetBusy(Busy.None);
            progress.Indeterminate = false;
            if (cancelled)
            {
                progress.Value = 0;
                Log("Stopped.", Theme.Warn, true);
                SetStatus("Stopped. Hit Download again to resume where it left off.", Theme.Warn);
                return;
            }
            foreach (string h in hints) Log("Tip: " + h, Theme.Tip, true);
            if (errorCount == 0)
            {
                progress.State = BarState.Success;
                progress.Value = 1000;
                Log("Done!", Theme.Success, true);
                SetStatus("Done! Saved to " + lastOutDir, Theme.Success);
                try { SystemSounds.Asterisk.Play(); } catch { }
            }
            else
            {
                progress.State = BarState.Error;
                progress.Value = 1000;
                Log("Finished with " + errorCount + (errorCount == 1 ? " error." : " errors."), Theme.Error, true);
                SetStatus("Finished with " + errorCount + (errorCount == 1 ? " error" : " errors") +
                    (hints.Count > 0 ? " - see Activity for tips." : " - see Activity below."), Theme.Error);
                try { SystemSounds.Exclamation.Play(); } catch { }
            }
        }

        void CancelWork()
        {
            cancelRequested = true;
            tools.Cancel = true;
            proc.Kill();
            SetStatus("Stopping...");
        }

        // ------------------------------------------------------------------ misc helpers

        void SetBusy(Busy b)
        {
            busy = b;
            if (b != Busy.None) { cancelRequested = false; progress.State = BarState.Normal; }
            bool idle = b == Busy.None;
            btnDownload.Enabled = idle;
            btnUpdate.Enabled = idle;
            btnAppUpdate.Enabled = idle;
            btnSettings.Enabled = idle;
            btnCancel.Enabled = !idle;
            btnDownload.Text = b == Busy.Downloading ? "Downloading" : b == Busy.Installing ? "Setting up" : b == Busy.Updating || b == Busy.AppUpdating ? "Updating" : "Download";
        }

        void SetStatus(string s) { SetStatus(s, Theme.SubText); }
        void SetStatus(string s, Color c) { lblStatus.Text = s; lblStatus.ForeColor = c; }

        void Ui(MethodInvoker a)
        {
            if (IsDisposed || Disposing) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void Log(string text, Color color) { Log(text, color, false); }

        Font boldLog;

        void Log(string text, Color color, bool bold)
        {
            if (rtbLog.TextLength > 400000)
            {
                rtbLog.Select(0, 100000);
                rtbLog.SelectedText = "";
            }
            if (boldLog == null) boldLog = new Font(rtbLog.Font, FontStyle.Bold);
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionLength = 0;
            rtbLog.SelectionColor = color;
            rtbLog.SelectionFont = bold ? boldLog : rtbLog.Font;
            rtbLog.AppendText(text + "\n");
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.ScrollToCaret();
        }

        void PasteClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string t = Clipboard.GetText().Trim();
                if (t.Length == 0) return;
                AppendUrl(t);
            }
            catch { }
        }

        void PasteClipboardIfUrl()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string t = Clipboard.GetText().Trim();
                if (t.StartsWith("http://") || t.StartsWith("https://")) AppendUrl(t);
            }
            catch { }
        }

        void AppendUrl(string t)
        {
            string cur = txtUrls.Text.TrimEnd();
            txtUrls.Text = cur.Length == 0 ? t : cur + Environment.NewLine + t;
            txtUrls.SelectionStart = txtUrls.TextLength;
            txtUrls.Focus();
        }

        void UrlsDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Text))
                e.Effect = DragDropEffects.Copy;
        }

        void UrlsDragDrop(object sender, DragEventArgs e)
        {
            string t = e.Data.GetData(DataFormats.UnicodeText) as string ?? e.Data.GetData(DataFormats.Text) as string;
            if (!string.IsNullOrEmpty(t)) AppendUrl(t.Trim());
        }

        void BrowseOutput()
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = "Where should downloads be saved?";
                if (Directory.Exists(outBox.Text)) d.SelectedPath = outBox.Text;
                if (d.ShowDialog(this) == DialogResult.OK) { outBox.Text = d.SelectedPath; SaveSettings(); }
            }
        }

        public static void OpenFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                if (Tools.IsWindows) Process.Start("explorer.exe", Proc.Quote(dir));
                else Process.Start("xdg-open", Proc.Quote(dir));
            }
            catch (Exception ex)
            {
                Dialogs.Warn(null, "Couldn't open the folder", ex.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy != Busy.None)
            {
                if (!Dialogs.Ask(this, "Still working", "A download or update is still running. Stop it and quit?", "Stop and quit", "Keep going"))
                {
                    e.Cancel = true;
                    return;
                }
                CancelWork();
            }
            SaveSettings();
            base.OnFormClosing(e);
        }
    }
}
