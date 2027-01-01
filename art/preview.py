"""Renders pictures of the design in Blender.

blender --background --factory-startup --python art/preview.py -- <folder> [mood] [picture ...]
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
from kit import GLOW, PALETTE, Nodes, Part, linear, turn  # noqa: E402

COLUMN, ROW = 9.0, 13.0
MOODS = {
    # Sky from top to horizon, haze, moonlight, street lamps, how far you can see, neon strength.
    "midnight": {"sky": ("04070F", "0F1F3C", "2F567E"), "haze": "1D3654", "moon": ("C2D6FF", 2.6), "lamp": "FFB765", "far": 330, "neon": 0.8,
                 "swap": {"NeonPink": ("FF5A6E", 2.2)}},
    "violet": {"sky": ("080A1C", "1E1E50", "5B4A8C"), "haze": "2E2D5E", "moon": ("CDD0FF", 2.6), "lamp": "FFB070", "far": 300, "neon": 1.0, "swap": {}},
    "dusk": {"sky": ("1E1E4C", "6C4C86", "FF9E68"), "haze": "9A6688", "moon": ("FFC4A0", 3.8), "lamp": "FFC37A", "far": 290, "neon": 0.8, "swap": {}},
}


def copy(source, at, spin=0.0, scale=1.0):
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
    top.scale = (scale,) * 3
    return top


def light(kind, at, target, color, power, size=8.0, shadow=True):
    data = bpy.data.lights.new(kind, kind)
    data.color = linear(color)[:3]
    data.energy = power
    data.use_shadow = shadow
    if kind == "AREA":
        data.size = size
    elif kind == "SUN":
        data.angle = 0.03
    else:
        data.shadow_soft_size = size
    lamp = bpy.data.objects.new(kind, data)
    bpy.context.scene.collection.objects.link(lamp)
    lamp.location = at
    lamp.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()


def camera(at, target, lens, aside=0.0):
    """Aside moves the whole picture sideways, to leave room for text next to Womp."""
    data = bpy.data.cameras.new("Camera")
    data.lens, data.clip_end, data.shift_x = lens, 1200, aside
    made = bpy.data.objects.new("Camera", data)
    bpy.context.scene.collection.objects.link(made)
    made.location = at
    made.rotation_euler = (Vector(target) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    return made


def bloom(scene):
    """The game gets this from Unity's own version of the same effect."""
    tree = bpy.data.node_groups.new("Glow", "CompositorNodeTree")
    tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    layers = tree.nodes.new("CompositorNodeRLayers")
    glare = tree.nodes.new("CompositorNodeGlare")
    for name, value in (("Type", "Bloom"), ("Threshold", 1.0), ("Strength", 0.4), ("Size", 0.5), ("Smoothness", 0.4)):
        glare.inputs[name].default_value = value
    output = tree.nodes.new("NodeGroupOutput")
    tree.links.new(layers.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], output.inputs[0])
    scene.compositing_node_group = tree


def sky(scene, mood):
    scene.world = bpy.data.worlds.new("Night")
    if not scene.world.node_tree:
        scene.world.use_nodes = True
    tree = scene.world.node_tree
    background = next(n for n in tree.nodes if n.type == "BACKGROUND")
    n = Nodes(tree)
    up = n.add("ShaderNodeSeparateXYZ", {"Vector": n.add("ShaderNodeTexCoord").outputs["Generated"]}).outputs[2]
    ramp = n.add("ShaderNodeValToRGB", {"Fac": up})
    top, middle, horizon = mood["sky"]
    stops = ramp.color_ramp
    stops.elements[0].position, stops.elements[0].color = 0.0, linear(horizon)
    stops.elements[1].position, stops.elements[1].color = 0.62, linear(top)
    stops.elements.new(0.2).color = linear(middle)
    dots = n.add("ShaderNodeTexVoronoi", {"Vector": n.add("ShaderNodeTexCoord").outputs["Generated"], "Scale": 95.0})
    size = n.math("MULTIPLY", n.add("ShaderNodeSeparateXYZ", {"Vector": dots.outputs["Color"]}).outputs[0], 0.075)
    stars = n.math("MULTIPLY", n.math("LESS_THAN", dots.outputs["Distance"], size), n.ramp(up, 0.12, 0.4))
    tree.links.new(n.mix(stars, ramp.outputs[0], linear("E8E4FF")), background.inputs[0])
    background.inputs[1].default_value = 1.0


