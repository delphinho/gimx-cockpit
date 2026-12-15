/*
 Copyright (c) 2016 Mathieu Laurendeau <mat.lau@laposte.net>
 License: GPLv3
 Modified for GIMX Cockpit (2026-12-12, 2026-12-15): see gimx/README.md of https://github.com/delphinho/gimx-cockpit
 */

#include <stdlib.h>
#include <stdio.h>
#include <gimxinput/include/ginput.h>
#include <haptic/haptic_common.h>
#include <haptic/haptic_sink.h>
#include <controller.h>
#include <tele_fx.h>

struct haptic_sink_state {
    int joystick;
    int base;          // last constant-force level from the console (0 when not playing)
    int fx_was_active; // to restore the clean base once when effects switch off
    int has_sine;      // the wheel can play a hardware sine (smooth engine rumble)
    int gain_was_active; // to restore the clean base once when the game strength is back to 1
    int last_level;    // last constant force sent while the game strength is not 1
};

// the console's constant force at the strength GIMX Cockpit asks for (per car)
static int scaled_base(const struct haptic_sink_state * state) {
    double v = (double) state->base * tele_fx_game_gain();
    if (v > 32767.0) v = 32767.0;
    if (v < -32767.0) v = -32767.0;
    return (int) (v >= 0 ? v + 0.5 : v - 0.5);
}

static void dump_event(const GE_Event * event) {

    switch (event->type) {
    case GE_JOYRUMBLE:
        dprintf("< RUMBLE, weak=%hu, strong=%hu\n", event->jrumble.weak, event->jrumble.strong);
        break;
    case GE_JOYCONSTANTFORCE:
        dprintf("< CONSTANT, level: %d\n", event->jconstant.level);
        break;
    case GE_JOYSPRINGFORCE:
        dprintf("< SPRING, saturation: %u %u, coefficient: %u %u, center: %d, deadband: %u\n",
                event->jcondition.saturation.left, event->jcondition.saturation.right,
                event->jcondition.coefficient.left, event->jcondition.coefficient.right,
                event->jcondition.center, event->jcondition.deadband);
        break;
    case GE_JOYDAMPERFORCE:
        dprintf("< DAMPER, saturation: %u %u, coefficient: %d %d\n",
                event->jcondition.saturation.left, event->jcondition.saturation.right,
                event->jcondition.coefficient.left, event->jcondition.coefficient.right);
        break;
    default:
        dprintf("< UNKNOWN\n");
        break;
    }
}

static struct haptic_sink_state * haptic_sink_os_init(int joystick) {

    if (joystick >= 0) {
        int haptic = ginput_joystick_get_haptic(joystick);
        if (haptic & (GE_HAPTIC_RUMBLE | GE_HAPTIC_CONSTANT | GE_HAPTIC_SPRING | GE_HAPTIC_DAMPER)) {
            void * ptr = calloc(1, sizeof(struct haptic_sink_state));
            if (ptr != NULL) {
                struct haptic_sink_state * state = (struct haptic_sink_state *) ptr;
                state->joystick = joystick;
                state->has_sine = (haptic & GE_HAPTIC_SINE) != 0;
                tele_fx_init(); // start the GIMX Cockpit telemetry-effects receiver
                return state;
            } else {
                PRINT_ERROR_ALLOC_FAILED("calloc");
            }
        }
    }
    return NULL;
}

static void haptic_sink_os_clean(struct haptic_sink_state * state) {

    free(state);
}

static void haptic_sink_os_process(struct haptic_sink_state * state, const s_haptic_core_data * data) {

    int ret = 0;

    GE_Event event = { .which = state->joystick };

    switch (data->type) {
    case E_DATA_TYPE_CONSTANT:
        event.type = GE_JOYCONSTANTFORCE;
        // remember the steering force the console wants; the telemetry effects ride on top of it
        state->base = data->playing ? data->constant.level : 0;
        if (tele_fx_active() || tele_fx_gain_active()) {
            // while effects run or the game strength is not 1, the update tick owns the constant-force output
            return;
        }
        if (data->playing) {
            event.jconstant.level = data->constant.level;
        }
        ret = 1;
        break;
    case E_DATA_TYPE_SPRING:
        event.type = GE_JOYSPRINGFORCE;
        if (data->playing) {
            event.jcondition.saturation.left = data->spring.saturation.left;
            event.jcondition.saturation.right = data->spring.saturation.right;
            event.jcondition.coefficient.left = data->spring.coefficient.left;
            event.jcondition.coefficient.right = data->spring.coefficient.right;
            event.jcondition.center = data->spring.center;
            event.jcondition.deadband = data->spring.deadband;
        }
        ret = 1;
        break;
    case E_DATA_TYPE_DAMPER:
        event.type = GE_JOYDAMPERFORCE;
        if (data->playing) {
            event.jcondition.saturation.left = data->damper.saturation.left;
            event.jcondition.saturation.right = data->damper.saturation.right;
            event.jcondition.coefficient.left = data->damper.coefficient.left;
            event.jcondition.coefficient.right = data->damper.coefficient.right;
            event.jcondition.center = data->damper.center;
            event.jcondition.deadband = data->damper.deadband;
        }
        ret = 1;
        break;
    case E_DATA_TYPE_RANGE:
        if (!adapter_steering_scaling_enabled()) {
            ginfo(_("adjust your wheel range to %u degrees\n"), data->range.value);
        }
        break;
    case E_DATA_TYPE_NONE:
    case E_DATA_TYPE_RUMBLE:
    case E_DATA_TYPE_LEDS:
        break;
    }

    if (ret != 0) {
        ginput_joystick_set_haptic(&event);
        if(gimx_params.debug.haptic) {
            dump_event(&event);
        }
    } else if (data->type == E_DATA_TYPE_RUMBLE) {
        GE_Event event = {
            .jrumble = {
                .type = GE_JOYRUMBLE,
                .which = state->joystick,
                .weak = data->rumble.weak,
                .strong = data->rumble.strong
            }
        };
        ginput_queue_push(&event);
        if(gimx_params.debug.haptic) {
            dump_event(&event);
        }
    }
}

