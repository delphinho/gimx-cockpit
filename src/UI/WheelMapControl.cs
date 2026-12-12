using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// Drawn formula-style steering wheel with the PlayStation buttons of the emulated wheel,
    /// plus an H-shifter. Click a button to map it; mapped buttons show the physical button number.
    /// </summary>
    class WheelMapControl : Control
    {
        enum Shape { Circle, Pill, ArrowUp, ArrowDown, ArrowLeft, ArrowRight, Paddle, Gear, Triangle, CircleSym, Cross, Square }

        sealed class Target
        {
            public string Id;
            public string Label;
            public RectangleF Box;   // canvas coordinates
            public Shape Shape;
            public GraphicsPath Path; // own outline (paddles), canvas coordinates
            public RectangleF TextBox; // where the label goes (paddles), else Box
            public bool Overlay;     // lies over a button of the picture: only highlights are drawn
            public PointF? BadgeCenter; // number badge position (canvas), if not at the top right
        }

        // the drawn rim (WheelArt), placed left of the shifter
        const float ImgScale = 640f / WheelArt.W, ImgX = 8, ImgY = 22;

        const float CanvasW = 880, CanvasH = 400;
        static readonly RectangleF BoxRect = new RectangleF(658, 316, 206, 82);   // button box below the shifter
        static readonly string[] BoxIds = { "abs_axis_27", "abs_axis_28", "abs_axis_29", "abs_axis_30", "abs_axis_31", ReconnectId, FfbToggleId };

        EmulatedWheel wheel;
        readonly List<Target> targets = new List<Target>();
        public Dictionary<string, InputRef> Mapping = new Dictionary<string, InputRef>();
        public HashSet<string> Active = new HashSet<string>();
        public string SelectedTarget;    // waiting for a physical button for this target
        public bool AwaitingClick;       // a physical button was pressed, waiting for a click
        string hover;
        readonly ToolTip tip = new ToolTip();

        public event Action<string> TargetClicked;
        public event Action<string, Point> TargetRightClicked;
        public event Action BackgroundClicked;

        static readonly Color BodyEdge = Color.FromArgb(70, 76, 88);
        static readonly Color Grip = Color.FromArgb(33, 36, 42);
        static readonly Color Key = Color.FromArgb(60, 66, 78);
        static readonly Color SymTriangle = Color.FromArgb(62, 196, 160);
        static readonly Color SymCircle = Color.FromArgb(240, 82, 92);
        static readonly Color SymCross = Color.FromArgb(110, 160, 255);
        static readonly Color SymSquare = Color.FromArgb(226, 128, 205);

        public WheelMapControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Panel;
            SetWheel(EmulatedWheel.All[0]);
        }

        public const string PsComboId = "ps_combo";
        public const string ReconnectId = "reconnect";   // not a PlayStation button: makes GIMX Cockpit restart GIMX
        public const string FfbToggleId = "ffb_toggle";  // not a PlayStation button: toggles the telemetry force feedback

        public void SetWheel(EmulatedWheel w)
        {
            wheel = w;
            targets.Clear();
            var labels = w.Buttons.ToDictionary(k => k.Key, k => k.Value);
            if (w.NeedsPsCombo) labels[PsComboId] = "PS";
            labels[ReconnectId] = "Reconnect";
            labels[FfbToggleId] = "FFB";
            Action<string, Shape, float, float, float, float> add = (id, shape, x, y, bw, bh) =>
            {
                if (labels.ContainsKey(id))
                    targets.Add(new Target { Id = id, Label = labels[id], Shape = shape, Box = new RectangleF(x, y, bw, bh) });
            };

            // the buttons of the drawn rim (WheelArt): click targets lie over them
            foreach (var wb in WheelArt.Buttons)
            {
                if (!labels.ContainsKey(wb.Id)) continue;
                var path = WheelArt.PathOf(wb);
                using (var m = new Matrix()) { m.Translate(ImgX, ImgY); m.Scale(ImgScale, ImgScale); path.Transform(m); }
                var bb = path.GetBounds();
                PointF? badge = null;
                if (wb.Badge.HasValue) badge = new PointF(ImgX + wb.Badge.Value.X * ImgScale, ImgY + wb.Badge.Value.Y * ImgScale);
                targets.Add(new Target { Id = wb.Id, Label = labels[wb.Id], Shape = wb.Outline != null ? Shape.Paddle : Shape.Circle,
                                         Overlay = true, Path = path, Box = bb, TextBox = bb, BadgeCenter = badge });
            }
            // extra buttons of the emulated wheel (L4..R5, Plus, Minus, dial...)
            var extras = new[] { "abs_axis_27", "abs_axis_28", "abs_axis_29", "abs_axis_30", "abs_axis_31" }.Where(labels.ContainsKey).ToList();
            // the last row of the button box: Reconnect and FFB side by side
            float rh = 24, rgap = 6, half = (BoxRect.Width - 20 - rgap) / 2;
            add(ReconnectId, Shape.Pill, BoxRect.X + 10, BoxRect.Bottom - 8 - rh, half, rh);
            add(FfbToggleId, Shape.Pill, BoxRect.X + 10 + half + rgap, BoxRect.Bottom - 8 - rh, half, rh);
            // ... sit in a separate button box below the shifter
            if (extras.Count > 0)
            {
                int perRow = extras.Count <= 4 ? extras.Count : 3;
                int rows = (extras.Count + perRow - 1) / perRow;
                float gap = 6, ew = (BoxRect.Width - 20 - (perRow - 1) * gap) / perRow, eh = rows > 1 ? 20 : 24;
                float y0 = BoxRect.Y + 22;
                for (int i = 0; i < extras.Count; i++)
                {
                    int row = i / perRow, col = i % perRow;
                    int inRow = Math.Min(perRow, extras.Count - row * perRow);
                    float rowW = inRow * ew + (inRow - 1) * gap;
                    float x = BoxRect.X + (BoxRect.Width - rowW) / 2 + col * (ew + gap);
                    add(extras[i], Shape.Pill, x, y0 + row * (eh + gap), ew, eh);
                }
            }
            // H-shifter: 1 3 5 / 2 4 6 R
            float gx = 680, top = 120, bottom = 250, step = 52;
            add("abs_axis_20", Shape.Gear, gx, top, 36, 36);
            add("abs_axis_21", Shape.Gear, gx, bottom, 36, 36);
            add("abs_axis_22", Shape.Gear, gx + step, top, 36, 36);
            add("abs_axis_23", Shape.Gear, gx + step, bottom, 36, 36);
            add("abs_axis_24", Shape.Gear, gx + 2 * step, top, 36, 36);
            add("abs_axis_25", Shape.Gear, gx + 2 * step, bottom, 36, 36);
            add("abs_axis_26", Shape.Gear, gx + 3 * step, bottom, 36, 36);
            Invalidate();
        }

        // ---------- geometry ----------

        float scale, offX, offY;

        void ComputeLayout()
        {
            scale = Math.Min(Width / CanvasW, Height / CanvasH);
            offX = (Width - CanvasW * scale) / 2;
            offY = (Height - CanvasH * scale) / 2;
        }

        PointF ToCanvas(Point p) { return new PointF((p.X - offX) / scale, (p.Y - offY) / scale); }

        Target Hit(Point p)
        {
            ComputeLayout();
            var c = ToCanvas(p);
            // a little tolerance around small targets; paddles only where they are visible (outside the rim)
            return targets.FirstOrDefault(t => t.Shape != Shape.Paddle && RectangleF.Inflate(t.Box, 4, 4).Contains(c))
                ?? targets.FirstOrDefault(t => t.Shape == Shape.Paddle && t.Path.IsVisible(c));
        }

        // ---------- mouse ----------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var t = Hit(e.Location);
            string id = t == null ? null : t.Id;
            if (id != hover)
            {
                hover = id;
                Cursor = t != null ? Cursors.Hand : Cursors.Default;
                if (t != null)
                {
                    InputRef m;
                    string text = t.Label + (Mapping.TryGetValue(t.Id, out m) && m != null
                        ? " → " + m.DeviceName + (m.DeviceId > 0 ? " (" + (m.DeviceId + 1) + ")" : "") + ", button " + (m.Index + 1)
                        : " – not assigned");
                    tip.SetToolTip(this, text);
                }
                else tip.SetToolTip(this, "");
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = null; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            Focus();
            var t = Hit(e.Location);
            if (t == null) { if (e.Button == MouseButtons.Left && BackgroundClicked != null) BackgroundClicked(); }
            else if (e.Button == MouseButtons.Right) { if (TargetRightClicked != null) TargetRightClicked(t.Id, e.Location); }
            else if (e.Button == MouseButtons.Left) { if (TargetClicked != null) TargetClicked(t.Id); }
            base.OnMouseUp(e);
        }

        // ---------- painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            ComputeLayout();
            g.TranslateTransform(offX, offY);
            g.ScaleTransform(scale, scale);

            DrawRim(g);
            if (targets.Any(t => t.Shape == Shape.Gear)) DrawShifterGate(g);
            if (targets.Any(t => BoxIds.Contains(t.Id))) DrawButtonBox(g);
            foreach (var t in targets) DrawTarget(g, t);
        }

        void DrawRim(Graphics g)
        {
            var state = g.Save();
            g.TranslateTransform(ImgX, ImgY);
            g.ScaleTransform(ImgScale, ImgScale);
            WheelArt.Draw(g, true, 1.0, wheel == null ? "" : wheel.Type, null, Color.FromArgb(238, 241, 245));
            g.Restore(state);
        }

        void DrawButtonBox(Graphics g)
        {
            using (var p = Theme.Round(BoxRect, 12))
            using (var b = new SolidBrush(Grip))
            using (var pen = new Pen(BodyEdge, 2)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            using (var f = new Font("Segoe UI", 9f))
            using (var b = new SolidBrush(Theme.Muted))
                g.DrawString("Button box", f, b, BoxRect.X + 8, BoxRect.Y + 3);
        }

        void DrawShifterGate(Graphics g)
        {
            using (var p = Theme.Round(new RectangleF(658, 96, 206, 214), 14))
            using (var b = new SolidBrush(Grip))
            using (var pen = new Pen(BodyEdge, 2)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            using (var gate = new Pen(Color.FromArgb(80, 88, 100), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float mid = 203;
                g.DrawLine(gate, 698, mid, 854, mid);
                for (int i = 0; i < 4; i++)
                {
                    float x = 698 + i * 52;
                    g.DrawLine(gate, x, i == 3 ? mid : 138, x, 268);
                }
            }
            using (var f = new Font("Segoe UI", 9f))
            using (var b = new SolidBrush(Theme.Muted))
                g.DrawString("Shifter", f, b, 666, 286);
        }

        void DrawTarget(Graphics g, Target t)
        {
            InputRef mapped;
            bool isMapped = Mapping.TryGetValue(t.Id, out mapped) && mapped != null;
            bool active = Active.Contains(t.Id);
            bool selected = t.Id == SelectedTarget;
            bool hovered = t.Id == hover;

            Color fill = active ? Theme.Accent : hovered || (AwaitingClick && !selected) ? Color.FromArgb(78, 86, 101) : Key;
            Color outline = selected ? Theme.Warn : isMapped ? Theme.Accent : Color.FromArgb(92, 100, 114);
            float outlineWidth = selected ? 3f : isMapped ? 2f : 1.2f;
            var r = t.Box;

            if (t.Overlay)
            {
                // the button is on the picture: only show states on top of it
                using (var path = TargetPath(t))
                {
                    if (active || hovered || (AwaitingClick && !selected))
                        using (var b = new SolidBrush(active ? Color.FromArgb(150, Theme.Accent) : Color.FromArgb(60, 255, 255, 255)))
                            g.FillPath(b, path);
                    if (selected || isMapped)
                        using (var pen = new Pen(selected ? Theme.Warn : Theme.Accent, selected ? 3f : 2f))
                            g.DrawPath(pen, path);
                }
                DrawBadge(g, t, isMapped ? mapped : null, t.Shape == Shape.Paddle ? t.TextBox : r);
                return;
            }

            using (var path = TargetPath(t))
            using (var b = new LinearGradientBrush(RectangleF.Inflate(path.GetBounds(), 1, 1), ControlPaint.Light(fill, 0.25f), fill, 90f))
            using (var pen = new Pen(outline, outlineWidth))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }

            // symbol or text
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = Math.Min(r.Width, r.Height) * 0.28f;
            switch (t.Shape)
            {
                case Shape.Triangle:
                    using (var pen = new Pen(active ? Color.White : SymTriangle, 2.4f))
                        g.DrawPolygon(pen, new[] { new PointF(cx, cy - s), new PointF(cx + s, cy + s * 0.75f), new PointF(cx - s, cy + s * 0.75f) });
                    break;
                case Shape.CircleSym:
                    using (var pen = new Pen(active ? Color.White : SymCircle, 2.4f)) g.DrawEllipse(pen, cx - s, cy - s, 2 * s, 2 * s);
                    break;
                case Shape.Cross:
                    using (var pen = new Pen(active ? Color.White : SymCross, 2.4f))
                    { g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s); g.DrawLine(pen, cx - s, cy + s, cx + s, cy - s); }
                    break;
                case Shape.Square:
                    using (var pen = new Pen(active ? Color.White : SymSquare, 2.4f)) g.DrawRectangle(pen, cx - s, cy - s, 2 * s, 2 * s);
                    break;
                case Shape.ArrowUp: case Shape.ArrowDown: case Shape.ArrowLeft: case Shape.ArrowRight:
                    int dir = t.Shape == Shape.ArrowUp ? 0 : t.Shape == Shape.ArrowRight ? 1 : t.Shape == Shape.ArrowDown ? 2 : 3;
                    var pts = new[] { new PointF(0, -s * 0.8f), new PointF(s * 0.72f, s * 0.48f), new PointF(-s * 0.72f, s * 0.48f) };
                    using (var m = new Matrix()) { m.Translate(cx, cy); m.Rotate(dir * 90); m.TransformPoints(pts); }
                    using (var ab = new SolidBrush(Theme.Text)) g.FillPolygon(ab, pts);
                    break;
                default:
                    string text = t.Shape == Shape.Gear ? t.Label.Replace("Gear ", "").Replace("Reverse", "R") : t.Label;
                    float size = t.Shape == Shape.Gear ? 12f : text.Length > 6 ? 7f : 8.5f;
                    using (var f = new Font("Segoe UI", size, FontStyle.Bold))
                    using (var b = new SolidBrush(Theme.Text))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        var box = t.Shape == Shape.Paddle ? t.TextBox : r;
                        g.DrawString(text, f, b, box, sf);
                    }
                    break;
            }

            DrawBadge(g, t, isMapped ? mapped : null, r);
        }

        static void DrawBadge(Graphics g, Target t, InputRef mapped, RectangleF r)
        {
            if (mapped == null) return;
            string n = (mapped.Index + 1).ToString();
            using (var f = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            {
                var sz = g.MeasureString(n, f);
                float bw = Math.Max(17, sz.Width + 6), bh = 16;
                var badge = t.BadgeCenter.HasValue
                    ? new RectangleF(t.BadgeCenter.Value.X - bw / 2, t.BadgeCenter.Value.Y - bh / 2, bw, bh)
                    : new RectangleF(r.Right - bw * 0.6f, r.Y - bh * 0.55f, bw, bh);
                using (var p = Theme.Round(badge, bh / 2))
                using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
                using (var b = new SolidBrush(Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(n, f, b, badge, sf);
            }
        }

        GraphicsPath TargetPath(Target t)
        {
            var r = t.Box;
            var p = new GraphicsPath();
            switch (t.Shape)
            {
                case Shape.Circle: case Shape.Triangle: case Shape.CircleSym: case Shape.Cross: case Shape.Square: case Shape.Gear:
                    p.AddEllipse(r); break;
                case Shape.Pill:
                    p.Dispose(); return Theme.Round(r, r.Height / 2);
                case Shape.Paddle:
                    p.Dispose(); return (GraphicsPath)t.Path.Clone();
                case Shape.ArrowUp: case Shape.ArrowDown: case Shape.ArrowLeft: case Shape.ArrowRight:
                    p.AddEllipse(r); break;
            }
            return p;
        }

        protected override void OnResize(EventArgs e) { Invalidate(); base.OnResize(e); }
    }
}
