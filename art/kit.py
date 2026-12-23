"""Small modelling toolkit: palette, materials and a mesh builder. Used by preview.py and export.py."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

import textures

FLOOR, BAY, SHOP = 0.95, 0.82, 1.65

# How much detail to build. None is for pictures. In the game, 0 is close, 1 is further away and 2 is far away.
LEVEL = None

# The one fixed palette. Lime always means danger.
PALETTE = {
    "Street": "141238",
    "Pavement": "39347A",
    "Kerb": "57509E",
    "Paint": "B9B2E6",
    "WallBlue": "2C3A92",
    "WallViolet": "4A35A0",
    "WallPlum": "6A3596",
    "WallTeal": "1F5580",
    "WallRose": "86386F",
    "WallInk": "28225F",
    "Trim": "1A1440",
    "Roof": "7345B0",
    "Awning": "C9473A",
    "WindowOff": "1A1A4E",
    "Skin": "FF7A34",
    "SkinDark": "8E2C30",
    "Cream": "EBBE8C",
    "Bone": "F0DDBB",
    "Gum": "8E2440",
    "Cabinet": "2B2038",
    "Cone": "15101F",
    "Steel": "7C82B8",
    "SteelDark": "34365F",
    "Leaf": "1E9484",
    "LeafDark": "146A6B",
    "Gold": "F0B04A",
}
GLOW = {
    "WindowAmber": ("FFA63E", 1.0),
    "WindowPale": ("FFD690", 0.95),
    "WindowDim": ("8A4A3A", 0.45),
    "WindowPink": ("F0458F", 0.8),
    "WindowCyan": ("38C6E0", 0.8),
    "NeonPink": ("FF1F78", 1.7),
    "NeonCyan": ("12DCE6", 1.7),
    "NeonAmber": ("FF8E14", 1.8),
    "Danger": ("A6F01E", 1.9),
    "Eye": ("FFE07A", 0.8),
    "Glint": ("FFFFFF", 1.6),
    "Moon": ("F2E9DC", 0.8),
    "MoonLabel": ("F0A070", 0.75),
    "MoonGroove": ("CFC3C0", 0.66),
}


def linear(hex_color):
    values = [int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in values] + [1.0]


def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
    if name == "Shops" or name in textures.FACADES or name in textures.TILES:
        return textured(name)
    created = bpy.data.materials.new(name)
    if not created.node_tree:
        created.use_nodes = True
    shader = next(n for n in created.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.55
    if name in GLOW:
        color, strength = GLOW[name]
        shader.inputs["Base Color"].default_value = linear(color)
        shader.inputs["Emission Color"].default_value = linear(color)
        shader.inputs["Emission Strength"].default_value = strength
    else:
        shader.inputs["Base Color"].default_value = linear(PALETTE[name])
        if name in ("Gold", "Steel"):
            shader.inputs["Metallic"].default_value = 0.8 if name == "Gold" else 0.35
            shader.inputs["Roughness"].default_value = 0.3
        if name == "Skin":
            hide(created.node_tree, shader, linear(PALETTE[name]), linear(PALETTE["SkinDark"]))
        if name in ("Cabinet", "Cream", "Bone", "SkinDark"):
            grain(created.node_tree, shader, {"Cabinet": 16, "Cream": 3, "Bone": 5, "SkinDark": 4}[name], {"Cabinet": 0.35, "Cream": 0.15, "Bone": 0.2, "SkinDark": 0.35}[name])
    created.diffuse_color = shader.inputs["Base Color"].default_value
    return created


def picture(name, pixels, color):
    height, width = pixels.shape[:2]
    image = bpy.data.images.new(name, width, height)
    image.colorspace_settings.name = "sRGB" if color else "Non-Color"
    rgba = np.ones((height, width, 4), np.float32)
    rgba[..., :3] = pixels if pixels.ndim == 3 else pixels[..., None]
    image.pixels.foreach_set(np.clip(rgba, 0, 1).ravel())
    image.update()
    return image


WINDOW_LIGHT = 2.6
GLOW_SCALE = 1.35  # Window light is stored at half strength, so that lamps can be brighter than white.


def textured(name):
    """A material made from drawn pictures. The game uses the same pictures."""
    sheet = textures.shops() if name == "Shops" else textures.facade(name) if name in textures.FACADES else textures.tile(name)
    created = bpy.data.materials.new(name)
    if not created.node_tree:
        created.use_nodes = True
    tree = created.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    n = Nodes(tree)

    def sample(kind, pixels, color=False):
        return n.add("ShaderNodeTexImage", image=picture(f"{name}{kind}", pixels, color)).outputs["Color"]

    tree.links.new(sample("Color", sheet.color, True), shader.inputs["Base Color"])
    tree.links.new(sample("Rough", sheet.rough), shader.inputs["Roughness"])
    bump = n.add("ShaderNodeNormalMap", {"Color": sample("Normal", sheet.normal()), "Strength": 1.0})
    tree.links.new(bump.outputs[0], shader.inputs["Normal"])
    if sheet.glow.any():
        tree.links.new(sample("Glow", sheet.glow / GLOW_SCALE, True), shader.inputs["Emission Color"])
        shader.inputs["Emission Strength"].default_value = WINDOW_LIGHT
    return created


class Nodes:
    """Short names for wiring up a material."""

    def __init__(self, tree):
        self.tree = tree

    def add(self, kind, inputs=(), **settings):
        node = self.tree.nodes.new(kind)
        for key, value in settings.items():
            setattr(node, key, value)
        for key, value in dict(inputs).items():
            socket = next(s for s in node.inputs if s.identifier == key or s.name == key)
            if hasattr(value, "is_output"):
                self.tree.links.new(value, socket)
            else:
                socket.default_value = value
        return node

    def math(self, operation, a, b=0.0, clamp=True):
        node = self.add("ShaderNodeMath", {}, operation=operation, use_clamp=clamp)
        for socket, value in zip(node.inputs, (a, b)):
            if hasattr(value, "is_output"):
                self.tree.links.new(value, socket)
            else:
                socket.default_value = value
        return node.outputs[0]

    def ramp(self, value, low, high):
        return self.add("ShaderNodeMapRange", {"Value": value, "From Min": low, "From Max": high}, interpolation_type="SMOOTHSTEP").outputs[0]

    def mix(self, amount, a, b):
        node = self.add("ShaderNodeMix", {"Factor_Float": amount, "A_Color": a, "B_Color": b}, data_type="RGBA")
        return next(s for s in node.outputs if s.identifier == "Result_Color")


def hide(tree, shader, base, dark):
    """Pebbly skin: scales, darker cracks and creases, and a darker back."""
    n = Nodes(tree)
    where = n.add("ShaderNodeTexCoord").outputs["Object"]
    wobble = n.add("ShaderNodeTexNoise", {"Vector": where, "Scale": 0.55, "Detail": 3.0})
    scales = n.add("ShaderNodeTexVoronoi", {"Vector": where, "Scale": 2.7}, feature="DISTANCE_TO_EDGE").outputs[0]
    pebbles = n.add("ShaderNodeTexVoronoi", {"Vector": where, "Scale": 8.0}, feature="DISTANCE_TO_EDGE").outputs[0]
    plate, pebble = n.ramp(scales, 0.0, 0.2), n.ramp(pebbles, 0.0, 0.22)
    facing = n.add("ShaderNodeSeparateXYZ", {"Vector": n.add("ShaderNodeNewGeometry").outputs["Normal"]})
    back = n.ramp(n.math("ADD", n.math("MULTIPLY", facing.outputs[1], 0.7, False), n.math("MULTIPLY", facing.outputs[2], 0.55, False), False), 0.1, 1.1)
    blotch = n.ramp(wobble.outputs[0], 0.5, 0.64)
    shade = n.math("ADD", n.math("MULTIPLY", back, 0.22), n.math("MULTIPLY", blotch, 0.3))
    deep = [c * 0.35 for c in dark[:3]] + [1.0]
    color = n.mix(shade, base, dark)
    color = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", 1.0, plate), 0.3), color, deep)
    color = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", 1.0, pebble), 0.12), color, deep)
    open_air = n.add("ShaderNodeAmbientOcclusion", {"Distance": 1.6}).outputs["AO"]
    color = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.ramp(open_air, 0.15, 0.85)), 0.6), color, deep)
    height = n.math("ADD", n.math("MULTIPLY", plate, 0.75), n.math("MULTIPLY", pebble, 0.25))
    bump = n.add("ShaderNodeBump", {"Strength": 0.4, "Distance": 0.12, "Height": height})
    tree.links.new(color, shader.inputs["Base Color"])
    tree.links.new(bump.outputs[0], shader.inputs["Normal"])
    shader.inputs["Roughness"].default_value = 0.48


def grain(tree, shader, scale, strength):
    n = Nodes(tree)
    noise = n.add("ShaderNodeTexNoise", {"Vector": n.add("ShaderNodeTexCoord").outputs["Object"], "Scale": float(scale), "Detail": 4.0})
    bump = n.add("ShaderNodeBump", {"Strength": strength, "Distance": 0.05, "Height": noise.outputs[0]})
    tree.links.new(bump.outputs[0], shader.inputs["Normal"])


def aim(direction):
    """Rotation that points a shape's +Z along the direction."""
    return Vector(direction).to_track_quat("Z", "Y").to_matrix().to_4x4()


