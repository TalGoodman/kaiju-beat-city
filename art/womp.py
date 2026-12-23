"""Womp: a heavy, round beast with loudspeakers growing out of its back and a plug for a tail tip.

Faces -Y, stands on Z = 0 and is about 12 metres tall. Every part that moves is its own object.
"""
import math

from mathutils import Vector

from kit import Part, Surface, aim, empty, turn

HIPS = (0, 0, 3.4)
# Centre, direction it faces, radius.
SPEAKERS = [
    ((0.0, 3.35, 6.9), (0, 1, 0.42), 1.95),
    ((-2.35, 2.35, 9.0), (-0.45, 1, 0.75), 1.2),
    ((2.35, 2.35, 9.0), (0.45, 1, 0.75), 1.2),
    ((-3.05, 2.35, 5.3), (-0.75, 1, 0.1), 0.85),
    ((3.05, 2.35, 5.3), (0.75, 1, 0.1), 0.85),
    ((0.0, 1.75, 10.0), (0, 0.75, 1), 0.85),
]


def chain(part, points, mat, steps=5):
    """Balls along a line. Each point is (position, radius)."""
    for (a, ra), (b, rb) in zip(points, points[1:]):
        for i in range(steps + 1):
            t = i / steps
            part.ball(Vector(a).lerp(Vector(b), t), ra + (rb - ra) * t, mat, detail=16)
    return part


def claw(part, base, tip, radius, mat="Bone"):
    """A curved claw or tooth, thick at the base."""
    base, tip = Vector(base), Vector(tip)
    way = tip - base
    droop = Vector((0, 0, -way.length * 0.12))
    return part.spike([base, base + way * 0.5 - droop, tip], radius, mat)


def build():
    root = empty("Womp")
    body = empty("Body", HIPS, root)

    torso = Part("Torso")
    torso.ball((0, 0, 5.7), (3.95, 3.55, 3.7), "Skin")
    torso.ball((0, 0.1, 7.9), (3.35, 2.95, 2.5), "Skin")
    for side in (-1, 1):
        torso.ball((side * 3.0, -0.4, 7.5), 1.45, "Skin")
        # Folds of heavy skin at the waist.
        torso.ball((side * 2.5, 0.1, 3.95), (1.7, 2.6, 0.75), "Skin")
    for center, facing, radius in SPEAKERS:
        torso.ball(Vector(center) - Vector(facing).normalized() * radius * 0.95, radius * 1.12, "Skin")
    skin = Surface(torso.melt(HIPS, body, voxel=0.1, faces=14000))

    belly(body)
    armour = Part("Armour")
    for x, y, z, size in (
        (4.6, 0.6, 9.3, 0.62), (4.9, 1.4, 8.3, 0.5), (5.2, 0.9, 7.4, 0.4), (3.2, 1.0, 10.6, 0.5),
        (5.0, 3.2, 7.2, 0.46), (4.6, 4.2, 6.7, 0.36), (3.4, 5.0, 4.2, 0.42), (4.6, 3.4, 3.9, 0.36),
        (5.4, 1.6, 5.6, 0.42), (5.4, 0.7, 4.7, 0.32), (1.5, 5.5, 4.4, 0.36),
    ):
        for side in (-1, 1):
            at, normal = skin.hit((side * x, y, z), (0, 0, z - 0.8))
            armour.scute(at, normal, size, "SkinDark", 0.75, 6, spin=x * 40)
    armour.finish(HIPS, body)

    for index, (center, facing, radius) in enumerate(SPEAKERS):
        out = Vector(facing).normalized()
        speaker(index, Vector(center) + out * radius * 0.3, out, radius, body)
    cables(skin, body)

    head(body)
    tail(body)
    for side, name in ((-1, "Right"), (1, "Left")):
        arm(side, name, body)
        leg(side, name, root)
    return root


