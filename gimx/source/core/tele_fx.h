/*
 GIMX Cockpit telemetry effects: receives effect parameters from GIMX Cockpit over a local
 UDP socket and turns them into a small oscillation that is added on top of the steering force.
 License: GPLv3
 Written for GIMX Cockpit (2026-12-12): see gimx/README.md of https://github.com/delphinho/gimx-cockpit
 */
#ifndef TELE_FX_H_
#define TELE_FX_H_

// Open the local receiver (idempotent). Safe to call once at startup.
void tele_fx_init(void);

// True while effects are fading in, active, or fading out. While true the OS sink drives the
// constant force every tick; while false the sink behaves exactly as before.
int tele_fx_active(void);

// Advance the effects by one tick and read the results. Call once per sink update.
//   return value   : signed offset for the CONSTANT force (the short, punchy effects:
//                    kerb, lock-up, wheelspin, rev-limit, shift), enveloped and clamped.
//   *sine_mag      : magnitude (0..clamp) for the engine rumble as a hardware SINE effect.
//   *sine_period_ms: period of that sine in milliseconds.
//   *engine_offset : the engine rumble as a constant-force oscillation instead (fallback for
//                    wheels that cannot play a sine); use this OR the sine, never both.
int tele_fx_update(int *sine_mag, int *sine_period_ms, int *engine_offset);

#endif /* TELE_FX_H_ */
