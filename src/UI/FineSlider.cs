// Percent sliders that are easy to set exactly: 1 % per arrow key or mouse-wheel notch (Shift = 10 %),
// and a value box next to the slider to type the value (Enter) or step it with the arrow keys / mouse wheel.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GimxCockpit.UI
{
    static class FineSlider
    {
        /// <summary>
        /// Sets up the slider and returns a value box that stays in step with it. userChanged is called with the new
        /// value whenever the user changes it (slider, wheel, keys or value box), not when the program sets Value.
        /// </summary>
        public static TextBox Attach(FlatSlider tb, Action<int> userChanged)
        {
            tb.SmallChange = 1;
            tb.LargeChange = 10;
            var box = new TextBox
            {
                Width = 46, TextAlign = HorizontalAlignment.Right, BackColor = Theme.PanelHi, ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle, Font = Theme.Body, Text = tb.Value.ToString()
            };
            var tip = new ToolTip();
            tip.SetToolTip(tb, "Drag, or click it and use the arrow keys / mouse wheel: 1 % per step, with Shift 10 %");
            tip.SetToolTip(box, "Type a value and press Enter, or use the arrow keys / mouse wheel: 1 % per step, with Shift 10 %");

            Action<int> set = v =>
            {
                v = Math.Max(tb.Minimum, Math.Min(tb.Maximum, v));
                box.Text = v.ToString();
                if (v == tb.Value) return;
                tb.Value = v;
                if (userChanged != null) userChanged(v);
            };
            Func<int> step = () => (Control.ModifierKeys & Keys.Shift) != 0 ? 10 : 1;
            Action commit = () =>
            {
                int v;
                if (int.TryParse(box.Text.Trim().TrimEnd('%').Trim(), out v)) set(v); else box.Text = tb.Value.ToString();
            };

            tb.ValueChanged += (s, e) => { if (!box.Focused) box.Text = tb.Value.ToString(); };
            tb.Scroll += (s, e) => { box.Text = tb.Value.ToString(); if (userChanged != null) userChanged(tb.Value); };
            tb.MouseWheel += (s, e) =>
            {
                var h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;   // the page doesn't scroll while the slider has the focus
                set(tb.Value + Math.Sign(e.Delta) * step());
            };
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { commit(); box.SelectAll(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Up) { commit(); set(tb.Value + step()); box.SelectAll(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down) { commit(); set(tb.Value - step()); box.SelectAll(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { box.Text = tb.Value.ToString(); box.SelectAll(); e.SuppressKeyPress = true; }
            };
            box.MouseWheel += (s, e) =>
            {
                var h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;
                set(tb.Value + Math.Sign(e.Delta) * step());
            };
            box.Leave += (s, e) => commit();
            box.Enter += (s, e) => box.BeginInvoke(new Action(box.SelectAll));
            return box;
        }
    }
}
