using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GimxCockpit.UI
{
    /// <summary>
    /// The formula rim of WheelArt, turned by the given angle. The rev LEDs show how far the wheel is
    /// turned, the screen shows a value. PlayStation mode: buttons with symbols, pressed buttons light up;
    /// plain mode: the same rim without symbols.
    /// </summary>
    class RimGauge : Control
    {
        public bool PlayStation;
        public double AngleDegrees;
        public bool HasValue;
        public bool AtLock;
        public double LockFraction;      // 0..1, lights the LED row
        public string DisplayBig = "";   // big text on the screen
        public string DisplaySmall = ""; // small caption on the screen
        public string Subtitle = "";

        // PlayStation buttons GIMX sends right now (GIMX status names: cross, l1, select, ...)
        readonly HashSet<string> pressed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public RimGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void Set(double? angle, double lockFraction, bool atLock, string big, string small, string subtitle)
        {
            bool has = angle.HasValue; double a = angle ?? 0;
            if (has == HasValue && Math.Abs(a - AngleDegrees) < 0.2 && Math.Abs(lockFraction - LockFraction) < 0.01 && atLock == AtLock
                && big == DisplayBig && small == DisplaySmall && subtitle == Subtitle) return;
            HasValue = has; AngleDegrees = a; LockFraction = lockFraction; AtLock = atLock;
            DisplayBig = big; DisplaySmall = small; Subtitle = subtitle;
            Invalidate();
        }

        public void SetPressed(IEnumerable<string> names)
        {
            var now = new HashSet<string>(names ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (now.SetEquals(pressed)) return;
            pressed.Clear(); pressed.UnionWith(now);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            // the rim turns: it needs a circle as wide as its diagonal; room below for the angle and the caption
            float diag = (float)Math.Sqrt(WheelArt.W * WheelArt.W + WheelArt.H * WheelArt.H);
            float avail = Math.Min(Width, Height - 56);
            if (avail < 40) return;
            float scale = avail / diag;
            float cx = Width / 2f, cy = avail / 2f;
            float textY = avail + 2;

            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform((float)AngleDegrees);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-WheelArt.W / 2, -WheelArt.H / 2);
            WheelArt.Draw(g, PlayStation, HasValue ? LockFraction : 0, DisplayBig, DisplaySmall,
                          !HasValue ? Theme.Muted : AtLock ? Theme.Warn : Color.FromArgb(238, 241, 245));
            if (PlayStation) WheelArt.DrawPressed(g, pressed);
            g.Restore(state);

            string deg = HasValue ? ((int)Math.Round(AngleDegrees)).ToString() + "°" : "–";
            var sz = TextRenderer.MeasureText(deg, Theme.Big);
            TextRenderer.DrawText(g, deg, Theme.Big, new Point((int)(cx - sz.Width / 2), (int)textY), AtLock ? Theme.Warn : Theme.Text);
            // centred under the wheel; wraps onto a second line when the column is narrow
            TextRenderer.DrawText(g, Subtitle, Theme.Small, new Rectangle(2, (int)(textY + sz.Height), Width - 4, 34), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }
}
