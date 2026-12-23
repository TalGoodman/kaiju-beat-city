"""The neon city, its street furniture and the army. Blocks stand on Z = 0 and face -Y.

One storey is 0.95 units, so Womp, at 12 units, stands about 13 storeys tall.
"""
import math
import random

from mathutils import Vector

from kit import FLOOR, Part, aim, empty, turn

SHOP_HEIGHT = 1.35
WORDS = ["NOODLES", "PHARMACY", "BOOKS", "CAFE", "VINYL", "PIZZA", "TAILOR", "BAKERY", "KEYS", "FLOWERS", "RADIO", "SUSHI", "LAUNDRY", "TEA", "CAMERAS", "BAR"]
# Made-up names for the big letters on office roofs. Some offices have none.
OFFICE_SIGNS = [("RADIO", "NeonAmber"), ("DISCO", "NeonPink"), ("MOON TEA", "NeonCyan"), ("BIG NAP", "NeonAmber"), ("", "NeonAmber")]
TOWER_SIGNS = [("TEMPO", "NeonCyan"), ("WOBBLE", "NeonPink"), ("FIZZLE", "NeonAmber"), ("", "NeonAmber")]
NEONS = ["NeonCyan", "NeonAmber", "NeonPink", "NeonAmber", "NeonCyan"]


# A block of building is (middle x, middle y, width, depth). Side 0 faces -Y, then they go round.

def spin(side):
    return turn(z=90 * side)


def spot(rect, side, along, z, out):
    x, y, w, d = rect
    reach = (d if side % 2 == 0 else w) / 2 + out
    return Vector((x, y, 0)) + spin(side) @ Vector((along, -reach, z))


def breadth(rect, side):
    return rect[2] if side % 2 == 0 else rect[3]


def put(part, rect, side, along, z, size, mat, out=0.0, bevel=0.0, tilt=None):
    """A box fixed to a wall. Size is (along, outward, up)."""
    rot = spin(side)
    part.box(spot(rect, side, along, z, out), size, mat, bevel, rot @ tilt if tilt else rot)


def grow(rect, by):
    return (rect[0], rect[1], rect[2] + by * 2, rect[3] + by * 2)


def slab(part, rect, z, height, mat, out=0.0, bevel=0.03):
    x, y, w, d = grow(rect, out)
    part.box((x, y, z + height / 2), (w, d, height), mat, bevel)
    return z + height


def walls(part, rng, rect, z, floors, mat, sides=range(4)):
    return part.facade((rect[0], rect[1], z), (rect[2], rect[3]), floors, mat, rng, sides)


def cornice(part, rect, z, mat="Cement", size=1.0):
    slab(part, rect, z - 0.34 * size, 0.1 * size, mat, 0.07 * size, 0.02)
    slab(part, rect, z - 0.18 * size, 0.2 * size, mat, 0.2 * size, 0.04)


def street_level(part, rng, rect, z=0.0, awnings=True):
    """A row of shops with lit fascias, neon names and awnings."""
    top = part.facade((rect[0], rect[1], z), (rect[2], rect[3]), SHOP_HEIGHT, "Shops", rng)
    slab(part, rect, z, 0.12, "Cement", 0.06, 0.02)
    slab(part, rect, top - 0.06, 0.16, "Cement", 0.1, 0.03)
    for side in range(4):
        wide = breadth(rect, side)
        count = max(1, round(wide / 1.65))
        for i in range(count):
            along = (i + 0.5 - count / 2) * wide / count
            roll, w = rng.random(), wide / count
            if roll < 0.4 and awnings:
                put(part, rect, side, along, top - 0.32, (w * 0.86, 0.62, 0.035), rng.choice(["Awning", "Leaf", "Roof", "WallTeal", "Awning"]), 0.3, tilt=turn(x=24))
                put(part, rect, side, along, top - 0.5, (w * 0.86, 0.02, 0.12), "Cream", 0.58)
            elif roll < 0.85:
                word = rng.choice(WORDS)
                size = min(0.27, w * 1.15 / len(word))
                bright = rng.random() < 0.4
                put(part, rect, side, along, top - 0.17, (w * 0.9, 0.09, 0.32), "WindowPale" if bright else "Trim", 0.06, 0.02)
                part.text(word, spot(rect, side, along, top - 0.17, 0.12), size, "Cone" if bright else rng.choice(NEONS), spin(side) @ turn(x=90), 0.012)
    return top + 0.1


def hanging_sign(part, rect, side, along, z, word, neon, size=0.4):
    """A narrow sign at right angles to the wall, so it reads from along the street."""
    height, rot = len(word) * size * 0.98 + 0.24, spin(side)
    at = spot(rect, side, along, z, 0.14 + size * 0.7)
    part.box(at, (0.13, size * 1.35, height), "Trim", 0.02, rot)
    for edge in (-1, 1):
        part.box(at + rot @ Vector((0, edge * size * 0.68, 0)), (0.15, 0.035, height - 0.04), neon, 0, rot)
        part.text(list(word), at + rot @ Vector((edge * 0.075, 0, 0)), size, neon, rot @ turn(z=90 * edge) @ turn(x=90), 0.015, stacked=True)
    for dz in (-0.38, 0.38):
        put(part, rect, side, along, z + dz * height, (0.05, 0.3, 0.05), "Steel", 0.1)


