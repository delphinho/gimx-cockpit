using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>"Wheel LEDs": the LEDs and display of a Fanatec wheel on this PC, with a live picture of what it shows.</summary>
    sealed class LedsPage : UserControl
    {
        readonly AppState app;
        readonly Timer timer = new Timer { Interval = 40 };
        readonly LedWheelPreview preview = new LedWheelPreview { Dock = DockStyle.Fill };
        readonly Label ledState = new SmoothLabel { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Body, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        readonly FlatButton ledOrderBtn = new FlatButton("Which LED is which?") { Width = 180, Height = 34 };
        readonly FlatButton ledDefaultsBtn = new FlatButton("Default colours") { Width = 150, Height = 34 };
        sealed class LedRow { public string Key; public ToggleSwitch Check; public FlatButton Test; public List<Panel> Swatches = new List<Panel>(); }
        readonly List<LedRow> ledRows = new List<LedRow>();
        bool lastLedFound; string lastLedText, lastLedTest = "";

        public LedsPage(AppState state)
        {
            app = state;
            if (app.Telemetry == null) app.StartServices();
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(24, 8, 24, 16);

            var page = new ScrollPage();
            Controls.Add(page);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Back };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 8 * 58 + 70));
            page.Inner.Controls.Add(grid);
            page.ContentHeight = 70 + 8 * 58 + 70 + 8;

            // status and buttons
            var top = new Card { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(18, 10, 18, 10) };
            var topRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel }; topRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 192));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152));
            ledOrderBtn.Anchor = ledDefaultsBtn.Anchor = AnchorStyles.Right;
            topRow.Controls.Add(ledState, 0, 0); topRow.Controls.Add(ledOrderBtn, 1, 0); topRow.Controls.Add(ledDefaultsBtn, 2, 0);
            top.Controls.Add(topRow);
            grid.Controls.Add(top, 0, 0); grid.SetColumnSpan(top, 2);
            new ToolTip().SetToolTip(ledOrderBtn, "Lights the six side LEDs one after another");
            ledOrderBtn.Click += (s, e) => ToggleLedTest("order");
            ledDefaultsBtn.Click += (s, e) => { app.Settings.Leds.ResetColours(); app.Settings.Save(); RefreshLedSwatches(); };

            // live picture of the wheel
            var prevCard = new Card("Live  ·  what your wheel shows") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            var prevBody = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            prevBody.Controls.Add(preview);
            prevBody.Controls.Add(new SmoothLabel { Text = "Press ▶ next to an effect to see it here and on the wheel. The picture works without a wheel, too.",
                                              Dock = DockStyle.Bottom, Height = 40, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false });
            prevCard.Controls.Add(prevBody);
            grid.Controls.Add(prevCard, 0, 1);

            // the effects
            var effCard = new Card("Effects") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 0) };
            var list = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, BackColor = Theme.Panel };
            for (int i = 0; i < 8; i++) list.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            list.Controls.Add(LedEffectRow("rev", "Shift lights", "Top LEDs", new[] { "rev1", "rev2", "rev3", "revlimit" }), 0, 0);
            list.Controls.Add(LedEffectRow("lock", "Lock-up", "Side LEDs · 1–3 from the bottom", new[] { "lock" }), 0, 1);
            list.Controls.Add(LedEffectRow("spin", "Wheelspin", "Side LEDs · the stronger one wins", new[] { "spin" }), 0, 2);
            list.Controls.Add(LedEffectRow("fuel", "Fuel warning", "Bottom LEDs · < 3 laps / < 2 laps", new[] { "fuel_warn", "fuel_low" }), 0, 3);
            list.Controls.Add(LedEffectRow("lastlap", "Last lap", "Side LEDs · 3 s", new[] { "lastlap" }), 0, 4);
            list.Controls.Add(LedEffectRow("finish", "Finish", "Side LEDs · checkered", new[] { "finish" }), 0, 5);
            list.Controls.Add(LedEffectRow("laptime", "Lap time", "Best / close / slower", new[] { "lap_best", "lap_close", "lap_slow" }), 0, 6);
            list.Controls.Add(LedEffectRow("gear", "Gear on the display", "R · N · 1–8", new string[0]), 0, 7);
            effCard.Controls.Add(list);
            grid.Controls.Add(effCard, 1, 1);

            timer.Tick += (s, e) => { preview.Set(app.Telemetry.PreviewRev, app.Telemetry.PreviewSide, app.Telemetry.PreviewDisplay); UpdateLedUi(); };
            VisibleChanged += (s, e) => { if (Visible) { lastLedText = null; timer.Start(); } else timer.Stop(); };
        }

        // one LED effect: on/off, its colours (click to change), its extra setting, and a test button
        Control LedEffectRow(string key, string name, string where, string[] colourKeys)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Theme.Panel, Margin = new Padding(0) }; row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46));
            var r = new LedRow { Key = key };
            r.Check = new ToggleSwitch { Text = "", Width = 46, Height = 30, Anchor = AnchorStyles.Left, Checked = LedEffectOn(key) };
            r.Check.CheckedChanged += (s, e) =>
            {
                if (key == "rev") app.Settings.WheelShiftLights = r.Check.Checked;
                else if (key == "gear") app.Settings.Leds.Gear = r.Check.Checked;
                else app.Settings.Leds.SetOn(key, r.Check.Checked);
                app.Settings.Save();
                lastLedText = null; UpdateLedUi();
            };
            var text = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            text.Controls.Add(new SmoothLabel { Text = where, Dock = DockStyle.Top, Height = 18, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false });
            text.Controls.Add(new SmoothLabel { Text = name, Dock = DockStyle.Top, Height = 24, Font = Theme.Bold, ForeColor = Theme.Text, UseMnemonic = false, Padding = new Padding(0, 6, 0, 0) });
            var swatches = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(0, 14, 0, 0) };
            var tip = new ToolTip();
            foreach (var ck in colourKeys)
            {
                string colourKey = ck;
                var sw = new Panel { Width = 26, Height = 26, Margin = new Padding(0, 0, 5, 0), Cursor = Cursors.Hand, Tag = colourKey };
                sw.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var b = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(b, sw.ClientRectangle);
                    using (var p = Theme.Round(new RectangleF(1, 1, sw.Width - 3, sw.Height - 3), 7)) { int rgb = app.Settings.Leds.Colour(colourKey); using (var b = new SolidBrush(Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF))) e.Graphics.FillPath(b, p); using (var pen = new Pen(Color.FromArgb(58, 63, 75))) e.Graphics.DrawPath(pen, p); }
                };
                tip.SetToolTip(sw, "Click to choose the colour");
                sw.Click += (s, e) => PickLedColour(key, colourKey);
                r.Swatches.Add(sw);
                swatches.Controls.Add(sw);
            }
            var extra = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(0, 14, 0, 0) };
            if (key == "rev")
            {
                var startPct = new NumericUpDown { Minimum = 50, Maximum = 98, DecimalPlaces = 0, Increment = 1, Width = 54, Margin = new Padding(0, 0, 4, 0),
                                                   Value = (decimal)Math.Max(50, Math.Min(98, app.Settings.Leds.ShiftStartPercent)) };
                Theme.Style(startPct);
                tip.SetToolTip(startPct, "The LEDs start at this % of the rpm where GT7 flashes its shift light; all blink from there on");
                startPct.ValueChanged += (s, e) => { app.Settings.Leds.ShiftStartPercent = (double)startPct.Value; app.Settings.Save(); };
                extra.Controls.Add(startPct);
                extra.Controls.Add(new SmoothLabel { Text = "% start", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 5, 0, 0) });
            }
            if (key == "laptime")
            {
                var close = new NumericUpDown { Minimum = 0, Maximum = 5, DecimalPlaces = 1, Increment = 0.1m, Width = 54, Margin = new Padding(0, 0, 4, 0),
                                                Value = (decimal)Math.Max(0, Math.Min(5, app.Settings.Leds.LapCloseSeconds)) };
                Theme.Style(close);
                tip.SetToolTip(close, "\"Close\" (yellow) = at most this many seconds slower than your best lap");
                close.ValueChanged += (s, e) => { app.Settings.Leds.LapCloseSeconds = (double)close.Value; app.Settings.Save(); };
                extra.Controls.Add(close);
                extra.Controls.Add(new SmoothLabel { Text = "s = close", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 5, 0, 0) });
            }
            r.Test = new FlatButton("▶") { Width = 40, Height = 36, Anchor = AnchorStyles.Right };
            tip.SetToolTip(r.Test, "Show this effect on the wheel for a few seconds");
            r.Test.Click += (s, e) => ToggleLedTest(key);
            row.Controls.Add(r.Check, 0, 0); row.Controls.Add(text, 1, 0); row.Controls.Add(swatches, 2, 0); row.Controls.Add(extra, 3, 0); row.Controls.Add(r.Test, 4, 0);
            row.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1); };
            ledRows.Add(r);
            RefreshLedSwatches();
            return row;
        }

        bool LedEffectOn(string key)
        {
            return key == "rev" ? app.Settings.WheelShiftLights : key == "gear" ? app.Settings.Leds.Gear : app.Settings.Leds.On(key);
        }

        void ToggleLedTest(string key)
        {
            if (app.Telemetry.LedTest == key) app.Telemetry.StopLedTest(); else app.Telemetry.StartLedTest(key);
            lastLedText = null; UpdateLedUi();
        }

        void PickLedColour(string effect, string colourKey)
        {
            int rgb = app.Settings.Leds.Colour(colourKey);
            using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF) })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                app.Settings.Leds.SetColour(colourKey, (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B);
            }
            app.Settings.Save();
            RefreshLedSwatches();
            app.Telemetry.StartLedTest(effect);   // show the new colour on the wheel (and the picture)
        }

        void RefreshLedSwatches()
        {
            foreach (var r in ledRows)
                foreach (var sw in r.Swatches) sw.Invalidate();
        }

        void UpdateLedUi()
        {
            var st = app.Settings;
            bool on = st.WheelShiftLights || st.Leds.AnySideOn || st.Leds.Gear, found = app.Telemetry.LedFound;
            string text = !on ? "All LED effects are off: GIMX Cockpit leaves the wheel's LEDs alone."
                : found ? "● " + app.Telemetry.LedDevice + (app.Telemetry.DisplayFound ? " with display" : "") + " found.  Close the Fanatec App while driving: it controls the LEDs too."
                : "No Fanatec wheel found. Plug in its USB cable; GIMX Cockpit looks for it every few seconds. Only Fanatec wheels are supported.";
            string test = app.Telemetry.LedTest ?? "";
            if (found == lastLedFound && text == lastLedText && test == lastLedTest) return;
            lastLedFound = found; lastLedText = text; lastLedTest = test;
            ledState.Text = text;
            ledState.ForeColor = on && found ? Theme.Ok : Theme.Muted;
            foreach (var r in ledRows)
            {
                r.Test.Enabled = LedEffectOn(r.Key);
                r.Test.Text = test == r.Key ? "■" : "▶";
                r.Test.Fill = test == r.Key ? Color.FromArgb(22, 101, 52) : Theme.PanelHi;
                r.Test.Invalidate();
            }
            ledOrderBtn.Text = test == "order" ? "■ Stop" : "Which LED is which?";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Stop();
            base.Dispose(disposing);
        }
    }
}
