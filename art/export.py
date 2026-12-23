"""Builds every model and texture the game uses, from the same scripts as the pictures.

blender --background --factory-startup --python-exit-code 1 --python art/export.py -- <Assets/Art folder> [textures] [city] [street] [props] [womp]

Models face +Z in Unity. Object names end in _L0, _L1 or _L2 for the level of detail and in _P0, _P1 ... for the
pieces a building breaks into. The second UV set of street props holds the point they stand on, for the shader.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import city  # noqa: E402
import kit  # noqa: E402
import textures  # noqa: E402
import womp  # noqa: E402
from kit import GLOW, PALETTE, linear, turn  # noqa: E402

COLUMN, ROW, SIDE_COLUMNS = 9.0, 13.0, 11
NO_PROP = 9999.0  # Second UV of anything that is part of the ground.
NEON_STRENGTH = 0.8
GLOW["NeonPink"] = ("FF5A6E", 2.2)
SWATCHES = [*PALETTE, *GLOW]
METAL = {"Gold", "Steel"}
STEADY = {"Danger", "Eye", "Glint", "Moon", "MoonLabel", "MoonGroove", "WindowCyan"}
real_material = kit.material


def plain(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def reset(level):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.LEVEL = level
    kit.material = plain


# ---------------------------------------------------------------- textures

def save(folder, name, pixels, alpha=None, kind="PNG"):
    height, width = pixels.shape[:2]
    image = bpy.data.images.new(name, width, height, alpha=alpha is not None)
    image.alpha_mode = "CHANNEL_PACKED"
    rgba = np.ones((height, width, 4), np.float32)
    rgba[..., :3] = pixels
    if alpha is not None:
        rgba[..., 3] = alpha
    image.pixels.foreach_set(np.clip(rgba, 0, 1).ravel())
    image.file_format = kind
    image.filepath_raw = os.path.join(folder, f"{name}.{'png' if kind == 'PNG' else 'jpg'}")
    image.save(quality=93)
    bpy.data.images.remove(image)


def half(pixels):
    h, w = pixels.shape[0] // 2, pixels.shape[1] // 2
    return pixels.reshape(h, 2, w, 2, *pixels.shape[2:]).mean((1, 3))


def export_textures(folder):
    reset(None)
    for name in [*textures.FACADES, "Shops", *textures.TILES]:
        sheet = textures.shops() if name == "Shops" else textures.facade(name) if name in textures.FACADES else textures.tile(name)
        save(folder, f"{name}Color", half(sheet.color), 1 - half(sheet.rough))
        save(folder, f"{name}Normal", half(sheet.normal()), kind="JPEG")
        if sheet.glow.any():
            save(folder, f"{name}Glow", half(np.clip(sheet.glow / kit.GLOW_SCALE, 0, 1)), kind="JPEG")
    encode = lambda v: np.where(v <= 0.0031308, v * 12.92, 1.055 * np.power(np.maximum(v, 1e-6), 1 / 2.4) - 0.055)
    color, glow, smooth = np.zeros((64, 64, 3)), np.zeros((64, 64, 3)), np.full((64, 64), 0.45)
    for i, name in enumerate(SWATCHES):
        area = (slice(i // 8 * 8, i // 8 * 8 + 8), slice(i % 8 * 8, i % 8 * 8 + 8))
        if name in GLOW:
            code, strength = GLOW[name]
            strength *= NEON_STRENGTH if name.startswith("Neon") else 1
            color[area] = encode(np.array(linear(code)[:3]) * 0.3)
            glow[area] = encode(np.array(linear(code)[:3]) * strength / 2)
        else:
            color[area] = encode(np.array(linear(PALETTE[name])[:3]))
            smooth[area] = 0.7 if name in METAL else 0.45
    save(folder, "PaletteColor", color, smooth)
    save(folder, "PaletteGlow", glow)
    export_effects(folder)
    print("SAVED textures")


def export_effects(folder):
    """Soft shapes for dust, sparks and beams."""
    y, x = np.mgrid[-1:1:128j, -1:1:128j]
    away = np.hypot(x, y)
    fade = np.clip(1 - away, 0, 1)
    rng = np.random.default_rng(3)
    puff = np.zeros((128, 128))
    for _ in range(26):
        a, r, size = rng.uniform(0, math.tau), rng.uniform(0, 0.55), rng.uniform(0.16, 0.42)
        puff += np.exp(-((x - math.cos(a) * r) ** 2 + (y - math.sin(a) * r) ** 2) / size ** 2 * 2) * rng.uniform(0.15, 0.4)
    alpha = np.clip(puff * np.clip(fade * 2.2, 0, 1), 0, 1)
    save(folder, "FxDust", np.repeat((0.72 + 0.28 * np.clip(puff - y * 0.4, 0, 1))[..., None], 3, 2), alpha)
    save(folder, "FxSpark", np.repeat((np.exp(-away ** 2 * 9) * np.clip(fade * 3, 0, 1))[..., None], 3, 2))
    save(folder, "FxBeam", np.repeat((np.exp(-y ** 2 * 7) * np.clip((1 - np.abs(y)) * 3, 0, 1))[..., None], 3, 2))


# ---------------------------------------------------------------- meshes

def group(name):
    if name in textures.FACADES or name in textures.TILES or name in ("Shops", "WompSkin"):
        return name
    if name in METAL:
        return "Metal"
    if name in GLOW:
        return "Lights" if name in STEADY else "Neon"
    return "Paint"


def gamify(thing):
    """Replaces all plain colours by one palette texture, so that whole buildings share a few materials."""
    data = thing.data
    names = [m.name for m in data.materials]
    groups = sorted({group(n) for n in names})
    uv = (data.uv_layers.get("UVMap") or data.uv_layers.new(name="UVMap")).data
    slots = np.zeros(len(data.polygons), np.int32)
    data.polygons.foreach_get("material_index", slots)
    for polygon, slot in zip(data.polygons, slots):
        name = names[slot]
        if name in SWATCHES:
            i = SWATCHES.index(name)
            spot = ((i % 8 + 0.5) / 8, (i // 8 + 0.5) / 8)
            for loop in polygon.loop_indices:
                uv[loop].uv = spot
    data.materials.clear()
    for name in groups:
        data.materials.append(plain(name))
    # Clearing the list puts every face back on the first material, so this comes last.
    data.polygons.foreach_set("material_index", np.array([groups.index(group(names[s])) for s in slots], np.int32))
    return thing


def merge(name, items):
    """Joins copies into one mesh. Items are (object, matrix, is a prop). Props remember where they stand."""
    shape, mats = bmesh.new(), []
    uv = shape.loops.layers.uv.new("UVMap")
    foot = shape.loops.layers.uv.new("Foot")
    for thing, matrix, prop in items:
        for m in thing.data.materials:
            if m.name not in mats:
                mats.append(m.name)
        slots = [mats.index(m.name) for m in thing.data.materials]
        data = thing.data.copy()
        data.transform(matrix)
        first = len(shape.faces)
        shape.from_mesh(data)
        bpy.data.meshes.remove(data)
        shape.faces.ensure_lookup_table()
        # Unity's x and z are Blender's x and y, both turned round.
        spot = (-matrix.translation.x, -matrix.translation.y) if prop else (NO_PROP, 0.0)
        for i in range(first, len(shape.faces)):
            face = shape.faces[i]
            face.material_index = slots[face.material_index]
            for loop in face.loops:
                loop[foot].uv = spot
    data = bpy.data.meshes.new(name)
    shape.to_mesh(data)
    shape.free()
    for m in mats:
        data.materials.append(plain(m))
    made = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(made)
    return made


def at(x, y, z=0.0, spin=0.0, scale=1.0):
    return Matrix.Translation((x, y, z)) @ turn(z=spin) @ Matrix.Scale(scale, 4)


def triangles(thing):
    return sum(len(p.vertices) - 2 for p in thing.data.polygons)


def pieces(thing, name):
    """Cuts a building into a few big chunks with rough concrete where it broke."""
    rng = random.Random(name)
    height = max(v.co.z for v in thing.data.vertices)
    if name.startswith("Suburb"):
        cells = [[((0, 0, 0), (sx, 0, 0)), ((0, 0, 0), (0, sy, 0))] for sx in (-1, 1) for sy in (-1, 1)]
    else:
        layers = 2 if height < 11 else 3 if height < 18 else 4
        tilt = lambda: Vector((rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35), 1)).normalized()
        cuts = [(Vector((0, 0, height * (i + 1) / layers + rng.uniform(-0.6, 0.6))), tilt()) for i in range(layers - 1)]
        cells = []
        for i in range(layers):
            slab = ([(cuts[i - 1][0], -cuts[i - 1][1])] if i else []) + ([cuts[i]] if i < layers - 1 else [])
            split = Vector((1, rng.uniform(-0.6, 0.6), rng.uniform(-0.4, 0.4))).normalized() if i % 2 else Vector((rng.uniform(-0.6, 0.6), 1, rng.uniform(-0.4, 0.4))).normalized()
            middle = Vector((rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5), height * (i + 0.5) / layers))
            cells += [[*slab, (middle, split)], [*slab, (middle, -split)]]
    made = []
    for planes in cells:
        shape = bmesh.new()
        shape.from_mesh(thing.data)
        uv = shape.loops.layers.uv["UVMap"]
        slot = [m.name for m in thing.data.materials].index("Cement")
        for point, normal in planes:
            cut = bmesh.ops.bisect_plane(shape, geom=[*shape.verts, *shape.edges, *shape.faces], plane_co=point, plane_no=normal, clear_outer=True)
            edges = [e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge) and len(e.link_faces) == 1]
            for face in bmesh.ops.holes_fill(shape, edges=edges, sides=0)["faces"]:
                face.material_index, face.smooth = slot, False
                axis = max(range(3), key=lambda i: abs(face.normal[i]))
                a, b = ((1, 2), (0, 2), (0, 1))[axis]
                for loop in face.loops:
                    loop[uv].uv = (loop.vert.co[a] / 4, loop.vert.co[b] / 4)
        if not shape.faces:
            shape.free()
            continue
        box = [(min(v.co[i] for v in shape.verts) + max(v.co[i] for v in shape.verts)) / 2 for i in range(3)]
        shape.transform(Matrix.Translation(-Vector(box)))
        data = bpy.data.meshes.new(f"{name}_P{len(made)}")
        shape.to_mesh(data)
        shape.free()
        for m in thing.data.materials:
            data.materials.append(m)
        piece = bpy.data.objects.new(data.name, data)
        bpy.context.scene.collection.objects.link(piece)
        piece.location = box
        made.append(piece)
    return made


def write(folder, name, things):
    """Blender's exporter turns parts that hang on another part the wrong way, so all parts go in side by side.

    The prefabs in Unity hang them together again.
    """
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.update()
    parts = [part for thing in things for part in (thing, *thing.children_recursive)]
    places = [part.matrix_world.copy() for part in parts]
    for part, place in zip(parts, places):
        part.parent = None
        part.matrix_world = place
        part.select_set(True)
    path = os.path.join(folder, f"{name}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
    print("SAVED", name, f"{os.path.getsize(path) / 1e6:.1f} MB")


def export_city(folder):
    reset(0)
    kept = []
    for level in (0, 1, 2):
        kit.LEVEL = level
        for blocks in city.buildings():
            for block in blocks:
                name = block.name.split(".")[0]
                block.name = block.data.name = f"{name}_L{level}"
                kept.append(gamify(block))
                if level == 1:
                    broken = pieces(block, name)
                    kept += broken
                    print("TRIANGLES", name, triangles(bpy.data.objects[f"{name}_L0"]), triangles(block), "pieces", len(broken))
                elif level == 2:
                    print("TRIANGLES", block.name, triangles(block))
    write(folder, "Buildings", kept)


def street_parts(level):
    kit.LEVEL = level
    cars = [city.car(0, "Leaf"), city.car(1, "Awning"), city.car(2, "Gold"), city.car(3, "Steel"), city.car(4, "WallInk")]
    parts = {"ground": city.ground(COLUMN, ROW), "lamp": city.lamp(), "signal": city.traffic_light(), "bulbs": city.lights_string(),
             "bench": city.bench(), "fountain": city.fountain(), "hoop": city.hoop()}
    for thing in (*cars, *parts.values()):
        gamify(thing)
    parts["cars"] = cars
    parts["trees"] = [gamify(city.tree(seed)) for seed in (5, 8, 13)]
    parts["stalls"] = [gamify(city.stall(i)) for i in range(3)]
    return parts


def street(parts, variant, level):
    """One row of pavement across the whole width, with the street behind it and everything that stands on it."""
    rng = random.Random(500 + variant)
    items = []
    for column in range(-SIDE_COLUMNS, SIDE_COLUMNS + 1):
        own = parts[level if abs(column) <= 5 else max(level, 1)]
        x = column * COLUMN
        items.append((own["ground"], at(x, 0), False))
        for s in (-1, 1):
            items.append((own["lamp"], at(x + s * 3.75, s * 4.1, 0.1), True))
        for tx in (-2.4, 0.3, 2.6):
            here, y, turned, size = rng.random() < 0.6, rng.choice((-4.12, 4.12)), rng.uniform(0, 360), rng.uniform(0.7, 1.0)
            kind = rng.randrange(3)
            if here:
                items.append((own["trees"][kind], at(x + tx, y, 0.06, turned, size), True))
        items.append((own["signal"], at(x + 3.8, -4.25, 0.1, rng.choice((0, 180))), True))
        if column % 2 and level < 2:
            items.append((own["bulbs"], at(x + COLUMN / 2, 2.6, 3.4), True))
    for lane in (-1.5, -0.5, 0.5, 1.5):
        x = -SIDE_COLUMNS * COLUMN + rng.uniform(0, 5)
        while x < SIDE_COLUMNS * COLUMN:
            own = parts[level if abs(x) < 50 else max(level, 1)]
            items.append((own["cars"][rng.randrange(5)], at(x, ROW / 2 + lane * 0.95, 0, 90 if lane < 0 else -90), True))
            x += rng.choice((2.2, 2.8, 4.5, 7.0))
    return merge(f"Street{variant}_L{level}", items)


def lot(parts, index, level):
    rng = random.Random(700 + index)
    own = parts[level]
    kit.LEVEL = level
    items = [(gamify(city.lot_ground(index)), at(0, 0), False)]
    if index == 0:
        items.append((own["fountain"], at(0, 0, 0.1), True))
        for i in range(12):
            a = i / 12 * math.tau + 0.26
            items.append((own["trees"][i % 3], at(math.cos(a) * 2.9, math.sin(a) * 3.3, 0.12, rng.uniform(0, 360), rng.uniform(0.9, 1.35)), True))
        for a in (45, 135, 225, 315):
            items.append((own["bench"], at(math.cos(math.radians(a)) * 2.1, math.sin(math.radians(a)) * 2.1, 0.17, a - 90), True))
    elif index == 1:
        for i in range(5):
            for y, spin in ((-2.9, 0), (2.9, 180)):
                if rng.random() < 0.8:
                    items.append((own["cars"][rng.randrange(5)], at((i - 2) * 1.25, y, 0.15, spin), True))
        for x in (-3.3, 3.3):
            items.append((own["lamp"], at(x, 0, 0.12, 90), True))
    elif index == 2:
        for i in range(8):
            items.append((own["stalls"][i % 3], at((i % 4 - 1.5) * 1.8, -1.6 if i < 4 else 1.6, 0.16, 0 if i < 4 else 180), True))
        items.append((own["bulbs"], at(0, 0, 3.2), True))
        items.append((own["bulbs"], at(0, 0, 3.0, 90, 0.9), True))
        for x in (-3.2, 3.2):
            items.append((own["trees"][0], at(x, 3.6, 0.12, 0, 1.1), True))
    else:
        for y, spin in ((3.2, 0), (-3.2, 180)):
            items.append((own["hoop"], at(0, y, 0.16, spin), True))
        for x in (-3.2, 3.2):
            for y in (-2, 2):
                items.append((own["bench"], at(x, y, 0.16, 90 if x < 0 else -90), True))
    return merge(f"Lot{index}_L{level}", items)


def skyline():
    """Far towers on the horizon. They never come closer."""
    kit.LEVEL = 2
    towers = [gamify(t) for t in city.buildings()[2]]
    rng = random.Random(9)
    items = []
    for i in range(90):
        x = (i / 89 - 0.5) * 760 + rng.uniform(-4, 4)
        items.append((towers[rng.randrange(len(towers))], at(x, -rng.uniform(0, 95), rng.uniform(-6, 3), rng.choice((0, 180)), rng.uniform(1.0, 1.5)), False))
    made = merge("Skyline", items)
    # It is one far-away thing, not ground, so the shader must leave its second UV alone.
    return made


def export_street(folder):
    reset(0)
    parts = {level: street_parts(level) for level in (0, 1, 2)}
    kept = [street(parts, v, level) for v in range(3) for level in (0, 1, 2)]
    kept += [lot(parts, i, level) for i in range(4) for level in (0, 1)]
    kept.append(skyline())
    for thing in kept:
        print("TRIANGLES", thing.name, triangles(thing))
    write(folder, "Street", kept)


def export_props(folder):
    reset(0)
    kept = []
    for thing in [city.tank(), city.helicopter(), *city.chunks()]:
        for part in (thing, *thing.children_recursive):
            if part.type == "MESH":
                gamify(part)
        kept.append(thing)
    for i in range(3):
        board = gamify(city.billboard(i))
        # The pictures show it hanging in the air. In the game it stands on its legs.
        board.data.materials.append(plain("Cement"))
        kept += [board, *pieces(board, board.name)]
    write(folder, "Props", kept)


# ---------------------------------------------------------------- Womp

def split_skin(thing):
    """Moves skin faces that share an object with other materials into an object of their own."""
    names = [m.name for m in thing.data.materials]
    if "Skin" not in names or len(names) == 1:
        return thing if names == ["Skin"] else None
    twin = thing.copy()
    twin.data = thing.data.copy()
    bpy.context.scene.collection.objects.link(twin)
    twin.name = twin.data.name = f"{thing.name}Skin"
    for one, keep in ((thing, False), (twin, True)):
        shape = bmesh.new()
        shape.from_mesh(one.data)
        gone = [f for f in shape.faces if (names[f.material_index] == "Skin") != keep]
        bmesh.ops.delete(shape, geom=gone, context="FACES")
        if keep:
            for face in shape.faces:
                face.material_index = 0
        shape.to_mesh(one.data)
        shape.free()
    twin.data.materials.clear()
    twin.data.materials.append(bpy.data.materials["Skin"])
    return twin


def bake(skins, folder, size=4096):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    cycles = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            cycles.compute_device_type = kind
            cycles.get_devices()
            for device in cycles.devices:
                device.use = device.type == kind
            scene.cycles.device = "GPU"
            break
        except TypeError:
            continue
    print("BAKING on", scene.cycles.device, cycles.compute_device_type)

    bpy.ops.object.select_all(action="DESELECT")
    for thing in skins:
        for layer in list(thing.data.uv_layers):
            thing.data.uv_layers.remove(layer)
        thing.data.uv_layers.new(name="UVMap")
        thing.select_set(True)
    bpy.context.view_layer.objects.active = skins[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.002)
    bpy.ops.object.mode_set(mode="OBJECT")

    tree = bpy.data.materials["Skin"].node_tree
    for kind, settings in (("Color", {"type": "DIFFUSE", "pass_filter": {"COLOR"}}), ("Normal", {"type": "NORMAL"})):
        image = bpy.data.images.new(f"WompSkin{kind}", size, size)
        image.colorspace_settings.name = "sRGB" if kind == "Color" else "Non-Color"
        node = tree.nodes.new("ShaderNodeTexImage")
        node.image = image
        tree.nodes.active = node
        bpy.ops.object.bake(margin=8, use_clear=True, **settings)
        image.file_format = "JPEG"
        image.filepath_raw = os.path.join(folder, f"WompSkin{kind}.jpg")
        image.save(quality=92)
        print("SAVED", image.name, f"{os.path.getsize(image.filepath_raw) / 1e6:.1f} MB")


def export_womp(models, sheets):
    reset(None)
    kit.material = lambda name: real_material(name) if name == "Skin" else plain(name)
    beast = womp.build()
    skins = [skin for skin in map(split_skin, [t for t in beast.children_recursive if t.type == "MESH"]) if skin]
    bpy.context.view_layer.update()
    bake(skins, sheets)
    for thing in skins:
        thing.data.materials.clear()
        thing.data.materials.append(plain("WompSkin"))
    for thing in beast.children_recursive:
        if thing.type == "MESH":
            gamify(thing)
    print("TRIANGLES Womp", sum(triangles(t) for t in beast.children_recursive if t.type == "MESH"))
    write(models, "Womp", [beast])


def main():
    folder, *wanted = sys.argv[sys.argv.index("--") + 1:]
    models, sheets = os.path.join(folder, "Models"), os.path.join(folder, "Textures")
    os.makedirs(models, exist_ok=True)
    os.makedirs(sheets, exist_ok=True)
    wanted = wanted or ["textures", "city", "street", "props", "womp"]
    if "textures" in wanted:
        export_textures(sheets)
    if "city" in wanted:
        export_city(models)
    if "street" in wanted:
        export_street(models)
    if "props" in wanted:
        export_props(models)
    if "womp" in wanted:
        export_womp(models, sheets)


main()