def roof_sign(part, rect, z, word, neon, size=1.25):
    """Big letters on a steel frame, lit from both sides."""
    x, y, w, d = rect
    if not word:
        return
    size = min(size, w / (len(word) * 0.8))
    wide = len(word) * size * 0.8
    for i in range(5):
        px = x + (i / 4 - 0.5) * wide
        part.box((px, y, z + 0.5 + size * 0.5), (0.07, 0.07, 1.0 + size), "SteelDark")
        part.box((px, y + 0.35, z + 0.45 + size * 0.3), (0.05, 0.05, 1.1 + size * 0.7), "SteelDark", rot=turn(x=28))
    for dz in (0.5, 0.5 + size * 0.5, 0.52 + size):
        part.box((x, y, z + dz), (wide, 0.06, 0.06), "SteelDark")
    part.box((x, y, z + 0.52 + size * 0.5), (wide + 0.3, 0.05, size * 1.12), "Trim")
    for facing in (0, 180):
        part.text(word, (x, y + (-0.09 if facing == 0 else 0.09), z + 0.52 + size * 0.5), size, neon, turn(x=90, z=facing), 0.05)


def roof(part, rng, rect, z, tank=False, units=3, mast=False):
    """Parapet, tar, stair house, air conditioning, ducts and a water tank."""
    x, y, w, d = rect
    slab(part, rect, z - 0.04, 0.06, "Tar", -0.05, 0)
    for side in range(4):
        put(part, rect, side, 0, z + 0.14, (breadth(rect, side) + 0.04, 0.12, 0.36), "Cement", -0.05, 0.02)
    part.box((x + w * 0.22, y + d * 0.24, z + 0.45), (1.0, 1.2, 0.9), "Cement", 0.03)
    part.box((x + w * 0.22, y + d * 0.24, z + 0.93), (1.15, 1.35, 0.07), "Tar")
    part.box((x + w * 0.22, y + d * 0.24 + 0.61, z + 0.36), (0.34, 0.03, 0.66), "SteelDark").box((x + w * 0.22, y + d * 0.24 + 0.63, z + 0.78), (0.16, 0.05, 0.07), "WindowPale")
    for i in range(units):
        ux, uy = x + rng.uniform(-0.36, 0.05) * w, y + rng.uniform(-0.38, 0.0) * d
        part.box((ux, uy, z + 0.28), (0.62, 0.5, 0.42), "Steel", 0.03)
        part.tube((ux, uy, z + 0.5), 0.19, 0.19, 0.05, "SteelDark", sides=14)
        part.pipe([Vector((ux, uy, z + 0.2)), Vector((ux + 0.6, uy + 0.3, z + 0.14)), Vector((x + w * 0.2, y + d * 0.1, z + 0.12))], 0.06, "Steel")
    for _ in range(4):
        part.tube((x + rng.uniform(-0.4, 0.4) * w, y + rng.uniform(-0.4, 0.4) * d, z + 0.24), 0.05, 0.05, 0.5, "Steel", sides=8)
    if tank:
        tx, ty = x - w * 0.24, y + d * 0.26
        for sx in (-1, 1):
            for sy in (-1, 1):
                part.box((tx + sx * 0.32, ty + sy * 0.32, z + 0.5), (0.06, 0.06, 1.0), "SteelDark")
        part.box((tx, ty, z + 1.0), (0.86, 0.86, 0.05), "SteelDark")
        part.tube((tx, ty, z + 1.55), 0.5, 0.48, 1.05, "Cabinet", sides=18)
        for dz in (1.15, 1.45, 1.75, 2.0):
            part.ring((tx, ty, z + dz), 0.5, 0.018, "SteelDark", sides=18, tube_sides=5)
        part.tube((tx, ty, z + 2.24), 0.58, 0.03, 0.36, "Tar", sides=18)
    if mast:
        part.tube((x, y, z + 1.9), 0.06, 0.03, 3.8, "Steel", sides=6).ball((x, y, z + 3.85), 0.09, "NeonPink", detail=8)
        for dz in (1.6, 2.2, 2.8):
            part.box((x, y, z + dz), (0.7 - dz * 0.14, 0.03, 0.03), "Steel")


def fire_escape(part, rect, side, along, z, floors):
    for i in range(floors):
        level = z + i * FLOOR + 0.1
        put(part, rect, side, along, level, (1.9, 0.44, 0.035), "SteelDark", 0.22)
        for dz in (0.16, 0.32):
            put(part, rect, side, along, level + dz, (1.9, 0.022, 0.022), "SteelDark", 0.43)
        for k in range(6):
            put(part, rect, side, along + (k / 5 - 0.5) * 1.88, level + 0.17, (0.022, 0.022, 0.34), "SteelDark", 0.43)
        if i:
            put(part, rect, side, along, level - FLOOR / 2, (1.28, 0.16, 0.035), "SteelDark", 0.28, tilt=turn(y=47 if i % 2 else -47))


def balconies(part, rng, rect, side, spots, z, floors):
    for i in range(floors):
        level = z + i * FLOOR + 0.05
        for along in spots:
            put(part, rect, side, along, level, (0.86, 0.36, 0.06), "Cement", 0.17, 0.01)
            put(part, rect, side, along, level + 0.17, (0.86, 0.025, 0.28), "Steel" if i % 3 else "WallTeal", 0.34)
            for edge in (-0.42, 0.42):
                put(part, rect, side, along + edge, level + 0.17, (0.025, 0.34, 0.28), "Steel", 0.17)
            if rng.random() < 0.28:
                part.ball(spot(rect, side, along + rng.uniform(-0.3, 0.3), level + 0.2, 0.24), (0.13, 0.1, 0.16), "Leaf", detail=8, smooth=False)


def edge_light(part, rect, z, neon):
    for side in range(4):
        put(part, rect, side, 0, z, (breadth(rect, side) + 0.06, 0.04, 0.05), neon, 0.02)


# ---------------------------------------------------------------- suburbs

