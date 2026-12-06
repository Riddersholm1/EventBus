"""Draws the NuGet package icon: a coin bearing a broadcast sign, on a dark disc.

Run from the repository root:  python3 eng/generate-icon.py

The icon is geometry rather than a font glyph, so regenerating it needs nothing but a Python
install — no image library, no font, and no binary asset that cannot be rebuilt from source. It
shares its background, coin and proportions with the Riddersholm.Money and Riddersholm.Resultify
icons; only the coin colour and the glyph differ.
"""
import math
import struct
import zlib

SIZE = 128

BACKGROUND = (0x14, 0x1B, 0x2D)   # deep navy, shared by every Riddersholm package icon
DISC = (0x5C, 0xA8, 0xF0)         # signal blue
DISC_EDGE = (0x34, 0x78, 0xC2)
GLYPH = (0x14, 0x1B, 0x2D)

# A broadcast sign: one publisher in the centre, its event spreading out to both sides as two
# pairs of arcs.
DOT_RADIUS = 6.0
ARC_RADII = (15.0, 26.0)
ARC_STROKE = 4.5
ARC_HALF_ANGLE = math.radians(42.0)

CENTRE = (SIZE - 1) / 2.0
RADIUS = 52.0
EDGE = 46.0


def coverage(x, y, inside):
    """4x4 supersampled coverage of `inside` over the pixel at (x, y)."""
    hits = 0
    for sy in range(4):
        for sx in range(4):
            if inside(x + (sx + 0.5) / 4.0, y + (sy + 0.5) / 4.0):
                hits += 1
    return hits / 16.0


def blend(under, over, alpha):
    return tuple(round(u + (o - u) * alpha) for u, o in zip(under, over))


def offset(px, py):
    return px - CENTRE - 0.5, py - CENTRE - 0.5


def distance(px, py):
    dx, dy = offset(px, py)
    return (dx * dx + dy * dy) ** 0.5


def in_disc(px, py):
    return distance(px, py) <= RADIUS


def in_face(px, py):
    return distance(px, py) <= EDGE


def segment_distance(px, py, ax, ay, bx, by):
    """Distance from (px, py) to the segment a-b, in the coin's centred coordinates."""
    vx, vy = bx - ax, by - ay
    t = max(0.0, min(1.0, ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)))
    cx, cy = ax + t * vx, ay + t * vy
    return ((px - cx) ** 2 + (py - cy) ** 2) ** 0.5


def in_glyph(px, py):
    dx, dy = offset(px, py)
    ring = (dx * dx + dy * dy) ** 0.5
    if ring <= DOT_RADIUS:
        return True

    # Angle away from the horizontal axis, on whichever side the point lies.
    angle = math.atan2(abs(dy), abs(dx))
    if angle > ARC_HALF_ANGLE:
        return False
    return any(abs(ring - radius) <= ARC_STROKE / 2.0 for radius in ARC_RADII)


rows = []
for y in range(SIZE):
    row = bytearray()
    for x in range(SIZE):
        colour = BACKGROUND
        colour = blend(colour, DISC_EDGE, coverage(x, y, in_disc))
        colour = blend(colour, DISC, coverage(x, y, in_face))
        colour = blend(colour, GLYPH, coverage(x, y, in_glyph))
        row.extend(colour)
    rows.append(bytes(row))

raw = b"".join(b"\x00" + row for row in rows)


def chunk(kind, payload):
    body = kind + payload
    return struct.pack(">I", len(payload)) + body + struct.pack(">I", zlib.crc32(body))


png = (
    b"\x89PNG\r\n\x1a\n"
    + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 2, 0, 0, 0))
    + chunk(b"IDAT", zlib.compress(raw, 9))
    + chunk(b"IEND", b"")
)

with open("assets/icon.png", "wb") as handle:
    handle.write(png)

print(f"assets/icon.png: {len(png)} bytes, {SIZE}x{SIZE}")
