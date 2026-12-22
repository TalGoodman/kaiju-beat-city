"""Small modelling toolkit: palette, materials and a mesh builder. Used by build_art.py."""
import math

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

# The one fixed palette. Lime always means danger.
PALETTE = {
    "Night": "120B2E",
    "Street": "1A1442",
    "Pavement": "3A2F7D",
    "WallBlue": "2E2A86",
    "WallViolet": "44309A",
    "WallPlum": "63309C",
    "Trim": "1A1140",
    "Roof": "7B3FB5",
    "WindowOff": "1B1650",
    "Skin": "FF6A32",
    "SkinDark": "C93A2B",
    "Cream": "FFE2B8",
    "Cabinet": "2B1B40",
    "Cone": "160D26",
    "Steel": "7C82B8",
    "SteelDark": "34365F",
    "Leaf": "1F9C8A",
    "Gold": "FFC24D",
}
GLOW = {
    "WindowAmber": ("FFAE4A", 0.95),
    "WindowPink": ("F0458F", 0.8),
    "WindowCyan": ("38C6E0", 0.8),
    "NeonPink": ("FF3D8B", 2.6),
    "NeonCyan": ("2EE6E0", 2.2),
    "NeonAmber": ("FFA01E", 2.2),
    "Danger": ("B8F52E", 2.6),
    "Eye": ("FFF0B0", 0.9),
}


def linear(hex_color):
    values = [int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in values] + [1.0]


def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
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
        if name == "Gold":
            shader.inputs["Metallic"].default_value = 0.8
            shader.inputs["Roughness"].default_value = 0.3
    created.diffuse_color = shader.inputs["Base Color"].default_value
    return created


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
        temporary = bpy.data.meshes.new("temporary")
        shape.to_mesh(temporary)
        shape.free()
        self.mesh.from_mesh(temporary)
        bpy.data.meshes.remove(temporary)
        return self

    def box(self, at, size, mat, bevel=0.0, rot=None, taper=1.0):
        shape = bmesh.new()
        bmesh.ops.create_cube(shape, size=1)
        for v in shape.verts:
            k = taper if v.co.z > 0 else 1.0
            v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
        if bevel:
            bmesh.ops.bevel(shape, geom=shape.edges[:], offset=bevel, segments=2, profile=0.5, affect="EDGES")
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, False)

    def ball(self, at, radii, mat, rot=None, detail=24):
        shape = bmesh.new()
        bmesh.ops.create_uvsphere(shape, u_segments=detail, v_segments=detail // 2, radius=1)
        if not hasattr(radii, "__len__"):
            radii = (radii,) * 3
        return self._add(shape, Matrix.Translation(at) @ (rot or Matrix()) @ Matrix.Diagonal((*radii, 1)), mat, True)

    def tube(self, at, bottom, top, height, mat, rot=None, sides=24, smooth=True):
        """A cylinder or cone centred on its own middle."""
        shape = bmesh.new()
        bmesh.ops.create_cone(shape, cap_ends=True, segments=sides, radius1=bottom, radius2=max(top, 0.001), depth=height)
        self._add(shape, Matrix.Translation(at) @ (rot or Matrix()), mat, smooth)
        if smooth:
            self.mesh.faces.ensure_lookup_table()
            for face in self.mesh.faces[-(sides + 2):]:
                face.smooth = len(face.verts) <= 4
        return self

    def ring(self, at, radius, thickness, mat, rot=None, sides=32, tube_sides=10):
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
        bmesh.ops.bevel(shape, geom=shape.edges[:], offset=0.12, segments=2, profile=0.5, affect="EDGES")
        return self._add(shape, Matrix.Translation(at), mat, False)

    def text(self, words, at, size, mat, rot=None, depth=0.08, stacked=False):
        curve = bpy.data.curves.new("words", "FONT")
        curve.body = "\n".join(words) if stacked else words
        curve.size = size
        curve.extrude = depth
        curve.resolution_u = 2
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

    def finish(self, pivot=(0, 0, 0), parent=None):
        pivot = Vector(pivot)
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
