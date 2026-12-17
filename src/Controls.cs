using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Grabber
{
    /// <summary>Base for custom-drawn controls: double buffered, tracks hover/pressed.</summary>
    class PaintedControl : Control
    {
        protected bool hover, pressed;

        public PaintedControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            hover = Enabled && ClientRectangle.Contains(PointToClient(Control.MousePosition));
            pressed = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected void DrawFocus(Graphics g, Rectangle r, float radius)
        {
            if (!Focused || !ShowFocusCues) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), radius))
            using (var pen = new Pen(Color.FromArgb(160, Theme.Accent), 1.5f)) g.DrawPath(pen, path);
        }
    }

    /// <summary>Rounded panel that groups related settings.</summary>
    class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            Theme.FillRound(e.Graphics, ClientRectangle, Theme.D(12), Theme.Card, Theme.CardBorder);
        }
    }

    /// <summary>A plain label that blends into whatever it's placed on.</summary>
    class Caption : Label
    {
        public Caption(string text, Font font, Color color)
        {
            Text = text;
            Font = font;
            ForeColor = color;
            AutoSize = true;
            UseMnemonic = false;
            BackColor = Color.Transparent;
        }
    }

    /// <summary>On/off switch with a label.</summary>
    class Toggle : PaintedControl
    {
        bool isChecked;
        float knob; // 0..1 animated position
        readonly Timer anim = new Timer();
        public event EventHandler CheckedChanged;

        public Toggle(string text, bool on)
        {
            Text = text;
            isChecked = on;
            knob = on ? 1 : 0;
            Font = Theme.Ui(9.5f);
            TabStop = true;
            anim.Interval = 15;
            anim.Tick += delegate
            {
                float target = isChecked ? 1 : 0;
                knob += (target - knob) * 0.45f;
                if (Math.Abs(target - knob) < 0.02f) { knob = target; anim.Stop(); }
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                if (IsHandleCreated && Visible) anim.Start(); else knob = value ? 1 : 0;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        public override Size GetPreferredSize(Size proposed)
        {
            Size t = TextRenderer.MeasureText(Text, Font);
            return new Size(Theme.D(36) + Theme.D(10) + t.Width + Theme.D(4), Math.Max(Theme.D(24), t.Height + Theme.D(6)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int tw = Theme.D(36), th = Theme.D(20);
            var track = new Rectangle(0, (Height - th) / 2, tw, th);
            Color off = hover ? Theme.Mix(Theme.ToggleOff, Color.White, 0.08f) : Theme.ToggleOff;
            Color on = hover ? Theme.AccentHover : Theme.Accent;
            Color fill = Theme.Mix(off, on, knob);
            if (!Enabled) fill = Theme.Mix(fill, BackColor, 0.55f);
            Theme.FillRound(g, track, th / 2f, fill, Color.Empty);

            int kd = th - Theme.D(6);
            float kx = track.X + Theme.D(3) + (tw - kd - Theme.D(6)) * knob;
            using (var b = new SolidBrush(Enabled ? Color.White : Color.FromArgb(150, 150, 150)))
                g.FillEllipse(b, kx, track.Y + Theme.D(3), kd, kd);
            DrawFocus(g, Rectangle.Inflate(track, Theme.D(2), Theme.D(2)), th / 2f + Theme.D(2));

            var tr = new Rectangle(tw + Theme.D(10), 0, Width - tw - Theme.D(10), Height);
            TextRenderer.DrawText(g, Text, Font, tr, Enabled ? Theme.Text : Theme.Faint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }
    }

    enum ButtonKind { Primary, Secondary, Ghost }

    /// <summary>Flat rounded button with an optional icon glyph.</summary>
    class FlatButton : PaintedControl, IButtonControl
    {
        public ButtonKind Kind;
        public string Glyph;
        Font glyphFont;
        DialogResult result;

        public FlatButton(string text, ButtonKind kind, string glyph)
        {
            Text = text;
            Kind = kind;
            Glyph = glyph;
            Font = kind == ButtonKind.Primary ? Theme.Semibold(10.5f) : Theme.Ui(9.5f);
            glyphFont = Theme.Icons(kind == ButtonKind.Primary ? 12f : 10f);
            TabStop = true;
        }

        public DialogResult DialogResult { get { return result; } set { result = value; } }
        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override void OnClick(EventArgs e)
        {
            Form f = FindForm();
            if (f != null && result != DialogResult.None) f.DialogResult = result;
            base.OnClick(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; }
            base.OnKeyUp(e);
        }

        public override Size GetPreferredSize(Size proposed)
        {
            Size t = TextRenderer.MeasureText(Text, Font);
            int w = t.Width + Theme.D(28);
            if (glyphFont != null && !string.IsNullOrEmpty(Glyph)) w += TextRenderer.MeasureText(Glyph, glyphFont).Width;
            return new Size(w, Theme.D(34));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Color fill, border = Color.Empty, text = Theme.Text;
            switch (Kind)
            {
                case ButtonKind.Primary:
                    fill = !Enabled ? Theme.AccentDim : pressed ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
                    text = Enabled ? Color.White : Color.FromArgb(170, 150, 150);
                    break;
                case ButtonKind.Secondary:
                    fill = pressed ? Theme.Pressed : hover ? Theme.Hover : Theme.Input;
                    border = hover && Enabled ? Theme.InputHover : Theme.InputBorder;
                    text = Enabled ? Theme.Text : Theme.Faint;
                    break;
                default:
                    fill = pressed ? Theme.Pressed : hover ? Theme.Hover : BackColor;
                    text = Enabled ? (hover ? Theme.Text : Theme.SubText) : Theme.Faint;
                    break;
            }
            float radius = Theme.D(Kind == ButtonKind.Primary ? 10 : 8);
            if (fill != BackColor || border != Color.Empty) Theme.FillRound(g, ClientRectangle, radius, fill, border);
            DrawFocus(g, ClientRectangle, radius);

            // icon + text, centered together
            bool hasGlyph = glyphFont != null && !string.IsNullOrEmpty(Glyph);
            Size ts = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
            Size gs = hasGlyph ? TextRenderer.MeasureText(g, Glyph, glyphFont, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
            int gap = hasGlyph && Text.Length > 0 ? Theme.D(8) : 0;
            int total = ts.Width + gs.Width + gap;
            int x = (Width - total) / 2;
            if (hasGlyph)
            {
                TextRenderer.DrawText(g, Glyph, glyphFont, new Rectangle(x, 0, gs.Width, Height + Theme.D(1)), text,
                    TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                x += gs.Width + gap;
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, ts.Width + Theme.D(2), Height), text,
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Rounded drop-down with a dark popup menu.</summary>
    class Dropdown : PaintedControl
    {
        public readonly List<string> Items = new List<string>();
        int selected;
        public event EventHandler SelectedIndexChanged;
        /// <summary>Raised only when the user picks something (not when code sets SelectedIndex).</summary>
        public event EventHandler UserChanged;

        public Dropdown(string[] items)
        {
            Items.AddRange(items);
            Font = Theme.Ui(9.5f);
            TabStop = true;
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value < 0 || value >= Items.Count) value = 0;
                if (selected == value) return;
                selected = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) ShowMenu(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down)) { ShowMenu(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down && selected < Items.Count - 1) { Pick(selected + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up && selected > 0) { Pick(selected - 1); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

        void Pick(int i)
        {
            SelectedIndex = i;
            if (UserChanged != null) UserChanged(this, EventArgs.Empty);
        }

        void ShowMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            menu.Padding = new Padding(0, Theme.D(4), 0, Theme.D(4));
            menu.Font = Font;
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                var item = new ToolStripMenuItem(Items[i]);
                item.Checked = i == selected;
                item.AutoSize = false;
                item.Size = new Size(Width - Theme.D(2), Theme.D(32));
                item.Click += delegate { Pick(idx); };
                menu.Items.Add(item);
            }
            menu.HandleCreated += delegate { Theme.RoundPopup(menu.Handle); };
            menu.Closed += delegate { BeginInvoke((MethodInvoker)delegate { menu.Dispose(); }); };
            pressed = true;
            Invalidate();
            menu.Closed += delegate { pressed = false; Invalidate(); };
            menu.Show(this, new Point(0, Height + Theme.D(4)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Color border = !Enabled ? Theme.CardBorder : pressed ? Theme.Accent : hover ? Theme.InputHover : Theme.InputBorder;
            Theme.FillRound(g, ClientRectangle, Theme.D(8), Enabled ? Theme.Input : Theme.Mix(Theme.Input, BackColor, 0.5f), border);
            DrawFocus(g, ClientRectangle, Theme.D(8));

            int pad = Theme.D(12), chev = Theme.D(10);
            var tr = new Rectangle(pad, 0, Width - pad * 2 - chev - Theme.D(6), Height);
            string t = selected >= 0 && selected < Items.Count ? Items[selected] : "";
            TextRenderer.DrawText(g, t, Font, tr, Enabled ? Theme.Text : Theme.Faint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // chevron
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = Width - pad - chev / 2f, cy = Height / 2f;
            float h = chev / 4f;
            using (var pen = new Pen(Enabled ? Theme.SubText : Theme.Faint, Math.Max(1.4f, 1.4f * Theme.S)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new[] { new PointF(cx - chev / 2f, cy - h), new PointF(cx, cy + h), new PointF(cx + chev / 2f, cy - h) });
            }
        }
    }

    /// <summary>TextBox that shows grey hint text while empty.</summary>
    class CueTextBox : TextBox
    {
        string cue = "";
        public string Cue { get { return cue; } set { cue = value; Invalidate(); } }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && TextLength == 0 && !string.IsNullOrEmpty(cue)) // WM_PAINT
            {
                using (var g = CreateGraphics())
                {
                    var flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix |
                                (Multiline ? TextFormatFlags.Top | TextFormatFlags.WordBreak : TextFormatFlags.VerticalCenter);
                    var r = ClientRectangle;
                    r.X += Multiline ? 1 : 0;
                    TextRenderer.DrawText(g, cue, Font, r, Theme.Faint, BackColor, flags);
                }
            }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (TextLength <= 1) Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    /// <summary>Rounded frame around a borderless text box; lights up when focused.</summary>
    class InputBox : Panel
    {
        public readonly CueTextBox Box = new CueTextBox();
        bool hover;

        public InputBox(bool multiline, string cue)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Input;
            Box.ForeColor = Theme.Text;
            Box.Font = Theme.Ui(10f);
            Box.Multiline = multiline;
            Box.Cue = cue;
            if (multiline) { Box.ScrollBars = ScrollBars.None; Box.WordWrap = false; Box.AcceptsReturn = true; }
            Theme.DarkScrollbars(Box);
            Controls.Add(Box);
            Cursor = Cursors.IBeam;
            EventHandler redraw = delegate { Invalidate(); };
            Box.GotFocus += redraw;
            Box.LostFocus += redraw;
            Box.MouseEnter += delegate { hover = true; Invalidate(); };
            Box.MouseLeave += delegate { hover = false; Invalidate(); };
            MouseEnter += delegate { hover = true; Invalidate(); };
            MouseLeave += delegate { hover = false; Invalidate(); };
            MouseDown += delegate { Box.Focus(); };
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int px = Theme.D(12);
            if (Box.Multiline)
                Box.SetBounds(px, Theme.D(9), Width - px - Theme.D(4), Height - Theme.D(14));
            else
                Box.SetBounds(px, (Height - Box.PreferredHeight) / 2 + 1, Width - px * 2, Box.PreferredHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : BackColor);
            Color border = Box.Focused ? Theme.Accent : hover ? Theme.InputHover : Theme.InputBorder;
            Theme.FillRound(e.Graphics, ClientRectangle, Theme.D(8), Theme.Input, border);
        }
    }

    enum BarState { Normal, Success, Error }

    /// <summary>Thin rounded progress bar with an animated "working..." mode.</summary>
    class SlimProgress : Control
    {
        int value;
        bool indeterminate;
        BarState state;
        float phase;
        readonly Timer anim = new Timer();

        public SlimProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            anim.Interval = 16;
            anim.Tick += delegate { phase += 0.012f; if (phase > 1.4f) phase = -0.4f; Invalidate(); };
        }

        public int Value { get { return value; } set { this.value = Math.Max(0, Math.Min(1000, value)); Invalidate(); } }
        public BarState State { get { return state; } set { state = value; Invalidate(); } }

        public bool Indeterminate
        {
            get { return indeterminate; }
            set
            {
                if (indeterminate == value) return;
                indeterminate = value;
                if (value) { phase = -0.4f; anim.Start(); } else anim.Stop();
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var track = ClientRectangle;
            float r = Height / 2f;
            Theme.FillRound(g, track, r, Theme.Input, Color.Empty);
            Color c = state == BarState.Success ? Theme.Success : state == BarState.Error ? Theme.Error : Theme.Accent;
            RectangleF bar;
            if (indeterminate)
            {
                float w = Width * 0.32f;
                bar = new RectangleF(Width * phase, 0, w, Height);
            }
            else
            {
                if (value <= 0) return;
                bar = new RectangleF(0, 0, Math.Max(Height, Width * value / 1000f), Height);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clip = Theme.Round(new RectangleF(0, 0, Width, Height), r))
            {
                g.SetClip(clip);
                using (var path = Theme.Round(bar, r))
                using (var b = new LinearGradientBrush(new RectangleF(bar.X - 1, 0, bar.Width + 2, Height),
                    Theme.Mix(c, Color.White, 0.18f), c, 0f))
                    g.FillPath(b, path);
                g.ResetClip();
            }
        }

        protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>The logo mark in the header.</summary>
    class Logo : Control
    {
        public Logo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            Theme.DrawLogo(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1));
        }
    }

    /// <summary>A variable "chip" you can drag into a text box (or click to insert at the cursor).</summary>
    class VarChip : PaintedControl
    {
        public readonly string Insert;
        Point downAt;
        bool dragged;
        public event EventHandler Picked;

        public VarChip(string name)
        {
            Text = name;
            Insert = "{" + name + "}";
            Font = Theme.Semibold(8.75f);
            BackColor = Theme.Card;
            Cursor = Cursors.SizeAll;
            TabStop = false;
        }

        public override Size GetPreferredSize(Size proposed)
        {
            Size t = TextRenderer.MeasureText(Text, Font);
            return new Size(t.Width + Theme.D(18), Theme.D(28));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            downAt = e.Location;
            dragged = false;
            pressed = e.Button == MouseButtons.Left;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button != MouseButtons.Left || dragged) return;
            Size slop = SystemInformation.DragSize;
            if (Math.Abs(e.X - downAt.X) < slop.Width && Math.Abs(e.Y - downAt.Y) < slop.Height) return;
            dragged = true;
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, Insert);
            data.SetData(DataFormats.Text, Insert);
            DoDragDrop(data, DragDropEffects.Copy);
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool click = pressed && !dragged && ClientRectangle.Contains(e.Location);
            pressed = false;
            Invalidate();
            if (click && Picked != null) Picked(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Color fill = pressed ? Theme.Pressed : hover ? Theme.Hover : Theme.Input;
            Color border = hover ? Theme.Accent : Theme.InputBorder;
            Theme.FillRound(g, ClientRectangle, Theme.D(4), fill, border); // square tile, slightly softened
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, hover ? Theme.Text : Theme.LogText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Thin horizontal divider line.</summary>
    class Divider : Control
    {
        public Divider() { BackColor = Theme.CardBorder; Height = 1; }
    }
}
