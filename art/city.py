"""The neon city, its street furniture and the army. Buildings stand on Z = 0 and face -Y."""
import random

from mathutils import Vector

from kit import Part, aim, empty, turn

SIDES = [(0, -1), (1, 0), (0, 1), (-1, 0)]


def window_color(rng, lit):
    roll = rng.random()
    if roll > lit:
        return "WindowOff"
    return "WindowAmber" if roll < lit * 0.74 else "WindowPink" if roll < lit * 0.87 else "WindowCyan"


def windows(part, rng, width, bottom, top, columns, floor=1.7, lit=0.6, size=(0.62, 0.6), sides=SIDES):
    """Glowing panes on each side of a square block. A few merge into wide ones."""
    pitch = width * 0.84 / columns
    rows = max(1, int((top - bottom) / floor))
    step = (top - bottom) / rows
    for dx, dy in sides:
        for row in range(rows):
            column = 0
            while column < columns:
                span = 2 if column + 1 < columns and rng.random() < 0.14 else 1
                along = (column + span / 2) * pitch - width * 0.42
                w, h = pitch * (span - 1) + pitch * size[0], step * size[1]
                z = bottom + (row + 0.5) * step
                out = width / 2 + 0.02
                at = (along, dy * out, z) if dx == 0 else (dx * out, along, z)
                dims = (w, 0.1, h) if dx == 0 else (0.1, w, h)
                part.box(at, dims, window_color(rng, lit))
                column += span


def band(part, width, z, mat="Trim", height=0.35, extra=0.3):
    part.box((0, 0, z), (width + extra, width + extra, height), mat, 0.09)


def roof_clutter(part, rng, width, z, mat):
    part.box((width * 0.2, width * 0.18, z + 0.45), (1.5, 1.2, 0.9), "Trim", 0.1)
    part.tube((-width * 0.22, width * 0.2, z + 1.35), 0.75, 0.75, 1.3, mat, sides=16)
    part.tube((-width * 0.22, width * 0.2, z + 2.25), 0.88, 0.05, 0.55, "Roof", sides=16)
    for x, y in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        part.box((-width * 0.22 + x * 0.45, width * 0.2 + y * 0.45, z + 0.35), (0.12, 0.12, 0.7), "Trim")


def shopfront(part, rng, width):
    glow = rng.choice(["WindowAmber", "WindowPink", "WindowCyan"])
    for dx, dy in SIDES:
        out = width / 2 + 0.03
        at = (0, dy * out, 0.95) if dx == 0 else (dx * out, 0, 0.95)
        part.box(at, (width * 0.76, 0.12, 1.15) if dx == 0 else (0.12, width * 0.76, 1.15), glow)
        lip = (0, dy * (out + 0.35), 1.85) if dx == 0 else (dx * (out + 0.35), 0, 1.85)
        part.box(lip, (width * 0.86, 0.9, 0.22) if dx == 0 else (0.9, width * 0.86, 0.22), rng.choice(["Roof", "SkinDark", "Leaf"]), 0.07)


def upright_sign(part, words, width, z, neon, side=1):
    """A tall sign that sticks out over the street, readable from both ends of it."""
    height = 1.15 * len(words) + 0.5
    x, y = side * (width / 2 + 0.72), -width / 2 + 0.6
    part.box((x, y, z), (1.35, 0.42, height), "Trim", 0.1)
    for dy, spin in ((-0.24, 0), (0.24, 180)):
        part.text(list(words), (x, y + dy, z), 1.1, neon, turn(x=90, z=spin), 0.05, stacked=True)
    for dx in (-0.66, 0.66):
        part.box((x + dx, y, z), (0.09, 0.5, height - 0.15), neon)