def turn(x=0, y=0, z=0):
    return Euler((math.radians(x), math.radians(y), math.radians(z))).to_matrix().to_4x4()


class Part:
    """Collects simple shapes into one mesh object."""

    def __init__(self, name):
        self.name = name
        self.mesh = bmesh.new()
        self.materials = []

    def _add(self, shape, matrix, mat, smooth):
        if mat not in self.materials:
            self.materials.append(mat)
        slot = self.materials.index(mat)
        for face in shape.faces:
            face.material_index = slot
            face.smooth = smooth
        shape.transform(matrix)
        if matrix.determinant() < 0:
            bmesh.ops.reverse_faces(shape, faces=shape.faces[:])
        if "UVMap" not in shape.loops.layers.uv:
            shape.loops.layers.uv.new("UVMap")
        temporary = bpy.data.meshes.new("temporary")
        shape.to_mesh(temporary)
        shape.free()
        self.mesh.from_mesh(temporary)
        bpy.data.meshes.remove(temporary)
        return self

    def box(self, at, size, mat, bevel=0.0, rot=None, taper=1.0, slope=0.0):
        if LEVEL == 2 and (max(size) < 0.7 or sorted(size)[1] < 0.12):
            return self
        shape = bmesh.new()
        bmesh.ops.create_cube(shape, size=1)
        for v in shape.verts:
            k = taper if v.co.z > 0 else 1.0
            v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2] + (slope * v.co.x * 2 if v.co.z > 0 else 0)))
        if bevel and (LEVEL is None or LEVEL == 0 and bevel > 0.025):
            bmesh.ops.bevel(shape, geom=shape.edges[:], offset=bevel, segments=2 if LEVEL is None else 1, profile=0.5, affect="EDGES")
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, False)

    def ball(self, at, radii, mat, rot=None, detail=24, bend=None, smooth=True):
        if LEVEL == 2 and (radii if not hasattr(radii, "__len__") else max(radii)) < 0.25:
            return self
        if LEVEL:
            detail = min(detail, 6)
        shape = bmesh.new()
        bmesh.ops.create_uvsphere(shape, u_segments=detail, v_segments=detail // 2, radius=1)
        if bend:
            for v in shape.verts:
                v.co = bend(v.co)
        if not hasattr(radii, "__len__"):
            radii = (radii,) * 3
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()) @ Matrix.Diagonal((*radii, 1)), mat, smooth)

    def scatter(self, count, mats, rng):
        """Gives the last few faces a random material each."""
        for name in mats:
            if name not in self.materials:
                self.materials.append(name)
        self.mesh.faces.ensure_lookup_table()
        for face in self.mesh.faces[-count:]:
            face.material_index = self.materials.index(rng.choice(mats))
        return self

    def pipe(self, points, radius, mat):
        """A soft cable through the points."""
        if LEVEL == 2:
            return self
        curve = bpy.data.curves.new("pipe", "CURVE")
        curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.resolution_u = "3D", radius, 3 if LEVEL is None else 0, 8 if LEVEL is None else 3
        line = curve.splines.new("BEZIER")
        line.bezier_points.add(len(points) - 1)
        for point, position in zip(line.bezier_points, points):
            point.co = position
            point.handle_left_type = point.handle_right_type = "AUTO"
        holder = bpy.data.objects.new("pipe", curve)
        mesh = bpy.data.meshes.new_from_object(holder)
        shape = bmesh.new()
        shape.from_mesh(mesh)
        bpy.data.objects.remove(holder)
        bpy.data.curves.remove(curve)
        bpy.data.meshes.remove(mesh)
        return self._add(shape, Matrix(), mat, True)

    def spike(self, points, radius, mat, sides=16, steps=14):
        """A smooth tooth or claw that follows a curve through three points and ends in a point."""
        a, b, c = (Vector(p) for p in points)
        shape = bmesh.new()
        rows = []
        for i in range(steps + 1):
            t = i / steps
            at = a * (1 - t) ** 2 + b * 2 * t * (1 - t) + c * t * t
            way = ((b - a) * (1 - t) + (c - b) * t).normalized()
            frame = way.to_track_quat("Z", "Y").to_matrix()
            thick = radius * (1 - t ** 1.7) + 0.012
            rows.append([shape.verts.new(at + frame @ Vector((math.cos(k * 2 * math.pi / sides), math.sin(k * 2 * math.pi / sides), 0)) * thick)
                         for k in range(sides)])
        for low, high in zip(rows, rows[1:]):
            for k in range(sides):
                m = (k + 1) % sides
                shape.faces.new((low[k], low[m], high[m], high[k]))
        shape.faces.new(rows[-1])
        return self._add(shape, Matrix(), mat, True)

    def scute(self, at, normal, size, mat, height=0.6, sides=6, spin=0.0):
        """A chunky armour plate standing on a surface."""
        profile = [(1.05, -0.35), (1.0, 0.05), (0.62, 0.55 * height + 0.05), (0, 0.8 * height + 0.05)]
        return self.lathe(at, [(r * size, z * size) for r, z in profile], mat, aim(normal) @ turn(z=spin), sides)

    def tube(self, at, bottom, top, height, mat, rot=None, sides=24, smooth=True):
        """A cylinder or cone centred on its own middle."""
        if LEVEL == 2 and max(bottom, top) < 0.2:
            return self
        if LEVEL:
            sides = min(sides, 8)
        shape = bmesh.new()
        bmesh.ops.create_cone(shape, cap_ends=True, segments=sides, radius1=bottom, radius2=max(top, 0.001), depth=height)
        self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, smooth)
        if smooth:
            self.mesh.faces.ensure_lookup_table()
            for face in self.mesh.faces[-(sides + 2):]:
                face.smooth = len(face.verts) <= 4
        return self

    def ring(self, at, radius, thickness, mat, rot=None, sides=32, tube_sides=10):
        if LEVEL == 2:
            return self
        if LEVEL is not None:
            sides, tube_sides = min(sides, 14), min(tube_sides, 4)
        shape = bmesh.new()
        rows = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            row = []
            for j in range(tube_sides):
                b = 2 * math.pi * j / tube_sides
                r = radius + thickness * math.cos(b)
                row.append(shape.verts.new((r * math.cos(a), r * math.sin(a), thickness * math.sin(b))))
            rows.append(row)
        for i in range(sides):
            for j in range(tube_sides):
                k, m = (i + 1) % sides, (j + 1) % tube_sides
                shape.faces.new((rows[i][j], rows[k][j], rows[k][m], rows[i][m]))
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, True)

    def lathe(self, at, profile, mat, rot=None, sides=40):
        """Spins a profile of (radius, height) pairs, listed from the outside bottom to the middle."""
        if LEVEL:
            sides = min(sides, 6)
        shape = bmesh.new()
        rows = []
        for radius, height in profile:
            rows.append([shape.verts.new((radius * math.cos(2 * math.pi * k / sides),
                                          radius * math.sin(2 * math.pi * k / sides), height)) for k in range(sides)])
        for low, high in zip(rows, rows[1:]):
            for k in range(sides):
                m = (k + 1) % sides
                shape.faces.new((low[k], low[m], high[m], high[k]))
        bmesh.ops.remove_doubles(shape, verts=shape.verts[:], dist=0.0001)
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, True)

    def roof(self, at, size, mat, overhang=0.35):
        """A pitched roof whose ridge runs along Y."""
        x, y, z = size[0] / 2 + overhang, size[1] / 2 + overhang, size[2]
        shape = bmesh.new()
        front = [shape.verts.new(c) for c in ((-x, -y, 0), (x, -y, 0), (x * 0.12, -y, z), (-x * 0.12, -y, z))]
        back = [shape.verts.new((v.co.x, y, v.co.z)) for v in front]
        shape.faces.new(front)
        shape.faces.new(back[::-1])
        for i in range(4):
            j = (i + 1) % 4
            shape.faces.new((front[j], front[i], back[i], back[j]))
        bmesh.ops.recalc_face_normals(shape, faces=shape.faces[:])
        if LEVEL is None:
            bmesh.ops.bevel(shape, geom=shape.edges[:], offset=0.12, segments=2, profile=0.5, affect="EDGES")
        return self._add(shape, Matrix.Translation(at), mat, False)

    def text(self, words, at, size, mat, rot=None, depth=0.08, stacked=False):
        if LEVEL and size < (0.3 if LEVEL == 1 else 0.6):
            return self
        curve = bpy.data.curves.new("words", "FONT")
        curve.body = "\n".join(words) if stacked else words
        curve.size = size
        curve.extrude = 0 if LEVEL else depth
        curve.resolution_u = 2 if LEVEL is None else 1
        curve.align_x, curve.align_y = "CENTER", "CENTER"
        curve.space_line = 0.8
        curve.offset = size * 0.018
        holder = bpy.data.objects.new("words", curve)
        mesh = bpy.data.meshes.new_from_object(holder)
        shape = bmesh.new()
        shape.from_mesh(mesh)
        bpy.data.objects.remove(holder)
        bpy.data.curves.remove(curve)
        bpy.data.meshes.remove(mesh)
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, False)

    def facade(self, at, size, floors, mat, rng, sides=range(4)):
        """Walls with windows. `at` is the middle of the floor. Returns the height of the top."""
        shape = bmesh.new()
        uv = shape.loops.layers.uv.new("UVMap")
        shop = mat == "Shops"
        across, up = (textures.SHOPS, 1) if shop else (textures.BAYS, textures.FLOORS)
        top = at[2] + (floors if shop else floors * FLOOR)
        for side in sides:
            nx, ny = ((0, -1), (1, 0), (0, 1), (-1, 0))[side]
            wide, reach = (size[0], size[1] / 2) if nx == 0 else (size[1], size[0] / 2)
            count = max(1, round(wide / (SHOP if shop else BAY)))
            right = Vector((-ny, nx, 0))
            middle = Vector((at[0] + nx * reach, at[1] + ny * reach, 0))
            u, v = rng.randrange(across), 0 if shop else rng.randrange(up)
            face = shape.faces.new([shape.verts.new(middle + right * wide / 2 * s + Vector((0, 0, z))) for s, z in ((-1, at[2]), (1, at[2]), (1, top), (-1, top))])
            for loop, (a, b) in zip(face.loops, ((0, 0), (count, 0), (count, 1 if shop else floors), (0, 1 if shop else floors))):
                loop[uv].uv = ((u + a) / across, (v + b) / up)
        self._add(shape, Matrix(), mat, False)
        return top

    def finish(self, pivot=(0, 0, 0), parent=None, scale=1.0):
        pivot = Vector(pivot)
        self.mesh.transform(Matrix.Scale(scale, 4))
        # At low detail a small model can end up with no parts at all.
        layers = self.mesh.loops.layers.uv
        uv = layers.get("UVMap") or layers.new("UVMap")
        for face in self.mesh.faces:
            repeat = textures.TILES.get(self.materials[face.material_index], (0, 0, 0))[2]
            if repeat:
                axis = max(range(3), key=lambda i: abs(face.normal[i]))
                a, b = ((1, 2), (0, 2), (0, 1))[axis]
                rx, ry = repeat if isinstance(repeat, tuple) else (repeat, repeat)
                for loop in face.loops:
                    loop[uv].uv = (loop.vert.co[a] / rx, loop.vert.co[b] / ry)
        self.mesh.transform(Matrix.Translation(-pivot))
        for edge in self.mesh.edges:
            edge.smooth = edge.calc_face_angle(0) < math.radians(38)
        data = bpy.data.meshes.new(self.name)
        self.mesh.to_mesh(data)
        self.mesh.free()
        for name in self.materials:
            data.materials.append(material(name))
        return place(bpy.data.objects.new(self.name, data), pivot, parent)

    def melt(self, pivot=(0, 0, 0), parent=None, voxel=0.13, smooth=10, faces=5000):
        """Fuses the shapes into one soft skin. Everything takes the first material."""
        rough = self.finish()
        for kind, settings in (
            ("REMESH", {"mode": "VOXEL", "voxel_size": voxel}),
            ("SMOOTH", {"factor": 0.6, "iterations": smooth}),
        ):
            modifier = rough.modifiers.new(kind.title(), kind)
            for key, value in settings.items():
                setattr(modifier, key, value)
        count = len(_baked(rough).polygons)
        shrink = rough.modifiers.new("Decimate", "DECIMATE")
        shrink.ratio = min(1.0, faces / max(count * 2, 1))
        data = _baked(rough)
        data.name = self.name
        data.transform(Matrix.Translation(-Vector(pivot)))
        data.shade_smooth()
        data.materials.clear()
        data.materials.append(material(self.materials[0]))
        bpy.data.objects.remove(rough)
        return place(bpy.data.objects.new(self.name, data), Vector(pivot), parent)


class Surface:
    """Finds points on a finished mesh, so that details sit exactly on it."""

    def __init__(self, thing):
        self.offset = world_position(thing)
        mesh = thing.data
        self.tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [p.vertices for p in mesh.polygons])

    def hit(self, start, target):
        start, target = Vector(start), Vector(target)
        point, normal, _, _ = self.tree.ray_cast(start - self.offset, (target - start).normalized())
        if point is None:
            raise ValueError(f"nothing between {tuple(start)} and {tuple(target)}")
        return point + self.offset, normal


def _baked(thing):
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    return bpy.data.meshes.new_from_object(thing.evaluated_get(graph))


def place(thing, position, parent=None):
    """Links an object at a world position, optionally under a parent that is not rotated or scaled."""
    bpy.context.scene.collection.objects.link(thing)
    thing.location = position
    if parent:
        thing.parent = parent
        thing.location = Vector(position) - world_position(parent)
    return thing


def world_position(thing):
    total = Vector(thing.location)
    while thing.parent:
        thing = thing.parent
        total += thing.location
    return total


def empty(name, position=(0, 0, 0), parent=None):
    return place(bpy.data.objects.new(name, None), Vector(position), parent)
