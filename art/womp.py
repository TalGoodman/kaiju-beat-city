"""Womp: a heavy, round beast with loudspeakers growing out of its back and a plug for a tail tip.

Faces -Y, stands on Z = 0 and is about 12 metres tall. Every part that moves is its own object.
"""
from mathutils import Vector

from kit import Part, aim, empty, turn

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


def build():
    root = empty("Womp")
    body = empty("Body", (0, 0, 3.4), root)

    torso = Part("Torso")
    torso.ball((0, 0, 5.7), (3.95, 3.55, 3.7), "Skin")
    torso.ball((0, 0.1, 7.9), (3.35, 2.95, 2.5), "Skin")
    torso.ball((-3.0, -0.4, 7.5), 1.45, "Skin").ball((3.0, -0.4, 7.5), 1.45, "Skin")
    for center, facing, radius in SPEAKERS:
        out = Vector(facing).normalized()
        torso.ball(Vector(center) - out * radius * 0.95, radius * 1.12, "Skin")
    torso.melt((0, 0, 3.4), body, voxel=0.11, faces=12000)

    details = Part("Markings")
    details.ball((0, -1.7, 5.3), (2.75, 2.35, 2.85), "Cream", detail=72)
    for x, y, z, r in ((-3.35, 1.4, 7.5, 0.62), (3.45, 1.1, 7.1, 0.5), (-3.65, 0.6, 6.0, 0.45),
                       (3.75, 0.7, 5.5, 0.6), (-1.55, 3.0, 4.2, 0.55), (1.75, 2.95, 3.9, 0.42)):
        out = Vector((x, y, (z - 6) * 0.6)).normalized()
        details.ball((x, y, z), (r, r, 0.22), "SkinDark", aim(out))
    details.finish((0, 0, 3.4), body)

    for index, (center, facing, radius) in enumerate(SPEAKERS):
        speaker(index, Vector(center) + Vector(facing).normalized() * radius * 0.3, Vector(facing).normalized(), radius, body)

    head(body)
    tail(body)
    for side, name in ((-1, "Right"), (1, "Left")):
        arm(side, name, body)
        leg(side, name, root)
    return root


def speaker(index, center, out, radius, body):
    face, r = aim(out), radius
    cabinet = Part(f"Cabinet{index}")
    cabinet.lathe(center, [(1.0 * r, -0.95 * r), (1.1 * r, -0.5 * r), (1.1 * r, 0.12 * r), (1.03 * r, 0.24 * r),
                           (0.88 * r, 0.24 * r), (0.84 * r, 0.14 * r), (0.84 * r, -0.2 * r), (0, -0.2 * r)], "Cabinet", face, 48)
    cabinet.ring(center + out * r * 0.2, 0.86 * r, 0.05 * r, "NeonCyan", face, 48, 8)
    for i in range(8):
        bolt = face @ turn(z=45 * i + 22) @ Vector((0.96 * r, 0, 0.25 * r))
        cabinet.ball(center + bolt, 0.05 * r, "Gold", detail=10)
    cabinet.finish((0, 0, 3.4), body)

    # The pumping part. Its own +Z points out of the back, so the game can push it along that.
    cone = Part(f"Cone{index}")
    cone.lathe((0, 0, 0), [(0.84 * r, 0.08 * r), (0.8 * r, 0.15 * r), (0.74 * r, 0.15 * r), (0.7 * r, 0.08 * r)], "SkinDark", sides=48)
    cone.lathe((0, 0, 0), [(0.7 * r, 0.08 * r), (0.52 * r, -0.03 * r), (0.3 * r, -0.12 * r), (0, -0.14 * r)], "Cone", sides=48)
    cone.ring((0, 0, -0.01 * r), 0.55 * r, 0.022 * r, "NeonPink", sides=48, tube_sides=6)
    cone.ball((0, 0, -0.12 * r), (0.3 * r, 0.3 * r, 0.2 * r), "NeonPink", detail=24)
    moving = cone.finish((0, 0, 0))
    moving.parent = body
    moving.location = center - Vector((0, 0, 3.4))
    moving.rotation_mode = "QUATERNION"
    moving.rotation_quaternion = out.to_track_quat("Z", "Y")


