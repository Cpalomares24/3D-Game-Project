"""
Builds the Bone Raider, a hunched skeleton with an oversized skull and a bone sword.
The bones are low poly, the hand-painted look (dark creases, worn edges) comes from
the material and is baked into a texture by export_skeleton.py.

Run from the project root:
    blender --background --factory-startup --python Tools/Blender/build_skeleton.py

Output:
    Tools/Blender/Skeleton.blend   (model + materials, no lights or camera)

Faces -Y (Unity +Z), stands on z = 0, in metres, about 1.65 m tall.
Every part stores the rig bone it follows in a "bone" property.
"""

import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

BLEND_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Skeleton.blend")

# joints for the left side (+X), also used by the rig
SHOULDER, ELBOW, WRIST = (0.21, 0.0, 0.98), (0.36, 0.07, 0.77), (0.38, -0.1, 0.58)
HIP, KNEE, ANKLE = (0.1, 0.09, 0.58), (0.23, -0.07, 0.35), (0.25, 0.07, 0.08)
PELVIS, CHEST, NECK, JAW = (0, 0.1, 0.62), (0, 0.06, 0.8), (0, -0.04, 1.02), (0, -0.2, 1.1)
SKULL = Vector((0, -0.25, 1.36))


def side_point(co, side):
    return Vector((co[0] * side, co[1], co[2]))


# ---------------------------------------------------------------- materials

def bone_material(name, light, dark, crease):
    """Cream bone with brown painted into every crease (ambient occlusion picks them out)."""
    mat = bpy.data.materials.new(name)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.8

    def occlusion(distance):
        n = nodes.new("ShaderNodeAmbientOcclusion")
        n.samples = 16
        n.inputs["Distance"].default_value = distance
        return n.outputs["AO"]

    def ramp(source, *stops):
        n = nodes.new("ShaderNodeValToRGB")
        for element, (position, color) in zip(n.color_ramp.elements, stops):
            element.position, element.color = position, (*color, 1)
        links.new(source, n.inputs["Fac"])
        return n.outputs["Color"]

    def multiply(a, b):
        n = nodes.new("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", "MULTIPLY"
        n.inputs["Factor"].default_value = 1
        links.new(a, n.inputs["A"])
        links.new(b, n.inputs["B"])
        return n.outputs["Result"]

    shade = ramp(occlusion(0.25), (0.25, dark), (0.9, light))
    lines = ramp(occlusion(0.035), (0.42, crease), (0.75, (1, 1, 1)))
    blotches = nodes.new("ShaderNodeTexNoise")
    blotches.inputs["Scale"].default_value = 7
    worn = ramp(blotches.outputs["Fac"], (0.35, (0.8, 0.74, 0.62)), (0.6, (1, 1, 1)))
    links.new(multiply(multiply(shade, lines), worn), bsdf.inputs["Base Color"])
    return mat


def plain_material(name, color):
    mat = bpy.data.materials.new(name)
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.9
    return mat


# ---------------------------------------------------------------- shapes

def add_mesh(name, verts, faces, mat, bone, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.materials.append(mat)
    for p in mesh.polygons:
        p.use_smooth = smooth
    obj = bpy.data.objects.new(name, mesh)
    obj["bone"] = bone
    bpy.context.collection.objects.link(obj)
    return obj


def tube(name, points, sizes, mat, bone, sides=7, across=(1, 0, 0), smooth=True):
    """Sweeps a ring along points. sizes are radii, or (width, height) pairs where width
    runs along the `across` direction."""
    points = [Vector(p) for p in points]
    verts, faces = [], []
    for i, (p, size) in enumerate(zip(points, sizes)):
        w, h = size if isinstance(size, tuple) else (size, size)
        along = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        u = Vector(across)
        u = u - along * u.dot(along)
        u = u.normalized() if u.length > 0.05 else along.orthogonal().normalized()
        v = along.cross(u)
        for k in range(sides):
            a = 2 * math.pi * (k + 0.5) / sides
            verts.append(p + u * math.cos(a) * w + v * math.sin(a) * h)
    for i in range(len(points) - 1):
        for k in range(sides):
            n = (k + 1) % sides
            faces.append((i * sides + k, i * sides + n, (i + 1) * sides + n, (i + 1) * sides + k))
    faces.append(tuple(reversed(range(sides))))
    faces.append(tuple(range(len(verts) - sides, len(verts))))
    return add_mesh(name, verts, faces, mat, bone, smooth)


def long_bone(name, a, b, r, mat, bone):
    """Classic cartoon bone: thin in the middle, knobbly at both ends."""
    a, b = Vector(a), Vector(b)
    profile = ((-0.04, 0.6), (0.02, 1.35), (0.1, 1.4), (0.2, 0.85), (0.5, 0.62),
               (0.8, 0.85), (0.9, 1.4), (0.98, 1.35), (1.04, 0.6))
    tube(name, [a.lerp(b, t) for t, _ in profile], [r * s for _, s in profile], mat, bone)


def block(name, location, size, mat, bone, taper=1.0, rotation=None):
    """A box with slightly cut corners, used for fingers, toes and teeth."""
    x, y, z = (s / 2 for s in size)
    turn = rotation or Matrix.Identity(3)
    rings = ((-1, 0.75), (-0.6, 1), (0.6, taper), (1, 0.75 * taper))
    verts = []
    for height, s in rings:
        for cx, cy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            verts.append(Vector(location) + turn @ Vector((cx * x * s, cy * y * s, height * z)))
    faces = [(3, 2, 1, 0), (12, 13, 14, 15)]
    for i in range(3):
        for k in range(4):
            n = (k + 1) % 4
            faces.append((i * 4 + k, i * 4 + n, i * 4 + 4 + n, i * 4 + 4 + k))
    return add_mesh(name, verts, faces, mat, bone)


# ---------------------------------------------------------------- body parts

def solid(kind, location, scale, rotation=(0, 0, 0)):
    if kind == "ball":
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=1, location=location)
    elif kind == "box":
        bpy.ops.mesh.primitive_cube_add(size=2, location=location)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=1, radius2=0.35, depth=2, location=location)
    obj = bpy.context.active_object
    obj.scale, obj.rotation_euler = scale, rotation
    return obj