def belly(body):
    """Pale, overlapping belly plates with a volume knob for a navel."""

    def plates(v):
        wave = (v.z * 4.2 + 10.15) % 1.0
        step = 1.0 + 0.018 * wave - 0.03 * math.exp(-((min(wave, 1 - wave) / 0.07) ** 2))
        return Vector((v.x * step, v.y * step, v.z))

    part = Part("Belly")
    part.ball((0, -1.7, 5.3), (2.72, 2.3, 2.85), "Cream", detail=128, bend=plates)
    center, out = Vector((0, -4.08, 4.62)), Vector((0, -1, -0.24)).normalized()
    face = aim(out)
    part.lathe(center, [(0.72, -0.2), (0.72, 0.08), (0.64, 0.14), (0, 0.14)], "Trim", face, 32)
    part.lathe(center, [(0.5, 0.1), (0.46, 0.42), (0.4, 0.5), (0, 0.5)], "Cabinet", face, 20)
    part.box(center + face @ Vector((0.16, 0.2, 0.52)), (0.09, 0.34, 0.06), "NeonPink", rot=face @ turn(z=-38))
    for i in range(11):
        a = math.radians(225 - i * 27)
        spot = face @ Vector((math.cos(a) * 0.9, math.sin(a) * 0.9, 0.02))
        part.ball(center + spot, 0.075, "NeonPink" if i > 7 else "NeonAmber", detail=8)
    part.finish(HIPS, body)


def speaker(index, center, out, radius, body):
    face, r = aim(out), radius
    cabinet = Part(f"Cabinet{index}")
    # Skin swells up around the cabinet, as if it had grown there.
    cabinet.lathe(center, [(1.0 * r, -0.95 * r), (1.34 * r, -0.62 * r), (1.3 * r, -0.36 * r), (1.12 * r, -0.2 * r), (1.02 * r, -0.2 * r)], "SkinDark", face, 40)
    cabinet.lathe(center, [(1.08 * r, -0.5 * r), (1.1 * r, 0.12 * r), (1.03 * r, 0.24 * r), (0.88 * r, 0.24 * r),
                           (0.84 * r, 0.14 * r), (0.84 * r, -0.2 * r), (0, -0.2 * r)], "Cabinet", face, 48)
    cabinet.ring(center + out * r * 0.02, 1.1 * r, 0.035 * r, "Gold", face, 48, 8)
    cabinet.ring(center + out * r * 0.2, 0.86 * r, 0.05 * r, "NeonCyan", face, 48, 8)
    for i in range(8):
        bolt = face @ turn(z=45 * i + 22) @ Vector((0.96 * r, 0, 0.25 * r))
        cabinet.tube(center + bolt, 0.06 * r, 0.05 * r, 0.05 * r, "Gold", face, 6, smooth=False)
    cabinet.finish(HIPS, body)

    # The pumping part. Its own +Z points out of the back, so the game can push it along that.
    cone = Part(f"Cone{index}")
    cone.lathe((0, 0, 0), [(0.84 * r, 0.08 * r), (0.8 * r, 0.15 * r), (0.74 * r, 0.15 * r), (0.7 * r, 0.08 * r)], "Gum", sides=48)
    ridges = [(0.7 * r, 0.08 * r)]
    for i in range(1, 9):
        t = i / 9
        ridges.append(((0.7 - 0.4 * t) * r, (0.08 - 0.2 * t ** 0.8 + (0.012 if i % 2 else -0.012)) * r))
    cone.lathe((0, 0, 0), [*ridges, (0.3 * r, -0.12 * r), (0, -0.14 * r)], "Cone", sides=48)
    cone.ring((0, 0, -0.0 * r), 0.55 * r, 0.022 * r, "NeonPink", sides=48, tube_sides=6)
    cone.ball((0, 0, -0.12 * r), (0.29 * r, 0.29 * r, 0.2 * r), "NeonPink", detail=24)
    cone.ring((0, 0, -0.1 * r), 0.31 * r, 0.03 * r, "Gold", sides=36, tube_sides=6)
    moving = cone.finish((0, 0, 0))
    moving.parent = body
    moving.location = center - Vector(HIPS)
    moving.rotation_mode = "QUATERNION"
    moving.rotation_quaternion = out.to_track_quat("Z", "Y")


