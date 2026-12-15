using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>The GIMX profile (part of the Settings page): wheel, pedals, force feedback and graphical button mapping.</summary>
    sealed class ProfilePage : UserControl
    {
        readonly AppState app;
        readonly ComboBox typeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        readonly Label fileLabel = Theme.MakeLabel("", Theme.Section);
        readonly Label dirtyLabel = Theme.MakeLabel("", Theme.Small, Theme.Warn);
        readonly WheelMapControl map = new WheelMapControl();
        readonly Label hint = Theme.MakeLabel("", Theme.Bold);
        readonly Label blocked = Theme.MakeLabel("", Theme.Small, Theme.Warn);
        readonly ComboBox ffbDevice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        readonly CheckBox ffbInvert = new ToggleSwitch { Text = "Invert force direction", AutoSize = true };
        readonly NumericUpDown wheelRange = new NumericUpDown { Minimum = 0, Maximum = 3600, Increment = 10, Width = 90 };
        readonly Dictionary<string, FlatSlider> gains = new Dictionary<string, FlatSlider>();
        readonly Dictionary<string, TextBox> gainLabels = new Dictionary<string, TextBox>();
        bool loading;

        // mapping state
        InputCapture buttonCapture;     // waiting for a physical button
        InputRef pendingPhysical;       // pressed, waiting for a click on the wheel
        string pendingTarget;           // clicked, waiting for a physical button
        AxisMapping axisCaptureFor;
        InputCapture axisCapture;
        DateTime axisCaptureUntil;

        sealed class AxisRow
        {
            public AxisMapping Mapping;
            public Label Source;
            public BarMeter Bar;
            public FlatButton Assign, Calibrate;
            public CheckBox Invert;
        }

        public ProfilePage(AppState state)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Back };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 450));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(grid);

            // --- top bar ---
            var top = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Back, WrapContents = false };
            var newBtn = new FlatButton("New …") { Width = 84 };
            var saveBtn = new FlatButton("Save", Theme.Accent) { Width = 104 };
            var saveAsBtn = new FlatButton("Save as …") { Width = 150 };
            fileLabel.Margin = new Padding(0, 6, 8, 0);
            dirtyLabel.Margin = new Padding(0, 11, 18, 0);
            top.Controls.Add(fileLabel); top.Controls.Add(dirtyLabel);
            top.Controls.Add(newBtn); top.Controls.Add(saveBtn); top.Controls.Add(saveAsBtn);
            foreach (Control c in new Control[] { newBtn, saveBtn, saveAsBtn }) c.Margin = new Padding(0, 2, 8, 0);
            var typeCaption = Theme.MakeLabel("Emulated wheel:", Theme.Body, Theme.Muted);
            typeCaption.Margin = new Padding(18, 8, 6, 0);
            top.Controls.Add(typeCaption);
            Theme.Style(typeBox); typeBox.Margin = new Padding(0, 3, 0, 0);
            foreach (var w in EmulatedWheel.All) typeBox.Items.Add(w.Label);
            top.Controls.Add(typeBox);
            grid.Controls.Add(top, 0, 0);
            grid.SetColumnSpan(top, 2);

            // --- left column: axes ---
            var axesCard = new Card("Wheel and pedals") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            var axesFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Panel };
            axesCard.Controls.Add(axesFlow);
            grid.Controls.Add(axesCard, 0, 1);

            // --- right column: buttons (top) and force feedback (bottom) ---
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Back, Margin = new Padding(10, 0, 0, 0) };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 272));
            grid.Controls.Add(right, 1, 1);

            var ffbCard = new Card("Force Feedback") { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
            var ffbGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel };
            ffbGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); ffbGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var ffbFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
            var gainFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel };
            ffbGrid.Controls.Add(ffbFlow, 0, 0); ffbGrid.Controls.Add(gainFlow, 1, 0);
            ffbCard.Controls.Add(ffbGrid);
            right.Controls.Add(ffbCard, 0, 1);

            // --- right: graphical button mapping ---
            var mapCard = new Card("Buttons") { Dock = DockStyle.Fill, Margin = new Padding(0) };
            var mapLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Theme.Panel };
            mapLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            mapLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            mapLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var hintBox = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, BackColor = Theme.Panel };
            hintBox.Controls.Add(hint); hintBox.Controls.Add(blocked);
            mapLayout.Controls.Add(hintBox, 0, 0);
            map.Dock = DockStyle.Fill;
            mapLayout.Controls.Add(map, 0, 1);
            var mapButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            var clearAll = new FlatButton("Clear all buttons") { Width = 160 };
            var help = Theme.MakeLabel("Right-click a button: remove assignment", Theme.Small, Theme.Muted);
            help.Margin = new Padding(12, 9, 0, 0);
            mapButtons.Controls.Add(clearAll); mapButtons.Controls.Add(help);
            mapLayout.Controls.Add(mapButtons, 0, 2);
            mapCard.Controls.Add(mapLayout);
            right.Controls.Add(mapCard, 0, 0);

            // axis rows
            foreach (var spec in new[] { Tuple.Create("Steering", 0), Tuple.Create("Throttle", 1), Tuple.Create("Brake", 2), Tuple.Create("Clutch", 3) })
                axesFlow.Controls.Add(BuildAxisRow(spec.Item1, spec.Item2));

            // force feedback
            Theme.Style(ffbDevice); Theme.Style(ffbInvert); Theme.Style(wheelRange);
            ffbFlow.Controls.Add(Theme.MakeLabel("Device", Theme.Small, Theme.Muted));
            ffbFlow.Controls.Add(ffbDevice);
            var rangeRow = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(0, 8, 0, 0) };
            var rl = Theme.MakeLabel("Wheel base range (degrees):", Theme.Body); rl.Margin = new Padding(0, 4, 6, 0);
            rangeRow.Controls.Add(rl); rangeRow.Controls.Add(wheelRange);
            ffbFlow.Controls.Add(rangeRow);
            var rangeHint = Theme.MakeLabel("Same value as in your Simucube profile: 1:1 up to this range, stretched to full lock when the car needs more. 0 = off.", Theme.Small, Theme.Muted);
            rangeHint.MaximumSize = new Size(300, 0);
            ffbFlow.Controls.Add(rangeHint);
            ffbFlow.Controls.Add(ffbInvert);
            // same names as in the GIMX config file and gimx-config
            foreach (var g in new[] {
                Tuple.Create("constant", "Steering force", "Steering force from the game"),
                Tuple.Create("spring", "Spring", "Centering spring"),
                Tuple.Create("damper", "Damper", "Damping"),
                Tuple.Create("rumble", "Vibration", "Vibration") })
                gainFlow.Controls.Add(BuildGain(g.Item1, g.Item2, g.Item3));

            // events
            typeBox.SelectedIndexChanged += (s, e) =>
            {
                if (loading || app.Profile == null) return;
                var w = EmulatedWheel.All[typeBox.SelectedIndex];
                app.Profile.ControllerType = w.Type;
                // drop buttons the new wheel does not have
                foreach (var id in app.Profile.Buttons.Keys.Where(k => !w.Buttons.Any(b => b.Key == k)).ToList()) app.Profile.Buttons.Remove(id);
                // a wheel with a real PS button gets the PS combo button as its PS button
                if (!w.NeedsPsCombo && app.Profile.PsCombo != null)
                {
                    app.Profile.Buttons[EmulatedWheel.PsId] = app.Profile.PsCombo;
                    app.Profile.PsCombo = null;
                }
                map.SetWheel(w);
                RefreshMap();
                app.MarkEdited();
            };
            newBtn.Click += (s, e) => NewProfile();
            saveBtn.Click += (s, e) => Save(false);
            saveAsBtn.Click += (s, e) => Save(true);
            clearAll.Click += (s, e) =>
            {
                if (app.Profile == null || (app.Profile.Buttons.Count == 0 && app.Profile.PsCombo == null)) return;
                if (MessageBox.Show(this, "Clear all button assignments of this profile?", "GIMX Cockpit", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                app.Profile.Buttons.Clear(); app.Profile.PsCombo = null; RefreshMap(); app.MarkEdited();
            };
            map.TargetClicked += OnTargetClicked;
            map.TargetRightClicked += OnTargetRightClicked;
            map.BackgroundClicked += () => { CancelMapping(); };
            map.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) CancelMapping(); };
            ffbDevice.SelectedIndexChanged += (s, e) =>
            {
                if (loading || app.Profile == null) return;
                var d = ffbDevice.SelectedItem as DeviceItem;
                app.Profile.ForceFeedback.Device = d == null || d.Ref == null ? null : d.Ref;
                app.MarkEdited();
            };
            ffbInvert.CheckedChanged += (s, e) => { if (!loading && app.Profile != null) { app.Profile.ForceFeedback.Invert = ffbInvert.Checked; app.MarkEdited(); } };
            wheelRange.ValueChanged += (s, e) => { if (!loading && app.Profile != null && app.Profile.ForceFeedback.WheelRange != (int)wheelRange.Value) { app.Profile.ForceFeedback.WheelRange = (int)wheelRange.Value; app.MarkEdited(); } };
            // take typed digits right away (a NumericUpDown only commits when it loses the focus)
            wheelRange.KeyUp += (s, e) => CommitRange();
            app.ProfileChanged += LoadFromProfile;
            app.ProfileEdited += UpdateTitle;

            LoadFromProfile();
        }

        sealed class DeviceItem
        {
            public InputRef Ref; public string Text;
            public override string ToString() { return Text; }
        }

        Control BuildAxisRow(string name, int which)
        {
            var panel = new TableLayoutPanel { Width = 396, Height = which == 0 ? 92 : 84, ColumnCount = 3, RowCount = 2, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 6) };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            var bar = new BarMeter { Caption = name, Dock = DockStyle.Fill, Centered = which == 0, BarColor = which == 0 ? Theme.Accent : which == 1 ? Theme.Ok : which == 2 ? Theme.Error : Theme.Warn };
            var assign = new FlatButton("Assign") { Width = 86, Height = 30, Margin = new Padding(6, 8, 0, 0) };
            var source = Theme.MakeLabel("", Theme.Small, Theme.Muted);
            source.AutoSize = false; source.Dock = DockStyle.Fill; source.AutoEllipsis = true;
            panel.Controls.Add(bar, 0, 0);
            panel.Controls.Add(assign, 1, 0);
            panel.Controls.Add(source, 0, 1);
            var row = new AxisRow { Bar = bar, Source = source, Assign = assign };
            if (which == 0)
            {
                row.Invert = new ToggleSwitch { Text = "Invert", AutoSize = true, Margin = new Padding(6, 10, 0, 0) };
                Theme.Style(row.Invert);
                panel.Controls.Add(row.Invert, 2, 0);
                row.Invert.CheckedChanged += (s, e) => { if (!loading && row.Mapping != null) { row.Mapping.Invert = row.Invert.Checked; app.MarkEdited(); } };
            }
            else
            {
                row.Calibrate = new FlatButton("Calibrate") { Width = 96, Height = 30, Margin = new Padding(4, 8, 0, 0) };
                panel.Controls.Add(row.Calibrate, 2, 0);
                row.Calibrate.Click += (s, e) => Calibrate(row);
            }
            assign.Click += (s, e) => StartAxisCapture(row);
            panel.Tag = which;
            rowsByIndex[which] = row;
            return panel;
        }

        readonly AxisRow[] rowsByIndex = new AxisRow[4];

        readonly ToolTip gainTips = new ToolTip();

        Control BuildGain(string key, string caption, string explanation)
        {
            // caption, slider, value: laid out by hand (fills the width it gets)
            var p = new Panel { Width = 360, Height = 40, BackColor = Theme.Panel, Margin = new Padding(0, 2, 0, 0) };
            var l = Theme.MakeLabel(caption, Theme.Body); l.Location = new Point(0, 10);
            gainTips.SetToolTip(l, explanation + " (\"" + key + "\" in the GIMX file)");
            var tb = new FlatSlider { Minimum = 0, Maximum = 200, Mark = 100, Height = 32 };
            var v = FineSlider.Attach(tb, null);   // the slider's ValueChanged below does the rest
            var pctLabel = new SmoothLabel { Text = "%", AutoSize = true, ForeColor = Theme.Muted, BackColor = Theme.Panel };
            p.Controls.Add(l); p.Controls.Add(tb); p.Controls.Add(v); p.Controls.Add(pctLabel);
            p.Resize += (s, e) =>
            {
                v.Location = new Point(p.Width - 66, 8);
                pctLabel.Location = new Point(p.Width - 17, 11);
                tb.SetBounds(116, 4, Math.Max(40, p.Width - 116 - 74), 32);
            };
            p.Width = 361; p.Width = 360;
            p.ParentChanged += (s, e) => { if (p.Parent != null) { p.Parent.Resize += (s2, e2) => p.Width = Math.Max(240, p.Parent.ClientSize.Width - 8); p.Width = Math.Max(240, p.Parent.ClientSize.Width - 8); } };
            gains[key] = tb; gainLabels[key] = v;
            tb.ValueChanged += (s, e) =>
            {
                ShowGain(key);
                if (loading || app.Profile == null) return;
                var f = app.Profile.ForceFeedback;
                switch (key) { case "constant": f.Constant = tb.Value; break; case "spring": f.Spring = tb.Value; break; case "damper": f.Damper = tb.Value; break; default: f.Rumble = tb.Value; break; }
                app.MarkEdited();
            };
            return p;
        }

        void ShowGain(string key)
        {
            var tb = gains[key]; var v = gainLabels[key];
            v.ForeColor = tb.Value > 100 ? Theme.Warn : Theme.Text;
        }

        // ---------- profile load / save ----------

        void LoadFromProfile()
        {
            CancelMapping();
            loading = true;
            var p = app.Profile;
            bool has = p != null;
            Enabled = true;
            if (has)
            {
                var w = app.Wheel;
                typeBox.SelectedIndex = Array.IndexOf(EmulatedWheel.All, w);
                map.SetWheel(w);
                rowsByIndex[0].Mapping = p.Wheel; rowsByIndex[1].Mapping = p.Gas; rowsByIndex[2].Mapping = p.Brake; rowsByIndex[3].Mapping = p.Clutch;
                rowsByIndex[0].Invert.Checked = p.Wheel.Invert;
                ffbInvert.Checked = p.ForceFeedback.Invert;
                wheelRange.Value = Math.Max(0, Math.Min(3600, p.ForceFeedback.WheelRange));
                gains["constant"].Value = Clamp(p.ForceFeedback.Constant); gains["spring"].Value = Clamp(p.ForceFeedback.Spring);
                gains["damper"].Value = Clamp(p.ForceFeedback.Damper); gains["rumble"].Value = Clamp(p.ForceFeedback.Rumble);
                foreach (var k in gains.Keys) ShowGain(k);   // also when the value did not change
            }
            FillDevices();
            loading = false;
            RefreshMap();
            UpdateRows();
            UpdateTitle();
        }

        static int Clamp(int v) { return Math.Max(0, Math.Min(200, v)); }

        public void FillDevices()
        {
            bool was = loading; loading = true;
            ffbDevice.Items.Clear();
            ffbDevice.Items.Add(new DeviceItem { Text = "(no force feedback)" });
            var cur = app.Profile == null ? null : app.Profile.ForceFeedback.Device;
            DeviceItem sel = (DeviceItem)ffbDevice.Items[0];
            foreach (var d in app.Input.Devices)
            {
                var item = new DeviceItem { Ref = d.Ref(0), Text = d.Display };
                ffbDevice.Items.Add(item);
                if (d.Matches(cur)) sel = item;
            }
            if (cur != null && sel.Ref == null)
            {
                // configured device is not connected right now: keep it
                sel = new DeviceItem { Ref = cur, Text = cur.DeviceName + " (not connected)" };
                ffbDevice.Items.Add(sel);
            }
            ffbDevice.SelectedItem = sel;
            loading = was;
        }

        void UpdateTitle()
        {
            fileLabel.Text = app.Profile == null ? "No profile" : Path.GetFileNameWithoutExtension(app.Profile.FilePath);
            dirtyLabel.Text = app.ProfileDirty ? "● not saved" : "";
        }

        void NewProfile()
        {
            if (!MainForm.ConfirmDiscard(this, app)) return;
            string name = Prompt("Name of the new profile:", "Simucube");
            if (string.IsNullOrWhiteSpace(name)) return;
            string file = SafeName(name);
            if (File.Exists(Path.Combine(app.ConfigDir, file)) &&
                MessageBox.Show(this, file + " already exists. Overwrite?", "GIMX Cockpit", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            app.NewProfile(file);
            // sensible defaults: first device with force feedback / wheel name
            var d = app.Input.Devices.FirstOrDefault();
            if (d != null)
            {
                app.Profile.Wheel.Input = d.Ref(0);
                app.Profile.ForceFeedback.Device = d.Ref(0);
            }
            app.Profile.ForceFeedback.WheelRange = 900;
            LoadFromProfile();
            app.MarkEdited();
        }

        static string SafeName(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            string s = new string(name.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray());
            return s.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? s : s + ".xml";
        }

        void CommitRange()
        {
            int v;
            if (int.TryParse(wheelRange.Text, out v) && v >= wheelRange.Minimum && v <= wheelRange.Maximum && v != wheelRange.Value)
                wheelRange.Value = v;
        }

        /// <summary>Take values that are still being typed into a field.</summary>
        public void CommitPendingEdits()
        {
            CommitRange();
            if (ParentForm != null) ParentForm.ValidateChildren();
        }

        public bool Save(bool saveAs)
        {
            if (app.Profile == null) return false;
            CommitPendingEdits();
            if (saveAs)
            {
                string name = Prompt("Save as:", Path.GetFileNameWithoutExtension(app.Profile.FilePath) + " copy");
                if (string.IsNullOrWhiteSpace(name)) return false;
                string path = Path.Combine(app.ConfigDir, SafeName(name));
                if (File.Exists(path) && MessageBox.Show(this, Path.GetFileName(path) + " already exists. Overwrite?", "GIMX Cockpit",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;
                try { app.Profile.Save(path); } catch (Exception ex) { Fail(ex); return false; }
                app.SaveProfile();
                return true;
            }
            try { app.SaveProfile(); return true; }
            catch (Exception ex) { Fail(ex); return false; }
        }

        void Fail(Exception ex)
        {
            MessageBox.Show(this, "Saving failed:\n" + ex.Message, "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        string Prompt(string text, string value)
        {
            using (var f = new Form { Text = "GIMX Cockpit", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                                      ClientSize = new Size(380, 130), MinimizeBox = false, MaximizeBox = false, BackColor = Theme.Panel, ShowInTaskbar = false })
            {
                var l = Theme.MakeLabel(text); l.Location = new Point(16, 16);
                var tb = new TextBox { Text = value, Location = new Point(16, 42), Width = 348 }; Theme.Style(tb);
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(196, 84), Width = 80, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(284, 84), Width = 80, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text };
                f.Controls.AddRange(new Control[] { l, tb, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }

        // ---------- graphical button mapping ----------

        Dictionary<string, InputRef> MappingForPicture()
        {
            var m = app.Profile == null ? new Dictionary<string, InputRef>() : new Dictionary<string, InputRef>(app.Profile.Buttons);
            if (app.Profile != null && app.Profile.PsCombo != null) m[WheelMapControl.PsComboId] = app.Profile.PsCombo;
            if (app.Settings.ReconnectButton != null) m[WheelMapControl.ReconnectId] = app.Settings.ReconnectButton;
            if (app.Settings.FfbToggleButton != null) m[WheelMapControl.FfbToggleId] = app.Settings.FfbToggleButton;
            return m;
        }

        void RefreshMap()
        {
            map.Mapping = MappingForPicture();
            map.SelectedTarget = pendingTarget;
            map.AwaitingClick = pendingPhysical != null;
            map.Invalidate();
            UpdateHint();
        }

        void UpdateHint()
        {
            if (app.Profile == null) { hint.Text = "Create a profile first (\"New …\")."; return; }
            if (app.GimxRunning) { hint.Text = "GIMX is running – stop it to assign buttons."; hint.ForeColor = Theme.Warn; return; }
            hint.ForeColor = Theme.Text;
            if (axisCaptureFor != null)
                hint.Text = axisCaptureFor == app.Profile.Wheel ? "Now turn the wheel clearly …" : "Now press the pedal all the way …";
            else if (pendingPhysical != null)
                hint.Text = "Button " + (pendingPhysical.Index + 1) + " detected – now click the PlayStation button in the picture (Esc = cancel).";
            else if (pendingTarget != null)
                hint.Text = "\"" + LabelOf(pendingTarget) + "\": now press the button on your wheel (Esc = cancel).";
            else
                hint.Text = "Press a button on your wheel – or click a button in the picture.";
        }

        string LabelOf(string id)
        {
            if (id == WheelMapControl.PsComboId) return "PS (Select+Start)";
            if (id == WheelMapControl.ReconnectId) return "Reconnect (hold 1 s while GIMX runs)";
            if (id == WheelMapControl.FfbToggleId) return "Telemetry FFB on/off";
            var kv = app.Wheel.Buttons.FirstOrDefault(b => b.Key == id);
            return kv.Value ?? id;
        }

        void OnTargetClicked(string id)
        {
            if (app.Profile == null || app.GimxRunning) return;
            if (pendingPhysical != null)
            {
                Assign(id, pendingPhysical);
                pendingPhysical = null;
                buttonCapture = null;
            }
            else
            {
                pendingTarget = pendingTarget == id ? null : id;
                buttonCapture = new InputCapture(app.Input, InputCapture.Kind.Button);
            }
            RefreshMap();
        }

        void Assign(string target, InputRef physical)
        {
            // one physical button triggers one PlayStation button: move it if it was used elsewhere
            foreach (var k in app.Profile.Buttons.Where(kv => kv.Value != null && kv.Value.DeviceName == physical.DeviceName
                         && kv.Value.DeviceId == physical.DeviceId && kv.Value.Index == physical.Index).Select(kv => kv.Key).ToList())
                app.Profile.Buttons.Remove(k);
            if (GimxProfile.Same(app.Profile.PsCombo, physical)) app.Profile.PsCombo = null;
            if (GimxProfile.Same(app.Settings.ReconnectButton, physical) || target == WheelMapControl.ReconnectId)
            {
                // the reconnect button is a GIMX Cockpit setting, not part of the GIMX profile
                app.Settings.ReconnectButton = target == WheelMapControl.ReconnectId ? physical.Clone() : null;
                app.Settings.Save();
            }
            if (GimxProfile.Same(app.Settings.FfbToggleButton, physical) || target == WheelMapControl.FfbToggleId)
            {
                // the telemetry-FFB toggle is also a GIMX Cockpit setting, not part of the GIMX profile
                app.Settings.FfbToggleButton = target == WheelMapControl.FfbToggleId ? physical.Clone() : null;
                app.Settings.Save();
            }
            if (target == WheelMapControl.PsComboId) app.Profile.PsCombo = physical.Clone();
            else if (target != WheelMapControl.ReconnectId && target != WheelMapControl.FfbToggleId) app.Profile.Buttons[target] = physical.Clone();
            app.MarkEdited();
            blocked.Text = "\"" + LabelOf(target) + "\" ← " + AppState.Describe(physical, false);
            blocked.ForeColor = Theme.Ok;
        }

        void OnTargetRightClicked(string id, Point where)
        {
            if (app.Profile == null) return;
            bool isCombo = id == WheelMapControl.PsComboId, isReconnect = id == WheelMapControl.ReconnectId;
            bool isFfb = id == WheelMapControl.FfbToggleId;
            if (isReconnect ? app.Settings.ReconnectButton == null : isFfb ? app.Settings.FfbToggleButton == null
                    : isCombo ? app.Profile.PsCombo == null : !app.Profile.Buttons.ContainsKey(id)) return;
            var menu = new ContextMenu();
            menu.MenuItems.Add("Remove assignment of \"" + LabelOf(id) + "\"", (s, e) =>
            {
                if (isReconnect) { app.Settings.ReconnectButton = null; app.Settings.Save(); RefreshMap(); return; }
                if (isFfb) { app.Settings.FfbToggleButton = null; app.Settings.Save(); RefreshMap(); return; }
                if (isCombo) app.Profile.PsCombo = null; else app.Profile.Buttons.Remove(id);
                app.MarkEdited(); RefreshMap();
            });
            menu.Show(map, where);
        }

        void CancelMapping()
        {
            pendingPhysical = null; pendingTarget = null; buttonCapture = null;
            axisCaptureFor = null; axisCapture = null;
            RefreshMap();
        }

        // ---------- axes ----------

        void StartAxisCapture(AxisRow row)
        {
            if (app.Profile == null || app.GimxRunning) return;
            CancelMapping();
            axisCaptureFor = row.Mapping;
            axisCapture = new InputCapture(app.Input, InputCapture.Kind.Axis);
            axisCaptureUntil = DateTime.Now.AddSeconds(10);
            UpdateHint();
        }

        void Calibrate(AxisRow row)
        {
            if (app.Profile == null || app.GimxRunning) return;
            if (row.Mapping.Input == null)
            {
                MessageBox.Show(this, "Please assign the pedal first.", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new CalibrationDialog(app, row.Mapping, row.Bar.Caption))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    row.Mapping.Calibration = dlg.Result;
                    app.MarkEdited();
                }
            }
            UpdateRows();
        }

        void UpdateRows()
        {
            foreach (var row in rowsByIndex)
            {
                if (row == null) continue;
                string text = AppState.Describe(row.Mapping == null ? null : row.Mapping.Input, true);
                if (row.Calibrate != null && row.Mapping != null && row.Mapping.Input != null)
                    text += row.Mapping.Calibration == null ? " · not calibrated" : " · calibrated";
                row.Source.Text = text;
                bool connected = row.Mapping != null && row.Mapping.Input != null && app.Input.Find(row.Mapping.Input) != null;
                row.Source.ForeColor = row.Mapping == null || row.Mapping.Input == null ? Theme.Muted : connected ? Theme.Muted : Theme.Warn;
                if (row.Mapping != null && row.Mapping.Input != null && !connected) row.Source.Text += " (not connected)";
            }
        }

        public void OnDevicesChanged()
        {
            FillDevices();
            UpdateRows();
        }

        public void Tick()
        {
            if (app.Profile == null) return;
            bool running = app.GimxRunning;

            // live bars
            foreach (var row in rowsByIndex)
            {
                if (row.Mapping == null) continue;
                if (row.Mapping == app.Profile.Wheel)
                {
                    var raw = app.Input.AxisValue(row.Mapping.Input);
                    double v = raw.HasValue ? raw.Value / 32767.0 * (row.Mapping.Invert ? -1 : 1) : 0;
                    var angle = app.PhysicalWheelAngle();
                    row.Bar.Set(v, angle.HasValue ? ((int)Math.Round(angle.Value)) + "°" : "–");
                }
                else
                {
                    var v = app.PhysicalPedal(row.Mapping);
                    row.Bar.Set(v ?? 0, v.HasValue ? null : "–");
                }
            }

            if (running) { UpdateHint(); return; }

            // axis capture
            if (axisCaptureFor != null)
            {
                var got = axisCapture.Check(app.Input);
                if (got != null)
                {
                    axisCaptureFor.Input = got;
                    if (axisCaptureFor != app.Profile.Wheel) axisCaptureFor.Calibration = null;
                    app.MarkEdited();
                    var row = rowsByIndex.First(r => r.Mapping == axisCaptureFor);
                    axisCaptureFor = null; axisCapture = null;
                    UpdateRows(); UpdateHint();
                    if (row.Calibrate != null) Calibrate(row); // pedals: calibrate right away
                }
                else if (DateTime.Now > axisCaptureUntil)
                {
                    axisCaptureFor = null; axisCapture = null;
                    blocked.Text = "No movement detected."; blocked.ForeColor = Theme.Warn;
                    UpdateHint();
                }
                return;
            }

            // button capture: always listening, so "press first, then click" works
            if (buttonCapture == null) buttonCapture = new InputCapture(app.Input, InputCapture.Kind.Button);
            var pressed = buttonCapture.Check(app.Input);
            if (pressed != null)
            {
                buttonCapture = new InputCapture(app.Input, InputCapture.Kind.Button);
                if (pendingTarget != null)
                {
                    Assign(pendingTarget, pressed);
                    pendingTarget = null;
                }
                else pendingPhysical = pressed;
                RefreshMap();
            }

            // live highlight of mapped buttons
            var active = new HashSet<string>();
            foreach (var kv in MappingForPicture())
            {
                var d = kv.Value == null ? null : app.Input.Find(kv.Value);
                if (d != null && kv.Value.Index < d.Buttons.Length && d.Buttons[kv.Value.Index]) active.Add(kv.Key);
            }
            if (!active.SetEquals(map.Active)) { map.Active = active; map.Invalidate(); }
        }

        public void SetRunning(bool running)
        {
            if (running) CancelMapping();
            foreach (var row in rowsByIndex) { row.Assign.Enabled = !running; if (row.Calibrate != null) row.Calibrate.Enabled = !running; }
            UpdateHint();
        }
    }
}