def apply_modifier(obj, kind, **settings):
    mod = obj.modifiers.new(kind, kind)
    for key, value in settings.items():
        setattr(mod, key, value)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def build_skull(mats):
    c = SKULL
    parts = [
        solid("ball", c + Vector((0, 0.02, 0.05)), (0.31, 0.32, 0.33)),                       # cranium
        solid("box", c + Vector((0, -0.15, -0.0)), (0.235, 0.135, 0.15), (-0.05, 0, 0)),        # brow and face
        solid("box", c + Vector((0, -0.18, -0.2)), (0.14, 0.11, 0.075), (0.1, 0, 0)),         # upper jaw
    ]
    for side in (1, -1):   # cheekbones that flare out at the bottom corners
        parts.append(solid("box", c + Vector((0.2 * side, -0.17, -0.125)), (0.085, 0.1, 0.045), (0.1, 0.5 * side, 0)))
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    skull = bpy.context.active_object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    apply_modifier(skull, "REMESH", mode="VOXEL", voxel_size=0.014)
    apply_modifier(skull, "SMOOTH", factor=0.5, iterations=14)

    # sockets tilt inward at the top, which gives it an angry brow
    sockets = [(c + Vector((0.118 * s, -0.31, 0.0)), (0.084, 0.15, 0.112), 0.3 * s) for s in (1, -1)]
    cutters = [solid("ball", at, size, (0, tilt, 0)) for at, size, tilt in sockets]
    cutters.append(solid("cone", c + Vector((0, -0.31, -0.135)), (0.038, 0.034, 0.1), (math.radians(90), 0, 0)))
    for cutter in cutters:
        apply_modifier(skull, "BOOLEAN", operation="DIFFERENCE", solver="EXACT", object=cutter)
        bpy.data.objects.remove(cutter)
    apply_modifier(skull, "DECIMATE", ratio=min(1, 900 / len(skull.data.polygons)))

    skull.name = "Skull"
    skull["bone"] = "Head"
    skull.data.materials.clear()
    skull.data.materials.append(mats["bone"])
    skull.data.materials.append(mats["hollow"])
    skull.data.shade_smooth()
    # anything on the inside wall of a socket is painted dark
    for p in skull.data.polygons:
        for at, size, tilt in sockets:
            d = Matrix.Rotation(-tilt, 3, "Y") @ (p.center - at)
            inside = sum((d[i] / size[i]) ** 2 for i in range(3)) ** 0.5
            if inside < 1.04 and d.y > 0.015:
                p.material_index = 1
        d = p.center - (c + Vector((0, -0.31, -0.135)))
        if abs(d.x) < 0.04 and -0.04 < d.z < 0.045 and 0.02 < d.y < 0.12 and p.normal.y > -0.6:
            p.material_index = 1

    # cracks and pits, projected onto the surface
    scratches = [
        [(0.1, 0.24), (0.14, 0.25), (0.165, 0.225)], [(0.13, 0.2), (0.165, 0.2), (0.18, 0.175)],
        [(-0.2, 0.17), (-0.205, 0.145)], [(-0.175, 0.2), (-0.18, 0.18)], [(-0.22, 0.12), (-0.222, 0.1)],
        [(-0.05, 0.3), (-0.02, 0.26), (-0.035, 0.22), (0.0, 0.19)],
        [(0.19, -0.14), (0.188, -0.16)], [(-0.17, -0.15), (-0.168, -0.17)], [(-0.2, -0.14), (-0.198, -0.16)],
    ]
    for i, line in enumerate(scratches):
        points = []
        for x, z in line:
            hit, at, _, _ = skull.ray_cast(c + Vector((x, -1, z)), Vector((0, 1, 0)))
            if hit:
                points.append(at)
        if len(points) == len(line):
            widths = [0.006] * len(points)
            widths[0] = widths[-1] = 0.003
            tube(f"Scratch{i}", points, widths, mats["ink"], "Head", sides=4)