def cables(skin, body):
    """Leads that run between the speakers and vanish under the skin."""
    part = Part("Cables")
    for side in (-1, 1):
        for starts, target in (
            ([(1.9, 5.0, 8.1), (2.7, 5.2, 7.2), (3.4, 4.8, 6.4)], (0, 0, 6.8)),
            ([(0.5, 3.9, 10.2), (1.0, 4.4, 9.7), (1.5, 4.4, 9.5)], (0, 0, 8.4)),
            ([(3.6, 4.6, 4.6), (2.9, 5.2, 3.9), (1.9, 5.4, 4.3), (1.4, 5.5, 5.3)], (0, 0, 5.0)),
        ):
            points = []
            for i, (x, y, z) in enumerate(starts):
                at, normal = skin.hit((side * x, y, z), target)
                points.append(at + normal * (0.55 if 0 < i < len(starts) - 1 else 0.02))
            part.pipe(points, 0.13, "Cone")
            for end, toward in ((points[0], points[1]), (points[-1], points[-2])):
                part.tube(end.lerp(toward, 0.12), 0.17, 0.15, 0.35, "Gold", aim(toward - end), 14)
    part.finish(HIPS, body)


def head(body):
    pivot = (0, -0.9, 9.2)
    joint = empty("Head", pivot, body)
    skull = Part("Skull")
    skull.ball((0, -1.5, 9.9), (2.55, 2.2, 1.85), "Skin")
    skull.ball((0, -3.0, 9.4), (2.05, 1.35, 1.0), "Skin")
    skull.ball((0, -3.75, 9.95), (0.95, 0.6, 0.42), "Skin")
    for side in (-1, 1):
        skull.ball((side * 1.15, -2.75, 10.75), (0.98, 0.8, 0.5), "Skin", turn(y=-side * 20))
        skull.ball((side * 1.95, -2.55, 9.35), (0.65, 0.95, 0.7), "Skin")
        # Creases that run from the nose, around the mouth.
        for i in range(3):
            skull.ball((side * (0.95 + i * 0.34), -4.02 + i * 0.22, 9.72 - i * 0.2), (0.24, 0.2, 0.3), "Skin", detail=12)
    skin = Surface(skull.melt(pivot, joint, voxel=0.085, smooth=6, faces=9000))

    face = Part("Face")
    for side in (-1, 1):
        eye = Vector((side * 1.12, -3.22, 10.32))
        look = Vector((side * 0.12, -1, -0.06)).normalized()
        turned = aim(look)
        face.ball(eye, (0.6, 0.46, 0.56), "Eye")
        face.ball(eye + look * 0.4 + Vector((-side * 0.06, 0, 0)), (0.31, 0.31, 0.1), "NeonAmber", turned, 24)
        face.ball(eye + look * 0.47 + Vector((-side * 0.06, 0, 0)), (0.12, 0.25, 0.07), "Cone", turned, 16)
        face.ball(eye + look * 0.52 + Vector((side * 0.08, 0, 0.13)), 0.07, "Glint", detail=8)
        # Heavy lids above, a bag below.
        face.ball(eye + Vector((side * 0.02, 0.06, 0.36)), (0.7, 0.5, 0.3), "SkinDark", turn(y=side * -24))
        face.ball(eye + Vector((0, 0.04, -0.46)), (0.62, 0.46, 0.16), "SkinDark", turn(y=side * 10))
        face.ball(eye + Vector((side * 0.06, -0.06, 0.62)), (0.9, 0.52, 0.24), "Skin", turn(y=side * -26))
        for i in range(3):
            at, normal = skin.hit((side * (0.75 + i * 0.42), -4.6 + i * 0.3, 12.2 - i * 0.22), (side * (0.7 + i * 0.4), -2.6, 10.6))
            face.scute(at, normal, 0.27 - i * 0.03, "SkinDark", 0.9, 5, spin=i * 30)
        at, normal = skin.hit((side * 0.42, -5.4, 10.1), (side * 0.36, -3.4, 9.95))
        face.ring(at, 0.17, 0.08, "SkinDark", aim(normal), 18, 8)
        face.ball(at, (0.15, 0.15, 0.05), "Cone", aim(normal), 14)
        horn(face, side)
        for x, y, z, size in ((3.4, -2.2, 9.6, 0.3), (3.4, -1.6, 9.0, 0.36), (3.4, -1.0, 9.8, 0.42), (3.4, -0.3, 9.3, 0.36)):
            at, normal = skin.hit((side * x, y, z), (0, y * 0.6, 9.5))
            face.scute(at, normal, size, "SkinDark", 0.8, 6, spin=y * 70)
        # Upper teeth.
        for x, size in ((0.32, 0.17), (0.78, 0.2), (1.18, 0.16), (1.58, 0.13)):
            y = -3.0 - 1.35 * math.sqrt(max(0, 1 - (x / 2.05) ** 2)) + 0.16
            claw(face, (side * x, y, 8.92), (side * x, y - 0.04, 8.92 - size * 2.1), size)
    for i in range(4):
        at, normal = skin.hit((0, -3.4 + i * 1.35, 13), (0, -2.6 + i * 0.75, 10))
        face.scute(at, normal, 0.36 + i * 0.05, "SkinDark", 1.3, 5, spin=90)
    face.finish(pivot, joint)

    jaw_pivot = (0, -1.6, 8.7)
    lip = Part("Jaw")
    lip.ball((0, -2.75, 8.4), (2.1, 1.65, 0.68), "Skin")
    lip.ball((0, -1.7, 8.15), (1.95, 1.4, 0.75), "Skin")
    skin = Surface(lip.melt(jaw_pivot, joint, voxel=0.09, smooth=5, faces=3000))
    mouth = Part("Teeth")
    mouth.ball((0, -2.9, 8.7), (1.82, 1.35, 0.36), "Gum")
    mouth.ball((0, -3.2, 8.92), (0.8, 0.95, 0.2), "WallRose")
    for side in (-1, 1):
        claw(mouth, (side * 1.36, -4.0, 8.5), (side * 1.72, -4.35, 9.95), 0.3)
        for x, size in ((0.28, 0.17), (0.72, 0.21)):
            y = -2.75 - 1.65 * math.sqrt(1 - (x / 2.1) ** 2) + 0.2
            claw(mouth, (side * x, y, 8.72), (side * x, y - 0.1, 8.72 + size * 2.5), size)
        for x, y, z in ((0.5, -5.2, 7.5), (1.2, -4.9, 7.5), (1.9, -4.2, 7.6)):
            at, normal = skin.hit((side * x, y, z), (side * x * 0.6, -2.4, 8.5))
            mouth.scute(at, normal, 0.24, "SkinDark", 1.1, 5, spin=x * 60)
    mouth.finish(jaw_pivot, joint)


