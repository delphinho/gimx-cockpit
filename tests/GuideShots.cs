// Screenshots for docs/setup-guide.md, made with simulated devices (SDL virtual joysticks):
//   "SC-Link Hub" (wheel base, steering axis), "Pedal Input" (3 pedal axes), "FANATEC Wheel" (rim buttons).
// Usage: mono GuideShots.exe <output folder>   (needs an X display, SDL2 >= 2.0.14 and ImageMagick's import)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GimxCockpit.Core;
using GimxCockpit.UI;

static class GuideShots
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
    [DllImport("SDL2")] static extern int SDL_JoystickSetVirtualButton(IntPtr j, int button, byte value);

    static IntPtr Attach(string name, int axes, int buttons)
    {
        var d = new VirtualDesc { version = 1, type = 3, naxes = (ushort)axes, nbuttons = (ushort)buttons, vendor_id = 0x16d0, product_id = 0x0d5a, name = Marshal.StringToHGlobalAnsi(name) };
        return SDL_JoystickOpen(SDL_JoystickAttachVirtualEx(ref d));
    }

    static string outDir;
    static void Wait(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }

    static void Shot(string file, Rectangle? crop)
    {
        Application.DoEvents();
        string full = Path.Combine(Path.GetTempPath(), "guide_full.png");
        using (var p = Process.Start(new ProcessStartInfo("import", "-window root " + full) { UseShellExecute = false })) p.WaitForExit();
        using (var img = new Bitmap(full))
        {
            var r = crop ?? new Rectangle(0, 0, img.Width, img.Height);
            r.Intersect(new Rectangle(0, 0, img.Width, img.Height));
            using (var part = img.Clone(r, img.PixelFormat)) part.Save(Path.Combine(outDir, file), System.Drawing.Imaging.ImageFormat.Png);
        }
        Console.WriteLine("screenshot " + file);
    }

    static Rectangle ScreenRect(Control c, int margin = 6)
    {
        var r = c.RectangleToScreen(c.ClientRectangle);
        r.Inflate(margin, margin);
        return r;
    }

    static T FindCard<T>(Control root, Func<T, bool> pick) where T : Control
    {
        if (root is T && pick((T)root)) return (T)root;
        foreach (Control c in root.Controls) { var r = FindCard(c, pick); if (r != null) return r; }
        return null;
    }

    static void ClickTab(Form form, int index)
    {
        var tabs = new System.Collections.Generic.List<Control>();
        Action<Control> collect = null;
        collect = c => { if (c.GetType().Name == "NavTab") tabs.Add(c); foreach (Control k in c.Controls) collect(k); };
        collect(form);
        typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(tabs[index], new object[] { EventArgs.Empty });
    }

    [STAThread]
    static void Main(string[] args)
    {
        outDir = Path.GetFullPath(args.Length > 0 ? args[0] : "docs/screenshots");
        Directory.CreateDirectory(outDir);
        string dir = Path.Combine(Path.GetTempPath(), "cockpit_guide");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        string cfgDir = Path.Combine(dir, "config");
        Directory.CreateDirectory(cfgDir);

        // the finished profile: the sample profile with a 540° wheel base
        var sample = GimxProfile.LoadFromString(File.ReadAllText("tests/fixtures/sample-g27-brook.xml"), "Simucube PS5.xml");
        sample.ForceFeedback.WheelRange = 540;
        File.WriteAllText(Path.Combine(cfgDir, "Simucube PS5.xml"), sample.ToXml());

        var settings = AppSettings.Load(Path.Combine(dir, "settings.txt"));
        settings.GimxExe = Path.GetFullPath("tests/fake/readme-gimx.sh");
        settings.ConfigDir = cfgDir; settings.Port = "COM4"; settings.Profile = "Simucube PS5.xml";
        settings.Save();

        Application.EnableVisualStyles();
        Environment.SetEnvironmentVariable("SDL_JOYSTICK_HIDAPI", "0");
        var app = new AppState { Settings = settings };
        app.Input.Init(null);
        var wheelBase = Attach("SC-Link Hub", 1, 0);
        var pedals = Attach("Pedal Input", 3, 0);
        var rim = Attach("FANATEC Wheel", 0, 40);
        app.Input.Poll();
        SDL_JoystickSetVirtualAxis(wheelBase, 0, 5461);    // 45° on a 540° base
        SDL_JoystickSetVirtualAxis(pedals, 0, -32768);     // throttle released
        SDL_JoystickSetVirtualAxis(pedals, 1, -32768);
        SDL_JoystickSetVirtualAxis(pedals, 2, -32768);

        // ---- 1: a new, empty profile ----
        app.NewProfile("Simucube PS5.xml");
        var form = new MainForm(app, null) { StartPosition = FormStartPosition.Manual, Left = 0, Top = 0 };
        form.Show();
        Wait(600);
        ClickTab(form, 1);
        Wait(600);
        Shot("guide-1-new-profile.png", form.Bounds);

        // ---- 2: the finished profile ----
        app.ProfileDirty = false;
        app.LoadProfile("Simucube PS5.xml");
        var page = FindCard<UserControl>(form, c => c.GetType().Name == "ProfilePage");
        var reload = page.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                         .FirstOrDefault(m => m.GetParameters().Length == 0 && (m.Name == "LoadFromProfile" || m.Name == "OnProfileChanged" || m.Name == "Reload"));
        if (reload != null) reload.Invoke(page, null);
        // throttle about 70 %, brake a little, steering 45°
        SDL_JoystickSetVirtualAxis(pedals, 0, 13000);
        SDL_JoystickSetVirtualAxis(pedals, 1, -26000);
        Wait(1200);

        var axesCard = FindCard<Card>(form, c => c.Heading == "Wheel and pedals");
        var buttonsCard = FindCard<Card>(form, c => c.Heading == "Buttons");
        var ffbCard = FindCard<Card>(form, c => c.Heading == "Force Feedback");
        var axesRect = ScreenRect(axesCard);
        axesRect.Height = Math.Min(axesRect.Height, 410);
        Shot("guide-2-steering-pedals.png", axesRect);
        Shot("guide-4-force-feedback.png", ScreenRect(ffbCard));

        // ---- 3: calibration dialog of the throttle (step 1: pedal released) ----
        SDL_JoystickSetVirtualAxis(pedals, 0, -32768);
        Wait(300);
        var dlg = new CalibrationDialog(app, app.Profile.Gas, "Throttle") { StartPosition = FormStartPosition.Manual, Left = 360, Top = 260 };
        dlg.Show(form);
        Wait(800);
        Shot("guide-3-calibrate.png", ScreenRect(dlg, -1));
        dlg.Close();
        Wait(300);

        // ---- 5: buttons: PS clicked, waiting for a wheel button; cross pressed right now ----
        var pending = page.GetType().GetField("pendingTarget", BindingFlags.NonPublic | BindingFlags.Instance);
        pending.SetValue(page, WheelMapControl.PsComboId);
        var capture = page.GetType().GetField("buttonCapture", BindingFlags.NonPublic | BindingFlags.Instance);
        if (capture != null) capture.SetValue(page, null);
        page.GetType().GetMethod("RefreshMap", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(page, null);
        var cross = app.Profile.Buttons.ContainsKey("abs_axis_9") ? app.Profile.Buttons["abs_axis_9"] : null;
        if (cross != null) SDL_JoystickSetVirtualButton(rim, cross.Index, 1);
        Wait(900);
        Shot("guide-5-buttons.png", ScreenRect(buttonsCard));
        if (cross != null) SDL_JoystickSetVirtualButton(rim, cross.Index, 0);

        form.Close();
    }
}
