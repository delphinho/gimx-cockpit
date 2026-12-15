using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>
    /// "Settings": the GIMX profile on top (saved in its file with Save), then the connection and the app
    /// (both saved at once).
    /// </summary>
    sealed class SettingsPage : UserControl
    {
        readonly AppState app;
        readonly TextBox exeBox = new TextBox { Width = 460 };
        readonly TextBox dirBox = new TextBox { Width = 460 };
        readonly NumericUpDown delay = new NumericUpDown { Minimum = 1, Maximum = 60, Width = 64 };
        readonly TextBox ps5Box = new TextBox { Width = 200 };
        readonly Label ps5State = Theme.MakeLabel("", Theme.Small);
        readonly Label exeState = Theme.MakeLabel("", Theme.Small);
        readonly Label dirState = Theme.MakeLabel("", Theme.Small);
        public event Action PathsChanged;
        public const int ProfileHeight = 840;

        public SettingsPage(AppState state, ProfilePage profile)
        {
            app = state;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            Padding = new Padding(24, 8, 24, 16);
            var page = new ScrollPage();
            Controls.Add(page);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, BackColor = Theme.Back };
            for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, ProfileHeight + 60));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 430));
            page.Inner.Controls.Add(grid);
            page.ContentHeight = ProfileHeight + 60 + 430 + 8;

            // the GIMX profile, framed: everything in it is saved in the profile's file with Save
            var profCard = new Card("GIMX profile  ·  saved in the profile's file with Save") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 16),
                                                                                                 Fill = Theme.Back, Outline = Color.FromArgb(44, 74, 122), HeadingColor = Color.FromArgb(169, 198, 245),
                                                                                                 Padding = new Padding(14, 38, 14, 10) };
            profile.Dock = DockStyle.Fill;
            profile.Padding = new Padding(0);
            profCard.Controls.Add(profile);
            grid.Controls.Add(profCard, 0, 0); grid.SetColumnSpan(profCard, 3);

            foreach (Control c in new Control[] { exeBox, dirBox, delay, ps5Box }) Theme.Style(c);

            // connection
            var conn = new Card("Connection  ·  saved at once") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 0) };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, AutoScroll = true };
            conn.Controls.Add(flow);
            grid.Controls.Add(conn, 0, 1); grid.SetColumnSpan(conn, 2);
            flow.Controls.Add(Theme.MakeLabel("PlayStation 5 IP address (for GT7 telemetry, optional)", Theme.Bold));
            flow.Controls.Add(Row(ps5Box, "Detect", () => SearchPs5()));
            flow.Controls.Add(ps5State);
            flow.Controls.Add(Theme.MakeLabel("Switch on the PS5 (a menu is fine), then press Detect. The address is saved and reused; press Detect again to search anew,\nor type the IP by hand. PC and PS5 must be on the same network.", Theme.Small, Theme.Muted));
            flow.Controls.Add(Spacer());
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

            // app
            var appCard = new Card("App  ·  saved at once") { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 0, 0) };
            var aflow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, AutoScroll = true };
            appCard.Controls.Add(aflow);
            grid.Controls.Add(appCard, 2, 1);
            var delayRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            var dl = Theme.MakeLabel("Waiting time before restarting GIMX", Theme.Bold); dl.Margin = new Padding(0, 5, 8, 0);
            delayRow.Controls.Add(dl); delayRow.Controls.Add(delay);
            delayRow.Controls.Add(new SmoothLabel { Text = "s", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(4, 6, 0, 0) });
            aflow.Controls.Add(delayRow);
            var delayHelp = new SmoothLabel { AutoSize = false, Width = 330, Height = 92, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(0, 6, 0, 0),
                Text = "If GIMX stops by itself while you drive, for example because the adapter's USB connection dropped, GIMX Cockpit starts it again after this many seconds (1–60). Only with \"Restart automatically\" on (Drive). After more than 5 restarts in a minute it waits longer: then check the adapter and cable." };
            aflow.Controls.Add(delayHelp);
            aflow.Controls.Add(Spacer());
            var updates = new ToggleSwitch { Text = "Check GitHub for a new version at start", AutoSize = true, Checked = app.Settings.CheckUpdates };
            updates.CheckedChanged += (s, e) => { app.Settings.CheckUpdates = updates.Checked; app.Settings.Save(); };
            aflow.Controls.Add(updates);
            var upHelp = new SmoothLabel { AutoSize = false, Width = 330, Height = 48, Font = Theme.Small, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(0, 4, 0, 0),
                Text = "Asks github.com once at start which release is the latest. No data about you or your setup is sent (GitHub sees your IP address, as any website does)." };
            aflow.Controls.Add(upHelp);
            aflow.Controls.Add(Spacer());
            aflow.Controls.Add(Theme.MakeLabel("GIMX Cockpit " + GetType().Assembly.GetName().Version.ToString(3) + "  ·  profiles are normal GIMX files;\na backup (.bak) is made before each save.", Theme.Small, Theme.Muted));
            aflow.Resize += (s, e) => { delayHelp.Width = upHelp.Width = Math.Max(200, aflow.ClientSize.Width - 8); };
            flow.Resize += (s, e) => { int w = Math.Max(200, flow.ClientSize.Width - 150); exeBox.Width = dirBox.Width = Math.Min(620, w); };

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