def horn(part, side):
    """Shaped like the bell of a horn loudspeaker, ringed like a goat's."""
    lean, at = turn(x=-8, y=side * 34), Vector((side * 1.45, -1.15, 11.1))
    profile = [(0.66, -0.25)]
    for i in range(9):
        t = i / 8
        thick = 0.5 - 0.13 * math.sin(t * math.pi) + 0.02 * t
        profile += [(thick + 0.02, t * 1.2), (thick, t * 1.2 + 0.07)]
    profile += [(0.62, 1.5), (0.84, 1.7), (0.8, 1.74), (0.56, 1.5), (0.3, 1.1), (0, 0.95)]
    part.lathe(at, profile, "Bone", lean, 32)
    part.ring(at + lean @ Vector((0, 0, 1.71)), 0.82, 0.06, "NeonPink", lean, 32, 8)
    part.ring(at + lean @ Vector((0, 0, 0.02)), 0.58, 0.16, "SkinDark", lean, 24, 8)


def arm(side, name, body):
    pivot = (side * 3.35, -0.5, 7.6)
    joint = empty(f"{name}Arm", pivot, body)
    limb = Part(f"{name}ArmSkin")
    chain(limb, [((side * 3.45, -0.6, 7.4), 1.25), ((side * 4.45, -1.1, 5.7), 1.0), ((side * 4.4, -2.1, 4.5), 1.12)], "Skin")
    limb.ball((side * 4.4, -2.45, 4.2), (1.15, 1.0, 0.85), "Skin")
    fingers = [((side * 4.4 + i * 0.72, -2.85, 4.0), (side * 4.4 + i * 0.85, -3.55, 3.45)) for i in (-1, 0, 1)]
    fingers.append(((side * 3.55, -2.5, 4.5), (side * 3.0, -3.2, 4.3)))
    for base, tip in fingers:
        chain(limb, [(base, 0.46), (tip, 0.4)], "Skin", 3)
    skin = Surface(limb.melt(pivot, joint, voxel=0.095, smooth=4, faces=5000))
    extras = Part(f"{name}Claws")
    for base, tip in fingers:
        way = (Vector(tip) - Vector(base)).normalized()
        claw(extras, Vector(tip) + way * 0.2, Vector(tip) + way * 0.95 + Vector((0, 0, -0.25)), 0.23)
        extras.scute(Vector(tip) + Vector((0, -0.1, 0.36)), (0, -0.4, 1), 0.2, "SkinDark", 0.7, 5)
    for x, y, z, size in ((7, -0.6, 7.6, 0.55), (7, -0.4, 6.7, 0.48), (7, -0.8, 5.8, 0.4), (7, -1.4, 5.0, 0.34)):
        at, normal = skin.hit((side * x, y + 1.5, z + 0.6), (side * 4.1, y, z - 0.2))
        extras.scute(at, normal, size, "SkinDark", 0.9, 6, spin=z * 50)
    extras.finish(pivot, joint)


