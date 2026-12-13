using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>"Settings" page: where GIMX and its profiles are.</summary>
    sealed class SettingsPage : UserControl
    {
        readonly AppState app;
        readonly TextBox exeBox = new TextBox { Width = 460 };
        readonly TextBox dirBox = new TextBox { Width = 460 };
        readonly NumericUpDown delay = new NumericUpDown { Minimum = 1, Maximum = 60, Width = 70 };
        readonly TextBox ps5Box = new TextBox { Width = 200 };
        readonly Label ps5State = Theme.MakeLabel("", Theme.Small);
        readonly Label exeState = Theme.MakeLabel("", Theme.Small);
        readonly Label dirState = Theme.MakeLabel("", Theme.Small);
        public event Action PathsChanged;

        public SettingsPage(AppState state)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(20, 16, 20, 20);

            var card = new Card("Settings") { Dock = DockStyle.Fill };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, AutoScroll = true };
            card.Controls.Add(flow);
            Controls.Add(card);
            foreach (Control c in new Control[] { exeBox, dirBox, delay, ps5Box }) Theme.Style(c);

            flow.Controls.Add(Theme.MakeLabel("GIMX program (gimx.exe)", Theme.Bold));
            flow.Controls.Add(Row(exeBox, "Browse …", () =>
            {
                using (var d = new OpenFileDialog { Filter = "gimx.exe|gimx.exe|Programs|*.exe", FileName = "gimx.exe" })
                    if (d.ShowDialog(this) == DialogResult.OK) exeBox.Text = d.FileName;
            }));
            flow.Controls.Add(exeState);
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("Folder with the GIMX profiles (set by GIMX)", Theme.Bold));
            dirBox.ReadOnly = true;
            flow.Controls.Add(Row(dirBox, "Open folder", () =>
            {
                try { System.IO.Directory.CreateDirectory(app.ConfigDir); System.Diagnostics.Process.Start(app.ConfigDir); } catch (Exception) { }
            }));
            flow.Controls.Add(dirState);
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("Delay before an automatic restart (seconds)", Theme.Bold));
            flow.Controls.Add(delay);
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("PlayStation 5 IP address (for the GT7 Telemetry tab, optional)", Theme.Bold));
            flow.Controls.Add(Row(ps5Box, "Detect", () => SearchPs5()));
            flow.Controls.Add(ps5State);
            flow.Controls.Add(Theme.MakeLabel("Switch on the PS5 (a menu is fine), then press Detect. The address is saved and reused \u2013 press Detect again to search anew, or type the IP by hand.\nPC and PS5 must be on the same network.", Theme.Small, Theme.Muted));
            flow.Controls.Add(Spacer());

            flow.Controls.Add(Theme.MakeLabel("Port for the GT7 data", Theme.Bold));
            var portBox = new NumericUpDown { Minimum = 1024, Maximum = 65535, Width = 90, Value = Math.Max(1024, Math.Min(65535, app.Settings.TelemetryPort)) };
            Theme.Style(portBox);
            var portDefault = new FlatButton("Default (33740)") { Width = 140, Height = 28, Margin = new Padding(10, 0, 0, 0) };
            var portRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
            portRow.Controls.Add(portBox); portRow.Controls.Add(portDefault);
            portBox.ValueChanged += (s, e) => { app.Settings.TelemetryPort = (int)portBox.Value; app.Settings.Save(); };
            portDefault.Click += (s, e) => portBox.Value = 33740;
            flow.Controls.Add(portRow);
            flow.Controls.Add(Theme.MakeLabel("Leave it at 33740. Only if another app on this PC uses the GT7 data too, such as SimHub: let that app receive\n" +
                "on 33740 and forward to 127.0.0.1 and a free port (SimHub: \"UDP forwarding\", e.g. 33741), and enter that port here.", Theme.Small, Theme.Muted));
            flow.Controls.Add(Spacer());


            var updates = new CheckBox { Text = "Check GitHub for a new version of GIMX Cockpit at start", AutoSize = true, ForeColor = Theme.Text,
                                         Checked = app.Settings.CheckUpdates, UseMnemonic = false };
            updates.CheckedChanged += (s, e) => { app.Settings.CheckUpdates = updates.Checked; app.Settings.Save(); };
            flow.Controls.Add(Theme.MakeLabel("Updates", Theme.Bold));
            flow.Controls.Add(updates);
            flow.Controls.Add(Theme.MakeLabel("Asks github.com once at start which release is the latest. No data about you or your setup is sent\n(GitHub sees your IP address, as with any website). If there is a newer one, a link appears at the top.", Theme.Small, Theme.Muted));
            flow.Controls.Add(Spacer());

            var about = Theme.MakeLabel(
                "GIMX Cockpit runs gimx.exe in the background and shows all its messages in the log.\n" +
                "Profiles are normal GIMX configuration files and also work with the GIMX launcher.\n" +
                "Before each save, a backup (.bak) of the old file is made.\n\n" +
                "Note: the automatic steering range scaling and reconnecting the wheel\n" +
                "only work with the improved gimx.exe.", Theme.Small, Theme.Muted);
            flow.Controls.Add(about);

            exeBox.Text = app.GimxExe;
            dirBox.Text = app.ConfigDir;
            delay.Value = Math.Max(1, Math.Min(60, app.Settings.RestartDelaySeconds));
            ps5Box.Text = app.Settings.Ps5Ip;
            exeBox.TextChanged += (s, e) => Apply();
            delay.ValueChanged += (s, e) => Apply();
            ps5Box.TextChanged += (s, e) => Apply();
            Validate_();
        }

        static Control Spacer() { return new Panel { Height = 14, Width = 10, BackColor = Color.Transparent }; }

        Control Row(TextBox box, string button, Action onClick)
        {
            var p = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Panel, WrapContents = false };
            var b = new FlatButton(button) { Width = 120, Height = 28, Margin = new Padding(8, 0, 0, 0) };
            b.Click += (s, e) => onClick();
            p.Controls.Add(box); p.Controls.Add(b);
            return p;
        }

        void SearchPs5()
        {
            ps5State.ForeColor = Theme.Muted;
            ps5State.Text = "Searching for a PlayStation on your network …";
            var t = new Thread(delegate ()
            {
                string ip = null, label = null;
                var consoles = PlayStationFinder.Discover(2500);   // works whenever the console is on, menu included
                if (consoles.Count > 0)
                {
                    ip = consoles[0].Ip;
                    label = "Found " + consoles[0].ToString();
                    if (consoles.Count > 1) label += " (and " + (consoles.Count - 1) + " more)";
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (ip != null)
                        {
                            ps5Box.Text = ip;              // TextChanged -> Apply() saves it
                            ps5State.ForeColor = Theme.Ok;
                            ps5State.Text = label;
                        }
                        else
                        {
                            ps5State.ForeColor = Theme.Warn;
                            ps5State.Text = "No PlayStation found. Make sure it is switched on and on the same network, then press Detect again – or type the IP by hand.";
                        }
                    });
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "ps5-search" };
            t.Start();
        }

        void Apply()
        {
            app.Settings.GimxExe = exeBox.Text.Trim();
            app.Settings.RestartDelaySeconds = (int)delay.Value;
            app.Runner.RestartDelaySeconds = (int)delay.Value;
            app.Settings.Ps5Ip = ps5Box.Text.Trim();
            app.Settings.Save();
            Validate_();
            if (PathsChanged != null) PathsChanged();
        }

        void Validate_()
        {
            bool exeOk = File.Exists(exeBox.Text.Trim());
            bool bundled = exeOk && string.Equals(System.IO.Path.GetFullPath(exeBox.Text.Trim()), System.IO.Path.GetFullPath(GimxPaths.BundledExe()), StringComparison.OrdinalIgnoreCase);
            exeState.Text = !exeOk ? "✗ gimx.exe not found – please install GIMX or set the path"
                          : bundled ? "✓ improved gimx.exe included with GIMX Cockpit"
                          : "✓ found (original GIMX – steering range scaling and wheel reconnect are not available)";
            exeState.ForeColor = exeOk ? Theme.Ok : Theme.Error;
            bool dirOk = Directory.Exists(dirBox.Text.Trim());
            int profileCount = dirOk ? GimxPaths.ListProfiles(dirBox.Text.Trim()).Length : 0;
            dirState.Text = dirOk ? "✓ " + profileCount + (profileCount == 1 ? " profile" : " profiles") : "The folder does not exist yet – it is created when you first save";
            dirState.ForeColor = dirOk ? Theme.Ok : Theme.Warn;
        }
    }
}
