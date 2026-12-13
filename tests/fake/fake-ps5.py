#!/usr/bin/env python3
# Fake PS5 for the documentation screenshots: answers the GT7 telemetry heartbeat on 127.0.0.1:33739
# with encrypted packets of type "B" (316 bytes) at 60 Hz, like a car at 162 km/h in 4th gear.
# The in-game wheel is turned 150 degrees to the right, the same angle GIMX sends to the console
# (tests/fake/readme-gimx.sh: a 900 degree game range, 1/3 of the way to full lock).
# Needs: pip install pycryptodome
import math, socket, struct, time
from Crypto.Cipher import Salsa20

KEY = b"Simulator Interface Packet GT7 ver 0.0"[:32]
SIZE = 316
IV1 = 0x11223344
_nonce = (IV1 ^ 0xDEADBEAF).to_bytes(4, 'little') + IV1.to_bytes(4, 'little')
KS = Salsa20.new(key=KEY, nonce=_nonce).encrypt(b'\x00' * SIZE)   # same IV every packet: keystream once

def packet(tms):
    p = bytearray(SIZE)
    struct.pack_into('<I', p, 0x00, 0x47375330)               # magic
    struct.pack_into('<f', p, 0x3C, 6200 + 300 * math.sin(tms / 500.0))  # rpm
    struct.pack_into('<f', p, 0x4C, 45.0)                     # 162 km/h
    p[0x90] = (5 << 4) | 4                                    # 4th gear, suggested 5th
    p[0x91] = 178                                             # throttle 70 %, like readme-gimx.sh
    p[0x92] = 0                                               # brake
    struct.pack_into('<i', p, 0x124, 3405)                    # car id: Audi R8 LMS Evo '19 (Gr.3)
    struct.pack_into('<h', p, 0x88, 7000)                     # rev alert min
    struct.pack_into('<h', p, 0x8A, 8000)                     # rev alert max
    radius = 0.33
    spin = 1.0 + max(0.0, 0.12 * math.sin(tms / 400.0))       # a little wheelspin at the rear
    for i, ground in enumerate([45.0, 45.0, 45.0 * spin, 45.0 * spin]):
        struct.pack_into('<f', p, 0xA4 + i * 4, ground / radius)
    for i in range(4):
        struct.pack_into('<f', p, 0xB4 + i * 4, radius)
    for i, temp in enumerate([78.0, 83.0, 96.0, 104.0]):
        struct.pack_into('<f', p, 0x60 + i * 4, temp)
    for i in range(4):                                        # a slightly bumpy road
        struct.pack_into('<f', p, 0xC4 + i * 4, 0.1 + 0.003 * math.sin(tms / 9.0 + i))
    struct.pack_into('<f', p, 296, math.radians(-150))        # in-game wheel rotation (GT7: positive = left)
    struct.pack_into('<f', p, 300, 0.0)                       # steering velocity
    struct.pack_into('<f', p, 304, -9.0)                      # sway (cornering)
    struct.pack_into('<f', p, 308, 2.0 * math.sin(tms / 70.0))  # heave
    struct.pack_into('<f', p, 312, 1.5)                       # surge
    for i in range(4):                                        # IV is stored unencrypted
        p[0x40 + i] = IV1.to_bytes(4, 'little')[i] ^ KS[0x40 + i]
    return (int.from_bytes(p, 'little') ^ int.from_bytes(KS, 'little')).to_bytes(SIZE, 'little')

s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.bind(('127.0.0.1', 33739))
s.setblocking(False)
client = None
t0 = time.time() * 1000
print("fake PS5 on 127.0.0.1:33739", flush=True)
while True:
    try:
        _, client = s.recvfrom(64)
    except (BlockingIOError, socket.timeout):
        pass
    if client:
        s.sendto(packet(time.time() * 1000 - t0), client)
    time.sleep(1 / 60.0)
