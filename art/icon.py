"""Makes the game's icon: Womp's face on midnight blue.

blender --background --factory-startup --python art/icon.py -- KaijuBeatCity/Assets/Art/Icon.png
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import womp  # noqa: E402
from kit import GLOW, linear  # noqa: E402

SIZE = 1024
CORNER = 0.22  # Of the width. Windows shows the picture as it is, so it is rounded here.
TOP, BOTTOM, EDGE = "0B1A36", "2F6E9E", "6FE9F5"


def light(at, target, color, power, size):
    data = bpy.data.lights.new("Light", "AREA")
    data.color, data.energy, data.size = linear(color)[:3], power, size
    lamp = bpy.data.objects.new("Light", data)
    bpy.context.scene.collection.objects.link(lamp)
    lamp.location = at
    lamp.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()


def studio(width, height):
    """An empty scene with nothing behind it, so that what is in it can be cut out."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 128
    scene.eevee.use_raytracing = True
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    scene.view_settings.exposure = 0.45
    scene.world = bpy.data.worlds.new("Night")
    scene.world.color = linear("1F3A66")[:3]
    GLOW["NeonPink"] = ("FF5A6E", 2.2)
    return scene


def face(path):
    scene = studio(SIZE, SIZE)
    womp.build()

    middle = (0, -1.5, 10.4)
    light((-9, -17, 18), middle, "FFEAD6", 3000, 6)
    light((9, -15, 9), middle, "FFD9C0", 900, 6)
    light((12, 4, 14), middle, GLOW["NeonPink"][0], 1600, 5)
    light((-12, 4, 13), middle, GLOW["NeonCyan"][0], 1600, 5)

    lens = bpy.data.cameras.new("Camera")
    lens.lens = 88
    eye = bpy.data.objects.new("Camera", lens)
    scene.collection.objects.link(eye)
    eye.location = (-4.2, -18.5, 10.2)
    eye.rotation_euler = (Vector((0.0, -1.7, 10.35)) - eye.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = eye
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def load(path):
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = "Non-Color"
    pixels = np.empty(SIZE * SIZE * 4, np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(SIZE, SIZE, 4)


def color(code):
    return np.array([int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def main():
    target = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "face.png")
        face(path)
        beast = load(path)

    # How far each point is from the rounded edge, in parts of the width. Inside is negative.
    line = (np.arange(SIZE, dtype=np.float32) + 0.5) / SIZE
    x, y = np.meshgrid(line, line)
    half, margin = 0.5 - 0.012, CORNER
    dx, dy = np.abs(x - 0.5) - (half - margin), np.abs(y - 0.5) - (half - margin)
    away = np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - margin

    height = y[..., None]
    back = color(BOTTOM) * (1 - height) ** 1.3 + color(TOP) * (1 - (1 - height) ** 1.3)
    alpha = beast[..., 3:4]
    whole = beast[..., :3] * alpha + back * (1 - alpha)
    rim = np.clip(1 - np.abs(away + 0.014) / 0.012, 0, 1)[..., None] ** 0.6
    glow = np.exp(-np.abs(away + 0.014) / 0.03)[..., None] * 0.35
    whole = whole * (1 - rim) + color(EDGE) * rim + color(EDGE) * glow * (1 - rim) * (1 - alpha * 0.6)
    cover = np.clip(0.5 - away * SIZE, 0, 1)[..., None]

    made = bpy.data.images.new("Icon", SIZE, SIZE, alpha=True)
    made.colorspace_settings.name = "sRGB"
    made.pixels.foreach_set(np.concatenate([np.clip(whole, 0, 1), cover], 2).astype(np.float32).ravel())
    made.filepath_raw, made.file_format = target, "PNG"
    made.save()
    print("SAVED", target)


if __name__ == "__main__":
    main()
