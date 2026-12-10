// Screenshot of the Drive tab for the README, with realistic data:
// wheel base range 540°, the game asks for 900°, the wheel is turned 90° to the right.
// Needs: tests/fixtures/sample-g27-brook.xml, tests/fake/readme-gimx.sh, an X display and ImageMagick's import.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using GimxCockpit.Core;
using GimxCockpit.UI;

static class ReadmeShot
{
    static void Wait(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }

    [STAThread]
    static void Main(string[] args)
    {
        string outFile = args.Length > 0 ? args[0] : "drive.png";
        string dir = Path.Combine(Path.GetTempPath(), "cockpit_readme");
        string cfgDir = Path.Combine(dir, "config");
        Directory.CreateDirectory(cfgDir);
        var profile = GimxProfile.LoadFromString(File.ReadAllText("tests/fixtures/sample-g27-brook.xml"), "Simucube PS5.xml");
        profile.ForceFeedback.WheelRange = 540;
        File.WriteAllText(Path.Combine(cfgDir, "Simucube PS5.xml"), profile.ToXml());

        var settings = AppSettings.Load(Path.Combine(dir, "settings.txt"));
        settings.GimxExe = Path.GetFullPath("tests/fake/readme-gimx.sh");
        settings.ConfigDir = cfgDir; settings.Port = "COM4"; settings.Profile = "Simucube PS5.xml";
        settings.ShowForceFeedback = true;
        settings.Save();

        Application.EnableVisualStyles();
        var app = new AppState { Settings = settings };
        app.Input.Init(null);
        app.LoadProfile("Simucube PS5.xml");
        var form = new MainForm(app, null) { Width = 1320, Height = 860, StartPosition = FormStartPosition.Manual, Left = 0, Top = 0 };
        form.Show();
        Wait(800);
        var start = form.GetType().GetMethod("StartGimx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        start.Invoke(form, null);
        Wait(3000);
        using (var p = Process.Start(new ProcessStartInfo("import", "-window root " + outFile) { UseShellExecute = false })) p.WaitForExit();
        Console.WriteLine("game range " + app.GameRange + ", your wheel " + app.RunningPhysicalAngle() + ", in game " + app.GameWheelAngle());
        app.Runner.Stop();
        Wait(1500);
        form.Close();
    }
}