static void sine_event(struct haptic_sink_state * state, int magnitude, int period_ms) {
    GE_Event event = { .which = state->joystick };
    event.jperiodic.type = GE_JOYSINEFORCE;
    event.jperiodic.which = (unsigned char) state->joystick;
    event.jperiodic.sine.direction = 0;
    event.jperiodic.sine.period = (unsigned short) period_ms;
    event.jperiodic.sine.magnitude = (short) magnitude;
    event.jperiodic.sine.offset = 0;
    ginput_joystick_set_haptic(&event);
}

static void constant_event(struct haptic_sink_state * state, int level) {
    if (level > 32767) level = 32767;
    if (level < -32768) level = -32768;
    GE_Event event = { .which = state->joystick };
    event.type = GE_JOYCONSTANTFORCE;
    event.jconstant.level = (short) level;
    ginput_joystick_set_haptic(&event);
}

static void haptic_sink_os_update(struct haptic_sink_state * state) {

    int sine_mag = 0, sine_period = 20, engine_off = 0;
    // MUST run every tick: it drains the socket and advances the ramp
    int off = tele_fx_update(&sine_mag, &sine_period, &engine_off);
    if (tele_fx_active()) {
        // engine rumble: a smooth hardware sine where the wheel supports it, else folded into the force
        if (state->has_sine) {
            sine_event(state, sine_mag, sine_period);
            constant_event(state, scaled_base(state) + off);
        } else {
            constant_event(state, scaled_base(state) + off + engine_off);
        }
        if (!state->fx_was_active) {
            printf("[tele_fx] sink: effects on, joystick %d, base=%d sine=%s mag=%d period=%dms transient=%d\n",
                   state->joystick, state->base, state->has_sine ? "yes" : "no(fallback)", sine_mag, sine_period, off);
            fflush(stdout);
        }
        state->fx_was_active = 1;
        state->last_level = 0x7fffffff;
    } else if (state->fx_was_active) {
        // effects just switched off: silence the sine and restore the steering force once
        state->fx_was_active = 0;
        if (state->has_sine) sine_event(state, 0, sine_period);
        state->last_level = scaled_base(state);
        constant_event(state, state->last_level);
    } else if (tele_fx_gain_active()) {
        // no effects, but the game strength is not 1: send the scaled force whenever it changes
        int level = scaled_base(state);
        if (!state->gain_was_active || level != state->last_level) {
            constant_event(state, level);
            state->last_level = level;
        }
    } else if (state->gain_was_active) {
        // the game strength is back to 1: the console's force goes through unchanged again
        constant_event(state, state->base);
        state->last_level = 0x7fffffff;
    }
    state->gain_was_active = tele_fx_gain_active();
}

static s_haptic_core_ids haptic_sink_os_ids[] = {
        /* This is a generic source, don't add anything here */
        { .vid = 0x0000,      .pid = 0x0000       }, // end of table
};

static s_haptic_sink sink_os = {
        .name = "haptic_sink_os",
        .ids = haptic_sink_os_ids,
        .caps = E_HAPTIC_SINK_CAP_RUMBLE | E_HAPTIC_SINK_CAP_CONSTANT | E_HAPTIC_SINK_CAP_SPRING | E_HAPTIC_SINK_CAP_DAMPER,
        .init = haptic_sink_os_init,
        .clean = haptic_sink_os_clean,
        .process = haptic_sink_os_process,
        .update = haptic_sink_os_update
};

void haptic_sink_os_constructor(void) __attribute__((constructor));
void haptic_sink_os_constructor(void) {

    haptic_sink_register(&sink_os);
}
