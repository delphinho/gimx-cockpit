// Controls of the 2.0 look: toggle switch, slider, side menu, LED strip, car seen from above, wheel LED preview.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// A label that paints into a buffer first. Plain labels erase and redraw on screen, which flickers when their
    /// text changes many times a second (rpm, lap time, status lines).
    /// </summary>
    class SmoothLabel : Label
    {
        public SmoothLabel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    /// <summary>
    /// The lap list of the dashboard, drawn by hand. A native ListView repaints in several passes
    /// (background, header, rows), which flickers next to values that change 20 times a second.
    /// </summary>
    class LapTable : Control
    {
        public sealed class Row { public string Lap, Time, Delta; public Color TimeColor, DeltaColor, LapColor; }
        readonly List<Row> rows = new List<Row>();
        public int RowHeight = 28, HeaderHeight = 24;

        public LapTable()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
        }

        public void SetRows(IEnumerable<Row> r) { rows.Clear(); rows.AddRange(r); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int w = ClientSize.Width, xTime = 60, deltaW = 90;
            var flagsL = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            var flagsR = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, "Lap", Theme.Small, new Rectangle(4, 0, xTime - 4, HeaderHeight), Theme.Muted, flagsL);
            TextRenderer.DrawText(g, "Time", Theme.Small, new Rectangle(xTime, 0, w - xTime - deltaW, HeaderHeight), Theme.Muted, flagsL);
            TextRenderer.DrawText(g, "Δ best", Theme.Small, new Rectangle(w - deltaW, 0, deltaW - 4, HeaderHeight), Theme.Muted, flagsR);
            using (var pen = new Pen(Theme.Line))
            {
                int y = HeaderHeight;
                foreach (var r in rows)
                {
                    if (y >= ClientSize.Height) break;
                    g.DrawLine(pen, 0, y, w, y);
                    TextRenderer.DrawText(g, r.Lap, Theme.Body, new Rectangle(4, y, xTime - 4, RowHeight), r.LapColor, flagsL);
                    TextRenderer.DrawText(g, r.Time, Theme.Mono, new Rectangle(xTime, y, w - xTime - deltaW, RowHeight), r.TimeColor, flagsL);
                    TextRenderer.DrawText(g, r.Delta, Theme.Mono, new Rectangle(w - deltaW, y, deltaW - 4, RowHeight), r.DeltaColor, flagsR);
                    y += RowHeight;
                }
            }
        }
    }

    /// <summary>A check box drawn as a toggle switch (same API as CheckBox).</summary>
    class ToggleSwitch : CheckBox
    {
        const int TrackW = 40, TrackH = 22;
        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            AutoSize = false;
            Height = 28;
            Width = 300;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var sz = TextRenderer.MeasureText(Text ?? "", Font);
            return new Size(TrackW + 12 + sz.Width + 4, Math.Max(TrackH + 4, sz.Height + 4));
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Parent != null) using (var b = new SolidBrush(Parent.BackColor == Color.Transparent ? Theme.Panel : Parent.BackColor)) g.FillRectangle(b, ClientRectangle);
            float y = (Height - TrackH) / 2f;
            var track = new RectangleF(1, y, TrackW, TrackH);
            Color tc = !Enabled ? Theme.Line : Checked ? Theme.Accent : Color.FromArgb(58, 63, 75);
            using (var p = Theme.Round(track, TrackH / 2f)) using (var b = new SolidBrush(tc)) g.FillPath(b, p);
            float k = TrackH - 6;
            float kx = Checked ? track.Right - 3 - k : track.X + 3;
            using (var b = new SolidBrush(Enabled ? Color.White : Theme.Muted)) g.FillEllipse(b, kx, y + 3, k, k);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(120, Theme.Accent), 2)) using (var p = Theme.Round(new RectangleF(0, y - 1, TrackW + 2, TrackH + 2), TrackH / 2f + 1)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(TrackW + 12, 0, Width - TrackW - 12, Height), Enabled ? ForeColor : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// A flat slider: rounded track, the part up to the value in the accent colour, a round thumb.
    /// Click or drag to set it; arrow keys = SmallChange, Page Up/Down = LargeChange, Home/End = ends.
    /// Scroll is raised for changes by the user, ValueChanged for every change.
    /// </summary>
    class FlatSlider : Control
    {
        int min, max = 100, val;
        public int SmallChange = 1, LargeChange = 10;
        public int Mark = -1;                 // a small tick at this value (e.g. 100 %), -1 = none
        public Color FillColor = Theme.Accent;
        public event EventHandler ValueChanged, Scroll;
        bool dragging;
        const int Thumb = 18;

        public FlatSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            TabStop = true;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(200, 28);
        }

        public int Minimum { get { return min; } set { min = value; if (max < min) max = min; Value = val; Invalidate(); } }
        public int Maximum { get { return max; } set { max = Math.Max(min, value); Value = val; Invalidate(); } }
        public int Value
        {
            get { return val; }
            set
            {
                int v = Math.Max(min, Math.Min(max, value));
                if (v == val) return;
                val = v; Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        void UserSet(int v)
        {
            int old = val;
            Value = v;
            if (val != old && Scroll != null) Scroll(this, EventArgs.Empty);
        }

        RectangleF Track { get { return new RectangleF(Thumb / 2f, Height / 2f - 3, Math.Max(1, Width - Thumb), 6); } }
        int ValueAt(int x)
        {
            var t = Track;
            double f = (x - t.X) / t.Width;
            return min + (int)Math.Round(Math.Max(0, Math.Min(1, f)) * (max - min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) { dragging = true; Capture = true; UserSet(ValueAt(e.X)); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) UserSet(ValueAt(e.X)); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; Capture = false; base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override bool IsInputKey(Keys k)
        {
            switch (k & Keys.KeyCode) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true; }
            return base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = e.Shift ? LargeChange : SmallChange;
            switch (e.KeyCode)
            {
                case Keys.Right: case Keys.Up: UserSet(val + step); e.Handled = true; break;
                case Keys.Left: case Keys.Down: UserSet(val - step); e.Handled = true; break;
                case Keys.PageUp: UserSet(val + LargeChange); e.Handled = true; break;
                case Keys.PageDown: UserSet(val - LargeChange); e.Handled = true; break;
                case Keys.Home: UserSet(min); e.Handled = true; break;
                case Keys.End: UserSet(max); e.Handled = true; break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var t = Track;
            float f = max == min ? 0 : (float)(val - min) / (max - min);
            float x = t.X + f * t.Width;
            using (var p = Theme.Round(t, 3)) using (var b = new SolidBrush(Theme.Border)) g.FillPath(b, p);
            if (x - t.X >= 1)
                using (var p = Theme.Round(new RectangleF(t.X, t.Y, x - t.X, t.Height), 3)) using (var b = new SolidBrush(Enabled ? FillColor : Theme.Muted)) g.FillPath(b, p);
            if (Mark >= min && Mark <= max)
            {
                float mx = t.X + (float)(Mark - min) / Math.Max(1, max - min) * t.Width;
                using (var pen = new Pen(Theme.Muted, 1.5f)) g.DrawLine(pen, mx, t.Y - 5, mx, t.Bottom + 5);
            }
            var thumb = new RectangleF(x - Thumb / 2f, Height / 2f - Thumb / 2f, Thumb, Thumb);
            if (Focused) using (var b = new SolidBrush(Color.FromArgb(70, Theme.Accent))) g.FillEllipse(b, RectangleF.Inflate(thumb, 4, 4));
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, thumb);
            using (var pen = new Pen(Enabled ? FillColor : Theme.Muted, 3)) g.DrawEllipse(pen, RectangleF.Inflate(thumb, -1.5f, -1.5f));
        }
    }

    /// <summary>The menu on the left: one entry per page, with a small drawn icon.</summary>
    class SideNav : Control
    {
        public readonly List<string> Items = new List<string>();
        public int SelectedIndex = -1;
        public event Action<int> ItemClicked;
        int hover = -1;
        const int Top0 = 76, ItemH = 42;

        public SideNav()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Side;
            Width = 220;
            Cursor = Cursors.Hand;
        }

        int IndexAt(Point p)
        {
            if (p.Y < Top0 || p.X < 12 || p.X > Width - 12) return -1;
            int i = (p.Y - Top0) / (ItemH + 4);
            return i < Items.Count && (p.Y - Top0) % (ItemH + 4) < ItemH ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = IndexAt(e.Location); if (h != hover) { hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (i >= 0 && ItemClicked != null) ItemClicked(i);
            base.OnMouseClick(e);
        }

        public void Select(int i) { SelectedIndex = i; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            // logo: a small wheel and the name
            using (var pen = new Pen(Theme.Accent, 2.2f)) DrawIcon(g, "logo", new RectangleF(22, 26, 24, 24), pen);
            TextRenderer.DrawText(g, "GIMX Cockpit", new Font("Segoe UI", 12.5f, FontStyle.Bold), new Point(54, 24), Theme.Text);
            for (int i = 0; i < Items.Count; i++)
            {
                var r = new RectangleF(12, Top0 + i * (ItemH + 4), Width - 24, ItemH);
                bool sel = i == SelectedIndex;
                if (sel || i == hover)
                    using (var p = Theme.Round(r, 10)) using (var b = new SolidBrush(sel ? Theme.Selected : Color.FromArgb(26, 30, 38))) g.FillPath(b, p);
                using (var pen = new Pen(sel ? Theme.Accent : (i == hover ? Theme.Text : Theme.Muted), 1.8f))
                    DrawIcon(g, Items[i], new RectangleF(r.X + 12, r.Y + 12, 18, 18), pen);
                TextRenderer.DrawText(g, Items[i], new Font("Segoe UI", 10f, FontStyle.Bold), new Point((int)r.X + 42, (int)r.Y + 11),
                    sel ? Color.White : i == hover ? Theme.Text : Theme.Muted);
            }
        }

        /// <summary>Simple line icons, drawn in a box of the given size.</summary>
        static void DrawIcon(Graphics g, string name, RectangleF b, Pen pen)
        {
            float x = b.X, y = b.Y, w = b.Width, h = b.Height;
            Func<float, float, PointF> P = (fx, fy) => new PointF(x + fx * w, y + fy * h);
            pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
            switch (name)
            {
                case "logo":
                case "GT7 FFB":
                    g.DrawEllipse(pen, x + w * 0.08f, y + h * 0.08f, w * 0.84f, h * 0.84f);
                    g.DrawEllipse(pen, x + w * 0.4f, y + h * 0.4f, w * 0.2f, h * 0.2f);
                    g.DrawLine(pen, P(0.12f, 0.42f), P(0.4f, 0.45f));
                    g.DrawLine(pen, P(0.6f, 0.45f), P(0.88f, 0.42f));
                    g.DrawLine(pen, P(0.5f, 0.6f), P(0.5f, 0.9f));
                    break;
                case "Drive":
                    g.DrawPolygon(pen, new[] { P(0.3f, 0.15f), P(0.85f, 0.5f), P(0.3f, 0.85f) });
                    break;
                case "Dashboard":
                    g.DrawArc(pen, x + w * 0.05f, y + h * 0.15f, w * 0.9f, h * 0.9f, 180, 180);
                    g.DrawLine(pen, P(0.5f, 0.6f), P(0.75f, 0.32f));
                    g.DrawLine(pen, P(0.1f, 0.85f), P(0.9f, 0.85f));
                    break;
                case "Wheel LEDs":
                    for (int i = 0; i < 3; i++) g.DrawEllipse(pen, x + w * (0.04f + i * 0.34f), y + h * 0.38f, w * 0.24f, h * 0.24f);
                    break;
                case "Settings":
                    g.DrawEllipse(pen, x + w * 0.32f, y + h * 0.32f, w * 0.36f, h * 0.36f);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(pen, P(0.5f + 0.3f * (float)Math.Cos(a), 0.5f + 0.3f * (float)Math.Sin(a)),
                                        P(0.5f + 0.46f * (float)Math.Cos(a), 0.5f + 0.46f * (float)Math.Sin(a)));
                    }
                    break;
                case "Log":
                    g.DrawLine(pen, P(0.1f, 0.25f), P(0.9f, 0.25f));
                    g.DrawLine(pen, P(0.1f, 0.5f), P(0.9f, 0.5f));
                    g.DrawLine(pen, P(0.1f, 0.75f), P(0.6f, 0.75f));
                    break;
            }
        }
    }

    /// <summary>A row of round-ended LED segments in given colours (BGR565 as the wheel takes them; 0 = off).</summary>
    class LedStrip : Control
    {
        ushort[] leds = new ushort[9];
        public LedStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 14;
        }
        public void Set(ushort[] c) { if (ShiftLights.Same(c, leds)) return; leds = (ushort[])c.Clone(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int n = leds.Length, gap = 6;
            float w = (Width - gap * (n - 1)) / (float)n;
            for (int i = 0; i < n; i++)
                using (var p = Theme.Round(new RectangleF(i * (w + gap), 0, w, Height - 1), (Height - 1) / 2f))
                using (var b = new SolidBrush(leds[i] == 0 ? Theme.Border : LedColor.ToColor(leds[i]))) g.FillPath(b, p);
        }
    }

    static class LedColor
    {
        /// <summary>BGR565 (as the wheel takes it) to a screen colour.</summary>
        public static Color ToColor(ushort c)
        {
            int r = (c & 0x1F) << 3, gr = ((c >> 5) & 0x3F) << 2, b = (c >> 11) << 3;
            return Color.FromArgb(r | (r >> 5), gr | (gr >> 6), b | (b >> 5));
        }

        /// <summary>Tyre temperature colour: cold blue, right green, warm yellow, hot red.</summary>
        public static Color Heat(float c)
        {
            var t = new[] { 40f, 80f, 100f, 120f };
            var col = new[] { Color.FromArgb(70, 110, 200), Color.FromArgb(34, 197, 94), Color.FromArgb(234, 179, 8), Color.FromArgb(239, 68, 68) };
            if (c <= t[0]) return col[0];
            for (int i = 1; i < t.Length; i++)
                if (c <= t[i])
                {
                    float f = (c - t[i - 1]) / (t[i] - t[i - 1]);
                    return Color.FromArgb((int)(col[i - 1].R + (col[i].R - col[i - 1].R) * f), (int)(col[i - 1].G + (col[i].G - col[i - 1].G) * f),
                                          (int)(col[i - 1].B + (col[i].B - col[i - 1].B) * f));
                }
            return col[col.Length - 1];
        }
    }

    /// <summary>The car seen from above: each tyre at its place, coloured by temperature, with °C and slip next to it.</summary>
    class CarTyres : Control
    {
        float[] temp, slip;
        public CarTyres()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void Set(float[] temps, float[] slips)
        {
            temp = temps == null ? null : (float[])temps.Clone();
            slip = slips == null ? null : (float[])slips.Clone();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float H = Math.Min(Height - 8, 260), W = H * 0.42f;
            float cx = Width / 2f, top = (Height - H) / 2f;
            var body = new RectangleF(cx - W / 2, top, W, H);
            using (var p = Theme.Round(body, W * 0.42f)) { using (var b = new SolidBrush(Theme.Border)) g.FillPath(b, p); using (var pen = new Pen(Color.FromArgb(58, 63, 75))) g.DrawPath(pen, p); }
            using (var p = Theme.Round(new RectangleF(cx - W * 0.33f, top + H * 0.28f, W * 0.66f, H * 0.2f), 10)) using (var b = new SolidBrush(Color.FromArgb(18, 21, 27))) g.FillPath(b, p);
            using (var p = Theme.Round(new RectangleF(cx - W * 0.36f, top + H * 0.88f, W * 0.72f, 7), 3)) using (var b = new SolidBrush(Color.FromArgb(58, 63, 75))) g.FillPath(b, p);
            string[] names = { "FL", "FR", "RL", "RR" };
            float tw = W * 0.24f, th = H * 0.21f;
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, rear = i >= 2;
                float tx = right ? body.Right - tw * 0.45f : body.X - tw * 0.55f;
                float ty = top + (rear ? H * 0.66f : H * 0.12f);
                bool has = temp != null && temp[i] > 1;
                using (var p = Theme.Round(new RectangleF(tx, ty, tw, th), 7)) using (var b = new SolidBrush(has ? LedColor.Heat(temp[i]) : Color.FromArgb(58, 63, 75))) g.FillPath(b, p);
                string t1 = has ? ((int)Math.Round(temp[i])) + "°" : "–";
                string t2 = names[i] + (slip != null && has ? " · " + slip[i].ToString("0.00") : "");
                bool slipping = slip != null && has && Math.Abs(slip[i] - 1) > 0.04;
                var f1 = new Font("Segoe UI", 13f, FontStyle.Bold);
                var s1 = TextRenderer.MeasureText(t1, f1); var s2 = TextRenderer.MeasureText(t2, Theme.Small);
                float lx = right ? tx + tw + 12 : tx - 12;
                int ax = (int)(right ? lx : lx - Math.Max(s1.Width, s2.Width));
                TextRenderer.DrawText(g, t1, f1, new Point(right ? ax : (int)(lx - s1.Width), (int)ty + 4), has ? Theme.Text : Theme.Muted);
                TextRenderer.DrawText(g, t2, Theme.Small, new Point(right ? ax : (int)(lx - s2.Width), (int)ty + 4 + s1.Height - 2), slipping ? Color.FromArgb(127, 178, 255) : Theme.Muted);
            }
        }
    }

    /// <summary>A sketch of the wheel with the LEDs as they are lit right now: 9 on top, 3 + 3 at the sides, the display.</summary>
    class LedWheelPreview : Control
    {
        ushort[] rev = new ushort[9], side = new ushort[6];
        string display = "";
        public LedWheelPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void Set(ushort[] r, ushort[] s, string d)
        {
            r = r ?? new ushort[9]; s = s ?? new ushort[6]; d = d ?? "";
            if (ShiftLights.Same(r, rev) && ShiftLights.Same(s, side) && d == display) return;
            rev = (ushort[])r.Clone(); side = (ushort[])s.Clone(); display = d;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float W = Math.Min(Width - 20, 440), H = W * 0.62f;
            float x0 = (Width - W) / 2f, y0 = Math.Max(0, (Height - H) / 2f);
            // grips and body
            using (var b = new SolidBrush(Color.FromArgb(26, 29, 36)))
            {
                using (var p = Theme.Round(new RectangleF(x0, y0 + H * 0.18f, W * 0.13f, H * 0.78f), W * 0.06f)) g.FillPath(b, p);
                using (var p = Theme.Round(new RectangleF(x0 + W * 0.87f, y0 + H * 0.18f, W * 0.13f, H * 0.78f), W * 0.06f)) g.FillPath(b, p);
            }
            var body = new RectangleF(x0 + W * 0.08f, y0, W * 0.84f, H * 0.82f);
            using (var p = Theme.Round(body, H * 0.16f)) { using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, p); using (var pen = new Pen(Color.FromArgb(46, 51, 64))) g.DrawPath(pen, p); }
            // 9 rev LEDs
            float d = W * 0.045f, gap = (body.Width * 0.62f - 9 * d) / 8f, rx = body.X + body.Width * 0.19f;
            for (int i = 0; i < 9; i++) Led(g, rev[i], rx + i * (d + gap), body.Y + H * 0.07f, d);
            // side LEDs: 3 left, 3 right, top to bottom
            float sd = W * 0.055f;
            for (int i = 0; i < 3; i++)
            {
                Led(g, side[i], body.X + W * 0.05f, body.Y + H * 0.22f + i * (sd + H * 0.06f), sd);
                Led(g, side[3 + i], body.Right - W * 0.05f - sd, body.Y + H * 0.22f + i * (sd + H * 0.06f), sd);
            }
            // display
            var disp = new RectangleF(body.X + body.Width * 0.32f, body.Y + H * 0.2f, body.Width * 0.36f, H * 0.3f);
            using (var p = Theme.Round(disp, 8)) { using (var b = new SolidBrush(Color.FromArgb(5, 7, 10))) g.FillPath(b, p); using (var pen = new Pen(Color.FromArgb(58, 63, 75))) g.DrawPath(pen, p); }
            using (var f = new Font("Consolas", Math.Max(10f, H * 0.17f), FontStyle.Bold))
                TextRenderer.DrawText(g, display, f, Rectangle.Round(disp), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        static void Led(Graphics g, ushort c, float x, float y, float d)
        {
            if (c == 0) { using (var b = new SolidBrush(Color.FromArgb(46, 51, 64))) g.FillEllipse(b, x, y, d, d); return; }
            var col = LedColor.ToColor(c);
            using (var b = new SolidBrush(Color.FromArgb(70, col))) g.FillEllipse(b, x - d * 0.35f, y - d * 0.35f, d * 1.7f, d * 1.7f);
            using (var b = new SolidBrush(col)) g.FillEllipse(b, x, y, d, d);
        }
    }

    /// <summary>A page that scrolls: content docked to the top of an inner panel that keeps the outer width.</summary>
    class ScrollPage : Panel
    {
        public readonly Panel Inner = new Panel { BackColor = Theme.Back };
        public ScrollPage()
        {
            AutoScroll = true;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(0);
            Controls.Add(Inner);
            Inner.Location = new Point(0, 0);
            Resize += (s, e) => Fit();
        }
        public int ContentHeight { get { return Inner.Height; } set { Inner.Height = value; Fit(); } }
        public void Fit()
        {
            // leave room for the vertical scroll bar when the content is taller, so no horizontal one appears
            int w = Width - (Inner.Height > Height ? SystemInformation.VerticalScrollBarWidth : 0);
            if (w > 0 && Inner.Width != w) Inner.Width = w;
        }
    }

    /// <summary>The status lines at the bottom of the side menu: GIMX, GT7, wheel.</summary>
    class StatusBlock : Control
    {
        readonly string[] names = { "GIMX", "GT7", "Wheel" };
        readonly string[] texts = { "–", "–", "–" };
        readonly Color[] colors = { Theme.Muted, Theme.Muted, Theme.Muted };
        public StatusBlock()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Side;
        }
        public void Set(int i, string text, Color c) { if (texts[i] == text && colors[i] == c) return; texts[i] = text; colors[i] = c; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Theme.Round(r, 12)) { using (var b = new SolidBrush(Color.FromArgb(24, 27, 34))) g.FillPath(b, p); using (var pen = new Pen(Theme.Line)) g.DrawPath(pen, p); }
            int rowH = (Height - 16) / 3;
            for (int i = 0; i < 3; i++)
            {
                var row = new Rectangle(14, 8 + i * rowH, Width - 28, rowH);
                TextRenderer.DrawText(g, names[i], Theme.Body, row, Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "● " + texts[i], Theme.Bold, row, colors[i], TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
