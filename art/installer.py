"""Pictures for the installer: Womp over the city at night, and the game's icon.

blender --background --factory-startup --python art/installer.py -- release/installer
"""
import os
import struct
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import womp  # noqa: E402
from icon import light, studio  # noqa: E402
from kit import GLOW  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WIDTH, HEIGHT = 600, 1149  # The shape that Inno Setup asks for, large enough for sharp screens.
NIGHT = np.array([7, 18, 38], np.float32) / 255


def beast(path):
    scene = studio(WIDTH, HEIGHT)
    womp.build()
    middle = (0, -1, 8)
    light((-10, -20, 19), middle, "FFEAD6", 4200, 7)
    light((10, -18, 8), middle, "FFD9C0", 1300, 7)
    light((13, 5, 15), middle, GLOW["NeonPink"][0], 2600, 6)
    light((-13, 5, 14), middle, GLOW["NeonCyan"][0], 2600, 6)
    lens = bpy.data.cameras.new("Camera")
    lens.lens = 78
    eye = bpy.data.objects.new("Camera", lens)
    scene.collection.objects.link(eye)
    eye.location = (-9.0, -33.0, 5.2)
    eye.rotation_euler = (Vector((0.3, 0.0, 7.9)) - eye.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = eye
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def load(path):
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = "Non-Color"
    pixels = np.empty(image.size[0] * image.size[1] * 4, np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(image.size[1], image.size[0], 4)


def sample(picture, height, width):
    """The picture in another size, without jagged edges when it grows."""
    for axis, size in ((0, height), (1, width)):
        at = np.clip((np.arange(size) + 0.5) * picture.shape[axis] / size - 0.5, 0, picture.shape[axis] - 1)
        low = np.floor(at).astype(int)
        high, part = np.minimum(low + 1, picture.shape[axis] - 1), (at - low).astype(np.float32)
        part = part.reshape([-1 if i == axis else 1 for i in range(3)])
        picture = np.take(picture, low, axis) * (1 - part) + np.take(picture, high, axis) * part
    return picture


def shrink(picture, size):
    """A square picture made smaller. Every point is the middle value of all the points it stands for."""
    times = picture.shape[0] // size
    flat = picture.copy()
    flat[..., :3] *= flat[..., 3:]
    flat = sample(flat, size * times, size * times).reshape(size, times, size, times, 4).mean((1, 3))
    flat[..., :3] /= np.maximum(flat[..., 3:], 1e-5)
    return flat


def icon(picture, path):
    """A Windows icon with every size that Windows asks for."""
    sizes, bodies = (16, 20, 24, 32, 40, 48, 64, 128, 256), []
    for size in sizes:
        points = (np.clip(shrink(picture, size), 0, 1) * 255 + 0.5).astype(np.uint8)[..., [2, 1, 0, 3]]
        head = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
        bodies.append(head + points.tobytes() + bytes((size + 31) // 32 * 4 * size))
    at = 6 + 16 * len(sizes)
    with open(path, "wb") as file:
        file.write(struct.pack("<HHH", 0, 1, len(sizes)))
        for size, body in zip(sizes, bodies):
            file.write(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(body), at))
            at += len(body)
        file.write(b"".join(bodies))
    print("SAVED", path, os.path.getsize(path) // 1024, "KB")


def save(pixels, path):
    made = bpy.data.images.new("Made", pixels.shape[1], pixels.shape[0], alpha=True)
    made.colorspace_settings.name = "sRGB"
    made.pixels.foreach_set(np.clip(pixels, 0, 1).astype(np.float32).ravel())
    made.filepath_raw, made.file_format = path, "PNG"
    made.save()
    print("SAVED", path, os.path.getsize(path) // 1024, "KB")


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    with tempfile.TemporaryDirectory() as temporary:
        path = os.path.join(temporary, "womp.png")
        beast(path)
        front = load(path)
    city = load(os.path.join(ROOT, "website", "public", "pictures", "skyline.webp"))
    tall, wide = city.shape[:2]
    part = int(tall * WIDTH / HEIGHT)
    left = int((wide - part) * 0.3)
    back = sample(city[:, left:left + part], HEIGHT, WIDTH)[..., :3]
    # Darker at the bottom, so that the feet stand in the night.
    height = ((np.arange(HEIGHT) + 0.5) / HEIGHT)[:, None, None]
    dark = np.clip(1 - height / 0.42, 0, 1) ** 1.2 * 0.92
    cover = front[..., 3:4]
    whole = front[..., :3] * cover + (back * 0.85 * (1 - dark) + NIGHT * dark) * (1 - cover)
    fade = np.clip(1 - height / 0.16, 0, 1) ** 1.5
    whole = whole * (1 - fade) + NIGHT * fade
    save(np.concatenate([whole, np.ones_like(cover)], 2), os.path.join(folder, "womp.png"))
    face = load(os.path.join(ROOT, "KaijuBeatCity", "Assets", "Art", "Icon.png"))
    save(shrink(face, 256), os.path.join(folder, "icon.png"))
    icon(face, os.path.join(folder, "icon.ico"))


main()
