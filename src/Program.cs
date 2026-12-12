using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using GimxCockpit.Core;
using GimxCockpit.UI;

[assembly: System.Reflection.AssemblyTitle("GIMX Cockpit")]
[assembly: System.Reflection.AssemblyVersion("1.6.0.0")]

namespace GimxCockpit
{
    static class Program
    {
        static bool IsWindows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        static bool IsAdmin()
        {
            if (!IsWindows) return true;
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        [STAThread]
        static void Main(string[] args)
        {
            // Like gimx-launcher, run GIMX with administrator rights (process priority, timers).
            // GIMX inherits them from this app, so the app asks once at startup.
            string note = null;
            bool noElevate = Array.IndexOf(args, "--no-admin") >= 0;
            if (IsWindows && !IsAdmin() && !noElevate)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--no-admin --elevated") { UseShellExecute = true, Verb = "runas" });
                    return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    note = "Started without administrator rights. If GIMX does not work properly, run GIMX Cockpit as administrator.";
                }
            }

            bool created;
            using (var mutex = new Mutex(true, "GimxCockpitSingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("GIMX Cockpit is already running.", "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var app = new AppState { Settings = AppSettings.Load() };
                app.Runner.AutoRestart = app.Settings.AutoRestart;
                app.Runner.RestartDelaySeconds = app.Settings.RestartDelaySeconds;

                string gimx = app.GimxExe;
                app.Input.Init(string.IsNullOrEmpty(gimx) ? null : Path.GetDirectoryName(gimx));

                if (!string.IsNullOrEmpty(app.Settings.Profile) && File.Exists(Path.Combine(app.ConfigDir, app.Settings.Profile)))
                {
                    try { app.LoadProfile(app.Settings.Profile); }
                    catch (Exception ex) { note = "The last profile could not be loaded: " + ex.Message; }
                }
                else
                {
                    var first = GimxPaths.ListProfiles(app.ConfigDir);
                    if (first.Length > 0) { try { app.LoadProfile(first[0]); } catch (Exception) { } }
                }

                Application.ThreadException += (s, e) =>
                    MessageBox.Show("Unexpected error:\n" + e.Exception.Message, "GIMX Cockpit", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Run(new MainForm(app, note));
            }
        }
    }
}
