using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Grabber
{
    /// <summary>
    /// Single-line text box where variables like {TITLE} show as tiles, inline with ordinary text.
    /// A tile is one unit: the caret jumps over it and Backspace removes all of it.
    /// Text is still a plain string ("{CHANNEL} - {TITLE}"), so saving and FileNamer work as before.
    /// </summary>
    class TokenBox : Control
    {
        // one atom = one typed character, or one whole variable
        struct Atom
        {
            public char Ch;
            public string Var;
            public bool IsVar { get { return Var != null; } }
        }

        List<Atom> atoms = new List<Atom>();
        int caret, anchor;           // positions between atoms, 0..Count
        int scrollX;                 // horizontal scroll when the text is wider than the box
        int dropAt = -1;             // where a dragged tile would land
        bool hover, caretOn = true, selecting;
        readonly Timer blink = new Timer();
        readonly Font tileFont;
        readonly List<KeyValuePair<string, int>> undo = new List<KeyValuePair<string, int>>();
        string cue = "";

        static readonly Regex Braced = BuildRegex(true), Bare = BuildRegex(false);

        static Regex BuildRegex(bool braced)
        {
            var names = new List<string>();
            foreach (FileNamer.Variable v in FileNamer.Variables) names.Add(Regex.Escape(v.Name));
            names.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
            string alt = string.Join("|", names.ToArray());
            return braced ? new Regex(@"\{(" + alt + @")\}")
                          : new Regex(@"(?<![A-Za-z0-9_])(" + alt + @")(?![A-Za-z0-9_])");
        }

        public TokenBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            Font = Theme.Ui(10f);
            tileFont = Theme.Semibold(8.75f);
            Cursor = Cursors.IBeam;
            TabStop = true;
            AllowDrop = true;
            blink.Interval = 530;
            blink.Tick += delegate { caretOn = !caretOn; Invalidate(); };
            ContextMenuStrip = BuildMenu();
        }

        public string Cue { get { return cue; } set { cue = value ?? ""; Invalidate(); } }

        // ------------------------------------------------------------------ text <-> atoms

        public override string Text
        {
            get { return Serialize(atoms, 0, atoms == null ? 0 : atoms.Count); }
            set
            {
                if (atoms == null) return;
                atoms = Parse(value ?? "", true);
                caret = anchor = atoms.Count;
                scrollX = 0;
                undo.Clear();
                Invalidate();
                OnTextChanged(EventArgs.Empty);
            }
        }

        static string Serialize(List<Atom> list, int from, int to)
        {
            var sb = new StringBuilder();
            for (int i = from; i < to; i++)
            {
                if (list[i].IsVar) sb.Append('{').Append(list[i].Var).Append('}');
                else sb.Append(list[i].Ch);
            }
            return sb.ToString();
        }

        /// <summary>{NAME} always becomes a tile; bare NAME only when bareWords is on (paste, drop, load, leaving the box).</summary>
        static List<Atom> Parse(string s, bool bareWords)
        {
            return Parse(s, bareWords, -1);
        }

        static List<Atom> Parse(string s, bool bareWords, int keepTypingAt)
        {
            s = s.Replace("\r", "").Replace("\n", " ").Replace("\t", " ");
            var hits = new List<KeyValuePair<int, Match>>();
            foreach (Match m in Braced.Matches(s)) hits.Add(new KeyValuePair<int, Match>(m.Index, m));
            if (bareWords)
                foreach (Match m in Bare.Matches(s))
                {
                    if (m.Index + m.Length == keepTypingAt) continue; // the word right before the caret may still be growing
                    bool inside = false;
                    foreach (var h in hits) if (m.Index >= h.Value.Index && m.Index < h.Value.Index + h.Value.Length) inside = true;
                    if (!inside) hits.Add(new KeyValuePair<int, Match>(m.Index, m));
                }
            hits.Sort(delegate(KeyValuePair<int, Match> a, KeyValuePair<int, Match> b) { return a.Key.CompareTo(b.Key); });

            var list = new List<Atom>();
            int pos = 0;
            foreach (var h in hits)
            {
                Match m = h.Value;
                if (m.Index < pos) continue;
                for (int i = pos; i < m.Index; i++) { var a = new Atom(); a.Ch = s[i]; list.Add(a); }
                var t = new Atom(); t.Var = m.Groups[1].Value; list.Add(t);
                pos = m.Index + m.Length;
            }
            for (int i = pos; i < s.Length; i++) { var a = new Atom(); a.Ch = s[i]; list.Add(a); }
            return list;
        }

        static int StringOffset(List<Atom> list, int atomIndex)
        {
            int n = 0;
            for (int i = 0; i < atomIndex && i < list.Count; i++) n += list[i].IsVar ? list[i].Var.Length + 2 : 1;
            return n;
        }

        static int AtomIndex(List<Atom> list, int offset)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (n >= offset) return i;
                n += list[i].IsVar ? list[i].Var.Length + 2 : 1;
            }
            return list.Count;
        }

        /// <summary>Re-reads the text so typed {NAME} (and finished bare names) turn into tiles; keeps the caret in place.</summary>
        void Normalize(bool allBareWords)
        {
            string s = Text;
            int c = StringOffset(atoms, caret);
            atoms = Parse(s, true, allBareWords ? -1 : c);
            caret = anchor = AtomIndex(atoms, c);
        }

        // ------------------------------------------------------------------ editing

        int SelStart { get { return Math.Min(caret, anchor); } }
        int SelEnd { get { return Math.Max(caret, anchor); } }
        bool HasSelection { get { return caret != anchor; } }

        void SaveUndo()
        {
            undo.Add(new KeyValuePair<string, int>(Text, StringOffset(atoms, caret)));
            if (undo.Count > 100) undo.RemoveAt(0);
        }

        void Changed()
        {
            caretOn = true;
            if (Focused) { blink.Stop(); blink.Start(); }
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        void DeleteSelection()
        {
            int a = SelStart, b = SelEnd;
            atoms.RemoveRange(a, b - a);
            caret = anchor = a;
        }

        /// <summary>Inserts text at the caret (or at 'at'); {NAME} and bare NAME become tiles.</summary>
        public void InsertText(string s, int at)
        {
            if (string.IsNullOrEmpty(s)) return;
            SaveUndo();
            if (at < 0) { if (HasSelection) DeleteSelection(); at = caret; }
            List<Atom> add = Parse(s, true);
            atoms.InsertRange(at, add);
            caret = anchor = at + add.Count;
            Normalize(false);
            Changed();
        }

        public void InsertVariable(string name)
        {
            Focus();
            InsertText("{" + name + "}", -1);
        }

        void TypeChar(char ch)
        {
            SaveUndo();
            if (HasSelection) DeleteSelection();
            var a = new Atom();
            a.Ch = ch;
            atoms.Insert(caret, a);
            caret = anchor = caret + 1;
            Normalize(false);
            Changed();
        }

        void Backspace(bool forward)
        {
            if (!HasSelection)
            {
                if (forward && caret >= atoms.Count) return;
                if (!forward && caret <= 0) return;
                SaveUndo();
                atoms.RemoveAt(forward ? caret : caret - 1);
                if (!forward) caret--;
                anchor = caret;
            }
            else { SaveUndo(); DeleteSelection(); }
            Changed();
        }

        void Undo()
        {
            if (undo.Count == 0) return;
            var last = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            atoms = Parse(last.Key, true);
            caret = anchor = AtomIndex(atoms, last.Value);
            Changed();
        }

        void Copy()
        {
            if (!HasSelection) return;
            try { Clipboard.SetText(Serialize(atoms, SelStart, SelEnd)); } catch { }
        }

        void Paste()
        {
            try { if (Clipboard.ContainsText()) InsertText(Clipboard.GetText(), -1); } catch { }
        }

        void SelectAll() { anchor = 0; caret = atoms.Count; Invalidate(); }

        int WordJump(int from, int dir)
        {
            int i = from;
            if (dir < 0)
            {
                while (i > 0 && !atoms[i - 1].IsVar && char.IsWhiteSpace(atoms[i - 1].Ch)) i--;
                if (i > 0 && atoms[i - 1].IsVar) return i - 1;
                while (i > 0 && !atoms[i - 1].IsVar && !char.IsWhiteSpace(atoms[i - 1].Ch)) i--;
            }
            else
            {
                if (i < atoms.Count && atoms[i].IsVar) return i + 1;
                while (i < atoms.Count && !atoms[i].IsVar && !char.IsWhiteSpace(atoms[i].Ch)) i++;
                while (i < atoms.Count && !atoms[i].IsVar && char.IsWhiteSpace(atoms[i].Ch)) i++;
            }
            return i;
        }

        protected override bool IsInputKey(Keys k)
        {
            Keys key = k & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Home || key == Keys.End) return true;
            return base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool shift = e.Shift, ctrl = e.Control;
            int to = -1;
            switch (e.KeyCode)
            {
                case Keys.Left: to = ctrl ? WordJump(caret, -1) : (!shift && HasSelection ? SelStart : Math.Max(0, caret - 1)); break;
                case Keys.Right: to = ctrl ? WordJump(caret, 1) : (!shift && HasSelection ? SelEnd : Math.Min(atoms.Count, caret + 1)); break;
                case Keys.Home: to = 0; break;
                case Keys.End: to = atoms.Count; break;
                case Keys.Back: Backspace(false); e.Handled = e.SuppressKeyPress = true; return;
                case Keys.Delete: Backspace(true); e.Handled = e.SuppressKeyPress = true; return;
            }
            if (to >= 0)
            {
                caret = to;
                if (!shift) anchor = caret;
                caretOn = true;
                Invalidate();
                e.Handled = true;
                return;
            }
            if (ctrl)
            {
                switch (e.KeyCode)
                {
                    case Keys.A: SelectAll(); break;
                    case Keys.C: Copy(); break;
                    case Keys.X: if (HasSelection) { Copy(); SaveUndo(); DeleteSelection(); Changed(); } break;
                    case Keys.V: Paste(); break;
                    case Keys.Z: Undo(); break;
                    default: return;
                }
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.KeyChar >= 32 && e.KeyChar != 127 && (ModifierKeys & Keys.Control) == 0)
            {
                TypeChar(e.KeyChar);
                e.Handled = true;
            }
        }

        // ------------------------------------------------------------------ layout & hit testing

        int Pad { get { return Theme.D(12); } }
        int TileMargin { get { return Theme.D(3); } }

        int TextWidth(string s)
        {
            if (s.Length == 0) return 0;
            // measure with a marker so trailing spaces count
            int with = TextRenderer.MeasureText(s + "|", Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int bar = TextRenderer.MeasureText("|", Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            return with - bar;
        }

        int TileWidth(string name)
        {
            return TextRenderer.MeasureText(name, tileFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + Theme.D(14);
        }

        /// <summary>x of every boundary between atoms (0..Count), relative to the start of the text.</summary>
        int[] Boundaries()
        {
            var xs = new int[atoms.Count + 1];
            int x = 0, i = 0;
            xs[0] = 0;
            while (i < atoms.Count)
            {
                if (atoms[i].IsVar)
                {
                    x += TileWidth(atoms[i].Var) + TileMargin * 2;
                    i++;
                    xs[i] = x;
                    continue;
                }
                int runX = x;
                var run = new StringBuilder();
                while (i < atoms.Count && !atoms[i].IsVar)
                {
                    run.Append(atoms[i].Ch);
                    i++;
                    xs[i] = runX + TextWidth(run.ToString());
                }
                x = xs[i];
            }
            return xs;
        }

        int HitTest(int clientX)
        {
            int[] xs = Boundaries();
            int x = clientX - Pad + scrollX;
            int best = 0, dist = int.MaxValue;
            for (int i = 0; i < xs.Length; i++)
            {
                int d = Math.Abs(xs[i] - x);
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }

        /// <summary>Index of the atom under a point, or -1.</summary>
        int AtomAt(int clientX)
        {
            int[] xs = Boundaries();
            int x = clientX - Pad + scrollX;
            for (int i = 0; i < atoms.Count; i++) if (x >= xs[i] && x < xs[i + 1]) return i;
            return atoms.Count > 0 && x >= xs[atoms.Count] ? atoms.Count - 1 : -1;
        }

        void KeepCaretVisible(int[] xs)
        {
            int visible = Width - Pad * 2;
            int cx = xs[Math.Min(caret, xs.Length - 1)];
            if (cx - scrollX > visible) scrollX = cx - visible;
            if (cx - scrollX < 0) scrollX = cx;
            int total = xs[xs.Length - 1];
            if (total - scrollX < visible) scrollX = Math.Max(0, total - visible);
        }

        // ------------------------------------------------------------------ mouse

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Focused) Focus();
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTest(e.X);
            if (e.Clicks == 2)
            {
                // double-click: select the tile (or word) under the mouse
                int i = AtomAt(e.X);
                if (i >= 0 && atoms[i].IsVar) { anchor = i; caret = i + 1; }
                else if (i >= 0) { anchor = WordJump(i + 1, -1); caret = WordJump(anchor, 1); }
                Invalidate();
                return;
            }
            caret = hit;
            if ((ModifierKeys & Keys.Shift) == 0) anchor = caret;
            selecting = true;
            caretOn = true;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!selecting) return;
            caret = HitTest(e.X);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); selecting = false; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            caretOn = true;
            blink.Start();
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            blink.Stop();
            string before = Text;
            Normalize(true); // a finished bare NAME at the very end becomes a tile too
            Invalidate();
            if (Text != before) OnTextChanged(EventArgs.Empty);
        }

        // ------------------------------------------------------------------ drag & drop (tiles from the list)

        static string DraggedText(DragEventArgs e)
        {
            return e.Data.GetData(DataFormats.UnicodeText) as string ?? e.Data.GetData(DataFormats.Text) as string;
        }

        protected override void OnDragEnter(DragEventArgs e) { base.OnDragEnter(e); OnDragOver(e); }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            if (DraggedText(e) == null) { e.Effect = DragDropEffects.None; return; }
            e.Effect = DragDropEffects.Copy;
            int at = HitTest(PointToClient(new Point(e.X, e.Y)).X);
            if (at != dropAt) { dropAt = at; Invalidate(); }
        }

        protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); dropAt = -1; Invalidate(); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            string t = DraggedText(e);
            int at = HitTest(PointToClient(new Point(e.X, e.Y)).X);
            dropAt = -1;
            Focus();
            caret = anchor = Math.Min(at, atoms.Count);
            InsertText(t, at);
        }

        // ------------------------------------------------------------------ right-click menu

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            m.Renderer = new DarkMenuRenderer();
            m.ShowImageMargin = false;
            m.Font = Theme.Ui(9.5f);
            m.Items.Add("Undo", null, delegate { Undo(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Cut", null, delegate { if (HasSelection) { Copy(); SaveUndo(); DeleteSelection(); Changed(); } });
            m.Items.Add("Copy", null, delegate { Copy(); });
            m.Items.Add("Paste", null, delegate { Paste(); });
            m.Items.Add("Select all", null, delegate { SelectAll(); });
            m.Opening += delegate
            {
                m.Items[0].Enabled = undo.Count > 0;
                m.Items[2].Enabled = m.Items[3].Enabled = HasSelection;
            };
            m.HandleCreated += delegate { Theme.RoundPopup(m.Handle); };
            return m;
        }

        // ------------------------------------------------------------------ painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            Color border = Focused || dropAt >= 0 ? Theme.Accent : hover ? Theme.InputHover : Theme.InputBorder;
            Theme.FillRound(g, ClientRectangle, Theme.D(8), Theme.Input, border);

            int[] xs = Boundaries();
            if (Focused) KeepCaretVisible(xs);
            int ox = Pad - scrollX;
            var inner = new Rectangle(Theme.D(4), 1, Width - Theme.D(8), Height - 2);
            g.SetClip(inner);

            if (atoms.Count == 0 && cue.Length > 0 && dropAt < 0)
                TextRenderer.DrawText(g, cue, Font, new Rectangle(Pad, 0, Width - Pad * 2, Height), Theme.Faint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // selection background
            if (HasSelection)
            {
                int sx = ox + xs[SelStart], ex = ox + xs[SelEnd];
                using (var b = new SolidBrush(Color.FromArgb(Focused ? 110 : 60, Theme.Accent)))
                    g.FillRectangle(b, sx, Theme.D(6), ex - sx, Height - Theme.D(12));
            }

            int textTop = (Height - TextRenderer.MeasureText("Ag", Font).Height) / 2;
            int tileH = Math.Min(Height - Theme.D(10), Theme.D(24));
            int i = 0;
            while (i < atoms.Count)
            {
                if (atoms[i].IsVar)
                {
                    bool sel = HasSelection && i >= SelStart && i < SelEnd;
                    var r = new Rectangle(ox + xs[i] + TileMargin, (Height - tileH) / 2, TileWidth(atoms[i].Var), tileH);
                    Theme.FillRound(g, r, Theme.D(4), sel ? Theme.AccentDim : Theme.Hover, sel ? Theme.Accent : Theme.InputHover);
                    TextRenderer.DrawText(g, atoms[i].Var, tileFont, r, Theme.Text,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    i++;
                    continue;
                }
                int start = i;
                var run = new StringBuilder();
                while (i < atoms.Count && !atoms[i].IsVar) { run.Append(atoms[i].Ch); i++; }
                TextRenderer.DrawText(g, run.ToString(), Font, new Point(ox + xs[start], textTop), Theme.Text,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // caret, or where a dragged tile will land
            if (dropAt >= 0)
            {
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, ox + xs[Math.Min(dropAt, xs.Length - 1)] - 1, Theme.D(6), Theme.D(2), Height - Theme.D(12));
            }
            else if (Focused && caretOn)
            {
                using (var b = new SolidBrush(Theme.Text))
                    g.FillRectangle(b, ox + xs[Math.Min(caret, xs.Length - 1)], Theme.D(8), Math.Max(1, Theme.D(1)), Height - Theme.D(16));
            }
            g.ResetClip();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { blink.Dispose(); tileFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
