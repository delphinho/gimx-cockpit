using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GimxCockpit.Core;

static class T
{
    public static int Fails, Passes;
    public static void Check(bool ok, string what)
    {
        if (ok) { Passes++; Console.WriteLine("ok: " + what); }
        else { Fails++; Console.WriteLine("FAIL: " + what); }
    }
}

static class CoreTests
{
    static int Run()
    {
        // ---------- pedal calibration ----------
        int lv, hv, lc, hc;
        var cal = new PedalCalibration(32767, -32768);          // Logitech style: pressed = negative
        cal.ToCorrection(out lv, out hv, out lc, out hc);
        T.Check(lc == -8192, "falling pedal coefficient matches GIMX example (-8192), got " + lc);
        T.Check(PedalCalibration.Apply(32767, lv, hv, lc, hc) == 0, "falling pedal: rest -> 0");
        T.Check(Math.Abs(PedalCalibration.Apply(-32768, lv, hv, lc, hc) - 32767) <= 1, "falling pedal: full -> 32767");
        T.Check(Math.Abs(PedalCalibration.Apply(0, lv, hv, lc, hc) - 16383) <= 2, "falling pedal: half -> ~16383");

        cal = new PedalCalibration(-32768, 32767);              // pressed = positive
        cal.ToCorrection(out lv, out hv, out lc, out hc);
        T.Check(PedalCalibration.Apply(-32768, lv, hv, lc, hc) == 0, "rising pedal: rest -> 0");
        T.Check(PedalCalibration.Apply(-40000, lv, hv, lc, hc) == 0, "rising pedal: below rest stays 0");
        T.Check(Math.Abs(PedalCalibration.Apply(32767, lv, hv, lc, hc) - 32767) <= 1, "rising pedal: full -> 32767");

        cal = new PedalCalibration(-30000, 25000);              // partial travel (load cell)
        cal.ToCorrection(out lv, out hv, out lc, out hc);
        T.Check(PedalCalibration.Apply(-30000, lv, hv, lc, hc) == 0, "partial pedal: rest -> 0");
        T.Check(Math.Abs(PedalCalibration.Apply(25000, lv, hv, lc, hc) - 32767) <= 2, "partial pedal: full -> 32767");
        var back = PedalCalibration.FromCorrection(lv, hv, lc, hc);
        T.Check(back != null && back.Rest == -30000 && Math.Abs(back.Full - 25000) <= 2, "calibration survives save/load");

        // ---------- multipliers ----------
        var g27 = EmulatedWheel.Find("G27 PS3");
        double scale = 16383 / 255.0;
        T.Check(Math.Abs(g27.WheelMultiplier() * scale * 32767 - 8192) < 1, "G27: full Simucube axis -> full G27 wheel axis");
        T.Check(Math.Abs(g27.WheelMultiplier() - 0.0039) < 0.0001, "G27 wheel multiplier ~0.0039 like the official configs");
        T.Check(Math.Abs(g27.PedalMultiplier() * 32767 - 255) < 1, "G27: full pedal -> 255");
        var g29 = EmulatedWheel.Find("G29 PS4");
        T.Check(Math.Abs(g29.WheelMultiplier() * (65535 / 255.0) * 32767 - 32768) < 1, "G29: full axis -> full wheel axis");

        // ---------- profile: edit an official GIMX config ----------
        string official = File.ReadAllText(Fixture("OFFICIAL_XML", "official-g920-g29.xml"));
        var p = GimxProfile.LoadFromString(official, "test.xml");
        T.Check(p.ControllerType == "G29 PS4", "reads controller type");
        T.Check(p.Wheel.Input != null && p.Wheel.Input.DeviceName == "Logitech G920 Driving Force Racing Wheel" && p.Wheel.Input.Index == 0, "reads wheel axis");
        T.Check(p.Gas.Input != null && p.Gas.Input.Index == 1 && p.Brake.Input.Index == 2 && p.Clutch.Input.Index == 3, "reads pedal axes");
        T.Check(p.Gas.Calibration != null && p.Gas.Calibration.Rest == 32767, "reads pedal calibration from corrections");
        T.Check(p.Buttons.ContainsKey("abs_axis_9") && p.Buttons["abs_axis_9"].Index == 0, "reads button mapping (cross = button 0)");
        T.Check(p.ForceFeedback.Device != null && !p.ForceFeedback.Invert, "reads force feedback device");

        // switch to the Simucube setup
        var sc = "Simucube 3 Pro";
        p.ControllerType = "G27 PS3";
        p.Wheel.Input = new InputRef { DeviceName = sc, DeviceId = 0, Index = 0 };
        p.Gas.Input = new InputRef { DeviceName = "SC-Link Hub", DeviceId = 0, Index = 1 };
        p.Gas.Calibration = new PedalCalibration(-32768, 32767);
        p.Brake.Input = new InputRef { DeviceName = "SC-Link Hub", DeviceId = 0, Index = 2 };
        p.Brake.Calibration = new PedalCalibration(-32768, 20000);
        p.Clutch.Input = null;
        p.Buttons.Clear();
        p.Buttons["abs_axis_9"] = new InputRef { DeviceName = sc, Index = 4 };
        p.Buttons["abs_axis_1"] = new InputRef { DeviceName = sc, Index = 7 };
        p.ForceFeedback.Device = new InputRef { DeviceName = sc };
        p.ForceFeedback.WheelRange = 900;
        p.ForceFeedback.Constant = 80;
        string xml = p.ToXml();
        File.WriteAllText("/tmp/cockpit_out.xml", xml);

        T.Check(xml.Contains("type=\"G27 PS3\""), "writes controller type");
        T.Check(xml.Contains("<force_feedback wheel_range=\"900\">"), "writes wheel_range");
        T.Check(xml.Contains("constant=\"80\""), "writes FFB gain");
        T.Check(!xml.Contains("Logitech G920"), "old wheel mappings fully replaced");
        T.Check(xml.Contains("<mouse_options_list />") || xml.Contains("<mouse_options_list/>"), "keeps sections it does not manage");

        var q = GimxProfile.LoadFromString(xml, "x.xml");
        T.Check(q.ControllerType == "G27 PS3", "reload: type");
        T.Check(q.Wheel.Input.DeviceName == sc, "reload: wheel");
        T.Check(q.Clutch.Input == null, "reload: clutch unmapped");
        T.Check(q.Brake.Calibration != null && q.Brake.Calibration.Rest == -32768 && Math.Abs(q.Brake.Calibration.Full - 20000) <= 2, "reload: brake calibration");
        T.Check(q.Buttons.Count == 2 && q.Buttons["abs_axis_1"].Index == 7, "reload: buttons");
        T.Check(q.ForceFeedback.WheelRange == 900 && q.ForceFeedback.Constant == 80, "reload: force feedback");

        // unchanged axes keep the user's own values (multiplier 0.008, correction -8192)
        var keep = GimxProfile.LoadFromString(official, "keep.xml");
        keep.ForceFeedback.WheelRange = 900;
        string kept = keep.ToXml();
        T.Check(kept.Contains("multiplier=\"0.008\"") && kept.Contains("multiplier=\"0.0039\""), "unchanged axes keep their multipliers");
        T.Check(kept.Contains("low_coef=\"-8192\""), "unchanged calibration keeps its correction values");
        keep.Gas.Calibration = new PedalCalibration(-32768, 32767);
        T.Check(!keep.ToXml().Contains("low_value=\"32767\" low_coef=\"-8192\" high_value=\"0\" high_coef=\"0\">\n          <device type=\"joystick\" id=\"0\" name=\"Logitech G920 Driving Force Racing Wheel\" />\n          <event type=\"axis\" id=\"1\""), "new calibration replaces the old one");

        // PS combo for the Brook adapter: one wheel button -> Select + Start together (G27)
        var ps = GimxProfile.LoadFromString(File.ReadAllText(Fixture("USER_XML", "sample-g27-brook.xml")), "ps.xml");
        T.Check(ps.ControllerType == "G27 PS3" && ps.PsCombo != null && ps.ControllerType == "G27 PS3" && ps.PsCombo.Index == 21, "user profile: PS combo read back (button 22)");
        var selBefore = ps.Buttons[EmulatedWheel.SelectId].Index; var startBefore = ps.Buttons[EmulatedWheel.StartId].Index;
        ps.PsCombo = new InputRef { DeviceName = "FANATEC Wheel", DeviceId = 0, Index = 40 };
        string psXml = ps.ToXml();
        File.WriteAllText("/tmp/cockpit_ps.xml", psXml);
        int comboEntries = System.Text.RegularExpressions.Regex.Matches(psXml, "<event type=\"button\" id=\"40\" />").Count;
        T.Check(comboEntries == 2, "PS combo writes two mappings (Select and Start), got " + comboEntries);
        var ps2 = GimxProfile.LoadFromString(psXml, "ps2.xml");
        T.Check(ps2.PsCombo != null && ps2.PsCombo.Index == 40, "PS combo is recognised again when loading");
        T.Check(ps2.Buttons[EmulatedWheel.SelectId].Index == selBefore && ps2.Buttons[EmulatedWheel.StartId].Index == startBefore,
                "the normal Select and Start buttons stay as they were");
        T.Check(!EmulatedWheel.Find("G29 PS4").NeedsPsCombo && EmulatedWheel.Find("G27 PS3").NeedsPsCombo, "only wheels without PS button use the combo");

        // keyboard mappings and macros are kept
        string withKeyboard = official.Replace("<button_map>",
            "<button_map>\n        <button id=\"abs_axis_2\" label=\"\">\n          <device type=\"keyboard\" id=\"0\" name=\"\"/>\n          <event type=\"button\" id=\"p\"/>\n        </button>")
            .Replace("</configuration>", "  <macros>KEYDOWN a</macros>\n    </configuration>");
        var k = GimxProfile.LoadFromString(withKeyboard, "k.xml");
        k.ForceFeedback.WheelRange = 540;
        string kx = k.ToXml();
        T.Check(kx.Contains("type=\"keyboard\""), "keeps keyboard mappings");
        T.Check(kx.Contains("<macros>KEYDOWN a</macros>"), "keeps macros");
        T.Check(kx.IndexOf("<force_feedback", StringComparison.Ordinal) < kx.IndexOf("<macros>", StringComparison.Ordinal), "force_feedback stays before macros");

        // new profile from scratch
        var n = GimxProfile.CreateNew("/tmp/cockpit_new.xml");
        n.Wheel.Input = new InputRef { DeviceName = sc, Index = 0 };
        n.Wheel.Invert = true;
        n.ForceFeedback.Device = new InputRef { DeviceName = sc };
        n.Save();
        var n2 = GimxProfile.Load("/tmp/cockpit_new.xml");
        T.Check(n2.Wheel.Input != null && n2.Wheel.Invert, "new profile: saved and reloaded (inverted wheel)");
        n2.Save();
        T.Check(File.Exists("/tmp/cockpit_new.xml.bak"), "keeps a .bak backup when saving");

        // ---------- gimx output ----------
        var now = DateTime.Now;
        var s = GimxOutput.Parse("0 1234.567890, wheel (-1234), gas (200), cross (255)", now);
        T.Check(s.Kind == LineKind.Status && s.Axes["wheel"] == -1234 && s.Axes["gas"] == 200 && s.Axes["cross"] == 255, "parses status line");
        s = GimxOutput.Parse("0 1234.567890", now);
        T.Check(s.Kind == LineKind.Status && s.Axes.Count == 0, "parses idle status line");
        var re = GimxOutput.Parse("Warning: the console initialised the wheel again (#1 since start), as after a reconnect of the wheel adapter (Brook)", now);
        T.Check(re.Kind == LineKind.Warning, "console re-init: shown as a warning");
        T.Check(GimxOutput.Parse("the console initialised the wheel", now).Kind == LineKind.Info, "console init at start: info");
        s = GimxOutput.Parse("< CONSTANT, level: -5000", now);
        T.Check(s.Kind == LineKind.ForceFeedback && s.ConstantForce == -5000, "parses constant force");
        s = GimxOutput.Parse("adjust your wheel range to 599 degrees", now);
        T.Check(s.Kind == LineKind.Range && s.RequestedRange == 599, "parses requested range (old gimx)");
        s = GimxOutput.Parse("steering scaled for a 599 degrees range requested by the game (wheel base: 900 degrees)", now);
        T.Check(s.Kind == LineKind.Range && s.RequestedRange == 599, "parses requested range (patched gimx)");
        s = GimxOutput.Parse("[2026-12-10 17:13:15] gimx: connection lost: read error on the adapter serial port", now);
        T.Check(s.Kind == LineKind.ConnectionLost, "detects connection loss");
        s = GimxOutput.Parse("[2026-12-10 17:13:15] gimx: joystick 1 (Simucube 3 Pro) disconnected, waiting for it to come back...", now);
        T.Check(s.Kind == LineKind.ConnectionLost, "detects wheel disconnect");
        s = GimxOutput.Parse("can't open serial port COM3", now);
        T.Check(s.Kind == LineKind.Error, "detects errors");

        // ---------- settings ----------
        var st = AppSettings.Load("/tmp/cockpit_settings.txt");
        st.Port = "COM3"; st.Profile = "Simucube.xml"; st.AutoRestart = false; st.RestartDelaySeconds = 5;
        st.Save();
        var st2 = AppSettings.Load("/tmp/cockpit_settings.txt");
        T.Check(st2.Port == "COM3" && st2.Profile == "Simucube.xml" && !st2.AutoRestart && st2.RestartDelaySeconds == 5, "settings round trip");
        T.Check(GimxPaths.BuildArguments("COM3", "Simucube 3.xml", true) == "--status --nograb --force-updates --config \"Simucube 3.xml\" --port COM3 --debug.haptic", "gimx arguments");

        // ---- effect strengths per car (Gr.1-Gr.4) ----
        T.Check(CarDb.RaceGroup(3405) == "Gr.3" && CarDb.Name(3405) == "Audi R8 LMS Evo '19", "car list: Gr.3 car");
        T.Check(CarDb.RaceGroup(3337) == null && CarDb.Name(3337) == "Alpine A110 '17", "car list: road car");
        T.Check(CarDb.RaceGroup(999999) == null && CarDb.Name(999999) == "Car #999999", "car list: unknown car");
        var ct = AppSettings.Load("/tmp/cockpit_cars.txt");
        if (File.Exists(ct.FilePath)) File.Delete(ct.FilePath);
        ct = AppSettings.Load("/tmp/cockpit_cars.txt");
        ct.FfbStrength = 0.35; ct.FfbGainKerb = 1.0;
        ct.SetTuning(3405, "kerb", 0.7);                 // Gr.3: own settings, standard unchanged
        ct.SetTuning(3405, "strength", 0.30);
        T.Check(ct.HasOwnTuning(3405) && Math.Abs(ct.EffectiveTuning(3405).Kerb - 0.7) < 1e-9 && ct.FfbGainKerb == 1.0
                && Math.Abs(ct.EffectiveTuning(3405).Strength - 0.30) < 1e-9 && ct.FfbStrength == 0.35, "per car: Gr.3 car gets its own");
        ct.SetTuning(3337, "spin", 1.4);                 // road car: changes the standard
        T.Check(!ct.HasOwnTuning(3337) && Math.Abs(ct.FfbGainSpin - 1.4) < 1e-9 && Math.Abs(ct.EffectiveTuning(3405).Spin - 1.0) < 1e-9,
                "per car: road car changes the standard");
        ct.Save();
        var ct2 = AppSettings.Load("/tmp/cockpit_cars.txt");
        T.Check(ct2.HasOwnTuning(3405) && Math.Abs(ct2.EffectiveTuning(3405).Kerb - 0.7) < 0.005 && Math.Abs(ct2.EffectiveTuning(3337).Spin - 1.4) < 0.005,
                "per car: saved and reloaded");
        ct2.AlsoChangeStandard = true;
        ct2.SetTuning(3405, "impact", 0.0);
        T.Check(Math.Abs(ct2.EffectiveTuning(3405).Impact) < 1e-9 && Math.Abs(ct2.FfbGainImpact) < 1e-9, "per car: also change standard");
        ct2.AlsoChangeStandard = false;
        ct2.SetTuning(3405, "impact", 0.5);
        T.Check(Math.Abs(ct2.EffectiveTuning(3405).Impact - 0.5) < 1e-9 && Math.Abs(ct2.FfbGainImpact) < 1e-9, "per car: switch off = car only");
        ct2.PerCarFfb = false;
        T.Check(Math.Abs(ct2.EffectiveTuning(3405).Kerb - 1.0) < 1e-9, "per car: off = standard for every car");
        ct2.PerCarFfb = true;
        ct2.ForgetCar(3405);
        T.Check(!ct2.HasOwnTuning(3405) && Math.Abs(ct2.EffectiveTuning(3405).Kerb - 1.0) < 1e-9, "per car: reset to standard");

        // ---- update check ----
        string tag, url;
        T.Check(UpdateCheck.Parse("{\"url\":\"x\",\"html_url\":\"https://github.com/delphinho/gimx-cockpit/releases/tag/v1.8.0\",\"tag_name\": \"v1.8.0\"}", out tag, out url)
                && tag == "v1.8.0" && url == "https://github.com/delphinho/gimx-cockpit/releases/tag/v1.8.0", "update check: reads tag and link");
        T.Check(UpdateCheck.IsNewer("v1.8.0", new Version(1, 7, 1, 0)) && UpdateCheck.IsNewer("v1.7.2", new Version(1, 7, 1, 0))
                && !UpdateCheck.IsNewer("v1.7.1", new Version(1, 7, 1, 0)) && !UpdateCheck.IsNewer("v1.6.0", new Version(1, 7, 1, 0))
                && !UpdateCheck.IsNewer("nightly", new Version(1, 7, 1, 0)), "update check: compares versions");

        Console.WriteLine(T.Fails == 0 ? "ALL CORE TESTS PASSED (" + T.Passes + ")" : T.Fails + " CORE TESTS FAILED");
        return T.Fails == 0 ? 0 : 1;
    }

    // test profiles: tests/fixtures, or a path given in an environment variable
    static string Fixture(string env, string file)
    {
        string p = Environment.GetEnvironmentVariable(env);
        return string.IsNullOrEmpty(p) ? Path.Combine("tests", Path.Combine("fixtures", file)) : p;
    }

    static int Main() { return Run(); }
}
