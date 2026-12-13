using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GimxCockpit.UI
{
    /// <summary>Flat button with rounded corners.</summary>
    class FlatButton : Control
    {
        public Color Fill = Theme.PanelHi;
        public Color HoverFill = Color.FromArgb(38, 43, 54);
        bool hover, down;

        public FlatButton(string text, Color? fill = null)
        {
            Text = text;
            if (fill.HasValue) { Fill = fill.Value; HoverFill = ControlPaint.Light(fill.Value, 0.15f); }
            Font = Theme.Bold;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            Size = new Size(110, 32);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // take the focus: fields like the range box commit what was typed into them
            Focus();
            down = true; Invalidate(); base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color c = !Enabled ? Color.FromArgb(38, 42, 50) : down ? ControlPaint.Dark(Fill, 0.05f) : hover ? HoverFill : Fill;
            using (var p = Theme.Round(r, 9))
            {
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
                if (Fill == Theme.PanelHi) using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Rounded panel used as a card.</summary>
    class Card : Panel
    {
        public string Heading;
        public Color Fill = Theme.Panel, Outline = Theme.Line, HeadingColor = Theme.Muted;
        public Card(string heading = null)
        {
            Heading = heading;
            BackColor = Theme.Back;
            Padding = new Padding(18, heading == null ? 16 : 40, 18, 16);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14))
            {
                using (var b = new SolidBrush(Fill)) g.FillPath(b, p);
                using (var pen = new Pen(Outline)) g.DrawPath(pen, p);
            }
            if (Heading != null)
                TextRenderer.DrawText(g, Heading.ToUpperInvariant(), Theme.Cap, new Point(18, 15), HeadingColor);
        }
    }

    /// <summary>Horizontal bar 0..1 (or -1..1 when Centered).</summary>
    class BarMeter : Control
    {
        public double Value;      // 0..1 or -1..1
        public bool Centered;
        public Color BarColor = Theme.Accent;
        public string Caption = "";
        public string ValueText;
        public bool Compact;          // one line: caption, bar, value (height ~20)
        public int CaptionWidth = 110;

        public BarMeter()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 44;
        }

        public void Set(double v, string text = null)
        {
            if (Math.Abs(v - Value) < 0.002 && text == ValueText) return;
            Value = v; ValueText = text; Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Compact) { PaintCompact(g); return; }
            TextRenderer.DrawText(g, Caption, Theme.Body, new Point(0, 0), Theme.Muted);
            string vt = ValueText ?? (Centered ? ((int)Math.Round(Value * 100)) + " %" : ((int)Math.Round(Value * 100)) + " %");
            var sz = TextRenderer.MeasureText(vt, Theme.Bold);
            TextRenderer.DrawText(g, vt, Theme.Bold, new Point(Width - sz.Width, 0), Theme.Text);
            var track = new RectangleF(0, 22, Width - 1, 14);
            using (var p = Theme.Round(track, track.Height / 2)) using (var b = new SolidBrush(Theme.Border)) g.FillPath(b, p);
            double v = Math.Max(Centered ? -1 : 0, Math.Min(1, Value));
            RectangleF fill;
            if (Centered)
            {
                float mid = track.X + track.Width / 2;
                float w = (float)(Math.Abs(v) * track.Width / 2);
                fill = v >= 0 ? new RectangleF(mid, track.Y, w, track.Height) : new RectangleF(mid - w, track.Y, w, track.Height);
            }
            else fill = new RectangleF(track.X, track.Y, (float)(v * track.Width), track.Height);
            if (fill.Width >= 1)
                using (var p = Theme.Round(fill, 7)) using (var b = new SolidBrush(BarColor)) g.FillPath(b, p);
            if (Centered)
                using (var pen = new Pen(Theme.Muted)) g.DrawLine(pen, track.X + track.Width / 2, track.Y - 2, track.X + track.Width / 2, track.Bottom + 2);
        }

        void PaintCompact(Graphics g)
        {
            int h = Height;
            TextRenderer.DrawText(g, Caption, Theme.Body, new Rectangle(0, 0, CaptionWidth, h), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string vt = ValueText ?? ((int)Math.Round(Value * 100)) + "%";
            TextRenderer.DrawText(g, vt, Theme.Body, new Rectangle(Width - 46, 0, 46, h), Theme.Text, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            var track = new RectangleF(CaptionWidth + 6, h / 2f - 3, Math.Max(1, Width - CaptionWidth - 6 - 54), 6);
            using (var p = Theme.Round(track, 3)) using (var b = new SolidBrush(Theme.Border)) g.FillPath(b, p);
            double v = Math.Max(0, Math.Min(1, Value));
            if (v * track.Width >= 1)
                using (var p = Theme.Round(new RectangleF(track.X, track.Y, (float)(v * track.Width), track.Height), 3)) using (var b = new SolidBrush(BarColor)) g.FillPath(b, p);
        }
    }

    /// <summary>Round steering wheel display rotating with the wheel angle.</summary>
    class WheelGauge : Control
    {
        public double AngleDegrees;
        public string Subtitle = "";
        public bool HasValue;

        public WheelGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void Set(double? angle, string subtitle)
        {
            bool has = angle.HasValue;
            double a = angle ?? 0;
            if (has == HasValue && Math.Abs(a - AngleDegrees) < 0.2 && subtitle == Subtitle) return;
            HasValue = has; AngleDegrees = a; Subtitle = subtitle; Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = Math.Min(Width, Height - 56);
            if (size < 40) return;
            float cx = Width / 2f, cy = size / 2f + 4;
            float r = size / 2f - 8;

            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)AngleDegrees);
            using (var rim = new Pen(HasValue ? Theme.Text : Theme.Border, Math.Max(6, r * 0.13f)))
                g.DrawEllipse(rim, -r, -r, 2 * r, 2 * r);
            using (var spoke = new Pen(HasValue ? Theme.Muted : Theme.Border, Math.Max(4, r * 0.09f)))
            {
                g.DrawLine(spoke, -r, 0, -r * 0.25f, 0);
                g.DrawLine(spoke, r * 0.25f, 0, r, 0);
                g.DrawLine(spoke, 0, r * 0.25f, 0, r);
            }
            using (var hub = new SolidBrush(Theme.PanelHi)) g.FillEllipse(hub, -r * 0.28f, -r * 0.28f, r * 0.56f, r * 0.56f);
            using (var mark = new SolidBrush(Theme.Accent)) g.FillRectangle(mark, -r * 0.06f, -r - r * 0.09f, r * 0.12f, r * 0.2f);
            g.Restore(state);

            string deg = HasValue ? ((int)Math.Round(AngleDegrees)).ToString() + "°" : "–";
            var sz = TextRenderer.MeasureText(deg, Theme.Big);
            TextRenderer.DrawText(g, deg, Theme.Big, new Point((int)(cx - sz.Width / 2), (int)(size + 8)), Theme.Text);
            var s2 = TextRenderer.MeasureText(Subtitle, Theme.Small);
            TextRenderer.DrawText(g, Subtitle, Theme.Small, new Point((int)(cx - s2.Width / 2), (int)(size + 8 + sz.Height)), Theme.Muted);
        }
    }

    /// <summary>Small colored status pill: "● Running".</summary>
    class StatusPill : Control
    {
        public Color Dot = Theme.Muted;

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Bold;
            Size = new Size(240, 30);
        }

        public void Set(string text, Color dot) { if (text == Text && dot == Dot) return; Text = text; Dot = dot; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var sz = TextRenderer.MeasureText(Text, Font);
            float w = Math.Min(Width - 1, sz.Width + 40);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, w, Height - 1.5f), (Height - 1) / 2f))
            using (var b = new SolidBrush(Theme.PanelHi)) g.FillPath(b, p);
            using (var b = new SolidBrush(Dot)) g.FillEllipse(b, 13, Height / 2f - 5, 10, 10);
            TextRenderer.DrawText(g, Text, Font, new Point(30, (Height - sz.Height) / 2), Theme.Text);
        }
    }
}