def house(index, wall, roof, seed):
    rng = random.Random(seed)
    part = Part(f"House{index}")
    width, height = 5.4, 2.9
    part.box((0, 0, height / 2), (width, width, height), wall, 0.18)
    part.roof((0, 0, height - 0.05), (width, width, 2.0), roof)
    windows(part, rng, width, 0.75, height - 0.35, 3, floor=1.7, lit=0.9, size=(0.55, 0.7))
    for y in (-1, 1):
        part.box((0, y * (width / 2 + 0.06), 0.8), (1.0, 0.16, 1.6), "Trim", 0.05)
        part.tube((0, y * (width / 2 + 0.32), height + 0.75), 0.45, 0.45, 0.14, "WindowAmber", turn(x=90), 20)
    part.box((1.35, 0.9, height + 1.65), (0.75, 0.75, 1.5), "Trim", 0.08)
    if index == 1:
        part.box((-1.5, -width / 2 - 0.5, 0.3), (1.7, 0.7, 0.6), "Leaf", 0.2)
    if index == 2:
        part.box((0, -width / 2 - 0.55, 1.95), (2.6, 1.3, 0.2), "SkinDark", 0.06)
    return part.finish()


def mid_rise(index, wall, words, neon, seed):
    rng = random.Random(seed)
    part = Part(f"MidRise{index}")
    width, height = 6.4, (10.5, 12.5, 14.5)[index]
    part.box((0, 0, height / 2), (width, width, height), wall, 0.22)
    shopfront(part, rng, width)
    band(part, width, 2.35)
    windows(part, rng, width, 2.8, height - 0.7, 4)
    if index == 1:
        band(part, width, height * 0.6)
    band(part, width, height - 0.1, height=0.55, extra=0.45)
    part.box((0, 0, height + 0.22), (width - 0.5, width - 0.5, 0.12), "Pavement")
    roof_clutter(part, rng, width, height + 0.25, wall)
    upright_sign(part, words, width, height * 0.56, neon, 1 if index % 2 else -1)
    return part.finish()


def tower(index, wall, neon, seed):
    rng = random.Random(seed)
    part = Part(f"Tower{index}")
    tiers = [
        [(7.2, 0, 15), (6.0, 15, 25), (4.4, 25, 30)],
        [(6.8, 0, 24), (5.2, 24, 28)],
        [(7.2, 0, 10), (6.4, 10, 22), (5.4, 22, 33)],
    ][index]
    shopfront(part, rng, tiers[0][0])
    for number, (width, bottom, top) in enumerate(tiers):
        part.box((0, 0, (bottom + top) / 2), (width, width, top - bottom), wall, 0.24)
        start = bottom + (2.8 if number == 0 else 0.6)
        windows(part, rng, width, start, top - 0.8, 4 if width > 5 else 3, floor=1.6)
        band(part, width, top - 0.1, height=0.5, extra=0.45)
        # Neon tubes up the corners, and around each step.
        for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            part.box((x * (width / 2 + 0.02), y * (width / 2 + 0.02), (start + top - 0.6) / 2),
                     (0.17, 0.17, top - start - 0.6), neon)
        for dx, dy in SIDES:
            edge = width / 2 + 0.26
            part.box((dx * edge, dy * edge, top - 0.1), (0.12 if dx else width, 0.12 if dy else width, 0.14), neon)
    width, _, top = tiers[-1]
    if index == 0:
        part.tube((0, 0, top + 1.0), width * 0.42, 0.3, 2.0, "Roof", sides=4, rot=turn(z=45), smooth=False)
        part.tube((0, 0, top + 4.0), 0.12, 0.05, 4.5, "Trim", sides=8)
        part.ball((0, 0, top + 6.3), 0.32, neon, detail=12)
    elif index == 1:
        part.ring((0, 0, top + 2.3), 1.9, 0.3, neon, turn(x=90), 32, 8)
        part.box((0, 0, top + 0.3), (1.6, 0.9, 0.8), "Trim", 0.1)
        part.tube((0.1, 0, top + 2.3), 1.05, 1.05, 0.3, "WindowCyan", aim((0, -1, 0)) @ turn(z=90), 3, smooth=False)
    else:
        for i, h in enumerate((1.6, 3.0, 2.2, 3.8, 1.9)):
            part.box(((i - 2) * 0.92, 0, top + 0.2 + h / 2), (0.62, 0.9, h), neon if i % 2 else "WindowCyan", 0.08)
    return part.finish()