def home(part, rng, x, y, wall, shingle, along_y=True):
    """A two-storey family house with a porch, a chimney and a real pitched roof."""
    rect = (x, y, 2.5, 2.7)
    slab(part, rect, 0.1, 0.14, "Cement", 0.05, 0.02)
    top = walls(part, rng, rect, 0.22, 2, wall)
    for side in range(4):
        for edge in (-1, 1):
            put(part, rect, side, edge * breadth(rect, side) / 2, (0.22 + top) / 2, (0.09, 0.09, top - 0.22), "Paint", 0.0)
    rise, half = 1.05, 1.25
    part.roof((x, y, top - 0.02), (2.5, 2.66, rise), "Siding", 0.0)
    pitch = math.degrees(math.atan2(rise, half * 0.9))
    for edge in (-1, 1):
        part.box((x + edge * 0.72, y, top + 0.5), (1.92, 3.15, 0.09), shingle, 0.02, turn(y=edge * pitch))
        part.box((x + edge * 1.4, y, top - 0.08), (0.08, 3.15, 0.09), "Paint")
        part.box((x, y + edge * 1.36, top + 0.46), (0.36, 0.04, 0.42), "Paint").box((x, y + edge * 1.38, top + 0.46), (0.28, 0.04, 0.34), "WindowAmber")
    part.box((x + 0.62, y + 0.5, top + 1.0), (0.36, 0.42, 1.1), "Brick", 0.02).box((x + 0.62, y + 0.5, top + 1.56), (0.44, 0.5, 0.08), "Cement")
    street = 0 if y < 0 else 2
    put(part, rect, street, 0.1, 0.2, (1.7, 0.7, 0.16), "Cement", 0.35, 0.02)
    put(part, rect, street, 0.1, 1.12, (1.8, 0.82, 0.07), shingle, 0.38, 0.02, turn(x=12))
    for along in (-0.7, 0.9):
        put(part, rect, street, along, 0.66, (0.07, 0.07, 0.86), "Paint", 0.66)
    put(part, rect, street, 0.1, 0.62, (0.4, 0.06, 0.76), "Awning" if rng.random() < 0.5 else "WallTeal", 0.02)
    put(part, rect, street, 0.1, 1.05, (0.12, 0.1, 0.05), "WindowPale", 0.3)


def suburb(index):
    rng = random.Random(100 + index)
    part = Part(f"Suburb{index}")
    part.box((0, 0, 0.14), (7.5, 8.3, 0.1), "Lawn", 0.02)
    colors = [("HouseBlue", "Shingle"), ("HouseCream", "ShingleRed"), ("HouseRose", "Shingle"), ("HouseCream", "Shingle"), ("HouseBlue", "ShingleRed")]
    lots = [(-1.95, -1.95), (1.95, -1.95), (-1.95, 1.95), (1.95, 1.95)]
    for i, (x, y) in enumerate(lots):
        out = -1 if y < 0 else 1
        if index == 2 and i == 3:  # One lot is a swimming pool instead.
            part.box((x, y, 0.2), (2.6, 1.7, 0.08), "Cement", 0.02).box((x, y, 0.23), (2.2, 1.3, 0.05), "WindowCyan")
        else:
            home(part, rng, x, y, *colors[(i + index) % len(colors)])
        part.box((x + 0.1, y + out * 1.78, 0.2), (0.5, 0.9, 0.03), "Paving")
        for _ in range(3):
            part.ball((x + rng.choice((-1.5, 1.5)), y + rng.uniform(-1.2, 1.2), 0.32), (0.24, 0.34, 0.24), rng.choice(("Leaf", "LeafDark")), detail=8, smooth=False)
        foliage(part, rng, x - 1.55 * (1 if x < 0 else -1), y + out * 1.6, rng.uniform(0.7, 1.0))
    for y in (-0.02, 0.02):
        part.box((0, y, 0.38), (7.3, 0.03, 0.42), "Siding")
    part.box((0, 0, 0.38), (0.04, 7.0, 0.42), "Siding")
    return part.finish()


def foliage(part, rng, x, y, size=1.0):
    part.pipe([Vector((x, y, 0.1)), Vector((x + 0.05, y, 0.6 * size)), Vector((x, y + 0.03, 1.1 * size))], 0.07 * size, "Cabinet")
    for _ in range(7):
        a, r = rng.uniform(0, 6.28), rng.uniform(0.1, 0.42) * size
        s = rng.uniform(0.28, 0.46) * size
        part.ball((x + math.cos(a) * r, y + math.sin(a) * r, (1.2 + rng.uniform(-0.2, 0.45)) * size), (s, s, s * 0.85), rng.choice(("Leaf", "LeafDark")), turn(rng.uniform(0, 90), rng.uniform(0, 90)), 8, smooth=False)


# ---------------------------------------------------------------- mid-rise blocks

def tenement(part, rng, rect, floors, mat, escape=None, tank=True, units=2):
    top = street_level(part, rng, rect)
    top = walls(part, rng, rect, top, floors, mat)
    cornice(part, rect, top)
    if escape is not None:
        fire_escape(part, rect, escape, 0, SHOP_HEIGHT + 0.1, floors - 1)
    roof(part, rng, rect, top, tank, units)
    return top


