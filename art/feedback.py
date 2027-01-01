"""Pictures for the feedback page: Womp holding up the page like a sign, and three small things to choose from.

blender --background --factory-startup --python art/feedback.py -- <folder> [picture ...]
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import womp  # noqa: E402
from icon import light, studio  # noqa: E402
from kit import GLOW, PALETTE, Part, Surface, aim, empty, turn  # noqa: E402

FRONT = -6.0  # Where the front of the sign is.
ABOVE, BELOW = 6.9, 2.6  # How much of the picture is above and below the top of the sign.


def gripping_arm(side, reach, edge):
    """An arm that comes from behind the sign, with the fingers over its edge."""
    limb = Part("GripSkin")
    hand = Vector((side * reach, FRONT + 0.95, edge + 0.66))
    womp.chain(limb, [((side * 3.3, -0.6, 7.3), 1.3), ((side * (reach * 0.62 + 1.6), -2.0, 7.5), 1.08), (hand + Vector((side * 0.15, 0.9, 0.0)), 0.95)], "Skin")
    limb.ball(hand, (1.5, 0.95, 0.66), "Skin")
    fingers = []
    for i in (-1, 0, 1):
        knuckle = hand + Vector((i * 1.02, -0.74, 0.06 - abs(i) * 0.05))
        bend, tip = knuckle + Vector((i * 0.08, -0.62, -0.24)), knuckle + Vector((i * 0.14, -0.74, -0.98))
        womp.chain(limb, [(knuckle, 0.47), (bend, 0.43), (tip, 0.36)], "Skin", 4)
        fingers.append((knuckle, bend, tip))
    limb.melt((0, 0, 0), None, voxel=0.07, smooth=3, faces=14000)
    extras = Part("GripClaws")
    for knuckle, bend, tip in fingers:
        womp.claw(extras, tip + Vector((0, 0, -0.18)), tip + Vector((0, 0.06, -1.2)), 0.27)
        extras.scute(bend + Vector((0, -0.28, 0.2)), (0, -0.75, 0.75), 0.25, "SkinDark", 0.7, 5)
        extras.scute(knuckle + Vector((0, 0.1, 0.42)), (0, -0.1, 1), 0.27, "SkinDark", 0.8, 5)
    extras.finish()


def holder(scene, reach, width, edge, happy):
    """Only what is above the sign or in front of it ends up in the picture."""
    womp.build()
    for name in ("LeftArm", "RightArm"):
        arm = bpy.data.objects[name]
        for thing in [*arm.children_recursive, arm]:
            bpy.data.objects.remove(thing)
    for side in (-1, 1):
        gripping_arm(side, reach, edge)
    head = bpy.data.objects["Head"]
    head.rotation_euler.x = math.radians(-7 if happy else 4)
    for name in ("Jaw", "Teeth"):
        bpy.data.objects[name].rotation_euler.x = math.radians(24 if happy else 0)

    sign = Part("Sign")
    sign.box((0, FRONT + 0.2, edge - 10), (60, 0.4, 20), "Cabinet")
    sign.finish().is_holdout = True

    middle = (0, -2, 9.5)
    light((-9, -19, 18), middle, "FFEAD6", 3600, 6)
    light((10, -17, 10), middle, "FFD9C0", 1100, 6)
    light((13, 3, 15), middle, GLOW["NeonPink"][0], 1700, 5)
    light((-13, 3, 14), middle, GLOW["NeonCyan"][0], 1700, 5)
    middle = edge + (ABOVE - BELOW) / 2
    look(scene, (0, -40, middle), (0, 0, middle), width)


def look(scene, at, target, width):
    lens = bpy.data.cameras.new("Camera")
    lens.type, lens.ortho_scale = "ORTHO", width
    eye = bpy.data.objects.new("Camera", lens)
    scene.collection.objects.link(eye)
    eye.location = at
    eye.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = eye


def broken():
    """A tower that has met Womp."""
    lean = turn(y=9)
    low = Part("Low")
    low.box((0, 0, 0.9), (1.5, 1.3, 1.9), "Ruin", 0.04)
    low.box((0, 0, 1.75), (1.28, 1.1, 0.35), "Cone")
    for x, z, size in ((-0.5, 1.98, 0.34), (0.05, 1.93, 0.26), (0.52, 1.9, 0.3)):
        low.box((x, -0.3, z), (size, 0.5, size), "Ruin", 0.03, turn(y=x * 50, z=20))
    for row in range(3):
        for column in range(3):
            low.box((-0.45 + column * 0.45, -0.66, 0.42 + row * 0.5), (0.25, 0.06, 0.3), "WindowAmber" if (row * 2 + column) % 4 else "WindowOff")
            low.box((0.76, -0.38 + column * 0.38, 0.42 + row * 0.5), (0.06, 0.2, 0.3), "WindowAmber" if (row + column) % 3 else "WindowOff")
    low.finish()
    top = Part("Top")
    top.box((0, 0, 0), (1.5, 1.3, 1.2), "Ruin", 0.04)
    top.box((0, 0, 0.68), (1.66, 1.46, 0.16), "Cement" if "Cement" in PALETTE else "Steel", 0.03)
    top.box((0.3, 0.1, 0.9), (0.5, 0.4, 0.3), "SteelDark", 0.02)
    for row in range(2):
        for column in range(3):
            top.box((-0.45 + column * 0.45, -0.66, -0.24 + row * 0.5), (0.25, 0.06, 0.3), "WindowAmber" if (row + column) % 2 else "WindowOff")
            top.box((0.76, -0.38 + column * 0.38, -0.24 + row * 0.5), (0.06, 0.2, 0.3), "WindowAmber" if (row * 2 + column) % 3 else "WindowOff")
    piece = top.finish()
    piece.location, piece.rotation_euler = (0.42, 0, 2.95), (0, math.radians(24), math.radians(6))
    bits = Part("Bits")
    for x, y, z, size in ((-0.95, -0.5, 2.35, 0.24), (-1.2, -0.3, 1.5, 0.18), (1.3, -0.5, 1.75, 0.22), (-0.6, -0.9, 2.9, 0.15), (1.15, -0.8, 0.14, 0.28), (-1.1, -0.7, 0.12, 0.24)):
        bits.box((x, y, z), (size,) * 3, "Ruin", 0.02, turn(x=x * 60, y=z * 40, z=30) @ lean)
    bits.finish()


def bulb():
    lamp = Part("Bulb")
    round_part = [(1.08 * math.cos(math.radians(a)), 1.42 + 1.08 * math.sin(math.radians(a))) for a in range(-30, 90, 6)]
    wide, high = round_part[0]
    # The neck runs into the round part without a crease.
    neck = [(0.42 + (wide - 0.42) * (3 - 2 * t) * t * t + math.tan(math.radians(30)) * high * (t - 1) * t * t, high * t) for t in (i / 16 for i in range(16))]
    lamp.lathe((0, 0, 1.25), [*neck, *round_part, (0, 2.5)], "BulbGlass", None, 64)
    lamp.lathe((0, 0, 0.3), [(0.3, 0), (0.42, 0.08), (0.42, 0.95), (0, 0.95)], "Steel", None, 48)
    for i in range(4):
        lamp.ring((0, 0, 0.5 + i * 0.19), 0.42, 0.065, "Steel", None, 48, 10)
    lamp.lathe((0, 0, 0.12), [(0.1, 0), (0.24, 0.1), (0.3, 0.2), (0, 0.2)], "Cone", None, 32)
    thing = lamp.finish()
    thing.rotation_euler = (0, math.radians(14), 0)
    rays = Part("Rays")
    for angle in (-62, -26, 10, 46, 82):
        way = Vector((math.sin(math.radians(angle + 4)), 0, math.cos(math.radians(angle + 4))))
        at = Vector((0.66, 0, 2.6)) + way * 1.56
        rays.tube(at, 0.075, 0.075, 0.42, "NeonAmber", aim(way), 16)
        for end in (-1, 1):
            rays.ball(at + way * 0.21 * end, 0.075, "NeonAmber", detail=12)
    rays.finish()


def heart():
    def bend(v):
        x, height = abs(v.x) * 5, v.z * 5
        up = 1.15 * height + x * math.sqrt(max(0.0, 20 - x) / 15)
        return Vector((v.x * 5 / 5, v.y * (0.5 + (up + 5) / 22), (up - 1.6) / 5))
    part = Part("Heart")
    part.ball((0, 0, 1.6), (1.5, 1.15, 1.3), "HeartRed", detail=96, bend=bend)
    thing = part.finish()
    thing.rotation_euler = (0, math.radians(-10), math.radians(14))
    thing.location = (0.6, 0, 0.42)


def small(scene, build):
    PALETTE["HeartRed"] = "FF3F5C"
    PALETTE["BulbGlass"] = "FFC648"
    PALETTE["Ruin"] = "3F7FD0"
    build()
    middle = (0, 0, 1.7)
    light((-4, -7, 7), middle, "FFF1E0", 620, 3)
    light((6, -5, 3), middle, "FFD9C0", 170, 3)
    light((5, 4, 6), middle, GLOW["NeonPink"][0], 300, 3)
    light((-5, 4, 4), middle, GLOW["NeonCyan"][0], 300, 3)
    look(scene, (-4, -16, 7.2), (0.25, 0, 2.0), 5.1)


PICTURES = {
    # Name: (width, height, what to build). The wide ones are for computers, the narrow ones for phones.
    "hold-wide": (1900, 1003, lambda scene: holder(scene, 6.7, 18, 8.0, False)),
    "hold-narrow": (1200, 905, lambda scene: holder(scene, 4.6, 12.6, 8.0, False)),
    "happy-wide": (1900, 1003, lambda scene: holder(scene, 6.7, 18, 6.3, True)),
    "happy-narrow": (1200, 905, lambda scene: holder(scene, 4.6, 12.6, 6.3, True)),
    "problem": (360, 360, lambda scene: small(scene, broken)),
    "idea": (360, 360, lambda scene: small(scene, bulb)),
    "praise": (360, 360, lambda scene: small(scene, heart)),
}


def main():
    folder, *wanted = sys.argv[sys.argv.index("--") + 1:]
    for name in wanted or PICTURES:
        width, height, build = PICTURES[name]
        scene = studio(width, height)
        build(scene)
        scene.render.image_settings.file_format = "WEBP"
        scene.render.image_settings.quality = 86
        scene.render.filepath = os.path.join(folder, name + ".webp")
        bpy.ops.render.render(write_still=True)
        print("SAVED", name, os.path.getsize(scene.render.filepath) // 1024, "KB")


main()