def build_jaw(mats):
    bone = mats["bone"]
    c = SKULL
    chin = [(0.185, -0.14, -0.2), (0.175, -0.2, -0.31), (0.12, -0.3, -0.345), (0, -0.345, -0.355)]
    arch = [c + Vector(p) for p in chin] + [c + Vector((-x, y, z)) for x, y, z in reversed(chin[:-1])]
    tube("Jawbone", arch, [(0.016, 0.03), (0.022, 0.036), (0.026, 0.036), (0.03, 0.038),
                           (0.026, 0.036), (0.022, 0.036), (0.016, 0.03)], bone, "Jaw", sides=6, across=(0, 1, 0))
    for k in range(6):
        x = (k - 2.5) * 0.04
        bend = (x / 0.1) ** 2 * 0.035
        block(f"UpperTooth{k}", c + Vector((x, -0.285 + bend, -0.272)), (0.036, 0.034, 0.05), mats["tooth"], "Head")
        block(f"LowerTooth{k}", c + Vector((x, -0.3 + bend * 1.2, -0.315)), (0.035, 0.03, 0.045), mats["tooth"], "Jaw")


def build_torso(mats):
    bone = mats["bone"]
    # spine: one chunky block per vertebra
    path = [Vector(PELVIS), Vector((0, 0.12, 0.72)), Vector(CHEST) + Vector((0, 0.06, 0.03)),
            Vector((0, 0.07, 0.93)), Vector(NECK), Vector((0, -0.12, 1.1))]
    for i in range(11):
        t = i / 10 * (len(path) - 1)
        k = min(int(t), len(path) - 2)
        p = path[k].lerp(path[k + 1], t - k)
        along = (path[k + 1] - path[k]).to_track_quat("Z", "Y").to_matrix()
        part = "Hips" if i < 3 else "Chest" if i < 9 else "Neck"
        block(f"Vertebra{i}", p, (0.07, 0.06, 0.048), bone, part, rotation=along)

    # ribs curl round from the spine to the breastbone
    for i in range(4):
        z, width, depth = 0.96 - i * 0.065, 0.15 + 0.012 * i - 0.014 * max(0, i - 2) * 2, 0.17 - 0.012 * i
        for side in (1, -1):
            points = []
            for k in range(7):
                a = math.radians(90 - k * 28)
                points.append(Vector((side * (width * math.cos(a) + 0.012), 0.07 - depth * 0.55 + depth * 0.62 * math.sin(a) - 0.01,
                                      z - 0.05 * k / 6)))
            tube(f"Rib{i}.{side}", points, [(0.012, 0.018)] * 7, bone, "Chest", sides=5, across=(0, 1, 0))
    tube("Breastbone", [(0, -0.12, 0.93), (0, -0.125, 0.85), (0, -0.115, 0.74)],
         [(0.032, 0.014), (0.026, 0.013), (0.015, 0.01)], bone, "Chest", sides=6)

    for side in (1, -1):
        def m(*co):
            return side_point(co, side)

        tube(f"Collarbone.{side}", [m(0.01, -0.1, 0.97), m(0.11, -0.09, 1.0), m(0.21, -0.01, 1.0)],
             [0.015, 0.013, 0.02], bone, "Chest", sides=6)
        tube(f"Shoulderblade.{side}", [m(0.2, 0.04, 1.0), m(0.13, 0.12, 0.93), m(0.09, 0.14, 0.82)],
             [(0.03, 0.012), (0.055, 0.014), (0.015, 0.01)], bone, "Chest", sides=6)
        # flared hip bones
        tube(f"Hipbone.{side}", [m(0.015, 0.13, 0.6), m(0.09, 0.12, 0.66), m(0.14, 0.03, 0.67), m(0.11, -0.02, 0.61),
                                 m(0.05, -0.01, 0.55), m(0.0, 0.0, 0.54)],
             [(0.035, 0.03), (0.05, 0.026), (0.045, 0.026), (0.035, 0.028), (0.028, 0.024), (0.024, 0.022)],
             bone, "Hips", sides=6, across=(0, 0, 1))