def mid_rise(index, word="", neon="NeonAmber"):
    rng = random.Random(f"{index}{word}")
    part = Part(f"MidRise{index}{word.title().replace(' ', '')}")
    if index == 0:  # Two brick tenements.
        a, b = (-1.75, 0, 3.4, 7.2), (1.75, 0.2, 3.4, 6.8)
        tenement(part, rng, a, 8, "Brick", 3)
        tenement(part, rng, b, 10, "BrickDark", 1, False)
        hanging_sign(part, b, 0, 1.3, 4.0, "RAMEN", "NeonPink", 0.5)
        hanging_sign(part, a, 3, 2.9, 3.6, "TEA", "NeonAmber", 0.4)
        hanging_sign(part, b, 1, -2.8, 5.2, "VINYL", "NeonCyan", 0.42)
    elif index == 1:  # An office with a sign on the roof.
        rect = (0, 0, 6.8, 7.2)
        top = walls(part, rng, rect, street_level(part, rng, rect), 11, "Concrete")
        for side in range(4):
            for edge in (-1, 1):
                put(part, rect, side, edge * breadth(rect, side) / 2, top / 2 + 0.7, (0.3, 0.3, top - 1.4), "Cement", -0.05, 0.03)
        roof(part, rng, rect, top, False, 5)
        roof_sign(part, (0, -1.6, 6.8, 1), top, word, neon, 1.7)
    elif index == 2:  # A grand old hotel.
        rect = (0, 0, 6.9, 7.4)
        top = street_level(part, rng, rect)
        mark = walls(part, rng, rect, top, 3, "Stone")
        slab(part, rect, mark, 0.16, "Cement", 0.14)
        top = walls(part, rng, rect, mark + 0.16, 8, "Stone")
        cornice(part, rect, top, size=1.4)
        crown = (0, 0, 5.4, 5.9)
        roof(part, rng, rect, top, False, 0)
        top = walls(part, rng, crown, top, 2, "Stone")
        cornice(part, crown, top)
        roof(part, rng, crown, top, False, 2, True)
        for side in (1, 3):
            hanging_sign(part, rect, side, 3.0, 7.4, "HOTEL", "NeonAmber", 0.95)
    elif index == 3:  # Flats with balconies.
        rect = (0, 0, 6.6, 6.8)
        base = street_level(part, rng, rect)
        top = walls(part, rng, rect, base, 10, "Plaster")
        for side in (0, 2):
            balconies(part, rng, rect, side, (-2.4, -0.8, 0.8, 2.4), base, 10)
        for side in (1, 3):
            balconies(part, rng, rect, side, (-2.4, 2.4), base, 10)
        cornice(part, rect, top, size=0.8)
        roof(part, rng, rect, top, True, 3)
        hanging_sign(part, rect, 1, 0.6, 4.6, "PHARMACY", "NeonCyan", 0.4)
        hanging_sign(part, rect, 3, -0.6, 5.0, "KARAOKE", "NeonPink", 0.44)
    elif index == 4:  # A low brick shop against a taller office.
        a, b = (-1.5, 0, 3.8, 7.3), (1.95, 0, 3.0, 6.9)
        tenement(part, rng, a, 6, "Brick", None, True)
        base = street_level(part, rng, b)
        top = walls(part, rng, b, base, 13, "Concrete")
        cornice(part, b, top, size=0.7)
        roof(part, rng, b, top, False, 3, True)
        hanging_sign(part, b, 1, 2.4, 6.5, "CINEMA", "NeonAmber", 0.62)
        hanging_sign(part, a, 3, -2.9, 3.6, "BOOKS", "NeonCyan", 0.4)
    else:  # Three narrow fronts in a row.
        for x, w, floors, mat in ((-2.3, 2.2, 7, "BrickDark"), (0, 2.3, 10, "Plaster"), (2.3, 2.2, 6, "Brick")):
            rect = (x, 0, w, 7.0 - floors * 0.06)
            tenement(part, rng, rect, floors, mat, None, floors == 7, 1)
            hanging_sign(part, rect, 0, 0.7, 2.6 + floors * 0.2, rng.choice(["SUSHI", "PIZZA", "BAR", "CAFE"]), rng.choice(NEONS), 0.36)
            hanging_sign(part, rect, 2, 0.7, 2.6 + floors * 0.2, rng.choice(["SUSHI", "PIZZA", "BAR", "CAFE"]), rng.choice(NEONS), 0.36)
        fire_escape(part, (-2.3, 0, 2.2, 6.58), 3, 1.2, SHOP_HEIGHT + 0.1, 6)
    return part.finish()


# ---------------------------------------------------------------- skyscrapers

def fins(part, rect, z0, z1, mat="Steel"):
    for side in range(4):
        for edge in (-1, 1):
            put(part, rect, side, edge * (breadth(rect, side) / 2 - 0.03), (z0 + z1) / 2, (0.12, 0.14, z1 - z0), mat, 0.02)


def tower_glass():
    rng, part = random.Random(300), Part("TowerGlass")
    podium, shaft, crown = (0, 0, 7.2, 7.8), (0, 0.2, 5.7, 6.2), (0, 0.2, 4.8, 5.3)
    top = walls(part, rng, podium, street_level(part, rng, podium), 3, "Concrete")
    roof(part, rng, podium, top, False, 0)
    for a in range(10):
        foliage_low(part, rng, podium, top)
    start = top
    top = walls(part, rng, shaft, top, 11, "Glass")
    top = slab(part, shaft, top, 0.5, "SteelDark", -0.08)
    top = walls(part, rng, shaft, top, 12, "Glass")
    fins(part, shaft, start, top)
    edge_light(part, shaft, top + 0.02, "NeonCyan")
    roof(part, rng, shaft, top, False, 0)
    top = walls(part, rng, crown, top, 2, "Glass")
    edge_light(part, crown, top, "NeonCyan")
    roof(part, rng, crown, top, False, 3, True)
    return part.finish()