def head(body):
    pivot = (0, -0.9, 9.2)
    joint = empty("Head", pivot, body)
    skull = Part("Skull")
    skull.ball((0, -1.5, 9.9), (2.55, 2.2, 1.85), "Skin")
    skull.ball((0, -3.0, 9.35), (2.05, 1.35, 1.05), "Skin")
    skull.ball((-1.15, -2.75, 10.75), (0.95, 0.75, 0.5), "Skin", turn(y=20))
    skull.ball((1.15, -2.75, 10.75), (0.95, 0.75, 0.5), "Skin", turn(y=-20))
    skull.melt(pivot, joint, voxel=0.1, smooth=6, faces=4500)

    face = Part("Face")
    for side in (-1, 1):
        face.ball((side * 1.12, -3.18, 10.32), (0.5, 0.32, 0.46), "Eye")
        face.ball((side * 1.02, -3.47, 10.3), (0.17, 0.1, 0.27), "Cone", detail=16)
        face.ball((side * 1.16, -3.3, 10.66), (0.72, 0.42, 0.22), "SkinDark", turn(y=side * -22))
        face.ball((side * 0.5, -4.27, 9.72), (0.2, 0.12, 0.13), "SkinDark", detail=12)
        # Horns shaped like the bell of a horn loudspeaker.
        lean = turn(x=-8, y=side * 34)
        face.lathe((side * 1.45, -1.15, 11.1), [(0.62, -0.2), (0.44, 0.25), (0.36, 0.75), (0.42, 1.15), (0.62, 1.5), (0.82, 1.68),
                                                (0.78, 1.72), (0.56, 1.5), (0.3, 1.1), (0, 0.95)], "Cream", lean, 32)
        face.ring(tuple(Vector((side * 1.45, -1.15, 11.1)) + lean @ Vector((0, 0, 1.69))), 0.8, 0.06, "NeonPink", lean, 32, 8)
        face.ring(tuple(Vector((side * 1.45, -1.15, 11.1)) + lean @ Vector((0, 0, 0.02))), 0.54, 0.14, "SkinDark", lean, 24, 8)
    face.finish(pivot, joint)

    jaw_pivot = (0, -1.6, 8.7)
    jaw = Part("Jaw")
    jaw.ball((0, -2.75, 8.45), (2.1, 1.65, 0.72), "SkinDark")
    jaw.ball((0, -3.05, 8.75), (1.75, 1.3, 0.35), "Cone")
    for x, y, size in ((-1.3, -4.12, 1.0), (1.3, -4.12, 1.0), (-0.45, -4.4, 0.5), (0.45, -4.4, 0.5)):
        jaw.tube((x, y, 8.75 + size * 0.45), 0.29 * size + 0.05, 0.05, 1.15 * size, "Cream", turn(x=10, y=x * 7), 16)
    jaw.finish(jaw_pivot, joint)


def arm(side, name, body):
    pivot = (side * 3.35, -0.5, 7.6)
    joint = empty(f"{name}Arm", pivot, body)
    limb = Part(f"{name}ArmSkin")
    chain(limb, [((side * 3.45, -0.6, 7.4), 1.25), ((side * 4.45, -1.1, 5.7), 1.1), ((side * 4.35, -2.2, 4.4), 1.2)], "Skin")
    limb.melt(pivot, joint, smooth=5, faces=1800)
    claws = Part(f"{name}Claws")
    for i in (-1, 0, 1):
        claws.tube((side * 4.3 + i * 0.62, -3.25, 4.0), 0.27, 0.05, 0.85, "Cream", turn(x=115, z=i * 8), 14)
    claws.ball((side * 4.95, -0.9, 6.2), (0.5, 0.5, 0.16), "SkinDark", aim((side, 0.2, 0.3)))
    claws.finish(pivot, joint)


def leg(side, name, root):
    pivot = (side * 1.95, 0.1, 4.0)
    joint = empty(f"{name}Leg", pivot, root)
    limb = Part(f"{name}LegSkin")
    chain(limb, [((side * 1.95, 0.1, 3.7), 1.65), ((side * 2.1, 0.0, 1.5), 1.45)], "Skin")
    limb.ball((side * 2.15, -0.45, 0.8), (1.6, 1.95, 0.82), "Skin")
    limb.melt(pivot, joint, smooth=5, faces=2000)
    toes = Part(f"{name}Toes")
    for i in (-1, 0, 1):
        toes.ball((side * 2.15 + i * 0.85, -2.1 + abs(i) * 0.28, 0.5), (0.42, 0.55, 0.42), "Cream", detail=16)
    toes.finish(pivot, joint)


def tail(body):
    pivot = (0, 2.7, 4.0)
    joint = empty("Tail", pivot, body)
    skin = Part("TailSkin")
    chain(skin, [((0, 2.5, 4.0), 1.5), ((0, 4.2, 2.7), 1.05), ((0, 5.8, 2.3), 0.72), ((0, 7.0, 2.9), 0.55)], "Skin")
    skin.melt(pivot, joint, smooth=5, faces=2000)

    # An audio plug instead of a spike.
    out = Vector((0, 0.75, 0.66)).normalized()
    at, face = Vector((0, 7.1, 3.0)), aim(out)
    plug = Part("Plug")
    plug.tube(at + out * 0.55, 0.62, 0.56, 1.1, "Cabinet", face, 24)
    plug.ring(at + out * 1.05, 0.52, 0.12, "NeonCyan", face, 24, 8)
    plug.tube(at + out * 1.75, 0.27, 0.27, 1.3, "Gold", face, 20)
    plug.ring(at + out * 1.9, 0.27, 0.045, "Cone", face, 20, 6)
    plug.ball(at + out * 2.5, (0.3, 0.3, 0.36), "Gold", face, 16)
    plug.finish(pivot, joint)