def buildings():
    return [
        house(0, "WallBlue", "Roof", 1), house(1, "WallViolet", "WallBlue", 2), house(2, "WallPlum", "Leaf", 3),
        mid_rise(0, "WallViolet", "RAMEN", "NeonPink", 4), mid_rise(1, "WallBlue", "DISCO", "NeonCyan", 5),
        mid_rise(2, "WallPlum", "HOTEL", "NeonAmber", 6),
        tower(0, "WallBlue", "NeonCyan", 7), tower(1, "WallPlum", "NeonPink", 8), tower(2, "WallViolet", "NeonAmber", 9),
    ]


def ground(column_width=9.0, row_depth=13.0):
    """One block of pavement with the streets around it. Tiles repeat without a seam."""
    part = Part("Ground")
    part.box((0, 0, -0.5), (column_width, row_depth, 1.0), "Street")
    part.box((0, 0, 0.07), (7.6, 8.4, 0.2), "Trim", 0.06)
    part.box((0, 0, 0.1), (7.25, 8.05, 0.2), "Pavement", 0.05)
    for x in (-1.8, 1.8):
        part.box((x, 0, 0.2), (0.06, 8.0, 0.02), "Trim")
    for y in (-2.0, 0, 2.0):
        part.box((0, y, 0.2), (7.2, 0.06, 0.02), "Trim")
    # Lane marks on the cross street, and a crossing at each corner.
    for x in (-3.0, 0, 3.0):
        part.box((x, row_depth / 2 - 0.05, 0.02), (1.5, 0.16, 0.04), "WindowAmber")
        part.box((x, -row_depth / 2 + 0.05, 0.02), (1.5, 0.16, 0.04), "WindowAmber")
    for side in (-1, 1):
        for i in range(5):
            part.box((side * 4.15, side * -(4.75 + i * 0.36), 0.02), (0.65, 0.18, 0.04), "WallViolet")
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


def lamp():
    part = Part("Lamp")
    part.tube((0, 0, 0.2), 0.32, 0.24, 0.4, "Trim", sides=12)
    part.tube((0, 0, 2.2), 0.1, 0.08, 4.0, "Trim", sides=10)
    part.box((0, -0.55, 4.25), (0.16, 1.3, 0.16), "Trim", 0.04)
    part.box((0, -1.05, 4.12), (0.42, 0.7, 0.16), "WindowAmber", 0.04)
    return part.finish()


def tree():
    part = Part("Tree")
    part.tube((0, 0, 0.7), 0.2, 0.15, 1.4, "Cabinet", sides=8)
    part.ball((0, 0, 2.1), (1.05, 1.05, 1.1), "Leaf", detail=12).ball((0.45, 0.25, 2.8), 0.7, "Leaf", detail=12)
    return part.finish()


def car(index, paint):
    part = Part(f"Car{index}")
    part.box((0, 0, 0.62), (1.55, 3.2, 0.7), paint, 0.2)
    part.box((0, 0.15, 1.15), (1.35, 1.7, 0.6), "Cone", 0.2, taper=0.85)
    for x in (-0.72, 0.72):
        for y in (-1.0, 1.05):
            part.tube((x, y, 0.36), 0.36, 0.36, 0.3, "Trim", turn(y=90), 14)
    for x in (-0.5, 0.5):
        part.box((x, -1.61, 0.68), (0.32, 0.06, 0.18), "WindowAmber")
        part.box((x, 1.61, 0.68), (0.32, 0.06, 0.18), "NeonPink")
    return part.finish()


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


def chunks():
    """Broken pieces of building, reused for every collapse."""
    made = []
    for index, wall in enumerate(("WallBlue", "WallViolet", "WallPlum")):
        rng = random.Random(20 + index)
        part = Part(f"Chunk{index}")
        part.box((0, 0, 0), (1.5, 1.3, 1.1), wall, 0.16, turn(12, 8, 5), taper=0.7)
        part.box((0.5, 0.3, 0.35), (0.9, 0.9, 0.8), wall, 0.12, turn(40, 25, 10))
        part.box((0, -0.68, 0.05), (0.7, 0.12, 0.4), window_color(rng, 1.0), rot=turn(12, 8, 5))
        made.append(part.finish())
    return made
