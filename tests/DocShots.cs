// Main screenshots for README.md and docs/features.md, made with simulated hardware:
//   SDL virtual joysticks "SC-Link Hub" (wheel base), "Pedal Input" (pedals), "FANATEC Wheel" (rim buttons),
//   tests/fake/readme-gimx.sh as gimx (540° wheel base, the game asks for 900°, wheel turned 90° to the right)
//   and tests/fake/fake-ps5.py as a PS5 sending GT7 telemetry on 127.0.0.1.
// Usage: mono DocShots.exe <output folder>
// Needs: an X display, SDL2 >= 2.0.14, ImageMagick's import, python3 with pycryptodome.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GimxCockpit.Core;
using GimxCockpit.UI;

static class DocShots
{
    [StructLayout(LayoutKind.Sequential)]
    struct VirtualDesc
    {
        public ushort version, type, naxes, nbuttons, nhats, vendor_id, product_id, padding;
        public uint button_mask, axis_mask; public IntPtr name, userdata, Update, SetPlayerIndex, Rumble, RumbleTriggers, SetLED, SendEffect;
    }
    [DllImport("SDL2")] static extern int SDL_JoystickAttachVirtualEx(ref VirtualDesc d);
    [DllImport("SDL2")] static extern IntPtr SDL_JoystickOpen(int index);
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualAxis(IntPtr j, int axis, short value);

    static IntPtr Attach(string name, int axes, int buttons)
    {
        var d = new VirtualDesc { version = 1, type = 3, naxes = (ushort)axes, nbuttons = (ushort)buttons, vendor_id = 0x16d0, product_id = 0x0d5a, name = Marshal.StringToHGlobalAnsi(name) };
        return SDL_JoystickOpen(SDL_JoystickAttachVirtualEx(ref d));
    }

    static string outDir;
    static void Wait(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }

    static void Shot(string file, Rectangle crop)
    {
        Application.DoEvents();
        string full = Path.Combine(Path.GetTempPath(), "doc_full.png");
        using (var p = Process.Start(new ProcessStartInfo("import", "-window root " + full) { UseShellExecute = false })) p.WaitForExit();
        using (var img = new Bitmap(full))
        {
            crop.Intersect(new Rectangle(0, 0, img.Width, img.Height));
            using (var part = img.Clone(crop, img.PixelFormat)) part.Save(Path.Combine(outDir, file), System.Drawing.Imaging.ImageFormat.Png);
        }
        Console.WriteLine("screenshot " + file);
    }

    // shows a page by its place in the side menu: 0 Drive, 1 Dashboard, 2 GT7 FFB, 3 Wheel LEDs, 4 Settings, 5 Log
    static void ClickTab(Form form, int index)
    {
        typeof(MainForm).GetMethod("ShowPage", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { index });
    }

    static Control FindCard(Control root, string heading)
    {
        var c = root as Card;
        if (c != null && c.Heading == heading) return c;
        foreach (Control k in root.Controls) { var r = FindCard(k, heading); if (r != null) return r; }
        return null;
    }

    static Control FindType(Control root, string typeName)
    {
        if (root.GetType().Name == typeName) return root;
        foreach (Control c in root.Controls) { var r = FindType(c, typeName); if (r != null) return r; }
        return null;
    }

