using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GimxCockpit.UI
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(21, 24, 29);
        public static readonly Color Panel = Color.FromArgb(31, 35, 42);
        public static readonly Color PanelHi = Color.FromArgb(42, 47, 56);
        public static readonly Color Border = Color.FromArgb(55, 61, 71);
        public static readonly Color Text = Color.FromArgb(230, 232, 235);
        public static readonly Color Muted = Color.FromArgb(154, 163, 174);
        public static readonly Color Accent = Color.FromArgb(61, 139, 253);
        public static readonly Color Ok = Color.FromArgb(63, 185, 80);
        public static readonly Color Warn = Color.FromArgb(210, 153, 34);
        public static readonly Color Error = Color.FromArgb(248, 81, 73);

        public static readonly Font Body = new Font("Segoe UI", 9.75f);
        public static readonly Font Small = new Font("Segoe UI", 8.25f);
        public static readonly Font Bold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 15f, FontStyle.Bold);
        public static readonly Font Section = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font Big = new Font("Segoe UI", 22f, FontStyle.Bold);
        public static readonly Font Mono = new Font("Consolas", 9f);

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Dark styling for standard controls.</summary>
        public static void Style(Control c)
        {
            c.ForeColor = Text;
            c.Font = c.Font == null || c.Font.Size < 9 ? Body : c.Font;
            if (c is TextBox || c is ComboBox || c is NumericUpDown || c is ListBox || c is RichTextBox)
            {
                c.BackColor = PanelHi;
                var tb = c as TextBox; if (tb != null) tb.BorderStyle = BorderStyle.FixedSingle;
                var cb = c as ComboBox; if (cb != null) cb.FlatStyle = FlatStyle.Flat;
            }
            else if (c is CheckBox)
            {
                c.BackColor = Color.Transparent;
            }
        }

        public static Label MakeLabel(string text, Font font = null, Color? color = null)
        {
            return new Label { Text = text, UseMnemonic = false, AutoSize = true, Font = font ?? Body, ForeColor = color ?? Text, BackColor = Color.Transparent };
        }
    }
}