def foliage_low(part, rng, rect, z):
    side = rng.randrange(4)
    part.ball(spot(rect, side, rng.uniform(-0.45, 0.45) * breadth(rect, side), z + 0.28, -0.32), (0.3, 0.3, 0.24), rng.choice(("Leaf", "LeafDark")), detail=8, smooth=False)


def tower_deco():
    rng, part = random.Random(301), Part("TowerDeco")
    top = street_level(part, rng, (0, 0, 7.2, 7.8), awnings=False)
    for w, d, floors in ((7.2, 7.8, 8), (5.9, 6.4, 9), (4.5, 5.0, 6), (3.2, 3.6, 3)):
        rect = (0, 0, w, d)
        top = walls(part, rng, rect, top, floors, "Stone")
        cornice(part, rect, top, size=0.8)
        roof(part, rng, rect, top, False, 0)
        for x in (-1, 1):
            for y in (-1, 1):
                part.box((x * (w / 2 - 0.18), y * (d / 2 - 0.18), top + 0.4), (0.3, 0.3, 0.9), "Cement", 0.02, taper=0.3)
    edge_light(part, (0, 0, 3.2, 3.6), top + 0.3, "NeonAmber")
    for i in range(4):
        w = 2.4 - i * 0.55
        part.box((0, 0, top + 0.45 + i * 0.6), (w, w, 0.62), "Cement", 0.03)
        for side in range(4):
            put(part, (0, 0, w, w), side, 0, top + 0.45 + i * 0.6, (w * 0.5, 0.03, 0.34), "WindowAmber", 0.01)
    part.tube((0, 0, top + 4.2), 0.12, 0.02, 3.2, "Steel", sides=8).ball((0, 0, top + 5.85), 0.1, "NeonPink", detail=8)
    return part.finish()


def tower_twins():
    rng, part = random.Random(302), Part("TowerTwins")
    podium, a, b = (0, 0, 7.3, 7.8), (-1.75, 0.5, 3.0, 6.0), (1.75, -0.5, 3.0, 6.0)
    base = walls(part, rng, podium, street_level(part, rng, podium), 2, "GlassWarm")
    roof(part, rng, podium, base, False, 0)
    for rect, floors, mat in ((a, 26, "GlassWarm"), (b, 21, "Glass")):
        top = walls(part, rng, rect, base, floors, mat)
        fins(part, rect, base, top + 0.5, "Cement")
        edge_light(part, rect, top + 0.36, "NeonPink" if rect is a else "NeonCyan")
        roof(part, rng, rect, top, False, 3, rect is a)
    part.box((0, 0, base + 13 * FLOOR), (1.2, 1.4, 0.95), "Steel", 0.04)
    part.box((0, 0, base + 13 * FLOOR), (1.0, 1.44, 0.5), "WindowPale")
    return part.finish()


def tower_office(word, neon):
    rng, part = random.Random(word), Part(f"TowerOffice{word.title()}")
    rect, thin = (0, 0, 6.6, 7.2), (0, 0, 6.3, 6.9)
    top = street_level(part, rng, rect)
    for floors in (9, 9, 6):
        start = top
        top = walls(part, rng, rect, top, floors, "Concrete")
        fins(part, rect, start, top, "Cement")
        # A plant floor, all louvres.
        for i in range(4):
            slab(part, rect, top + 0.05 + i * 0.16, 0.06, "Steel", -0.1, 0)
        top = slab(part, thin, top, 0.7, "SteelDark", 0, 0)
        slab(part, rect, top - 0.06, 0.1, "Cement", 0.04, 0.02)
    roof(part, rng, rect, top, False, 5, True)
    roof_sign(part, (0, -2.0, 6.6, 1), top, word, neon, 1.7)
    return part.finish()


def tower_flats():
    rng, part = random.Random(304), Part("TowerFlats")
    rect = (0, 0, 5.8, 6.6)
    base = street_level(part, rng, rect)
    top = walls(part, rng, rect, base, 25, "Plaster")
    for side, spots in ((0, (-2.05, 0, 2.05)), (2, (-2.05, 0, 2.05)), (1, (-2.4, 2.4)), (3, (-2.4, 2.4))):
        balconies(part, rng, rect, side, spots, base, 25)
    cornice(part, rect, top, size=0.8)
    pent = (0, 0.4, 3.6, 3.8)
    roof(part, rng, rect, top, False, 0)
    top = walls(part, rng, pent, top, 2, "Glass")
    roof(part, rng, pent, top, True, 1)
    return part.finish()


def tower_terraces():
    rng, part = random.Random(305), Part("TowerTerraces")
    top = street_level(part, rng, (0, 0, 7.0, 7.6))
    for i, (x, w, floors) in enumerate(((0, 7.0, 7), (0.55, 5.9, 7), (1.1, 4.8, 6), (1.65, 3.7, 5))):
        rect = (x, 0, w, 7.6 - i * 0.5)
        start, top = top, walls(part, rng, rect, top, floors, "GlassWarm" if i % 2 else "Glass")
        fins(part, rect, start, top, "Cement")
        slab(part, rect, top - 0.05, 0.1, "Cement", 0.06, 0.02)
        roof(part, rng, rect, top, False, 2 if i == 3 else 0, i == 3)
        for _ in range(10):
            part.ball((x - w / 2 + 0.45 + rng.uniform(-0.1, 0.25), rng.uniform(-3.0, 3.0), top + 0.36), (0.34, 0.4, 0.3), rng.choice(("Leaf", "LeafDark")), detail=8, smooth=False)
    edge_light(part, (1.65, 0, 3.7, 6.1), top + 0.34, "NeonAmber")
    return part.finish()