def haze(mood):
    """Far things fade into the sky, exactly as distance fog does in the game."""
    for mat in bpy.data.materials:
        if mat.name in ("Moon", "MoonGroove", "MoonLabel") or not mat.node_tree:
            continue
        tree = mat.node_tree
        output = next(node for node in tree.nodes if node.type == "OUTPUT_MATERIAL")
        surface = output.inputs["Surface"].links[0].from_socket
        n = Nodes(tree)
        away = n.add("ShaderNodeCameraData").outputs["View Distance"]
        amount = n.math("MULTIPLY", n.math("POWER", n.math("DIVIDE", away, float(mood["far"])), 1.15), 0.92)
        fog = n.add("ShaderNodeEmission", {"Color": linear(mood["haze"]), "Strength": 1.0})
        mix = tree.nodes.new("ShaderNodeMixShader")
        tree.links.new(amount, mix.inputs[0])
        tree.links.new(surface, mix.inputs[1])
        tree.links.new(fog.outputs[0], mix.inputs[2])
        tree.links.new(mix.outputs[0], output.inputs["Surface"])


def moon():
    """Look closely: it is grooved like a record."""
    part = Part("MoonDisc")
    face = turn(x=90)
    part.lathe((0, 0, 0), [(1, 0), (0, 0.001)], "Moon", face, 96)
    for r in (0.93, 0.82, 0.73, 0.65, 0.58, 0.5):
        part.ring((0, -0.01, 0), r, 0.006, "MoonGroove", face, 96, 4)
    part.lathe((0, -0.01, 0), [(0.3, 0), (0, 0.001)], "MoonLabel", face, 64)
    part.ball((0, -0.015, 0), (0.028, 0.002, 0.028), "MoonGroove", detail=16)
    disc = part.finish()
    disc.location, disc.scale = (62, -620, 118), (46, 46, 46)
    disc.rotation_euler.z = math.radians(180)
    disc.visible_shadow = False


def street(blocks, mood, boards=(), portrait=False):
    low, middle, tall = blocks
    tile, lamp, tree, signal, bulbs = city.ground(COLUMN, ROW), city.lamp(), city.tree(), city.traffic_light(), city.lights_string()
    cars = [city.car(0, "Leaf"), city.car(1, "Awning"), city.car(2, "Gold"), city.car(3, "Steel"), city.car(4, "WallInk")]
    rubble = city.chunks()
    rows = range(-4, 22) if portrait else range(-24, 2)
    for row in range(rows.start - 2, rows.stop + 3):
        for column in range(-12, 13):
            copy(tile, (column * COLUMN, row * ROW, 0))

    for thing in (tile, lamp, tree, signal, bulbs, *cars, *rubble):
        thing.location.y += 3000  # The originals wait out of sight.
    rng = random.Random(31)
    last = None
    for row in rows:
        y = row * ROW
        for column in range(-11, 12):
            x = column * COLUMN
            clear = column == 0 and row >= -1 or row == 0 and abs(column) <= 1 or portrait and column in (-1, 0) and row >= -3
            if (column, row) in boards:
                copy(boards[column, row], (x * 0.95, y + 3.0, 8.0), 180)
            if clear:
                continue
            far = abs(row) / 11 + abs(column) * 0.05 + rng.uniform(-0.28, 0.28)
            near = abs(row) <= 1 and abs(column) <= 3
            kinds = low if far < 0.24 or near else middle if far < 0.62 else tall
            choice = rng.choice([k for k in kinds if k is not last])
            last = choice
            copy(choice, (x, y, 0.1), rng.choice((0, 180)))
            if abs(row) > 13:
                continue
            for sx, sy in ((-1, -1), (1, 1)):
                copy(lamp, (x + sx * 3.75, y + sy * 4.1, 0.1))
                if abs(column) <= 4 and abs(row) < 7:
                    light("POINT", (x + sx * 3.75, y + sy * 4.8, 2.4), (0, 0, 0), mood["lamp"], 240, 0.15, False)
            for tx in (-2.4, 0.3, 2.6):
                if rng.random() < 0.55:
                    copy(tree, (x + tx, y + rng.choice((-1, 1)) * 4.12, 0.06), rng.uniform(0, 360), rng.uniform(0.7, 1.0))
            copy(signal, (x + 3.8, y - 4.25, 0.1), rng.choice((0, 180)))
    for row in range(max(rows.start, -13), min(rows.stop, 13)):
        y = row * ROW + ROW / 2
        for lane in (-1.5, -0.5, 0.5, 1.5):
            x = -60 + rng.uniform(0, 5)
            while x < 60:
                if not (row >= -1 and abs(x) < 7):
                    copy(rng.choice(cars), (x, y + lane * 0.95, 0.0), 90 if lane < 0 else -90)
                x += rng.choice((2.2, 2.8, 4.5, 7.0))
        if row < -1 or row > 1:
            for column in (-1, 1, 3, -3):
                copy(bulbs, (column * COLUMN + COLUMN / 2, y + 2.6, 3.4), 0)
    # What Womp has already been through.
    for _ in range(34):
        x, y = rng.uniform(-6.5, 6.5), rng.uniform(-9, 14)
        if abs(x) < 4.2 and -4 < y < 5:
            continue
        piece = copy(rng.choice(rubble), (x, y, rng.uniform(0.1, 0.5)), rng.uniform(0, 360), rng.uniform(0.25, 0.85))
        piece.rotation_euler.x, piece.rotation_euler.y = rng.uniform(-1, 1), rng.uniform(-1, 1)


