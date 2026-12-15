/*
 GIMX Cockpit telemetry effects.
 License: GPLv3
 Written for GIMX Cockpit (2026-12-12, game force strength 2026-12-15): see gimx/README.md of https://github.com/delphinho/gimx-cockpit

 GIMX Cockpit computes the effect intensities from Gran Turismo 7 telemetry and sends them here,
 to 127.0.0.1:29810, as a small fixed-size packet at ~100 Hz. This module turns those slow-moving
 intensities into an actual waveform at the GIMX refresh rate and adds it on top of the steering
 force in the OS haptic sink.

 Safety:
   - The added offset is hard-clamped to TELE_FX_MAX (a small fraction of full scale).
   - If no packet arrives for TELE_FX_TIMEOUT_MS, the effects fade out (fail-safe).
   - Switching on/off ramps over ~0.2 s, so there is never a jolt.
   - When nothing is active, the sink is left completely untouched.
*/

#include "tele_fx.h"

#include <string.h>
#include <stdio.h>
#include <stdarg.h>
#include <math.h>

#ifdef WIN32
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#else
#include <sys/socket.h>
#include <netinet/in.h>
#include <arpa/inet.h>
#include <unistd.h>
#include <fcntl.h>
#include <time.h>
#endif

#define TELE_FX_PORT        29810
#define TELE_FX_MAGIC       0x58463147u   /* "G1FX" little-endian */
#define TELE_FX_MAX         5000          /* hard cap on the added offset (of 32767) */
#define TELE_FX_TIMEOUT_MS  250.0         /* no packet for this long -> fade out */
#define TELE_FX_RAMP_S      0.20          /* on/off fade time */

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

/* The packet GIMX Cockpit sends. Keep this layout in sync with the C# sender. */
#pragma pack(push, 1)
typedef struct {
    unsigned int magic;      /* TELE_FX_MAGIC */
    float master;            /* 0 = off, >0 = armed (overall gain 0..1) */
    float engineAmp;         /* 0..1 */
    float engineHz;          /* oscillation frequency of the engine rumble, Hz */
    float rev;               /* 0..1 rev-limiter */
    float wheelspin;         /* 0..1 */
    float lockup;            /* 0..1 */
    float kerb;              /* 0..1 */
    float shift;             /* 0..1 */
    float gameGain;          /* strength of the game's own constant force, 1 = unchanged (40-byte packet only) */
} s_fx_packet;

#define TELE_FX_OLD_SIZE    36            /* GIMX Cockpit before 2.1: no gameGain */
#define GAIN_MIN            0.25
#define GAIN_MAX            1.5
#define GAIN_TIMEOUT_MS     1000.0        /* no packet for this long -> back to 1.0 */
#define GAIN_RATE           1.0           /* gain change per second (0.5 -> 1.0 takes 0.5 s) */
#pragma pack(pop)

/* amplitude (in constant-force units) that each effect reaches at value 1.0 */
#define SC_ENGINE     7000.0
#define SC_REV        7000.0
#define SC_SPIN       5000.0
#define SC_LOCK       6000.0
#define SC_KERB       8000.0
#define SC_SHIFT      8000.0

/* fixed carrier frequencies (Hz) for the effects whose pitch does not vary */
#define HZ_REV        55.0
#define HZ_SPIN       20.0
#define HZ_LOCK       12.0
#define HZ_KERB       40.0
#define HZ_SHIFT      30.0

static int initialised = 0;
#ifdef WIN32
static SOCKET sock = INVALID_SOCKET;
#else
static int sock = -1;
#endif

static s_fx_packet latest;        /* last packet received */
static double last_packet_ms = -1e18;
static double envelope = 0.0;      /* 0..1 on/off ramp */
static double engine_phase = 0.0;  /* radians, accumulated (engine pitch varies) */
static double t_sec = 0.0;         /* running clock for fixed-frequency carriers */
static double last_now_ms = -1.0;
static unsigned long packets_seen = 0;
static int was_active = 0;
static double last_status_ms = 0.0;
static int last_offset = 0;
static double game_gain = 1.0;     /* smoothed strength of the game's force */
static double gain_target = 1.0;
static int last_logged_gain = 100;