def build_limbs(mats):
    bone = mats["bone"]
    for side, tag in ((1, "L"), (-1, "R")):
        def m(co, offset=(0, 0, 0)):
            return side_point(co, side) + Vector((offset[0] * side, offset[1], offset[2]))

        long_bone("UpperArm." + tag, m(SHOULDER), m(ELBOW), 0.027, bone, "Arm." + tag)
        for dx, r in ((0.014, 0.018), (-0.014, 0.015)):
            long_bone("Forearm." + tag, m(ELBOW, (dx, 0, 0)), m(WRIST, (dx, 0, 0.02)), r, bone, "Forearm." + tag)
        long_bone("Thigh." + tag, m(HIP), m(KNEE), 0.032, bone, "Thigh." + tag)
        long_bone("Shin." + tag, m(KNEE), m(ANKLE), 0.028, bone, "Shin." + tag)
        block("Kneecap." + tag, m(KNEE, (0, -0.045, 0.005)), (0.05, 0.03, 0.06), bone, "Shin." + tag)

        # closed fist: palm, two rows of knuckles and a thumb
        fist = m(WRIST, (0, -0.035, -0.05))
        block("Palm." + tag, fist + Vector((0, 0.015, 0)), (0.07, 0.07, 0.1), bone, "Hand." + tag)
        for k in range(4):
            z = 0.042 - k * 0.028
            block(f"Knuckle{k}." + tag, fist + Vector((0.03 * side, -0.035, z)), (0.045, 0.045, 0.025), bone, "Hand." + tag)
            block(f"Finger{k}." + tag, fist + Vector((-0.018 * side, -0.042, z)), (0.042, 0.04, 0.025), bone, "Hand." + tag)
        block("Thumb." + tag, fist + Vector((-0.03 * side, 0.0, 0.062)), (0.03, 0.065, 0.03), bone, "Hand." + tag)

        # big flat feet
        foot = m(ANKLE)
        block("Heel." + tag, foot + Vector((0, 0.02, -0.045)), (0.08, 0.09, 0.07), bone, "Foot." + tag)
        for k in range(4):
            x = (k - 1.5) * 0.034
            block(f"Instep{k}." + tag, foot + Vector((x * 0.85, -0.06, -0.045)), (0.03, 0.09, 0.055), bone, "Foot." + tag)
            block(f"Toe{k}." + tag, foot + Vector((x * 1.15, -0.145 + abs(k - 1.5) * 0.012, -0.058)), (0.034, 0.07, 0.042),
                  bone, "Foot." + tag)


def build_sword(mats):
    """A curved blade carved from one big bone, held in the right fist, pointing down and forward."""
    grip = side_point(WRIST, -1) + Vector((0, -0.055, -0.05))
    down = Vector((0.1, -0.5, -0.62)).normalized()
    curve = Vector((0, 1, -0.8)).normalized()
    points, sizes = [], []
    for t, width, bend in ((-0.16, 0.02, 0), (-0.145, 0.034, 0), (-0.11, 0.03, 0), (-0.07, 0.019, 0), (0.07, 0.02, 0),
                           (0.1, 0.038, 0), (0.22, 0.044, 0.018), (0.36, 0.05, 0.03), (0.5, 0.042, 0.028), (0.62, 0.004, -0.005)):
        points.append(grip + down * t + curve * bend)
        sizes.append((width if t < 0.08 else 0.016, width))
    sizes[-1] = (0.003, 0.004)
    tube("Sword", points, sizes, mats["blade"], "Hand.R", sides=6, across=(0.75, -0.66, 0), smooth=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cream, tan, brown = (0.82, 0.74, 0.56), (0.42, 0.31, 0.17), (0.16, 0.05, 0.03)
    mats = {
        "bone": bone_material("Skeleton_Bone", cream, tan, brown),
        "tooth": bone_material("Skeleton_Tooth", (0.88, 0.82, 0.66), tan, (0.07, 0.03, 0.03)),
        "blade": bone_material("Skeleton_Blade", (0.74, 0.68, 0.52), tan, brown),
        "hollow": plain_material("Skeleton_Hollow", (0.022, 0.012, 0.012)),
        "ink": plain_material("Skeleton_Ink", (0.2, 0.09, 0.05)),
    }
    build_skull(mats)
    build_jaw(mats)
    build_torso(mats)
    build_limbs(mats)
    build_sword(mats)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True)
    print("SKELETON_OK parts=%d tris=%d" % (len(bpy.data.objects), sum(
        len(p.vertices) - 2 for o in bpy.data.objects for p in o.data.polygons)))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