def main():
    folder, *rest = sys.argv[sys.argv.index("--") + 1:]
    name = rest[0] if rest else "violet"
    wanted = rest[1:] or ["in-game", "womp-front", "womp-back"]
    mood = MOODS[name]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 1920, 1080
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = 90
    scene.eevee.taa_render_samples = 64
    scene.eevee.use_raytracing = True
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    for key, value in mood["swap"].items():
        GLOW[key] = value
    for key in [k for k in GLOW if k.startswith("Neon")]:
        GLOW[key] = (GLOW[key][0], GLOW[key][1] * mood["neon"])
    scene.view_settings.exposure = 0.25
    sky(scene, mood)

    beast = womp.build()
    blocks = city.buildings()
    army = [city.tank(), city.helicopter()]
    boards = [city.billboard(i) for i in range(3)]
    ads = "commercial-break" in wanted
    street(blocks, mood, {(-2, -2): boards[0], (2, -2): boards[1], (-2, -6): boards[2]} if ads else {}, "womp-front" in wanted or "website" in wanted)
    copy(army[0], (-8.0, -14, 0.1), 215, 0.8)
    copy(army[0], (8.3, -13, 0.1), 150, 0.8)
    copy(army[1], (7.5, -20, 17), 210, 0.8)
    for thing in [*(b for group in blocks for b in group), *army, *boards]:
        thing.location.y += 3000
    moon()

    color, power = mood["moon"]
    light("SUN", (38, -60, 70), (0, 0, 0), color, power)
    light("SUN", (-30, 60, 60), (0, 0, 0), color, power * 0.3)
    # Womp's own lights, which follow it around.
    light("AREA", (-9, 17, 19), (0, 0, 7), "FFEAD6", 4200, 6)
    light("AREA", (-13, -17, 15), (0, 0, 7), "FFEAD6", 2600, 6)
    light("AREA", (15, -5, 9), (0, 0, 7), GLOW["NeonPink"][0], 700, 5)
    light("AREA", (-15, 5, 9), (0, 0, 7), GLOW["NeonCyan"][0], 700, 5)
    haze(mood)
    bloom(scene)

    count = lambda things: sum(len(p.vertices) - 2 for o in things if o.type == "MESH" for p in o.data.polygons)
    print("TRIANGLES Womp", count([beast, *beast.children_recursive]), [(b.name, count([b])) for group in blocks for b in group])
    print("TRIANGLES in scene", count(bpy.data.objects), "in", len(bpy.data.objects), "objects")

    shots = {
        "womp-front": ((-10.5, -21, 5.5), (0, 0, 7.2), 34),
        "womp-back": ((10, 20, 14), (0, 0.8, 6.4), 36),
        "in-game": ((0, 31, 19), (0, -20, 11.5), 25),
        "street": ((-5.2, 7, 2.2), (4, -30, 9), 24),
        "website": ((-10.5, -21, 5.5), (0, 0, 7.0), 30, -0.17),
        # The city on its own, as the background of the feedback page.
        "empty-city": ((0, 34, 15), (0, -30, 15.5), 24),
    }
    shots["commercial-break"] = shots["in-game"]
    for shot in wanted:
        for thing in [beast, *beast.children_recursive]:
            thing.hide_render = shot == "empty-city"
        scene.camera = camera(*shots[shot])
        scene.render.resolution_x, scene.render.resolution_y = (2400, 1200) if shot == "website" else (1920, 1080)
        scene.render.filepath = os.path.join(folder, f"{shot}-{name}.jpg")
        bpy.ops.render.render(write_still=True)
        print("SAVED", shot, name)


main()