static void diag(const char * fmt, ...) {
    va_list ap;
    va_start(ap, fmt);
    printf("[tele_fx] ");
    vprintf(fmt, ap);
    printf("\n");
    fflush(stdout);
    va_end(ap);
}

static double now_ms(void) {
#ifdef WIN32
    static LARGE_INTEGER freq = { .QuadPart = 0 };
    LARGE_INTEGER c;
    if (freq.QuadPart == 0) {
        QueryPerformanceFrequency(&freq);
    }
    QueryPerformanceCounter(&c);
    return (double) c.QuadPart * 1000.0 / (double) freq.QuadPart;
#else
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (double) ts.tv_sec * 1000.0 + (double) ts.tv_nsec / 1e6;
#endif
}

void tele_fx_init(void) {
    if (initialised) {
        return;
    }
    initialised = 1;
    memset(&latest, 0, sizeof(latest));

#ifdef WIN32
    WSADATA wsa;
    WSAStartup(MAKEWORD(2, 2), &wsa); /* refcounted; GIMX already uses winsock */
    sock = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    if (sock == INVALID_SOCKET) {
        return;
    }
    u_long nb = 1;
    ioctlsocket(sock, FIONBIO, &nb);
#else
    sock = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    if (sock < 0) {
        return;
    }
    fcntl(sock, F_SETFL, O_NONBLOCK);
#endif
    struct sockaddr_in addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons(TELE_FX_PORT);
    addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK); /* local only */
    if (bind(sock, (struct sockaddr *) &addr, sizeof(addr)) != 0) {
#ifdef WIN32
        diag("ERROR: could not listen on 127.0.0.1:%d (WSA err %d)", TELE_FX_PORT, WSAGetLastError());
        closesocket(sock);
        sock = INVALID_SOCKET;
#else
        diag("ERROR: could not listen on 127.0.0.1:%d", TELE_FX_PORT);
        close(sock);
        sock = -1;
#endif
    } else {
        diag("listening for GIMX Cockpit effects on 127.0.0.1:%d", TELE_FX_PORT);
    }
}

/* Drain the socket, keeping only the newest valid packet. */
static void drain(double now) {
#ifdef WIN32
    if (sock == INVALID_SOCKET) {
        return;
    }
#else
    if (sock < 0) {
        return;
    }
#endif
    s_fx_packet p;
    for (;;) {
        int n = recv(sock, (char *) &p, sizeof(p), 0);
        if (n == TELE_FX_OLD_SIZE) {
            p.gameGain = 1.0f;
        } else if (n != (int) sizeof(p)) {
            break;
        }
        if (p.magic != TELE_FX_MAGIC) {
            continue;
        }
        if (packets_seen == 0) {
            diag("first effect packet received (master=%.2f) - link to GIMX Cockpit is up", p.master);
        }
        packets_seen++;
        latest = p;
        last_packet_ms = now;
    }
}

double tele_fx_game_gain(void) {
    return game_gain;
}

int tele_fx_gain_active(void) {
    return (game_gain != 1.0 || gain_target != 1.0) ? 1 : 0;
}

int tele_fx_active(void) {
    return envelope > 0.0005 ? 1 : 0;
}

