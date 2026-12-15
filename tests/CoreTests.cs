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

        // ---- strength of GT7's own force feedback, per car ----
        var gt = AppSettings.Load("/tmp/cockpit_game.txt");
        if (File.Exists(gt.FilePath)) File.Delete(gt.FilePath);
        gt = AppSettings.Load("/tmp/cockpit_game.txt");
        T.Check(Math.Abs(gt.EffectiveTuning(0).Game - 1.0) < 1e-9 && Math.Abs(gt.EffectiveTuning(3405).Game - 1.0) < 1e-9, "game strength: 100 % by default");
        gt.SetTuning(3405, "game", 0.8);
        gt.SetTuning(0, "game", 1.1);
        gt.Save();
        var gt2 = AppSettings.Load("/tmp/cockpit_game.txt");
        T.Check(Math.Abs(gt2.EffectiveTuning(3405).Game - 0.8) < 0.005 && Math.Abs(gt2.FfbGame - 1.1) < 0.005
                && Math.Abs(gt2.EffectiveTuning(3337).Game - 1.1) < 0.005,
                "game strength: per car and standard, saved and reloaded");
        var clamp = new FfbTuning(); clamp.Set("game", 5); double hi = clamp.Game; clamp.Set("game", 0); 
        T.Check(Math.Abs(hi - FfbTuning.GameMax) < 1e-9 && Math.Abs(clamp.Game - FfbTuning.GameMin) < 1e-9, "game strength: limited to 25-150 %");
        var oldCar = FfbTuning.Parse("0.30,1.00,1.00,1.00,1.00,0.70,1.00,1.00", new FfbTuning { Game = 1.2 });   // saved by 2.0
        T.Check(Math.Abs(oldCar.Kerb - 0.7) < 1e-9 && Math.Abs(oldCar.Game - 1.2) < 1e-9, "game strength: older car settings keep the standard");

        // ---- update check ----
        string tag, url;
        T.Check(UpdateCheck.Parse("{\"url\":\"x\",\"html_url\":\"https://github.com/delphinho/gimx-cockpit/releases/tag/v1.8.0\",\"tag_name\": \"v1.8.0\"}", out tag, out url)
                && tag == "v1.8.0" && url == "https://github.com/delphinho/gimx-cockpit/releases/tag/v1.8.0", "update check: reads tag and link");
        T.Check(UpdateCheck.IsNewer("v1.8.0", new Version(1, 7, 1, 0)) && UpdateCheck.IsNewer("v1.7.2", new Version(1, 7, 1, 0))
                && !UpdateCheck.IsNewer("v1.7.1", new Version(1, 7, 1, 0)) && !UpdateCheck.IsNewer("v1.6.0", new Version(1, 7, 1, 0))
                && !UpdateCheck.IsNewer("nightly", new Version(1, 7, 1, 0)), "update check: compares versions");

        // ---- shift lights ----
        Func<ushort[], int> lit = c => { int cnt = 0; foreach (var x in c) if (x != 0) cnt++; return cnt; };
        T.Check(ShiftLights.Green == 0x07E0 && ShiftLights.Yellow == 0x07FF && ShiftLights.Red == 0x001F && ShiftLights.Blue == 0xF800,
                "shift lights: BGR565 colours as the Fanatec driver uses them");
        // GT7's shift rpm 9200 (a Gr.3 car: limiter ~9600): the LEDs start at 70 % = 6440 rpm
        T.Check(lit(ShiftLights.Compute(6400, 9200, 0)) == 0, "shift lights: off below 70 % of the shift rpm");
        var half = ShiftLights.Compute(7820, 9200, 0);
        T.Check(lit(half) == 5 && half[0] == ShiftLights.Yellow && half[3] == ShiftLights.Red && half[5] == 0, "shift lights: half way = 5 LEDs");
        T.Check(lit(ShiftLights.Compute(9190, 9200, 0)) == 9, "shift lights: just below the shift rpm = all 9");
        var b1 = ShiftLights.Compute(9300, 9200, 0.01); var b2 = ShiftLights.Compute(9300, 9200, 0.01 + 1.0 / 16);
        T.Check(lit(b1) == 9 && b1[0] == ShiftLights.Blue && lit(b2) == 0, "shift lights: blink blue from GT7's shift rpm on (reachable below the limiter)");
        T.Check(lit(ShiftLights.Compute(7500, 0, 0)) == 0 && lit(ShiftLights.Compute(0, 9200, 0)) == 0, "shift lights: off without a shift rpm or engine");
        var late = new LedConfig { ShiftStartPercent = 85 };
        T.Check(lit(ShiftLights.Compute(7000, 9200, 0, late)) == 0 && lit(ShiftLights.Compute(7000, 9200, 0)) > 0, "shift lights: later start when set higher");

        // ---- LED settings and side LEDs ----
        {
            var cfg = new LedConfig();
            cfg.SetOn("spin", false); cfg.SetColour("lock", 0x123456); cfg.LapCloseSeconds = 0.8;
            var loaded = new LedConfig();
            foreach (var line in cfg.Format()) { int eq = line.IndexOf('='); loaded.Parse(line.Substring(0, eq), line.Substring(eq + 1)); }
            T.Check(!loaded.On("spin") && loaded.On("lock") && loaded.Colour("lock") == 0x123456 && Math.Abs(loaded.LapCloseSeconds - 0.8) < 1e-9,
                    "LEDs: settings survive save and load");
            var own = new LedConfig(); own.SetColour("rev1", 0x00FF00);
            T.Check(ShiftLights.Compute(7900, 9200, 0, own)[0] == ShiftLights.Green, "LEDs: own colour for the shift lights");
        }
        {
            Func<int, int, int, int, float, Telemetry> tel = (lap, total, last, best, fuel) =>
                new Telemetry { Valid = true, Flags = Telemetry.FlagOnTrack, CarMs = 30, Rpm = 5000, Lap = lap, TotalLaps = total,
                                LastLapMs = last, BestLapMs = best, Fuel = fuel, FuelCapacity = 100 };
            var cfg = new LedConfig();
            var none = new Effects();
            Func<ushort[], int> litCount = a => a.Count(v => v != 0);

            // lock-up on the left, from the bottom up; nothing at walking pace; a switched-off effect stays dark
            var sl = new SideLights();
            sl.Update(true, tel(1, 0, -1, -1, 100), none, 0, cfg);
            var lk = sl.Update(true, tel(1, 0, -1, -1, 100), new Effects { Lockup = 0.4f }, 0.016, cfg);
            T.Check(lk[2] == cfg.Wheel("lock") && lk[1] == cfg.Wheel("lock") && lk[0] == 0 && lk[5] == cfg.Wheel("lock") && lk[4] == cfg.Wheel("lock") && litCount(lk) == 4,
                    "side LEDs: lock-up fills both sides from the bottom");
            var both = sl.Update(true, tel(1, 0, -1, -1, 100), new Effects { Lockup = 0.2f, Wheelspin = 0.9f }, 0.5, cfg);
            T.Check(both[0] == cfg.Wheel("spin") && both[3] == cfg.Wheel("spin") && litCount(both) == 6, "side LEDs: lock-up and wheelspin at once = the stronger one");
            var slow = tel(1, 0, -1, -1, 100); slow.CarMs = 1;
            var sl2 = new SideLights(); sl2.Update(true, slow, none, 0, cfg);
            T.Check(litCount(sl2.Update(true, slow, new Effects { Lockup = 1, Wheelspin = 1 }, 0.016, cfg)) == 0, "side LEDs: no slip lights below 10 km/h");
            var off = new LedConfig(); off.SetOn("spin", false);
            var sl3 = new SideLights(); sl3.Update(true, tel(1, 0, -1, -1, 100), none, 0, off);
            T.Check(litCount(sl3.Update(true, tel(1, 0, -1, -1, 100), new Effects { Wheelspin = 1 }, 0.016, off)) == 0, "side LEDs: a switched-off effect stays dark");
            var lockOnly = sl3.Update(true, tel(1, 0, -1, -1, 100), new Effects { Wheelspin = 1, Lockup = 0.3f }, 1.0, off);
            T.Check(litCount(lockOnly) == 2 && lockOnly[2] == off.Wheel("lock"), "side LEDs: with wheelspin off, a weaker lock-up still shows");

            // lap times: nothing after the first lap, then best / close / slower
            var lt = new SideLights(); double t0 = 100;
            lt.Update(true, tel(1, 0, -1, -1, 100), none, t0, cfg);
            var a1 = lt.Update(true, tel(2, 0, 90000, 90000, 100), none, t0 += 1, cfg);
            T.Check(litCount(a1) == 0, "lap time: nothing after the first lap (no best yet)");
            var a2 = lt.Update(true, tel(3, 0, 89500, 89500, 100), none, t0 += 90, cfg);
            var a3 = lt.Update(true, tel(4, 0, 89800, 89500, 100), none, t0 += 90, cfg);
            var a4 = lt.Update(true, tel(5, 0, 91000, 89500, 100), none, t0 += 90, cfg);
            var a5 = lt.Update(true, tel(5, 0, 91000, 89500, 100), none, t0 += 2.5, cfg);
            T.Check(a2[0] == cfg.Wheel("lap_best") && litCount(a2) == 6 && a3[0] == cfg.Wheel("lap_close") && a4[0] == cfg.Wheel("lap_slow") && litCount(a5) == 0,
                    "lap time: green for a best lap, yellow within 0.5 s, red when slower, then off");

            // last lap: white after the lap-time light; finish: checkered when the counter passes the race laps
            var race = new SideLights(); double r0 = 0;
            race.Update(true, tel(2, 3, 90000, 90000, 100), none, r0, cfg);
            var rb1 = race.Update(true, tel(3, 3, 90500, 90000, 100), none, r0 += 90, cfg);
            var rb2 = race.Update(true, tel(3, 3, 90500, 90000, 100), none, r0 += 2.5, cfg);
            T.Check(rb1[0] == cfg.Wheel("lap_close") && rb2[0] == cfg.Wheel("lastlap") && litCount(rb2) == 6, "last lap: white after the lap-time light");
            var rb3 = race.Update(true, tel(4, 3, 89000, 89000, 100), none, r0 += 90, cfg);
            T.Check(litCount(rb3) == 3 && (rb3[0] == cfg.Wheel("finish") || rb3[1] == cfg.Wheel("finish")), "finish: checkered pattern when the race is over");
            var race2 = new SideLights();
            race2.Update(true, tel(3, 3, 90000, 90000, 100), none, 0, cfg);
            race2.Update(true, tel(3, 3, 90000, 90000, 100), none, 20, cfg);
            var c1 = race2.Update(true, tel(3, 3, 89000, 89000, 100), none, 90, cfg);
            T.Check(litCount(c1) == 3, "finish: also when GT7 keeps the counter on the last lap");

            // fuel: yellow below 3 laps, red below 2; none if it lasts to the end or nothing is used; refuelling doesn't count
            var fu = new SideLights();
            fu.Update(true, tel(1, 0, -1, -1, 60), none, 0, cfg);
            fu.Update(true, tel(2, 0, 90000, 90000, 50), none, 90, cfg);
            T.Check(fu.FuelLevel == 0 && Math.Abs(fu.FuelLapsLeft - 5) < 0.01, "fuel: 5 laps left = no warning");
            var fw = new SideLights();
            fw.Update(true, tel(1, 0, -1, -1, 40), none, 0, cfg);
            var w1 = fw.Update(true, tel(2, 0, 90000, 90000, 25), none, 90, cfg);       // 15 a lap, 1.7 laps left
            T.Check(fw.FuelLevel == 2 && w1[2] == cfg.Wheel("fuel_low") && w1[5] == cfg.Wheel("fuel_low"), "fuel: red below 2 laps");
            var fy = new SideLights(); fy.Update(true, tel(1, 0, -1, -1, 50), none, 0, cfg); fy.Update(true, tel(2, 0, 90000, 90000, 40), none, 90, cfg);
            fy.Update(true, tel(2, 0, 90000, 90000, 25), none, 100, cfg);  // 25 left at 10 a lap = 2.5 laps
            T.Check(fy.FuelLevel == 1, "fuel: yellow between 2 and 3 laps");
            var fe = new SideLights(); fe.Update(true, tel(1, 3, -1, -1, 50), none, 0, cfg); fe.Update(true, tel(2, 3, 90000, 90000, 35), none, 90, cfg);   // 2.3 laps left, 2 to go
            T.Check(fe.FuelLevel == 0, "fuel: no warning when it lasts to the finish");
            var fn = new SideLights(); fn.Update(true, tel(1, 0, -1, -1, 100), none, 0, cfg); fn.Update(true, tel(2, 0, 90000, 90000, 100), none, 90, cfg);
            T.Check(fn.FuelLevel == 0, "fuel: no warning without fuel use");
            var fr = new SideLights(); fr.Update(true, tel(1, 0, -1, -1, 30), none, 0, cfg);
            fr.Update(true, tel(1, 0, -1, -1, 90), none, 30, cfg);        // refuelled in the pits
            fr.Update(true, tel(2, 0, 90000, 90000, 80), none, 90, cfg);
            T.Check(Math.Abs(fr.FuelLapsLeft - 8) < 0.01, "fuel: a refuel doesn't spoil the consumption");

            // LED test: one side LED after another, then it ends
            ushort[] rv, sd;
            SideLights.Demo("order", 0.1, cfg, out rv, out sd); bool first = sd[0] != 0 && litCount(sd) == 1;
            SideLights.Demo("order", 3.1, cfg, out rv, out sd); bool lastOn = sd[5] != 0 && litCount(sd) == 1;
            T.Check(first && lastOn && !SideLights.Demo("order", 4, cfg, out rv, out sd), "LED test: side LEDs one after another, then it ends");
        }

        {
            // the wheel counts its side LEDs right bottom..top, then left bottom..top (checked on a Formula V2)
            var w = FanatecLeds.SideToWheel(new ushort[] { 1, 2, 3, 4, 5, 6 });   // left top, mid, bottom, right top, mid, bottom
            T.Check(w[0] == 6 && w[2] == 4 && w[3] == 3 && w[5] == 1, "side LEDs: right bottom is the wheel's first LED, left top its last");
        }

        {
            // gear on the display: seven-segment bytes as hid-fanatecff sends them
            var g3 = Display7.Encode("3"); var gr = Display7.Encode("R"); var n123 = Display7.Encode("123"); var blank = Display7.Encode("");
            T.Check(g3[0] == 0 && g3[1] == 79 && g3[2] == 0 && gr[1] == 80 && n123[0] == 6 && n123[1] == 91 && n123[2] == 79 && blank[0] + blank[1] + blank[2] == 0,
                    "display: gear in the middle, 3 characters as they are, blank");
            T.Check(Display7.Encode("1.5")[1] == (6 | Display7.Dot) && Display7.Encode("N")[1] == 84, "display: dot after a character, N for neutral");
            var gc = new LedConfig { Gear = false }; var gl = new LedConfig();
            foreach (var line in gc.Format()) { int eq = line.IndexOf('='); gl.Parse(line.Substring(0, eq), line.Substring(eq + 1)); }
            T.Check(!gl.Gear && Display7.Demo(0.5) == "123" && Display7.Demo(1.1) == "R", "display: setting saved, test shows 123 then the gears");
        }

        {
            // lap times: running time from the lap counter, completed laps from GT7's last lap time, pause not counted
            Func<int, int, int, int, Telemetry> lap = (ln, total, last, flags) => new Telemetry { Valid = true, Lap = ln, TotalLaps = total, LastLapMs = last, BestLapMs = last, Flags = flags };
            var lt = new LapTimer();
            lt.Update(true, lap(0, 3, -1, Telemetry.FlagOnTrack), 0);
            T.Check(double.IsNaN(lt.Running(1)) && lt.Completed().Count == 0, "laps: nothing before the start");
            lt.Update(true, lap(1, 3, -1, Telemetry.FlagOnTrack), 10);
            lt.Update(true, lap(1, 3, -1, Telemetry.FlagOnTrack | Telemetry.FlagPaused), 20);
            lt.Update(true, lap(1, 3, -1, Telemetry.FlagOnTrack | Telemetry.FlagPaused), 25);   // 5 s in pause
            lt.Update(true, lap(1, 3, -1, Telemetry.FlagOnTrack), 30);
            lt.Update(true, lap(1, 3, -1, Telemetry.FlagOnTrack), 40);
            T.Check(Math.Abs(lt.Running(40) - 20) < 0.01, "laps: running time without the pause");
            lt.Update(true, lap(2, 3, 91500, Telemetry.FlagOnTrack), 100);
            lt.Update(true, lap(3, 3, 90200, Telemetry.FlagOnTrack), 190);
            var done = lt.Completed();
            T.Check(done.Count == 2 && done[0].Number == 2 && done[0].Ms == 90200 && done[1].Number == 1 && lt.BestMs() == 90200 && lt.CurrentLap == 3,
                    "laps: completed laps newest first, best lap");
            lt.Update(true, lap(3, 3, 89900, Telemetry.FlagOnTrack), 280);   // finish: GT7 keeps the counter on the last lap
            T.Check(lt.Completed()[0].Number == 3 && lt.BestMs() == 89900, "laps: the last lap counts at the finish");
            lt.Update(true, lap(0, 3, 89900, Telemetry.FlagOnTrack), 300);   // restart
            T.Check(lt.Completed().Count == 0 && LapTimer.Format(92418) == "1:32.418", "laps: a restart clears the list; time format");
        }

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