def leg(side, name, root):
    pivot = (side * 1.95, 0.1, 4.0)
    joint = empty(f"{name}Leg", pivot, root)
    limb = Part(f"{name}LegSkin")
    chain(limb, [((side * 1.95, 0.1, 3.7), 1.65), ((side * 2.1, 0.0, 1.5), 1.4)], "Skin")
    limb.ball((side * 2.15, -0.45, 0.8), (1.6, 1.95, 0.82), "Skin")
    for z in (1.35, 1.8):
        limb.ball((side * 2.1, -0.1, z), (1.62, 1.6, 0.24), "Skin")
    toes = [(side * 2.15 + i * 0.88, -2.0 + abs(i) * 0.3, 0.5) for i in (-1, 0, 1)]
    for toe in toes:
        limb.ball(toe, (0.52, 0.7, 0.48), "Skin", detail=16)
    skin = Surface(limb.melt(pivot, joint, voxel=0.1, smooth=4, faces=5000))
    extras = Part(f"{name}Toes")
    for x, y, z in toes:
        extras.ball((x, y - 0.62, 0.42), (0.34, 0.36, 0.36), "Bone", detail=16)
    for x, y, z, size in ((6, 0.6, 3.4, 0.42), (6, -0.6, 2.6, 0.36), (6, 1.2, 2.3, 0.34), (2.3, -5, 2.9, 0.36), (1.6, -5, 2.4, 0.28)):
        at, normal = skin.hit((side * x, y, z), (side * 2.0, 0, z))
        extras.scute(at, normal, size, "SkinDark", 0.8, 6, spin=z * 50)
    extras.finish(pivot, joint)


def tail(body):
    pivot = (0, 2.7, 4.0)
    joint = empty("Tail", pivot, body)
    limb = Part("TailSkin")
    line = [((0, 2.5, 4.0), 1.5), ((0, 4.2, 2.7), 1.05), ((0, 5.8, 2.3), 0.72), ((0, 7.0, 2.9), 0.55)]
    chain(limb, line, "Skin")
    skin = Surface(limb.melt(pivot, joint, voxel=0.09, smooth=5, faces=4500))

    # An audio plug instead of a spike.
    out = Vector((0, 0.75, 0.66)).normalized()
    at, face = Vector((0, 7.1, 3.0)), aim(out)
    plug = Part("Plug")
    for i in range(7):
        y = 3.7 + i * 0.5
        spot, normal = skin.hit((0, y + 1.0, 8), (0, y, 2.4))
        plug.scute(spot, normal, 0.5 - i * 0.04, "SkinDark", 1.3, 5, spin=90)
    plug.lathe(at, [(0.7, -0.1), (0.68, 0.2), (0.6, 0.35), (0.62, 0.9), (0.56, 1.08), (0, 1.08)], "Cabinet", face, 24)
    for i in range(4):
        plug.ring(at + out * (0.42 + i * 0.14), 0.6, 0.035, "Cone", face, 24, 6)
    plug.ring(at + out * 1.05, 0.5, 0.1, "NeonCyan", face, 24, 8)
    plug.lathe(at + out * 1.1, [(0.27, 0), (0.27, 0.6), (0.23, 0.64), (0.27, 0.68), (0.27, 1.0), (0.23, 1.04), (0.27, 1.08),
                                (0.27, 1.25), (0.2, 1.34), (0.3, 1.5), (0.22, 1.72), (0, 1.8)], "Gold", face, 20)
    plug.finish(pivot, joint)