static double clampd(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

int tele_fx_update(int *sine_mag, int *sine_period_ms, int *engine_offset) {
    if (sine_mag) *sine_mag = 0;
    if (sine_period_ms) *sine_period_ms = 20;
    if (engine_offset) *engine_offset = 0;

    double now = now_ms();
    if (last_now_ms < 0) {
        last_now_ms = now;
    }
    double dt = (now - last_now_ms) / 1000.0;
    last_now_ms = now;
    if (dt < 0.0) {
        dt = 0.0;
    }
    if (dt > 0.1) {
        dt = 0.1; /* guard against a stall */
    }
    t_sec += dt;

    drain(now);

    /* strength of the game's own force: follows GIMX Cockpit, back to 1.0 when it goes quiet */
    double gt = 1.0;
    if ((now - last_packet_ms) < GAIN_TIMEOUT_MS && latest.gameGain == latest.gameGain) { /* not NaN */
        gt = clampd((double) latest.gameGain, GAIN_MIN, GAIN_MAX);
    }
    gain_target = gt;
    if (game_gain < gain_target) {
        game_gain += GAIN_RATE * dt;
        if (game_gain > gain_target) game_gain = gain_target;
    } else if (game_gain > gain_target) {
        game_gain -= GAIN_RATE * dt;
        if (game_gain < gain_target) game_gain = gain_target;
    }
    int pct = (int) (gain_target * 100.0 + 0.5);
    if (pct != last_logged_gain) {
        last_logged_gain = pct;
        diag("game force feedback strength %d%%", pct);
    }

    /* target envelope: on only while a recent packet says master > 0 */
    double target = 0.0;
    if ((now - last_packet_ms) < TELE_FX_TIMEOUT_MS && latest.master > 0.0f) {
        target = latest.master > 1.0f ? 1.0 : (double) latest.master;
    }
    double step = (TELE_FX_RAMP_S > 0.0) ? dt / TELE_FX_RAMP_S : 1.0;
    if (envelope < target) {
        envelope += step;
        if (envelope > target) envelope = target;
    } else if (envelope > target) {
        envelope -= step;
        if (envelope < target) envelope = target;
    }

    int active = envelope > 0.0005 ? 1 : 0;
    if (active && !was_active) {
        diag("effects ARMED - adding vibration to the steering force");
    } else if (!active && was_active) {
        diag("effects off - steering force left untouched");
    }
    was_active = active;
    if (!active) {
        last_offset = 0;
        return 0;
    }

    /* engine rumble pitch follows engineHz; accumulate phase for the fallback oscillation */
    double hz = latest.engineHz;
    if (hz < 0.0) hz = 0.0;
    if (hz > 200.0) hz = 200.0;
    engine_phase += 2.0 * M_PI * hz * dt;
    if (engine_phase > 2.0 * M_PI * 1e6) {
        engine_phase = fmod(engine_phase, 2.0 * M_PI);
    }

    /* engine as a hardware sine: magnitude and period */
    double eng_amp = clampd(SC_ENGINE * (double) latest.engineAmp * envelope, 0.0, TELE_FX_MAX);
    if (sine_mag) *sine_mag = (int) eng_amp;
    if (sine_period_ms) {
        double p = hz > 1.0 ? 1000.0 / hz : 1000.0;
        *sine_period_ms = (int) clampd(p, 5.0, 200.0);
    }
    /* engine as a constant-force oscillation (fallback) */
    if (engine_offset) {
        *engine_offset = (int) clampd(SC_ENGINE * (double) latest.engineAmp * sin(engine_phase) * envelope,
                                      -TELE_FX_MAX, TELE_FX_MAX);
    }

    /* short, punchy effects ride on the constant force */
    double osc = 0.0;
    osc += SC_REV   * (double) latest.rev       * sin(2.0 * M_PI * HZ_REV  * t_sec);
    osc += SC_SPIN  * (double) latest.wheelspin * sin(2.0 * M_PI * HZ_SPIN * t_sec);
    osc += SC_LOCK  * (double) latest.lockup    * sin(2.0 * M_PI * HZ_LOCK * t_sec);
    osc += SC_KERB  * (double) latest.kerb      * sin(2.0 * M_PI * HZ_KERB * t_sec);
    osc += SC_SHIFT * (double) latest.shift     * sin(2.0 * M_PI * HZ_SHIFT * t_sec);
    osc *= envelope;
    osc = clampd(osc, -TELE_FX_MAX, TELE_FX_MAX);
    last_offset = (int) osc;

    if (now - last_status_ms > 1000.0) {
        last_status_ms = now;
        diag("active: env=%.2f engineAmp=%.2f hz=%.0f sineMag=%d transOffset=%d (packets=%lu)",
             envelope, (double) latest.engineAmp, (double) latest.engineHz,
             sine_mag ? *sine_mag : 0, last_offset, packets_seen);
    }

    return last_offset;
}
