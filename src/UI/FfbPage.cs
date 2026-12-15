using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// "GT7 FFB": the force-feedback effects GIMX Cockpit adds from GT7's telemetry. On/off, a test, the car whose
    /// settings are shown (Gr.1-Gr.4 cars can have their own), the overall strength and one strength per effect.
    /// </summary>
    sealed class FfbPage : UserControl
    {
        readonly AppState app;
        readonly TelemetryReceiver rx;
        readonly Timer timer = new Timer { Interval = 50 };
        readonly ScrollPage page = new ScrollPage();
        readonly TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 5, BackColor = Theme.Back };

        readonly ToggleSwitch ffbSwitch = new ToggleSwitch { Text = "Telemetry effects", Font = Theme.Section, Width = 230, Height = 34 };
        readonly FlatButton ffbTestBtn = new FlatButton("● Test vibration") { Width = 160, Height = 34 };
        readonly Label ffbState = new SmoothLabel { AutoSize = false, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        bool lastFfbEnabled, lastFfbTest, syncing;

        // car
        int carId;                    // car whose settings are shown: the one driven, or one picked by hand; 0 = standard settings
        int drivenCar;                // GT7 car being driven (or last driven); 0 = none yet
        sealed class CarChoice { public int Id; public string Text; public override string ToString() { return Text; } }
        readonly ComboBox carPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, MaxDropDownItems = 20 };
        bool fillingPick;
        readonly Label carBadge = new SmoothLabel { AutoSize = true, Font = Theme.Bold, Padding = new Padding(6, 2, 6, 2), UseMnemonic = false };
        readonly Label carStatus = new SmoothLabel { AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Muted, UseMnemonic = false };
        readonly Label carHint = new SmoothLabel { AutoSize = false, Height = 36, Width = 400, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false };
        readonly FlatButton carReset = new FlatButton("Reset to standard") { Width = 160, Height = 32 };
        readonly ToggleSwitch perCar = new ToggleSwitch { Text = "Remember settings per car (Gr.1–Gr.4)", AutoSize = true };
        readonly ToggleSwitch alsoStd = new ToggleSwitch { Text = "Also change my standard settings", AutoSize = true };
        string carPickKey;

        // strengths
        readonly FlatSlider strength = new FlatSlider { Minimum = 0, Maximum = 100, Height = 30 };
        TextBox strengthNum;
        readonly FlatSlider gameStrength = new FlatSlider { Minimum = 25, Maximum = 150, Mark = 100, Height = 30 };
        TextBox gameNum;
        readonly Label gameNow = new SmoothLabel { AutoSize = true, Font = Theme.Small, ForeColor = Color.FromArgb(169, 184, 208), UseMnemonic = false, Margin = new Padding(0, 0, 0, 12) };
        sealed class TuningRow { public string Key; public FlatSlider Slider; public TextBox Pct; public FlatButton Test; public BarMeter Live; }
        readonly List<TuningRow> tuningRows = new List<TuningRow>();
        static readonly string[,] EffectDefs = {
            { "engine", "Engine vibration", "Rumble with the revs" }, { "rev", "Rev limit", "Buzz at the limiter" },
            { "spin", "Wheelspin", "Driven wheels spinning" }, { "lock", "Lock-up", "Wheels locking on the brakes" },
            { "kerb", "Kerb / bump", "Kerbs and bumps" }, { "shift", "Shift", "Kick on a gear change" },
            { "impact", "Impact", "Hitting a wall or a car" } };

        // cars with their own settings
        readonly Card savedCard = new Card("Cars with their own settings") { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        readonly FlowLayoutPanel savedList = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
        string savedListKey;

        public FfbPage(AppState state)
        {
            app = state;
            if (app.Telemetry == null) app.StartServices();
            rx = app.Telemetry.Rx;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(24, 8, 24, 16);
            Controls.Add(page);
            for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 4 * 92));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            page.Inner.Controls.Add(grid);

            // on/off and test
            var top = new Card { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(18, 10, 18, 10) };
            var topRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Panel }; topRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ffbSwitch.Anchor = AnchorStyles.Left; ffbTestBtn.Anchor = AnchorStyles.Left;
            topRow.Controls.Add(ffbSwitch, 0, 0); topRow.Controls.Add(ffbTestBtn, 1, 0); topRow.Controls.Add(ffbState, 2, 0);
            top.Controls.Add(topRow);
            grid.Controls.Add(top, 0, 0); grid.SetColumnSpan(top, 3);
            ffbSwitch.CheckedChanged += (s, e) =>
            {
                if (syncing) return;
                app.Telemetry.FfbEnabled = ffbSwitch.Checked;
                if (app.Telemetry.FfbEnabled) app.Telemetry.FfbTest = false;
                UpdateFfbUi();
            };
            ffbTestBtn.Click += (s, e) => ToggleFfbTest();

            // car
            var carCard = new Card("Settings for") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 10) };
            var carGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel }; carGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            carGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55)); carGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            var left = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
            Theme.Style(carPick); carPick.Margin = new Padding(0, 0, 0, 12);
            left.Controls.Add(carPick);
            var badgeRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 6) };
            carBadge.Margin = new Padding(0, 0, 10, 0); carStatus.Margin = new Padding(0, 2, 0, 0);
            badgeRow.Controls.Add(carBadge); badgeRow.Controls.Add(carStatus);
            left.Controls.Add(badgeRow);
            left.Controls.Add(carHint);
            left.Resize += (s, e) => { carPick.Width = Math.Max(200, left.ClientSize.Width - 10); carHint.Width = carPick.Width; };
            var right = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(10, 0, 0, 0) };
            perCar.Margin = alsoStd.Margin = new Padding(0, 0, 0, 10);
            right.Controls.Add(perCar); right.Controls.Add(alsoStd); right.Controls.Add(carReset);
            carGrid.Controls.Add(left, 0, 0); carGrid.Controls.Add(right, 1, 0);
            carCard.Controls.Add(carGrid);
            grid.Controls.Add(carCard, 0, 1); grid.SetColumnSpan(carCard, 2);
            new ToolTip().SetToolTip(carPick, "Choose the standard settings or a Gr.1–Gr.4 car to change its settings, also when GT7 isn't running. A car you start driving is chosen automatically.");
            carPick.SelectedIndexChanged += (s, e) =>
            {
                if (fillingPick) return;
                var c = carPick.SelectedItem as CarChoice;
                if (c == null || c.Id == carId) return;
                carId = c.Id; RefreshCar();
            };
            perCar.Checked = app.Settings.PerCarFfb;
            perCar.CheckedChanged += (s, e) => { app.Settings.PerCarFfb = perCar.Checked; app.Settings.Save(); RefreshCar(); };
            alsoStd.Checked = app.Settings.AlsoChangeStandard;
            alsoStd.CheckedChanged += (s, e) => { app.Settings.AlsoChangeStandard = alsoStd.Checked; app.Settings.Save(); RefreshCar(); };
            carReset.Click += (s, e) => { app.Settings.ForgetCar(carId); app.Settings.Save(); RefreshCar(); };

            // strengths: GT7's own force feedback, and the telemetry effects
            var strCard = new Card("Strength") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 10), Fill = Theme.Selected, Outline = Color.FromArgb(44, 74, 122), HeadingColor = Color.FromArgb(169, 198, 245) };
            var strFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Selected };
            Func<string, Label> caption = text => new SmoothLabel { Text = text, AutoSize = true, Font = Theme.Bold, ForeColor = Theme.Text, UseMnemonic = false, Margin = new Padding(0, 0, 0, 0) };
            Func<FlatSlider, TextBox, FlowLayoutPanel> sliderRow = (sl, num) =>
            {
                var r = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Selected, Margin = new Padding(0, 2, 0, 2) };
                sl.Margin = new Padding(0, 2, 8, 0); num.Margin = new Padding(0, 4, 0, 0);
                r.Controls.Add(sl); r.Controls.Add(num);
                r.Controls.Add(new SmoothLabel { Text = "%", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(3, 8, 0, 0) });
                return r;
            };
            gameNum = FineSlider.Attach(gameStrength, v => ChangeTuning("game", v / 100.0));
            strengthNum = FineSlider.Attach(strength, v => ChangeTuning("strength", v / 100.0));
            strFlow.Controls.Add(caption("GT7 force feedback"));
            strFlow.Controls.Add(sliderRow(gameStrength, gameNum));
            strFlow.Controls.Add(gameNow);
            strFlow.Controls.Add(caption("Telemetry effects"));
            strFlow.Controls.Add(sliderRow(strength, strengthNum));
            strFlow.Controls.Add(new SmoothLabel { Text = "Scales every effect. Your wheel base's own strength counts too.",
                                             AutoSize = false, Width = 300, Height = 34, ForeColor = Color.FromArgb(169, 184, 208), Font = Theme.Small, UseMnemonic = false });
            strFlow.Resize += (s, e) => { strength.Width = gameStrength.Width = Math.Max(80, strFlow.ClientSize.Width - 80); };
            new ToolTip().SetToolTip(gameStrength, "The force GT7 sends, for this car: 100 % = as the game sends it. Changes live, no GIMX restart. Above 100 % the strongest forces are cut off.");
            strCard.Controls.Add(strFlow);
            grid.Controls.Add(strCard, 2, 1);

            // effects
            var effHead = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
            effHead.Controls.Add(new SmoothLabel { Text = "Arrow keys or mouse wheel: 1 %  ·  with Shift: 10 %  ·  0 % switches an effect off", Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight });
            effHead.Controls.Add(new SmoothLabel { Text = "Effects", Dock = DockStyle.Left, Width = 200, Font = Theme.Section, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft });
            grid.Controls.Add(effHead, 0, 2); grid.SetColumnSpan(effHead, 3);
            var effGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, BackColor = Theme.Back, Margin = new Padding(0) };
            effGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); effGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < 4; i++) effGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            for (int i = 0; i < EffectDefs.GetLength(0); i++)
                effGrid.Controls.Add(EffectTile(EffectDefs[i, 0], EffectDefs[i, 1], EffectDefs[i, 2], i % 2 == 0), i % 2, i / 2);
            grid.Controls.Add(effGrid, 0, 3); grid.SetColumnSpan(effGrid, 3);

            // cars with their own settings
            savedCard.Controls.Add(savedList);
            grid.Controls.Add(savedCard, 0, 4); grid.SetColumnSpan(savedCard, 3);

            RefreshCar();
            UpdateFfbUi();
            timer.Tick += (s, e) => Tick();
            VisibleChanged += (s, e) =>
            {
                if (Visible) timer.Start();
                else { timer.Stop(); app.Telemetry.FfbTest = false; app.Telemetry.StopEffectTest(); UpdateEffectTestUi(); UpdateFfbUi(); }
            };
            page.Resize += (s, e) => LayoutSaved();
        }

        // one effect: name, what it is, how strong it is right now, its slider, value and test button
        Control EffectTile(string key, string name, string what, bool leftCol)
        {
            var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(leftCol ? 0 : 7, 0, leftCol ? 7 : 0, 12), Padding = new Padding(16, 12, 14, 12) };
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Theme.Panel }; row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
            var info = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            var live = new BarMeter { Compact = true, CaptionWidth = 0, Caption = "", ValueText = "", Height = 10, Dock = DockStyle.Top, BarColor = Theme.Accent };
            info.Controls.Add(live);
            info.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 4, BackColor = Theme.Panel });
            info.Controls.Add(new SmoothLabel { Text = what, Dock = DockStyle.Top, Height = 18, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false });
            info.Controls.Add(new SmoothLabel { Text = name, Dock = DockStyle.Top, Height = 22, Font = Theme.Bold, ForeColor = Theme.Text, UseMnemonic = false });
            var slider = new FlatSlider { Minimum = 0, Maximum = 200, Mark = 100, Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 30 };
            var num = FineSlider.Attach(slider, v => ChangeTuning(key, v / 100.0));
            num.Anchor = AnchorStyles.Left;
            var test = new FlatButton("▶") { Width = 40, Height = 36, Anchor = AnchorStyles.Right };
            new ToolTip().SetToolTip(test, "Test this effect (GIMX must be running)");
            test.Click += (s, e) => ToggleEffectTest(key);
            row.Controls.Add(info, 0, 0); row.Controls.Add(slider, 1, 0); row.Controls.Add(num, 2, 0);
            row.Controls.Add(new SmoothLabel { Text = "%", AutoSize = true, ForeColor = Theme.Muted, Anchor = AnchorStyles.Left }, 3, 0);
            row.Controls.Add(test, 4, 0);
            card.Controls.Add(row);
            tuningRows.Add(new TuningRow { Key = key, Slider = slider, Pct = num, Test = test, Live = live });
            return card;
        }

        void UpdateFfbUi()
        {
            bool on = app.Telemetry.FfbEnabled;
            syncing = true; ffbSwitch.Checked = on; syncing = false;
            ffbSwitch.Text = on ? "Telemetry effects ON" : "Telemetry effects OFF";
            ffbTestBtn.Text = app.Telemetry.FfbTest ? "■ Stop test" : "● Test vibration";
            string hint = app.Settings.FfbToggleButton == null
                ? "  Tip: assign a wheel button for this in Settings › Buttons."
                : "  Your assigned wheel button switches it on the wheel too.";
            if (app.Telemetry.FfbTest) { ffbState.ForeColor = Theme.Ok; ffbState.Text = "Test vibration ON: a fixed gentle rumble is sent to the wheel (to check the connection)."; }
            else if (on) { ffbState.ForeColor = Theme.Ok; ffbState.Text = "Engine, kerbs, lock-up, wheelspin, shifts and impacts are added to the steering force while you drive. They pause in menus." + hint; }
            else { ffbState.ForeColor = Theme.Muted; ffbState.Text = "Only the plain steering force from GT7 reaches the wheel. Switch on to feel engine, kerbs, lock-up, wheelspin, shifts and impacts." + hint; }
        }

        void ToggleFfbTest()
        {
            app.Telemetry.StopEffectTest();
            app.Telemetry.FfbTest = !app.Telemetry.FfbTest;
            UpdateFfbUi();
        }

        void ToggleEffectTest(string key)
        {
            if (app.Telemetry.TestEffect == key) { app.Telemetry.StopEffectTest(); UpdateEffectTestUi(); return; }
            app.Telemetry.FfbTest = false;
            app.Telemetry.StartEffectTest(key);
            UpdateEffectTestUi();
            if (!app.GimxRunning) { ffbState.ForeColor = Theme.Warn; ffbState.Text = "GIMX is not running: start it (top right) to feel the test on your wheel."; }
        }

        string lastTestShown = "";
        void UpdateEffectTestUi()
        {
            string te = app.Telemetry.TestEffect ?? "";
            if (te == lastTestShown) return;
            if (te.Length == 0) UpdateFfbUi();
            lastTestShown = te;
            foreach (var r in tuningRows)
            {
                bool on = r.Key == te;
                r.Test.Text = on ? "■" : "▶";
                r.Test.Fill = on ? Color.FromArgb(22, 101, 52) : Theme.PanelHi;
                r.Test.Invalidate();
            }
        }

        void ChangeTuning(string key, double value)
        {
            app.Settings.SetTuning(carId, key, value);
            app.Settings.Save();
            RefreshCar();
        }

        /// <summary>Shows the car picked (or driven) and puts the sliders to the strengths that apply to it.</summary>
        void RefreshCar()
        {
            var st = app.Settings;
            string group = CarDb.RaceGroup(carId);
            bool own = st.HasOwnTuning(carId);
            var eff = st.EffectiveTuning(carId);
            var std = st.StandardTuning();

            carBadge.Visible = carId > 0;
            carBadge.Text = group ?? "Road car";
            carBadge.BackColor = group != null ? Theme.Accent : Theme.Border;
            carBadge.ForeColor = group != null ? Color.FromArgb(11, 18, 32) : Theme.Text;
            carReset.Visible = own;
            alsoStd.Enabled = group != null && st.PerCarFfb;
            if (carId <= 0) { carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings"; carHint.Text = "For road cars and every car without its own settings. Pick a Gr.1–Gr.4 car above, or drive one, to give it its own."; }
            else if (group == null) { carStatus.ForeColor = Theme.Text; carStatus.Text = CarDb.Name(carId) + ": standard settings"; carHint.Text = "Only Gr.1–Gr.4 cars get their own settings. Changes here change your standard settings."; }
            else if (!st.PerCarFfb) { carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings (per car is off)"; carHint.Text = "Switch on \"Remember settings per car\" to give Gr.1–Gr.4 cars their own settings."; }
            else if (own) { carStatus.ForeColor = Theme.Ok; carStatus.Text = "✓ Own settings"; carHint.Text = (st.AlsoChangeStandard ? "Changes go into this car's settings and your standard settings." : "Changes are saved for this car and loaded the next time you drive it.") + " Blue values differ from the standard."; }
            else { carStatus.ForeColor = Theme.Text; carStatus.Text = "Standard settings for now"; carHint.Text = st.AlsoChangeStandard ? "Move a slider: this car gets its own settings, and your standard settings change too." : "Move a slider to give this car its own settings."; }
            if (carId > 0 && carId == drivenCar && rx.Connected) carStatus.Text += "  ·  driving now";
            else if (carId > 0 && drivenCar > 0 && carId != drivenCar && rx.Connected) carStatus.Text += "  ·  not the car you are driving";
            FillCarPick();

            int gv = (int)Math.Round(Math.Max(FfbTuning.GameMin, Math.Min(FfbTuning.GameMax, eff.Game)) * 100);
            if (gameStrength.Value != gv) gameStrength.Value = gv;
            gameNum.ForeColor = own && Math.Abs(eff.Game - std.Game) > 0.004 ? Color.FromArgb(127, 178, 255) : Theme.Text;
            int sv = (int)Math.Round(Math.Max(0, Math.Min(1, eff.Strength)) * 100);
            if (strength.Value != sv) strength.Value = sv;
            strengthNum.ForeColor = own && Math.Abs(eff.Strength - std.Strength) > 0.004 ? Color.FromArgb(127, 178, 255) : Theme.Text;
            foreach (var r in tuningRows)
            {
                double v = eff.Get(r.Key);
                int iv = (int)Math.Round(Math.Max(0, Math.Min(2, v)) * 100);
                if (r.Slider.Value != iv) r.Slider.Value = iv;
                r.Pct.ForeColor = own && Math.Abs(v - std.Get(r.Key)) > 0.004 ? Color.FromArgb(127, 178, 255) : Theme.Text;
            }
            RebuildSavedList();
        }

        void FillCarPick()
        {
            var st = app.Settings;
            var saved = new HashSet<int>(st.SavedCars());
            string key = carId + ":" + string.Join(",", saved.Select(i => i.ToString()).ToArray()) + ":" + st.PerCarFfb;
            if (key == carPickKey) return;
            carPickKey = key;
            fillingPick = true;
            try
            {
                carPick.BeginUpdate();
                carPick.Items.Clear();
                var std = new CarChoice { Id = 0, Text = "Standard settings" };
                carPick.Items.Add(std);
                CarChoice sel = std;
                if (carId > 0 && !CarDb.IsRaceCar(carId)) { sel = new CarChoice { Id = carId, Text = CarDb.Name(carId) + "  (road car: standard settings)" }; carPick.Items.Add(sel); }
                if (st.PerCarFfb)
                    foreach (int id in CarDb.RaceCars())
                    {
                        var c = new CarChoice { Id = id, Text = CarDb.RaceGroup(id) + "   " + CarDb.Name(id) + (saved.Contains(id) ? "   ✓" : "") };
                        carPick.Items.Add(c);
                        if (id == carId) sel = c;
                    }
                carPick.SelectedItem = sel;
            }
            finally { carPick.EndUpdate(); fillingPick = false; }
        }

        void RebuildSavedList()
        {
            var ids = app.Settings.SavedCars();
            string key = carId + "/" + drivenCar + ":" + string.Join(",", ids.Select(i => i.ToString()).ToArray());
            if (key == savedListKey) return;    // unchanged: don't rebuild while a slider is dragged
            savedListKey = key;
            savedList.SuspendLayout();
            foreach (Control c in savedList.Controls.Cast<Control>().ToList()) { savedList.Controls.Remove(c); c.Dispose(); }
            if (ids.Count == 0)
                savedList.Controls.Add(new SmoothLabel { Text = "None yet: pick a Gr.1–Gr.4 car above (or drive one) and move a slider.", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 4, 0, 6), UseMnemonic = false });
            foreach (int id in ids)
            {
                int car = id;
                var row = new Panel { Height = 40, BackColor = Theme.Panel, Margin = new Padding(0) };
                var del = new FlatButton("✕") { Width = 36, Height = 32, Dock = DockStyle.Right };
                new ToolTip().SetToolTip(del, "Forget this car's settings");
                del.Click += (s, e) => { app.Settings.ForgetCar(car); app.Settings.Save(); RefreshCar(); };
                var grp = new SmoothLabel { Dock = DockStyle.Left, Width = 56, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Font = Theme.Bold, Text = CarDb.RaceGroup(car) ?? "–" };
                var text = new SmoothLabel { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text, UseMnemonic = false,
                                       Text = CarDb.Name(car) + (car == drivenCar ? "   ·  driving now" : "") };
                var show = new FlatButton(car == carId ? "Shown" : "Show", car == carId ? Theme.Selected : (Color?)null) { Width = 80, Height = 32, Dock = DockStyle.Right, Enabled = car != carId };
                show.Click += (s, e) => { carId = car; RefreshCar(); };
                row.Controls.Add(text); row.Controls.Add(grp); row.Controls.Add(show);
                row.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Theme.Panel }); row.Controls.Add(del);
                savedList.Controls.Add(row);
            }
            savedList.ResumeLayout();
            LayoutSaved();
        }

        void LayoutSaved()
        {
            int n = Math.Max(1, app.Settings.SavedCars().Count);
            int h = 40 + 16 + n * 42 + 8;
            grid.RowStyles[4].Height = h + 10;
            page.ContentHeight = 76 + 220 + 40 + 4 * 92 + h + 10 + 8;
            int w = savedList.ClientSize.Width - 4;
            foreach (Control c in savedList.Controls) if (c is Panel) c.Width = Math.Max(200, w);
        }

        void Tick()
        {
            Telemetry t; Effects e;
            rx.GetLatest(out t, out e);
            UpdateEffectTestUi();
            if (app.Telemetry.FfbEnabled != lastFfbEnabled || app.Telemetry.FfbTest != lastFfbTest)
            {
                lastFfbEnabled = app.Telemetry.FfbEnabled; lastFfbTest = app.Telemetry.FfbTest;
                UpdateFfbUi();
            }
            // a car you start driving is shown; a car picked by hand stays until you drive another one
            if (rx.Connected && t.Valid && t.CarId > 0 && t.CarId != drivenCar) { drivenCar = t.CarId; carId = t.CarId; RefreshCar(); }
            bool live = rx.Connected && t.Valid;
            string now = !app.GimxRunning ? "Applies while GIMX runs, without a restart"
                       : "Now in GIMX: " + (int)Math.Round(app.Telemetry.GameGain * 100) + " %";
            if (gameNow.Text != now) gameNow.Text = now;
            float[] ev = { e.EngineAmp, e.RevLimit, e.Wheelspin, e.Lockup, e.Kerb, e.Shift, e.Impact };
            for (int i = 0; i < tuningRows.Count; i++) tuningRows[i].Live.Set(live ? ev[i] : 0, "");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Stop(); app.Telemetry.FfbTest = false; }
            base.Dispose(disposing);
        }
    }
}