def buildings():
    """Low, medium and tall, for calm, medium and heavy music."""
    return ([suburb(i) for i in range(4)], [*(mid_rise(i) for i in (0, 2, 3, 4, 5)), *(mid_rise(1, *sign) for sign in OFFICE_SIGNS)],
            [tower_glass(), tower_deco(), tower_twins(), *(tower_office(*sign) for sign in TOWER_SIGNS), tower_flats(), tower_terraces()])


# ---------------------------------------------------------------- streets

def ground(column_width=9.0, row_depth=13.0):
    """One block of pavement with the streets around it. Tiles repeat without a seam."""
    part = Part("Ground")
    part.box((0, 0, -0.5), (column_width, row_depth, 1.0), "Asphalt")
    part.box((0, 0, 0.04), (7.96, 8.86, 0.12), "Cement", 0.03)
    part.box((0, 0, 0.05), (7.8, 8.7, 0.12), "Paving")
    for edge in (-1, 1):
        y = edge * row_depth / 2
        for i in range(6):
            part.box(((i - 2.5) * 1.5, y - edge * 0.05, 0.008), (0.85, 0.045, 0.016), "Paint")
            part.box(((i - 2.5) * 1.5, y - edge * 1.02, 0.008), (0.6, 0.05, 0.016), "Paint")
        for i in range(7):
            part.box((edge * 3.0 + (i - 3) * 0.24, y - edge * 1.0, 0.009), (0.13, 1.7, 0.018), "Paint")
    part.tube((-1.2, row_depth / 2 - 0.6, 0.006), 0.17, 0.17, 0.02, "SteelDark", sides=16)
    return part.finish()


def lamp():
    part = Part("Lamp")
    part.lathe((0, 0, 0), [(0.13, 0), (0.12, 0.2), (0.05, 0.28), (0.035, 2.3), (0, 2.32)], "Trim", sides=12)
    for side in (-1, 1):
        part.pipe([Vector((0, 0, 2.2)), Vector((0, side * 0.16, 2.48)), Vector((0, side * 0.62, 2.56))], 0.028, "Trim")
        part.box((0, side * 0.72, 2.54), (0.13, 0.36, 0.05), "Trim", 0.015).box((0, side * 0.72, 2.51), (0.1, 0.3, 0.02), "WindowPale")
    return part.finish()


def tree(seed=5):
    rng = random.Random(seed)
    part = Part("Tree")
    part.box((0, 0, 0.13), (0.8, 0.8, 0.06), "SteelDark")
    foliage(part, rng, 0, 0, 1.25)
    return part.finish()


def traffic_light():
    part = Part("TrafficLight")
    part.tube((0, 0, 1.0), 0.04, 0.035, 2.0, "Trim", sides=8)
    part.box((0, -0.35, 1.98), (0.04, 0.75, 0.04), "Trim")
    for y in (0, -0.68):
        part.box((0, y, 1.75), (0.16, 0.14, 0.46), "Trim", 0.02)
        for side in (-1, 1):
            for z, mat in ((1.89, "NeonPink"), (1.75, "SteelDark"), (1.61, "SteelDark")):
                part.ball((side * 0.085, y, z), (0.02, 0.05, 0.05), mat, detail=8)
    return part.finish()


def lights_string(length=8.4):
    """Bulbs on a sagging wire, hung across a street."""
    part = Part("LightString")
    drop = lambda x: -0.7 * (1 - (2 * x / length) ** 2)
    part.pipe([Vector((x * length, 0, drop(x * length))) for x in (-0.5, -0.25, 0, 0.25, 0.5)], 0.012, "Trim")
    for i in range(19):
        x = (i / 18 - 0.5) * length
        part.ball((x, 0, drop(x) - 0.06), 0.045, "NeonAmber", detail=6)
    return part.finish()


def car(index, paint):
    """About one and a half units long, like a real car beside a 13-storey monster."""
    part = Part(f"Car{index}")
    part.box((0, 0, 0.58), (1.62, 3.9, 0.52), paint, 0.14)
    part.box((0, 0.2, 1.0), (1.46, 2.2, 0.52), "WindowOff", 0.12, taper=0.8)
    part.box((0, 0.2, 1.25), (1.14, 1.6, 0.05), paint, 0.02)
    for x in (-0.7, 0.7):
        for y in (-1.25, 1.25):
            part.tube((x, y, 0.34), 0.34, 0.34, 0.26, "Cone", turn(y=90), 16).tube((x * 1.17, y, 0.34), 0.19, 0.19, 0.06, "Steel", turn(y=90), 10)
    for x in (-0.55, 0.55):
        part.box((x, -1.94, 0.66), (0.36, 0.06, 0.16), "Glint", 0.02)
        part.box((x, 1.94, 0.68), (0.4, 0.06, 0.12), "NeonPink", 0.02)
    if index == 2:
        part.box((0, 0.2, 1.36), (0.5, 0.2, 0.16), "NeonAmber", 0.03)
    return part.finish(scale=0.4)


def chunks():
    """Broken pieces of building, reused for every collapse."""
    made = []
    for index, wall in enumerate(("Brick", "Concrete", "Glass")):
        rng = random.Random(20 + index)
        part = Part(f"Chunk{index}")
        part.facade((0, 0, -0.95), (1.64, 1.64), 2, wall, rng)
        part.box((0, 0, 0), (1.5, 1.5, 1.84), "Cement", 0.05)
        for z in (-0.95, 0, 0.95):
            part.box((0.05, 0, z), (1.76, 1.7, 0.1), "Cement", 0.02, turn(rng.uniform(-4, 4), rng.uniform(-4, 4)))
        for _ in range(6):
            x, y = rng.uniform(-0.7, 0.7), rng.uniform(-0.7, 0.7)
            part.pipe([Vector((x, y, 0.9)), Vector((x + 0.05, y, 1.15)), Vector((x + rng.uniform(-0.2, 0.2), y + rng.uniform(-0.2, 0.2), 1.4))], 0.02, "SteelDark")
        made.append(part.finish())
    return made


