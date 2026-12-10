"""Vector drawing of the formula rim (front view, no perspective), traced from the user's reference picture.
Image space 1310 x 736 (same as the picture, so the click targets keep their positions).
Writes wheel_vector.svg; the app embeds a PNG rendered from it."""
import math, sys
VARIANT = sys.argv[1] if len(sys.argv) > 1 else "ps"
PLAIN = VARIANT == "plain"

W, H = 1310, 736
CX = 655
out = []
a = out.append

def mirror(pts):
    return [(2 * CX - x, y) for (x, y) in pts]

def path_sym(left_half):
    """closed outline from a list of commands for the left half, top centre -> bottom centre, mirrored for the right"""
    return left_half

def hexagon(cx, cy, r, rot=0):
    return " ".join(f"{cx + r * math.cos(rot + i * math.pi / 3):.1f},{cy + r * math.sin(rot + i * math.pi / 3):.1f}" for i in range(6))

def octagon(cx, cy, r):
    return " ".join(f"{cx + r * math.cos(math.pi / 8 + i * math.pi / 4):.1f},{cy + r * math.sin(math.pi / 8 + i * math.pi / 4):.1f}" for i in range(8))

def bolt(cx, cy, r=8):
    a(f'<circle cx="{cx}" cy="{cy}" r="{r + 2}" fill="#7d8187"/>')
    a(f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#bolt)"/>')
    a(f'<polygon points="{hexagon(cx, cy, r * 0.42)}" fill="#2a2c30"/>')

def push_button(cx, cy, r=26, label=None, symbol=None, sym_color="#e9ecf1"):
    a(f'<circle cx="{cx}" cy="{cy + 3}" r="{r + 3}" fill="#000" opacity="0.35"/>')
    a(f'<circle cx="{cx}" cy="{cy + 2}" r="{r}" fill="#16181b"/>')
    a(f'<circle cx="{cx}" cy="{cy}" r="{r - 1}" fill="url(#cap)"/>')
    a(f'<circle cx="{cx}" cy="{cy}" r="{r - 1}" fill="none" stroke="#5a5f68" stroke-width="1"/>')
    if PLAIN:
        led = "#35c8ff"
        a(f'<circle cx="{cx}" cy="{cy}" r="{r + 4}" fill="{led}" opacity="0.55" filter="url(#glow)"/>')
        a(f'<circle cx="{cx}" cy="{cy}" r="{r - 1}" fill="url(#cap)"/>')
        a(f'<circle cx="{cx}" cy="{cy}" r="{r - 2}" fill="none" stroke="{led}" stroke-width="3"/>')
        a(f'<circle cx="{cx}" cy="{cy}" r="{r * 0.45}" fill="{led}" opacity="0.18"/>')
        return
    if label:
        a(f'<text x="{cx}" y="{cy + 6.5}" font-family="Segoe UI, Arial" font-weight="700" font-size="17" fill="{sym_color}" text-anchor="middle">{label}</text>')
    s = r * 0.42
    if symbol == "square":
        a(f'<rect x="{cx - s}" y="{cy - s}" width="{2 * s}" height="{2 * s}" fill="none" stroke="#e48ad0" stroke-width="3"/>')
    elif symbol == "triangle":
        a(f'<polygon points="{cx},{cy - s * 1.1} {cx + s * 1.05},{cy + s * 0.8} {cx - s * 1.05},{cy + s * 0.8}" fill="none" stroke="#4fd1a8" stroke-width="3" stroke-linejoin="round"/>')
    elif symbol == "circle":
        a(f'<circle cx="{cx}" cy="{cy}" r="{s * 1.05}" fill="none" stroke="#ff5a63" stroke-width="3"/>')
    elif symbol == "cross":
        a(f'<path d="M{cx - s} {cy - s} L{cx + s} {cy + s} M{cx - s} {cy + s} L{cx + s} {cy - s}" stroke="#7aa8ff" stroke-width="3" stroke-linecap="round"/>')
    elif symbol == "share":
        # three strokes fanning out upwards (create / share icon)
        for dx_bottom, dx_top in ((-2.5, -s * 0.95), (0, 0), (2.5, s * 0.95)):
            a(f'<line x1="{cx + dx_bottom}" y1="{cy + s * 0.9}" x2="{cx + dx_top}" y2="{cy - s * 0.9}" stroke="{sym_color}" stroke-width="2.6" stroke-linecap="round"/>')
    elif symbol == "options":
        for i in range(3):
            a(f'<line x1="{cx - s}" y1="{cy - s * 0.7 + i * s * 0.7}" x2="{cx + s}" y2="{cy - s * 0.7 + i * s * 0.7}" stroke="{sym_color}" stroke-width="2.6" stroke-linecap="round"/>')
    elif symbol == "ps":
        a(f'<text x="{cx}" y="{cy + 6.5}" font-family="Segoe UI, Arial" font-weight="800" font-size="17" fill="{sym_color}" text-anchor="middle">PS</text>')

def thumb_stick(cx, cy):
    a(f'<circle cx="{cx}" cy="{cy}" r="27" fill="#1c1e22" stroke="#3c4047" stroke-width="2"/>')
    a(f'<circle cx="{cx}" cy="{cy}" r="17" fill="url(#cap)"/>')
    a(f'<circle cx="{cx - 4}" cy="{cy - 5}" r="6" fill="#ffffff" opacity="0.15"/>')

def knob(cx, cy, r=24):
    a(f'<circle cx="{cx}" cy="{cy + 2}" r="{r + 2}" fill="#1b1d21"/>')
    a(f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#cap)" stroke="#5a5f68"/>')

def rotary(cx, cy, r, scale=True):
    a(f'<polygon points="{octagon(cx, cy, r + 26)}" fill="#3a3e45" stroke="#24272c" stroke-width="2"/>')
    if scale:
        for i in range(12):
            ang = -math.pi * 0.8 + i * (1.6 * math.pi / 11)
            x, y = cx + (r + 15) * math.cos(ang), cy + (r + 15) * math.sin(ang)
            a(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="5.5" fill="#5b6068"/>')
    pts = []
    for i in range(12):
        ang = i * math.pi / 6
        rr = r if i % 2 == 0 else r * 0.86
        pts.append(f"{cx + rr * math.cos(ang):.1f},{cy + rr * math.sin(ang):.1f}")
    a(f'<polygon points="{" ".join(pts)}" fill="url(#knob)" stroke="#17191c" stroke-width="1.5"/>')
    a(f'<path d="M{cx - 7} {cy + 4} L{cx} {cy - r * 0.95} L{cx + 7} {cy + 4} Z" fill="#c9ccd1"/>')

import random
def forged_carbon():
    rnd = random.Random(17)
    out_p = ['<pattern id="carbon" patternUnits="userSpaceOnUse" x="0" y="0" width="1310" height="736">',
             '<rect width="1310" height="736" fill="#202226"/>']
    for _ in range(1400):
        cx, cy = rnd.uniform(0, 1310), rnd.uniform(0, 736)
        k = rnd.randint(3, 5); r = rnd.uniform(10, 34); rot = rnd.uniform(0, math.pi)
        pts = []
        for i in range(k):
            ang = rot + i * 2 * math.pi / k + rnd.uniform(-0.45, 0.45)
            rr = r * rnd.uniform(0.5, 1.25)
            pts.append(f"{cx + rr * math.cos(ang):.1f},{cy + rr * math.sin(ang) * rnd.uniform(0.3, 0.8):.1f}")
        g = rnd.randint(34, 78)
        out_p.append(f'<polygon points="{" ".join(pts)}" fill="rgb({g},{g + 2},{g + 6})" opacity="{rnd.uniform(0.35, 0.9):.2f}"/>')
    out_p.append('</pattern>')
    return "\n".join(out_p)

a(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">')
a("<defs>")
a(forged_carbon())
a('''
<linearGradient id="plate" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#b3b7bc"/><stop offset="1" stop-color="#94989e"/></linearGradient>
<linearGradient id="grip" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#0c0d0f"/><stop offset="0.45" stop-color="#2a2d33"/><stop offset="0.6" stop-color="#16181b"/><stop offset="1" stop-color="#0a0b0d"/></linearGradient>
<linearGradient id="gripR" x1="1" y1="0" x2="0" y2="0"><stop offset="0" stop-color="#0c0d0f"/><stop offset="0.45" stop-color="#2a2d33"/><stop offset="0.6" stop-color="#16181b"/><stop offset="1" stop-color="#0a0b0d"/></linearGradient>
<linearGradient id="bezel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4b5058"/><stop offset="1" stop-color="#2b2f35"/></linearGradient>
<radialGradient id="cap" cx="40%" cy="32%" r="75%"><stop offset="0" stop-color="#5d626b"/><stop offset="1" stop-color="#30343a"/></radialGradient>
<radialGradient id="knob" cx="40%" cy="30%" r="80%"><stop offset="0" stop-color="#6a6f78"/><stop offset="1" stop-color="#2c2f35"/></radialGradient>
<radialGradient id="bolt" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#d9dcdf"/><stop offset="1" stop-color="#8a8e94"/></radialGradient>
<linearGradient id="paddle" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3b3f46"/><stop offset="1" stop-color="#202328"/></linearGradient>
<linearGradient id="strut" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8d9298"/><stop offset="1" stop-color="#5d6168"/></linearGradient>

<linearGradient id="cw1" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#2b2e34"/><stop offset="0.5" stop-color="#3d4148"/><stop offset="1" stop-color="#25282d"/></linearGradient>
<linearGradient id="cw2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#202327"/><stop offset="0.5" stop-color="#30333a"/><stop offset="1" stop-color="#1b1d21"/></linearGradient>
<linearGradient id="carbonSheen" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity="0.10"/><stop offset="0.45" stop-color="#ffffff" stop-opacity="0"/></linearGradient>
<filter id="glow" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="6"/></filter>
<linearGradient id="screen" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#2a2534"/><stop offset="1" stop-color="#121116"/></linearGradient>
</defs>''')

# ---------------- shift paddles (behind) ----------------
for side in (1, -1):
    def X(x): return x if side == 1 else 2 * CX - x
    # strut: leaves the paddle with a soft curve and runs to the centre column (behind the plate)
    st = (f"M{X(312)} 226 C{X(338)} 226 {X(352)} 238 {X(372)} 240 L{X(476)} 234 L{X(478)} 280 L{X(372)} 284 "
          f"C{X(352)} 286 {X(338)} 300 {X(312)} 300 Z")
    a(f'<path d="{st}" fill="url(#strut)" stroke="#3a3e45" stroke-width="2"/>')
    a(f'<path d="M{X(372)} 243 L{X(474)} 237" stroke="#ffffff" stroke-opacity="0.25" stroke-width="2"/>')
    a(f'<circle cx="{X(440)}" cy="258" r="5" fill="#d0d3d7"/><circle cx="{X(440)}" cy="258" r="2" fill="#2a2c30"/>')
    d = (f"M{X(250)} 205 C{X(258)} 188 {X(300)} 184 {X(318)} 196 L{X(338)} 228 L{X(344)} 300 "
         f"C{X(330)} 318 {X(290)} 318 {X(262)} 312 C{X(246)} 280 {X(242)} 236 {X(250)} 205 Z")
    a(f'<path d="{d}" fill="url(#paddle)" stroke="#9ba0a6" stroke-width="2.5"/>')
    # pivot hub where paddle and strut meet
    a(f'<circle cx="{X(330)}" cy="263" r="15" fill="url(#strut)" stroke="#3a3e45" stroke-width="2"/>')
    a(f'<circle cx="{X(330)}" cy="263" r="6" fill="#2a2c30"/>')
    if not PLAIN: a(f'<text x="{X(288)}" y="262" font-family="Segoe UI, Arial" font-weight="700" font-size="22" fill="#e9ecf1" text-anchor="middle">{"L1" if side == 1 else "R1"}</text>')
    # lower (secondary) blade under the grip
    d2 = (f"M{X(270)} 432 L{X(318)} 418 L{X(356)} 452 L{X(352)} 482 L{X(300)} 494 L{X(272)} 468 Z")
    a(f'<path d="{d2}" fill="#202328" stroke="#3a3e45" stroke-width="2"/>')

# ---------------- plate ----------------
# left half outline, from top centre clockwise backwards (counter-clockwise on the left), mirrored for the right
left = ("M655 46 C520 48 320 62 150 90 C118 96 100 108 98 132 L96 206 "
        "C96 216 104 222 116 224 L206 232 C218 234 226 244 228 256 "
        "L242 318 C246 336 256 344 270 346 "
        "L276 408 C278 420 286 430 296 436 L452 570 C470 586 490 594 520 598 C580 604 620 606 655 606")
def mirror_path(d):
    # mirror x of every coordinate pair in an SVG path made of M/C/L with absolute coordinates
    toks = d.replace(",", " ").split()
    outt = []
    i = 0
    while i < len(toks):
        t = toks[i]
        if t[0].isalpha():
            cmd = t[0]
            rest = t[1:]
            outt.append(cmd)
            if rest:
                toks.insert(i + 1, rest)
            i += 1
            continue
        x = float(toks[i]); y = float(toks[i + 1])
        outt.append(f"{2 * CX - x:.1f} {y:.1f}")
        i += 2
    return " ".join(outt)

def reverse_path(d):
    """reverse a M/L/C path so that the mirrored half can be appended"""
    import re
    segs = re.findall(r"([MLC])([^MLC]*)", d)
    pts = []
    cur = None
    items = []
    for cmd, body in segs:
        nums = [float(v) for v in body.replace(",", " ").split()]
        pairs = [(nums[k], nums[k + 1]) for k in range(0, len(nums), 2)]
        if cmd == "M":
            cur = pairs[0]
        else:
            items.append((cmd, cur, pairs))
            cur = pairs[-1]
    end = cur
    rev = [f"M{end[0]:.1f} {end[1]:.1f}"]
    for cmd, start, pairs in reversed(items):
        if cmd == "L":
            rev.append(f"L{start[0]:.1f} {start[1]:.1f}")
        else:
            c1, c2, _ = pairs
            rev.append(f"C{c2[0]:.1f} {c2[1]:.1f} {c1[0]:.1f} {c1[1]:.1f} {start[0]:.1f} {start[1]:.1f}")
    return " ".join(rev)

right = mirror_path(reverse_path(left))
plate = left + " " + right.replace("M", "L", 1) + " Z"
# windows: openings in the plate where the paddles show (cut out with evenodd)
win = []
for side in (1, -1):
    def X(x): return x if side == 1 else 2 * CX - x
    win.append(f"M{X(226)} 212 C{X(232)} 180 {X(262)} 162 {X(304)} 160 L{X(410)} 160 C{X(446)} 162 {X(460)} 184 {X(458)} 214 "
               f"L{X(452)} 236 C{X(444)} 252 {X(426)} 258 {X(406)} 262 L{X(292)} 314 C{X(270)} 322 {X(252)} 314 {X(246)} 294 "
               f"L{X(232)} 246 C{X(228)} 234 {X(226)} 224 {X(226)} 212 Z")
if PLAIN:
    a(f'<path d="{plate} {" ".join(win)}" fill="url(#carbon)" fill-rule="evenodd" stroke="#4a4e55" stroke-width="3"/>')
    a(f'<path d="{plate} {" ".join(win)}" fill="url(#carbonSheen)" fill-rule="evenodd"/>')
else:
    a(f'<path d="{plate} {" ".join(win)}" fill="url(#plate)" fill-rule="evenodd" stroke="#6f7379" stroke-width="3"/>')
a(f'<path d="M150 98 C320 70 520 56 655 54 C790 56 990 70 1160 98" fill="none" stroke="#ffffff" stroke-opacity="0.35" stroke-width="2"/>')

# ---------------- grips ----------------
for side in (1, -1):
    def X(x): return x if side == 1 else 2 * CX - x
    d = (f"M{X(98)} 214 L{X(176)} 226 C{X(198)} 232 {X(214)} 250 {X(218)} 276 "
         f"C{X(222)} 300 {X(240)} 330 {X(268)} 342 L{X(272)} 404 "
         f"C{X(246)} 414 {X(228)} 440 {X(232)} 480 C{X(238)} 540 {X(270)} 600 {X(294)} 640 "
         f"C{X(306)} 664 {X(296)} 696 {X(268)} 700 C{X(236)} 704 {X(206)} 682 {X(186)} 648 "
         f"C{X(140)} 572 {X(96)} 480 {X(80)} 400 C{X(70)} 340 {X(72)} 260 {X(98)} 214 Z")
    a(f'<path d="{d}" fill="url({"#grip" if side == 1 else "#gripR"})" stroke="#000" stroke-width="2"/>')
    # carbon top piece of the grip and the silver joints
    d3 = f"M{X(98)} 214 L{X(176)} 226 C{X(196)} 230 {X(210)} 244 {X(214)} 262 C{X(176)} 270 {X(122)} 290 {X(86)} 330 C{X(80)} 290 {X(84)} 244 {X(98)} 214 Z"
    a(f'<path d="{d3}" fill="#4a4e55"/>')
    a(f'<path d="M{X(94)} 216 L{X(178)} 228" stroke="#c7cbd0" stroke-width="7" stroke-linecap="round"/>')
    a(f'<path d="M{X(268)} 344 L{X(272)} 404" stroke="#c7cbd0" stroke-width="8" stroke-linecap="round"/>')
    # gloss line
    a(f'<path d="M{X(118)} 360 C{X(130)} 470 {X(180)} 570 {X(236)} 650" fill="none" stroke="#ffffff" stroke-opacity="0.18" stroke-width="5" stroke-linecap="round"/>')

# ---------------- details on the plate ----------------
# dark button strips (top left/right)
# rev LEDs (coloured: green, yellow, red, blue) in a dark strip
a('<rect x="522" y="78" width="276" height="28" rx="14" fill="#2c3036"/>')
led_colors = ["#2ecc71", "#2ecc71", "#2ecc71", "#f1c40f", "#f1c40f", "#f1c40f", "#ff4d4d", "#ff4d4d", "#4d8dff"]
for i, c in enumerate(led_colors):
    x = 548 + i * 28
    a(f'<circle cx="{x}" cy="92" r="6" fill="{c}" opacity="0.28"/>')
# display: dark bezel, screen with the emulated wheel
a('<rect x="560" y="116" width="220" height="112" rx="14" fill="#2c3036" stroke="#1f2226" stroke-width="2"/>')
a('<rect x="572" y="128" width="196" height="88" rx="8" fill="url(#screen)"/>')

# dark button strips (top left/right)
# a rounded strip exactly along each button row (from the first to the last button centre)
for (x1, y1, x2, y2, r) in ((237, 128, 396, 106, 25), (943, 113, 1098, 143, 26)):
    a(f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="#2c3036" stroke-width="{2 * (r + 12)}" stroke-linecap="round"/>')
# lower panels: rotaries and PS cluster
a('<path d="M520 308 C560 296 600 292 660 292 C720 292 760 298 800 310 C830 320 846 346 842 376 C838 404 820 424 790 430 L530 430 C500 424 482 404 478 376 C474 346 490 318 520 308 Z" fill="#4a4e55" stroke="#33363b" stroke-width="2"/>')
a('<path d="M620 432 L700 432 C716 432 726 440 730 452 L748 482 C770 486 760 552 723 552 L601 552 C564 552 552 486 572 482 L590 452 C594 440 604 432 620 432 Z" fill="#2c3036"/>')

# bolts
for (x, y) in [(148, 150), (1162, 150), (310, 410), (1000, 410), (488, 446), (822, 446), (520, 574), (790, 574)]:
    bolt(x, y)

# push buttons (positions shared with the app's click targets)
push_button(237, 128, 25, label="L2"); push_button(316, 116, 25, label="L3"); push_button(396, 106, 25, label="R2")
push_button(943, 113, 26, symbol="square"); push_button(1021, 125, 26, symbol="triangle"); push_button(1098, 143, 26, symbol="circle")
push_button(483, 283, 27, label="R3"); push_button(853, 288, 27, symbol="cross")
thumb_stick(562, 265); thumb_stick(775, 268)
for (x, y) in [(528, 222), (806, 222)]:
    a(f'<path d="M{x - 7} {y - 3} L{x} {y - 12} L{x + 7} {y - 3} Z M{x - 7} {y + 3} L{x} {y + 12} L{x + 7} {y + 3} Z" fill="#3a3e45"/>')
knob(405, 345)
# classic PlayStation d-pad (right, below the cross button): four arms pointing to the centre
DPAD_SCALE = 1.25
def dpad(cx, cy):
    a(f'<circle cx="{cx}" cy="{cy}" r="{46 * DPAD_SCALE}" fill="#2c3036"/>')
    for ang in (0, 90, 180, 270):
        # arm pointing up, rotated: inner tip at 7, outer end at 38, width 24
        a(f'<g transform="translate({cx},{cy}) rotate({ang}) scale({DPAD_SCALE})">'
          f'<path d="M0 -7 L12 -19 L12 -36 C12 -39 10 -40 8 -40 L-8 -40 C-10 -40 -12 -39 -12 -36 L-12 -19 Z" fill="url(#cap)" stroke="#1d1f23" stroke-width="1.5"/>'
          + ('' if PLAIN else '<path d="M0 -33 L6 -24 L-6 -24 Z" fill="#c9ccd1"/>') + '</g>')
dpad(925, 348)
rotary(548, 372, 26); rotary(660, 350, 24, scale=False); rotary(772, 375, 26)
push_button(660, 465, 24, symbol="ps"); push_button(601, 515, 24, symbol="share"); push_button(723, 518, 24, symbol="options")
a('<circle cx="660" cy="515" r="7" fill="#2a2d32" stroke="#5c6068" stroke-width="1.5"/>')

a('</svg>')
open(f"/home/claude/cockpit/designs/vector/wheel_{VARIANT}.svg", "w").write("\n".join(out))
print("ok")
