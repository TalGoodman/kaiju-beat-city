"""Renders pictures of the design in Blender.

blender --background --factory-startup --python art/preview.py -- <output folder>
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import city  # noqa: E402
import womp  # noqa: E402
from kit import Part, linear  # noqa: E402

COLUMN, ROW = 9.0, 13.0


def copy(source, at, spin=0.0):
    made = {}
    for thing in [source, *source.children_recursive]:
        clone = thing.copy()
        bpy.context.scene.collection.objects.link(clone)
        made[thing] = clone
        if thing.parent in made:
            clone.parent = made[thing.parent]
    top = made[source]
    top.location = Vector(at)
    top.rotation_euler.z = math.radians(spin)
    return top


def light(kind, at, target, color, power, size=8.0):
    data = bpy.data.lights.new(kind, kind)
    data.color = linear(color)[:3]
    data.energy = power
    if kind == "AREA":
        data.size = size
    if kind == "SUN":
        data.angle = 0.1
    lamp = bpy.data.objects.new(kind, data)
    bpy.context.scene.collection.objects.link(lamp)
    lamp.location = at
    lamp.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()


def camera(at, target, lens):
    data = bpy.data.cameras.new("Camera")
    data.lens = lens
    data.clip_end = 600
    made = bpy.data.objects.new("Camera", data)
    bpy.context.scene.collection.objects.link(made)
    made.location = at
    made.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    return made


def glow(scene):
    """Bloom, which the game gets from Unity's own version of the same effect."""
    tree = bpy.data.node_groups.new("Glow", "CompositorNodeTree")
    tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    layers = tree.nodes.new("CompositorNodeRLayers")
    glare = tree.nodes.new("CompositorNodeGlare")
    for name, value in (("Type", "Bloom"), ("Threshold", 1.0), ("Strength", 0.55), ("Size", 0.55), ("Smoothness", 0.4)):
        if name in glare.inputs:
            glare.inputs[name].default_value = value
    output = tree.nodes.new("NodeGroupOutput")
    tree.links.new(layers.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], output.inputs[0])
    scene.compositing_node_group = tree


def street(blocks, boards=()):
    tile = city.ground(COLUMN, ROW)
    for row in range(-18, 4):
        for column in range(-9, 10):
            copy(tile, (column * COLUMN, row * ROW, 0))
    rng = random.Random(11)
    lamp, tree = city.lamp(), city.tree()
    cars = [city.car(0, "Leaf"), city.car(1, "WallPlum"), city.car(2, "Gold")]
    for row in range(-15, 1):
        y = row * ROW
        for column in range(-6, 7):
            x = column * COLUMN
            if (column, row) in boards:
                copy(boards[column, row], (x * 0.95, y, 5.5), 180)
                continue
            if abs(column) == 0 or (row >= -1 and abs(column) <= 1):
                if rng.random() < 0.7:
                    copy(tree, (x + rng.uniform(-2, 2), y + rng.uniform(-2, 2), 0.1))
            else:
                far = -row / 15 + abs(column) * 0.05
                kinds = blocks[:3] if rng.random() > far * 1.4 + 0.25 else blocks[3:6] if rng.random() > far else blocks[6:]
                copy(rng.choice(kinds), (x, y, 0.1), rng.choice((0, 180)))
            if (row + column) % 2 == 0:
                copy(lamp, (x + 4.2, y - 4.4, 0))
            if rng.random() < 0.3:
                copy(rng.choice(cars), (x + rng.uniform(-3, 3), y + ROW / 2 + rng.choice((-0.9, 0.9)), 0), rng.choice((90, -90)))


def main():
    folder = sys.argv[sys.argv.index("--") + 1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 1920, 1080
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = 90
    scene.eevee.taa_render_samples = 48
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("Night")
    if not scene.world.node_tree:
        scene.world.use_nodes = True
    sky = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    sky.inputs[0].default_value = linear("3A2A8C")
    sky.inputs[1].default_value = 0.55

    beast = womp.build()
    blocks = city.buildings()
    army = [city.tank(), city.helicopter()]
    boards = [city.billboard(i) for i in range(3)]
    street(blocks, {(-2, -2): boards[0], (2, -2): boards[1], (-2, -6): boards[2]} if "--ads" in sys.argv else {})
    copy(army[0], (-8.5, -14, 0.2), 215)
    copy(army[0], (8.5, -12, 0.2), 150)
    copy(army[1], (6.5, -20, 19), 210)
    # The originals wait out of sight.
    for thing in [*blocks, *army, *boards]:
        thing.location.y += 900

    light("SUN", (30, 40, 60), (0, 0, 0), "D8D2FF", 1.6)
    light("AREA", (-13, -17, 17), (0, 0, 6), "FFE6D0", 2300)
    light("AREA", (3, 20, 22), (0, 0, 7), "FFE6D0", 2600)
    light("AREA", (16, -4, 10), (0, 0, 7), "FF4FA0", 1500)
    light("AREA", (-16, 6, 10), (0, 0, 7), "3CC8FF", 1500)
    glow(scene)

    triangles = sum(len(p.vertices) - 2 for o in [beast, *beast.children_recursive] if o.type == "MESH" for p in o.data.polygons)
    print("WOMP TRIANGLES", triangles)
    for block in blocks:
        print("BUILDING", block.name, sum(len(p.vertices) - 2 for p in block.data.polygons))

    shots = {
        "womp-front": ((-11, -23, 7.0), (0, 0, 6.6), 34),
        "womp-back": ((11, 21, 14), (0, 0.8, 6.2), 36),
        "in-game": ((0, 31, 19), (0, -20, 10.5), 25),
    }
    if "--ads" in sys.argv:
        shots = {"commercial-break": shots["in-game"]}
    for name, (at, target, lens) in shots.items():
        scene.camera = camera(at, target, lens)
        scene.render.filepath = os.path.join(folder, name + ".jpg")
        bpy.ops.render.render(write_still=True)
        print("SAVED", name)


main()