def bench():
    part = Part("Bench")
    part.box((0, 0, 0.2), (0.9, 0.26, 0.04), "Awning").box((0, 0.13, 0.36), (0.9, 0.04, 0.2), "Awning", rot=turn(x=-10))
    for x in (-0.36, 0.36):
        part.box((x, 0, 0.1), (0.05, 0.24, 0.2), "SteelDark")
    return part.finish()


def stall(index):
    """A night market stall with a striped roof."""
    part = Part(f"Stall{index}")
    stripe, light = (("Awning", "NeonAmber"), ("Leaf", "NeonPink"), ("WallBlue", "NeonCyan"))[index]
    part.box((0, 0, 0.32), (1.5, 0.8, 0.6), "Cabinet", 0.03).box((0, 0, 0.65), (1.6, 0.9, 0.06), "Cream")
    for i in range(6):
        part.box(((i - 2.5) * 0.23, -0.1, 0.75), (0.18, 0.5, 0.14), ("Gold", "Awning", "Leaf")[(i + index) % 3], 0.02)
    for x in (-0.76, 0.76):
        for y in (-0.42, 0.42):
            part.box((x, y, 0.75), (0.04, 0.04, 1.5), "SteelDark")
    for i in range(7):
        part.box(((i - 3) * 0.25, 0, 1.52), (0.25, 1.3, 0.05), stripe if i % 2 else "Cream", rot=turn(x=9))
    part.box((0, -0.6, 1.4), (1.7, 0.03, 0.05), light)
    return part.finish()


def fountain():
    part = Part("Fountain")
    part.lathe((0, 0, 0.1), [(1.5, 0), (1.5, 0.35), (1.3, 0.38), (1.28, 0.2), (0, 0.2)], "Cement", sides=20)
    part.tube((0, 0, 0.31), 1.28, 1.28, 0.02, "WindowCyan", sides=20)
    part.lathe((0, 0, 0.3), [(0.22, 0), (0.12, 0.6), (0.7, 0.8), (0.66, 0.86), (0, 0.78)], "Cement", sides=14)
    part.ball((0, 0, 1.2), (0.16, 0.16, 0.24), "WindowCyan", detail=8)
    return part.finish()


def lot_ground(index):
    """The floor of an empty lot: a park, a car park, a market square or a ball court."""
    part = Part(f"LotGround{index}")
    if index == 0:
        part.box((0, 0, 0.13), (7.4, 8.2, 0.08), "Lawn", 0.02)
        part.box((0, 0, 0.16), (0.9, 8.2, 0.05), "Paving").box((0, 0, 0.165), (7.4, 0.9, 0.05), "Paving")
        part.tube((0, 0, 0.17), 1.9, 1.9, 0.06, "Paving", sides=24)
    elif index == 1:
        part.box((0, 0, 0.12), (7.3, 8.1, 0.06), "Tar")
        for i in range(6):
            for y in (-2.9, 2.9):
                part.box(((i - 2.5) * 1.25, y, 0.155), (0.05, 1.9, 0.02), "Paint")
    elif index == 2:
        part.box((0, 0, 0.13), (7.5, 8.3, 0.06), "Paving")
    else:
        part.box((0, 0, 0.13), (6.8, 7.8, 0.06), "WallTeal").box((0, 0, 0.165), (5.4, 6.8, 0.03), "WallRose")
        for x, y, w, d in ((0, 3.4, 5.4, 0.06), (0, -3.4, 5.4, 0.06), (2.7, 0, 0.06, 6.8), (-2.7, 0, 0.06, 6.8), (0, 0, 5.4, 0.06)):
            part.box((x, y, 0.185), (w, d, 0.02), "Paint")
        for i in range(20):
            a = i / 20 * math.tau
            part.box((math.cos(a) * 0.9, math.sin(a) * 0.9, 0.185), (0.06, 0.3, 0.02), "Paint", rot=turn(z=math.degrees(a)))
    return part.finish()


def hoop():
    part = Part("Hoop")
    part.tube((0, 0.5, 1.0), 0.05, 0.05, 2.0, "SteelDark", sides=8).box((0, 0.25, 1.9), (0.05, 0.5, 0.05), "SteelDark")
    part.box((0, 0, 1.95), (1.0, 0.05, 0.65), "Cream").box((0, -0.03, 1.85), (0.4, 0.02, 0.26), "Awning")
    part.ring((0, -0.24, 1.72), 0.2, 0.02, "NeonAmber", sides=12, tube_sides=4)
    return part.finish()


PRODUCTS = [
    ("SOUP\nSHOES", "SLURP AS YOU STROLL", "NeonPink", "WallPlum"),
    ("MAYBE\nGLUE", "IT MIGHT HOLD", "NeonCyan", "WallBlue"),
    ("TOAST\nHAT", "BREAKFAST ON TOP", "NeonAmber", "SkinDark"),
]


