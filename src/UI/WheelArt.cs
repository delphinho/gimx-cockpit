using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace GimxCockpit.UI
{
    /// <summary>
    /// The formula rim (vector drawing, rendered to assets/wheel_ps.png and assets/wheel_plain.png, embedded).
    /// Everything here is in picture coordinates (1310 x 736); callers set the transform.
    /// The rev LEDs and the screen text are drawn by the app, the buttons' positions are shared
    /// by the Profile page (click targets) and the Drive page (pressed buttons).
    /// </summary>
    static class WheelArt
    {
        public const float W = 1310, H = 736;

        public sealed class Button
        {
            public string Id;        // GIMX profile id (abs_axis_n) or WheelMapControl.PsComboId
            public string Status;    // name in the GIMX status line (cross, l1, select, ...)
            public float X, Y, R;    // round buttons
            public PointF[] Outline; // paddles, d-pad arms
            public PointF? Badge;    // where the number badge goes, if not at the top right
        }

        // d-pad (right below the cross button): one arm per direction, as drawn (scale 1.25)
        const float DpadX = 925, DpadY = 348, DpadScale = 1.25f;
        static PointF[] DpadArm(int quarter)
        {
            var arm = new[] { new PointF(0, -7), new PointF(12, -19), new PointF(12, -40), new PointF(-12, -40), new PointF(-12, -19) };
            return arm.Select(p =>
            {
                float x = p.X * DpadScale, y = p.Y * DpadScale;
                for (int i = 0; i < quarter; i++) { float t = x; x = -y; y = t; }   // turn by 90° clockwise
                return new PointF(DpadX + x, DpadY + y);
            }).ToArray();
        }
        static PointF DpadBadge(int quarter)
        {
            float d = 40 * DpadScale + 16;
            float x = 0, y = -d;
            for (int i = 0; i < quarter; i++) { float t = x; x = -y; y = t; }
            return new PointF(DpadX + x, DpadY + y);
        }

        static readonly PointF[] PaddleLeft =
        {
            new PointF(250, 205), new PointF(270, 190), new PointF(300, 186), new PointF(318, 196), new PointF(338, 228),
            new PointF(344, 300), new PointF(320, 314), new PointF(290, 316), new PointF(262, 312), new PointF(248, 280), new PointF(246, 240)
        };

        public static readonly Button[] Buttons =
        {
            new Button { Id = "abs_axis_11", Status = "l1", Outline = PaddleLeft },
            new Button { Id = "abs_axis_12", Status = "r1", Outline = PaddleLeft.Select(p => new PointF(W - p.X, p.Y)).ToArray() },
            new Button { Id = "abs_axis_13", Status = "l2", X = 237, Y = 128, R = 26 },
            new Button { Id = "abs_axis_15", Status = "l3", X = 316, Y = 116, R = 26 },
            new Button { Id = "abs_axis_14", Status = "r2", X = 396, Y = 106, R = 26 },
            new Button { Id = "abs_axis_10", Status = "square", X = 943, Y = 113, R = 27 },
            new Button { Id = "abs_axis_7", Status = "triangle", X = 1021, Y = 125, R = 27 },
            new Button { Id = "abs_axis_8", Status = "circle", X = 1098, Y = 143, R = 27 },
            new Button { Id = "abs_axis_16", Status = "r3", X = 483, Y = 283, R = 28 },
            new Button { Id = "abs_axis_9", Status = "cross", X = 853, Y = 288, R = 28 },
            new Button { Id = "abs_axis_3", Status = "up", Outline = DpadArm(0), Badge = DpadBadge(0) },
            new Button { Id = "abs_axis_4", Status = "right", Outline = DpadArm(1), Badge = DpadBadge(1) },
            new Button { Id = "abs_axis_5", Status = "down", Outline = DpadArm(2), Badge = DpadBadge(2) },
            new Button { Id = "abs_axis_6", Status = "left", Outline = DpadArm(3), Badge = DpadBadge(3) },
            new Button { Id = "abs_axis_0", Status = "select", X = 601, Y = 515, R = 25 },
            new Button { Id = "abs_axis_1", Status = "start", X = 723, Y = 518, R = 25 },
            new Button { Id = "abs_axis_2", Status = "ps", X = 660, Y = 465, R = 25 },
            new Button { Id = WheelMapControl.PsComboId, Status = null, X = 660, Y = 465, R = 25 },
        };

        /// <summary>Outline of a button in picture coordinates.</summary>
        public static GraphicsPath PathOf(Button b)
        {
            var p = new GraphicsPath();
            if (b.Outline != null) p.AddPolygon(b.Outline);
            else p.AddEllipse(b.X - b.R, b.Y - b.R, 2 * b.R, 2 * b.R);
            return p;
        }

        static Image ps, plain;
        public static Image Picture(bool playStation)
        {
            if (playStation) return ps ?? (ps = Load("GimxCockpit.wheel_ps.png"));
            return plain ?? (plain = Load("GimxCockpit.wheel_plain.png"));
        }

        static Image Load(string name)
        {
            using (var st = typeof(WheelArt).Assembly.GetManifestResourceStream(name))
                return st == null ? null : new Bitmap(st);
        }

        static readonly Color[] LedColors =
        {
            Color.FromArgb(46, 204, 113), Color.FromArgb(46, 204, 113), Color.FromArgb(46, 204, 113),
            Color.FromArgb(241, 196, 15), Color.FromArgb(241, 196, 15), Color.FromArgb(241, 196, 15),
            Color.FromArgb(255, 77, 77), Color.FromArgb(255, 77, 77), Color.FromArgb(77, 141, 255)
        };

        /// <summary>Picture, lit rev LEDs (0..1) and the screen text.</summary>
        public static void Draw(Graphics g, bool playStation, double ledFraction, string big, string small, Color bigColor)
        {
            var img = Picture(playStation);
            if (img != null)
            {
                var mode = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(img, new RectangleF(0, 0, W, H));
                g.InterpolationMode = mode;
            }
            int lit = (int)Math.Round(Math.Max(0, Math.Min(1, ledFraction)) * LedColors.Length);
            for (int i = 0; i < lit; i++)
            {
                float x = 548 + i * 28;
                using (var b = new SolidBrush(Color.FromArgb(70, LedColors[i]))) g.FillEllipse(b, x - 10, 82, 20, 20);
                using (var b = new SolidBrush(LedColors[i])) g.FillEllipse(b, x - 6, 86, 12, 12);
                using (var b = new SolidBrush(Color.FromArgb(150, 255, 255, 255))) g.FillEllipse(b, x - 4, 88, 4, 4);
            }
            var screen = new RectangleF(572, 128, 196, 88);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                bool two = !string.IsNullOrEmpty(small);
                if (!string.IsNullOrEmpty(big))
                    using (var f = new Font("Segoe UI", 30f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var b = new SolidBrush(bigColor))
                        g.DrawString(big, f, b, new RectangleF(screen.X, screen.Y + (two ? 4 : 0), screen.Width, two ? 52 : screen.Height), sf);
                if (two)
                    using (var f = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var b = new SolidBrush(Color.FromArgb(130, 200, 255)))
                        g.DrawString(small, f, b, new RectangleF(screen.X, screen.Y + 54, screen.Width, 26), sf);
            }
        }

        /// <summary>Light up the buttons whose status names are given (Drive page).</summary>
        public static void DrawPressed(Graphics g, ICollection<string> pressedStatusNames)
        {
            if (pressedStatusNames == null || pressedStatusNames.Count == 0) return;
            foreach (var b in Buttons)
            {
                if (b.Status == null || !pressedStatusNames.Contains(b.Status)) continue;
                using (var p = PathOf(b))
                using (var br = new SolidBrush(Color.FromArgb(150, Theme.Accent)))
                using (var pen = new Pen(Theme.Accent, 3f))
                { g.FillPath(br, p); g.DrawPath(pen, p); }
            }
        }
    }
}