    [STAThread]
    static void Main(string[] args)
    {
        outDir = Path.GetFullPath(args.Length > 0 ? args[0] : "docs/screenshots");
        Directory.CreateDirectory(outDir);
        string dir = Path.Combine(Path.GetTempPath(), "cockpit_docshots");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        string cfgDir = Path.Combine(dir, "config");
        Directory.CreateDirectory(cfgDir);

        var ps5 = Process.Start(new ProcessStartInfo("python3", Path.GetFullPath("tests/fake/fake-ps5.py")) { UseShellExecute = false });
        try
        {
            var sample = GimxProfile.LoadFromString(File.ReadAllText("tests/fixtures/sample-g27-brook.xml"), "Simucube PS5.xml");
            sample.ForceFeedback.WheelRange = 540;
            File.WriteAllText(Path.Combine(cfgDir, "Simucube PS5.xml"), sample.ToXml());

            var settings = AppSettings.Load(Path.Combine(dir, "settings.txt"));
            settings.GimxExe = Path.GetFullPath("tests/fake/readme-gimx.sh");
            settings.ConfigDir = cfgDir; settings.Port = "COM4"; settings.Profile = "Simucube PS5.xml";
            settings.ShowForceFeedback = true;
            settings.Ps5Ip = "127.0.0.1";
            settings.TelemetryEnrichFfb = true;
            settings.FfbStrength = 0.35;
            settings.ReconnectButton = new InputRef { DeviceName = "FANATEC Wheel", DeviceId = 0, Index = 18 };
            settings.FfbToggleButton = new InputRef { DeviceName = "FANATEC Wheel", DeviceId = 0, Index = 19 };
            // the Gr.3 car of tests/fake/fake-ps5.py has its own settings, as do two more cars
            settings.SetTuning(3405, "strength", 0.30); settings.SetTuning(3405, "engine", 0.8); settings.SetTuning(3405, "spin", 1.4);
            settings.SetTuning(3405, "lock", 1.2); settings.SetTuning(3405, "kerb", 0.7);
            settings.SetTuning(3245, "kerb", 0.9);
            settings.SetTuning(296, "engine", 1.2);
            settings.Save();

            Application.EnableVisualStyles();
            Environment.SetEnvironmentVariable("SDL_JOYSTICK_HIDAPI", "0");
            var app = new AppState { Settings = settings };
            app.Input.Init(null);
            var wheelBase = Attach("SC-Link Hub", 1, 0);
            var pedals = Attach("Pedal Input", 3, 0);
            Attach("FANATEC Wheel", 0, 40);
            app.Input.Poll();
            SDL_JoystickSetVirtualAxis(wheelBase, 0, 10923);   // 90° on a 540° base
            SDL_JoystickSetVirtualAxis(pedals, 0, 26000);      // throttle about 90 %
            SDL_JoystickSetVirtualAxis(pedals, 1, -32768);     // brake released
            SDL_JoystickSetVirtualAxis(pedals, 2, -32768);
            app.LoadProfile("Simucube PS5.xml");

            var form = new MainForm(app, null) { StartPosition = FormStartPosition.Manual, Left = 0, Top = 0 };
            form.Show();
            Wait(800);
            Func<Rectangle> client = () => form.RectangleToScreen(form.ClientRectangle);

            Func<string, ScrollableControl> scrollOf = pageName => (ScrollableControl)FindType(FindType(form, pageName), "ScrollPage");

            ClickTab(form, 4);          // Settings with the profile, before GIMX runs (buttons can only be assigned then)
            int normalHeight = form.Height;
            form.Height = 1090;         // the whole profile without scrolling
            Wait(1500);
            Shot("profile.png", client());
            form.Height = normalHeight;

            form.GetType().GetMethod("StartGimx", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
            Wait(3000);
            ClickTab(form, 0);
            Wait(1200);
            Shot("drive.png", client());

            ClickTab(form, 1);
            Wait(5000);
            Shot("dashboard.png", client());

            ClickTab(form, 2);
            Wait(1500);
            Shot("gt7-ffb.png", client());
            var carCard = FindCard(FindType(form, "FfbPage"), "Settings for");
            var cr = carCard.RectangleToScreen(carCard.ClientRectangle); cr.Inflate(6, 6);
            Shot("car-settings.png", cr);

            ClickTab(form, 3);
            Wait(1500);
            Shot("wheel-leds.png", client());

            ClickTab(form, 4);
            Wait(600);
            var page = FindType(form, "SettingsPage");
            // show Windows paths and the bundled gimx.exe instead of the test paths of this harness
            Action<string, string> set = (field, text) => ((Control)page.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(page)).Text = text;
            set("ps5Box", "192.168.1.42");     // a typical home network address
            set("exeBox", @"C:\GIMX Cockpit\gimx.exe");
            set("dirBox", @"C:\Users\you\AppData\Roaming\gimx\config");
            var exeState = (Label)page.GetType().GetField("exeState", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(page);
            var dirState = (Label)page.GetType().GetField("dirState", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(page);
            exeState.Text = "\u2713 improved gimx.exe included with GIMX Cockpit"; exeState.ForeColor = Theme.Ok;
            dirState.Text = "\u2713 1 profile"; dirState.ForeColor = Theme.Ok;
            scrollOf("SettingsPage").AutoScrollPosition = new Point(0, 5000);
            Wait(600);
            Shot("settings.png", client());

            app.Runner.Stop();
            Wait(1000);
            form.Close();
        }
        finally
        {
            try { ps5.Kill(); } catch (Exception) { }
        }
    }
}