def billboard(index):
    """A giant advert for a product that nobody asked for."""
    name, line, neon, back = PRODUCTS[index]
    part = Part(f"Billboard{index}")
    for x in (-3.2, 3.2):
        part.tube((x, 0.3, -1.0), 0.3, 0.3, 14.0, "Trim", sides=10)
    part.box((0, 0, 9.2), (11.5, 0.7, 7.0), "Trim", 0.15)
    for spin in (0, 180):
        side = turn(z=spin)
        part.box(side @ Vector((0, -0.38, 9.2)), (10.8, 0.1, 6.3), back)
        for z in (5.95, 12.45):
            part.box(side @ Vector((0, -0.46, z)), (11.0, 0.14, 0.16), neon)
        for x in (-5.45, 5.45):
            part.box(side @ Vector((x, -0.46, 9.2)), (0.16, 0.14, 6.6), neon)
        front = side @ turn(x=90)
        part.text(name.split("\n"), side @ Vector((1.75, -0.48, 9.75)), 2.15, "Eye", front, 0.07, stacked=True)
        part.text(line, side @ Vector((0, -0.48, 6.75)), 0.82, neon, front, 0.05)
        product(part, index, side)
    return part.finish()


def product(part, index, side):
    at = lambda x, y, z: side @ Vector((x, y, z))
    if index == 0:  # A boot full of soup.
        part.tube(at(-3.6, -0.9, 10.2), 0.75, 0.95, 2.1, "SkinDark", side, 20)
        part.ball(at(-3.95, -1.0, 9.1), (1.35, 0.8, 0.65), "SkinDark", side)
        part.tube(at(-3.6, -0.9, 11.3), 0.85, 0.85, 0.12, "NeonAmber", side, 20)
        part.box(at(-3.95, -1.0, 8.5), (2.7, 1.5, 0.25), "Cream", 0.1, side)
    elif index == 1:  # A tube of glue that is not sure about it.
        part.tube(at(-3.8, -0.9, 9.4), 0.95, 0.75, 2.4, "Cream", side, 20)
        part.tube(at(-3.8, -0.9, 11.0), 0.42, 0.12, 0.9, "NeonPink", side, 16)
        part.text("?", at(-3.8, -1.95, 9.4), 1.7, "WallPlum", side @ turn(x=90), 0.06)
    else:  # Toast, worn as a hat.
        part.ball(at(-3.8, -0.8, 9.1), (0.95, 0.75, 0.95), "Cream", side)
        for x in (-0.33, 0.33):
            part.ball(at(-3.8 + x, -1.5, 9.2), (0.11, 0.08, 0.16), "Cone", side, 10)
        part.box(at(-3.8, -0.9, 10.75), (2.3, 0.55, 1.9), "Gold", 0.22, side @ turn(y=8))
        part.box(at(-3.8, -1.2, 10.75), (1.75, 0.1, 1.35), "Cream", 0.04, side @ turn(y=8))


def tank():
    root = empty("Tank")
    hull = Part("Hull")
    hull.box((0, 0, 1.0), (2.5, 4.0, 0.95), "Steel", 0.22, taper=0.88)
    for x in (-1.35, 1.35):
        hull.box((x, 0, 0.62), (0.85, 4.3, 1.2), "SteelDark", 0.35)
        for y in (-1.3, -0.45, 0.45, 1.3):
            hull.tube((x + (0.44 if x > 0 else -0.44), y, 0.55), 0.36, 0.36, 0.1, "Steel", turn(y=90), 14)
    for x in (-0.8, 0.8):
        hull.box((x, -1.98, 1.1), (0.5, 0.14, 0.26), "Danger")
        hull.box((x * 1.68, 0, 1.24), (0.14, 3.6, 0.1), "Danger")
    hull.finish((0, 0, 0), root)
    turret = Part("Turret")
    turret.tube((0, 0.15, 1.8), 1.15, 0.85, 0.85, "Steel", sides=10, smooth=False)
    turret.tube((0, -1.7, 1.85), 0.21, 0.21, 2.8, "SteelDark", turn(x=90), 14)
    turret.ring((0, -3.05, 1.85), 0.24, 0.1, "Danger", turn(x=90), 16, 8)
    turret.ball((0, 0.2, 2.25), (0.45, 0.45, 0.25), "Danger", detail=12)
    turret.finish((0, 0.15, 1.4), root)
    return root


def helicopter():
    root = empty("Helicopter")
    cabin = Part("Cabin")
    cabin.ball((0, -0.3, 0), (1.25, 1.8, 1.15), "Steel", detail=20)
    cabin.ball((0, -1.05, 0.12), (1.0, 1.25, 0.9), "Danger", detail=20)
    cabin.tube((0, 2.6, 0.3), 0.55, 0.22, 3.4, "Steel", turn(x=-90), 14)
    cabin.box((0, 4.2, 0.85), (0.16, 0.8, 1.3), "SteelDark", 0.05)
    cabin.box((0, 4.1, 0.35), (1.7, 0.5, 0.12), "SteelDark", 0.04)
    for x in (-0.95, 0.95):
        cabin.box((x, -0.2, -1.45), (0.16, 3.2, 0.16), "SteelDark", 0.05)
        cabin.box((x * 0.85, -0.2, -1.1), (0.12, 0.12, 0.7), "SteelDark")
        cabin.tube((x * 1.35, -0.5, -0.45), 0.24, 0.24, 1.1, "SteelDark", turn(x=90), 12)
    cabin.tube((0, -0.2, 1.3), 0.16, 0.16, 0.5, "SteelDark", sides=10)
    cabin.finish((0, 0, 0), root)
    rotor = Part("Rotor")
    rotor.box((0, -0.2, 1.6), (7.0, 0.42, 0.08), "SteelDark", 0.02).box((0, -0.2, 1.6), (0.42, 7.0, 0.08), "SteelDark", 0.02)
    rotor.ball((0, -0.2, 1.65), (0.35, 0.35, 0.2), "Danger", detail=12)
    rotor.finish((0, -0.2, 1.6), root)
    return root
