using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GimxCockpit.UI
{
    static class Theme
    {
        // 2.0 look: graphite background, slightly lighter cards, blue accent
        public static readonly Color Back = Color.FromArgb(14, 16, 20);
        public static readonly Color Side = Color.FromArgb(19, 22, 28);       // side menu
        public static readonly Color Panel = Color.FromArgb(23, 26, 33);      // cards
        public static readonly Color PanelHi = Color.FromArgb(29, 33, 42);    // fields, buttons
        public static readonly Color Line = Color.FromArgb(34, 38, 47);       // card borders, dividers
        public static readonly Color Border = Color.FromArgb(42, 47, 58);     // tracks, field borders
        public static readonly Color Selected = Color.FromArgb(29, 37, 51);   // selected menu item, highlighted card
        public static readonly Color Text = Color.FromArgb(232, 234, 237);
        public static readonly Color Muted = Color.FromArgb(163, 172, 185);
        public static readonly Color Accent = Color.FromArgb(61, 139, 253);
        public static readonly Color Ok = Color.FromArgb(74, 222, 128);
        public static readonly Color Warn = Color.FromArgb(250, 204, 21);
        public static readonly Color Error = Color.FromArgb(248, 113, 113);
        public static readonly Color Danger = Color.FromArgb(229, 72, 77);    // Stop button

        public static readonly Font Body = new Font("Segoe UI", 9.75f);
        public static readonly Font Small = new Font("Segoe UI", 8.25f);
        public static readonly Font Bold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 15f, FontStyle.Bold);
        public static readonly Font Section = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font Big = new Font("Segoe UI", 22f, FontStyle.Bold);
        public static readonly Font Mono = new Font("Consolas", 9f);
        public static readonly Font Cap = new Font("Segoe UI", 8.25f, FontStyle.Bold);           // card headings, in capitals
        public static readonly Font PageTitle = new Font("Segoe UI", 17f, FontStyle.Bold);
        public static readonly Font Number = new Font("Consolas", 30f, FontStyle.Bold);           // big live numbers
        public static readonly Font NumberSmall = new Font("Consolas", 15f, FontStyle.Bold);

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
            return new SmoothLabel { Text = text, UseMnemonic = false, AutoSize = true, Font = font ?? Body, ForeColor = color ?? Text, BackColor = Color.Transparent };
        }
    }
}
