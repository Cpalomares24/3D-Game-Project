"""
Builds the Cinder Wyrm dragon model in Blender.

The body, legs, neck, tail, wing arms and horns are drawn as a stick skeleton
of vertices and edges, then Blender's Skin modifier wraps them in a tube and
Subdivision smooths it into an organic shape. Wing membranes are flat meshes
stretched between the wing fingers.

Run from the project root:
    blender --background --factory-startup --python Tools/Blender/build_dragon.py

Output:
    Tools/Blender/Dragon.blend   (model + materials, no lights or camera)

The dragon faces -Y (Unity +Z), stands on z = 0, about 9 units tall with wings up.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLEND_PATH = os.path.join(ROOT, "Tools", "Blender", "Dragon.blend")


# ---------------------------------------------------------------- materials

def node(nodes, kind, x, y, **inputs):
    n = nodes.new(kind)
    n.location = (x, y)
    for key, value in inputs.items():
        n.inputs[key].default_value = value
    return n


def scale_material():
    """Dark scales with a bumpy scale pattern and glowing lava cracks between them."""
    mat = bpy.data.materials.new("Dragon_Scales")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    out = nodes["Material Output"]

    coords = node(nodes, "ShaderNodeTexCoord", -1400, 0)

    # scale bumps
    scales = node(nodes, "ShaderNodeTexVoronoi", -1100, 200, Scale=9.0)
    links.new(coords.outputs["Object"], scales.inputs["Vector"])
    bump = node(nodes, "ShaderNodeBump", -300, -300, Strength=0.6, Distance=0.05)
    links.new(scales.outputs["Distance"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    # lava cracks: distance to the edge of bigger cells, plus noise so they break up
    cracks = nodes.new("ShaderNodeTexVoronoi")
    cracks.location = (-1100, -100)
    cracks.feature = "DISTANCE_TO_EDGE"
    cracks.inputs["Scale"].default_value = 2.2
    links.new(coords.outputs["Object"], cracks.inputs["Vector"])
    crack_ramp = nodes.new("ShaderNodeValToRGB")
    crack_ramp.location = (-850, -100)
    crack_ramp.color_ramp.elements[0].position = 0.0
    crack_ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
    crack_ramp.color_ramp.elements[1].position = 0.022
    crack_ramp.color_ramp.elements[1].color = (0, 0, 0, 1)
    links.new(cracks.outputs["Distance"], crack_ramp.inputs["Fac"])

    noise = node(nodes, "ShaderNodeTexNoise", -1100, -400, Scale=1.5, Detail=4.0)
    links.new(coords.outputs["Object"], noise.inputs["Vector"])
    noise_ramp = nodes.new("ShaderNodeValToRGB")
    noise_ramp.location = (-850, -400)
    noise_ramp.color_ramp.elements[0].position = 0.55
    noise_ramp.color_ramp.elements[1].position = 0.68
    links.new(noise.outputs["Fac"], noise_ramp.inputs["Fac"])

    crack_mask = node(nodes, "ShaderNodeMath", -550, -200)
    crack_mask.operation = "MULTIPLY"
    links.new(crack_ramp.outputs["Color"], crack_mask.inputs[0])
    links.new(noise_ramp.outputs["Color"], crack_mask.inputs[1])

    # underside is a warmer bronze, top is near black
    sep = nodes.new("ShaderNodeSeparateXYZ")
    sep.location = (-1100, 500)
    geo = node(nodes, "ShaderNodeNewGeometry", -1400, 500)
    links.new(geo.outputs["Normal"], sep.inputs["Vector"])
    belly_ramp = nodes.new("ShaderNodeValToRGB")
    belly_ramp.location = (-850, 500)
    belly_ramp.color_ramp.elements[0].position = 0.0
    belly_ramp.color_ramp.elements[0].color = (0.16, 0.07, 0.03, 1)
    belly_ramp.color_ramp.elements[1].position = 0.55
    belly_ramp.color_ramp.elements[1].color = (0.018, 0.016, 0.02, 1)
    map_range = node(nodes, "ShaderNodeMapRange", -1000, 650)
    map_range.inputs["From Min"].default_value = -1.0
    links.new(sep.outputs["Z"], map_range.inputs["Value"])
    links.new(map_range.outputs["Result"], belly_ramp.inputs["Fac"])

    # scale tint variation
    tint = node(nodes, "ShaderNodeMix", -500, 400)
    tint.data_type = "RGBA"
    tint.blend_type = "MULTIPLY"
    tint.inputs["Factor"].default_value = 0.35
    links.new(belly_ramp.outputs["Color"], tint.inputs["A"])
    links.new(scales.outputs["Color"], tint.inputs["B"])
    links.new(tint.outputs["Result"], bsdf.inputs["Base Color"])

    bsdf.inputs["Metallic"].default_value = 0.25
    bsdf.inputs["Roughness"].default_value = 0.38
    bsdf.inputs["Coat Weight"].default_value = 0.3
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.28, 0.03, 1)
    strength = node(nodes, "ShaderNodeMath", -300, -100)
    strength.operation = "MULTIPLY"
    strength.inputs[1].default_value = 14.0
    links.new(crack_mask.outputs["Value"], strength.inputs[0])
    links.new(strength.outputs["Value"], bsdf.inputs["Emission Strength"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def membrane_material():
    """Leathery wing skin that glows red when light shines through it."""
    mat = bpy.data.materials.new("Dragon_Membrane")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    out = nodes["Material Output"]
    bsdf.inputs["Base Color"].default_value = (0.09, 0.02, 0.015, 1)
    bsdf.inputs["Roughness"].default_value = 0.55

    veins = node(nodes, "ShaderNodeTexNoise", -900, -200, Scale=6.0, Detail=8.0)
    bump = node(nodes, "ShaderNodeBump", -600, -200, Strength=0.25)
    links.new(veins.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    # branching veins: dark lines that block some of the light coming through
    coords = node(nodes, "ShaderNodeTexCoord", -1300, -500)
    warp = node(nodes, "ShaderNodeTexNoise", -1100, -650, Scale=1.2, Detail=2.0)
    links.new(coords.outputs["Object"], warp.inputs["Vector"])
    warped = node(nodes, "ShaderNodeMix", -900, -500)
    warped.data_type = "VECTOR"
    warped.inputs["Factor"].default_value = 0.6
    links.new(coords.outputs["Object"], warped.inputs[4])
    links.new(warp.outputs["Color"], warped.inputs[5])
    veins_cells = nodes.new("ShaderNodeTexVoronoi")
    veins_cells.location = (-700, -500)
    veins_cells.feature = "DISTANCE_TO_EDGE"
    veins_cells.inputs["Scale"].default_value = 0.9
    links.new(warped.outputs[1], veins_cells.inputs["Vector"])
    vein_ramp = nodes.new("ShaderNodeValToRGB")
    vein_ramp.location = (-500, -500)
    vein_ramp.color_ramp.elements[0].position = 0.0
    vein_ramp.color_ramp.elements[0].color = (0.3, 0.045, 0.015, 1)
    vein_ramp.color_ramp.elements[1].position = 0.012
    vein_ramp.color_ramp.elements[1].color = (0.9, 0.16, 0.03, 1)
    links.new(veins_cells.outputs["Distance"], vein_ramp.inputs["Fac"])

    translucent = nodes.new("ShaderNodeBsdfTranslucent")
    translucent.location = (-300, -300)
    links.new(vein_ramp.outputs["Color"], translucent.inputs["Color"])
    mix = nodes.new("ShaderNodeMixShader")
    mix.location = (200, 0)
    mix.inputs["Fac"].default_value = 0.55
    links.new(bsdf.outputs["BSDF"], mix.inputs[1])
    links.new(translucent.outputs["BSDF"], mix.inputs[2])
    links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat


def horn_material():
    """Dark bone that fades to a pale, worn tip."""
    mat = bpy.data.materials.new("Dragon_Horn")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.6
    # Object space Z doesn't follow each horn, so use a noisy streak pattern instead
    coords = node(nodes, "ShaderNodeTexCoord", -900, 0)
    streaks = node(nodes, "ShaderNodeTexWave", -650, 0, Scale=3.0, Distortion=4.0)
    links.new(coords.outputs["Object"], streaks.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.location = (-400, 0)
    ramp.color_ramp.elements[0].color = (0.018, 0.014, 0.012, 1)
    ramp.color_ramp.elements[1].color = (0.07, 0.055, 0.04, 1)
    links.new(streaks.outputs["Fac"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def simple_material(name, color, roughness=0.5, metallic=0.0, emission=None, strength=0.0):
    mat = bpy.data.materials.new(name)
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1)
        bsdf.inputs["Emission Strength"].default_value = strength
    return mat


# ---------------------------------------------------------------- skin-modifier skeleton

class Skeleton:
    """Collects vertices (with radii) and edges, then builds one skinned mesh."""

    def __init__(self):
        self.verts, self.radii, self.edges = [], [], []

    def point(self, co, r):
        self.verts.append(Vector(co))
        self.radii.append(r if isinstance(r, tuple) else (r, r))
        return len(self.verts) - 1

    def chain(self, points, start=None):
        """points: list of (co, radius). Connects them in order, optionally to an existing vertex."""
        ids = [self.point(co, r) for co, r in points]
        prev = start
        for i in ids:
            if prev is not None:
                self.edges.append((prev, i))
            prev = i
        return ids

    def build(self, name, material, subdiv=2):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([tuple(v) for v in self.verts], self.edges, [])
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        skin = obj.modifiers.new("Skin", "SKIN")
        skin.use_smooth_shade = True
        for i, r in enumerate(self.radii):
            obj.data.skin_vertices[0].data[i].radius = r
        obj.data.skin_vertices[0].data[0].use_root = True
        sub = obj.modifiers.new("Subdivision", "SUBSURF")
        sub.levels = 1
        sub.render_levels = subdiv
        obj.data.materials.append(material)
        return obj

    def add_scale_bumps(self, obj, strength=0.035):
        """Pushes the surface out in little cells so the scales are real geometry, not just shading."""
        tex = bpy.data.textures.new(obj.name + "_Scales", "VORONOI")
        tex.noise_scale = 0.11
        tex.distance_metric = "DISTANCE"
        disp = obj.modifiers.new("ScaleBumps", "DISPLACE")
        disp.texture = tex
        disp.texture_coords = "OBJECT"
        disp.strength = strength
        disp.mid_level = 0.5


def mirror_x(co):
    return (-co[0], co[1], co[2])


def build_body(mats):
    s = Skeleton()

    # spine from tail tip to snout
    tail = s.chain([
        ((0.0, 15.5, 0.35), 0.06), ((0.0, 13.5, 0.45), 0.16), ((0.4, 11.5, 0.7), 0.28),
        ((0.6, 9.5, 1.1), 0.42), ((0.4, 7.5, 1.7), 0.6), ((0.0, 5.6, 2.4), 0.85),
        ((0.0, 4.0, 3.0), (1.15, 1.05)),
    ])
    body = s.chain([
        ((0.0, 2.6, 3.35), (1.45, 1.3)), ((0.0, 1.0, 3.55), (1.7, 1.55)),
        ((0.0, -0.6, 3.6), (1.75, 1.65)), ((0.0, -1.9, 3.6), (1.45, 1.5)),
    ], start=tail[-1])
    neck = s.chain([
        ((0.0, -2.9, 4.4), (1.3, 1.35)), ((0.0, -3.4, 5.3), (1.12, 1.18)),
        ((0.0, -3.5, 6.2), (0.98, 1.02)), ((0.0, -3.8, 7.05), (0.86, 0.9)),
        ((0.0, -4.4, 7.85), (0.76, 0.8)),
    ], start=body[-1])
    # skull and upper snout, angled a little downward
    s.chain([
        ((0.0, -5.3, 8.25), (0.88, 0.74)), ((0.0, -6.2, 8.1), (0.64, 0.52)),
        ((0.0, -7.05, 7.85), (0.46, 0.36)), ((0.0, -7.65, 7.65), (0.3, 0.22)),
    ], start=neck[-1])
    # lower jaw, hanging open for a roar
    s.chain([
        ((0.0, -5.1, 7.85), (0.62, 0.44)), ((0.0, -6.0, 7.3), (0.48, 0.3)),
        ((0.0, -6.8, 6.9), (0.34, 0.2)), ((0.0, -7.3, 6.7), (0.2, 0.13)),
    ], start=neck[-1])

    # legs: shoulder/hip, elbow/knee, wrist/ankle, foot
    for side in (1, -1):
        def m(co):
            return (co[0] * side, co[1], co[2])

        front = s.chain([
            (m((1.25, -1.7, 3.0)), 0.7), (m((1.75, -2.4, 1.85)), 0.5),
            (m((1.6, -2.1, 0.6)), 0.34), (m((1.65, -2.8, 0.22)), (0.4, 0.2)),
        ], start=body[-1])
        hind = s.chain([
            (m((1.35, 2.8, 2.9)), 0.95), (m((1.95, 1.7, 1.7)), 0.62),
            (m((1.85, 3.2, 0.75)), 0.38), (m((1.85, 2.3, 0.22)), (0.45, 0.22)),
        ], start=body[0])
        # wing arm: shoulder, elbow, wrist, then four fingers
        wing = s.chain([
            (m((1.0, -1.2, 4.6)), 0.45), (m((3.6, -0.6, 6.9)), 0.26), (m((6.6, 0.6, 8.6)), 0.18),
        ], start=body[-2])
        for tip in ((11.8, 1.0, 7.4), (11.0, 4.0, 5.4), (8.8, 6.3, 3.9), (5.6, 6.0, 3.6)):
            mid = Vector(m((6.6, 0.6, 8.6))).lerp(Vector(m(tip)), 0.55)
            s.chain([(tuple(mid), 0.1), (m(tip), 0.035)], start=wing[-1])

    obj = s.build("DragonBody", mats["scales"], subdiv=3)
    s.add_scale_bumps(obj)
    return obj, {"neck": [s.verts[i] for i in neck], "neck_r": [s.radii[i] for i in neck],
                 "body": [s.verts[i] for i in body], "body_r": [s.radii[i] for i in body]}


def build_membranes(mats):
    """One membrane per wing: fans between the fingers with a scalloped trailing edge."""
    objs = []
    for side in (1, -1):
        def m(co):
            return Vector((co[0] * side, co[1], co[2]))

        shoulder, elbow, wrist = m((1.0, -1.2, 4.6)), m((3.6, -0.6, 6.9)), m((6.6, 0.6, 8.6))
        tips = [m(t) for t in ((11.8, 1.0, 7.4), (11.0, 4.0, 5.4), (8.8, 6.3, 3.9), (5.6, 6.0, 3.6))]
        body_attach = m((1.0, 2.2, 3.9))

        verts = [shoulder, elbow, wrist] + tips + [body_attach]
        faces = []
        # scallops: a point between each pair of finger tips pulled toward the wrist
        edge_ids = []
        for a, b in zip(tips, tips[1:] + [body_attach]):
            mid = a.lerp(b, 0.5).lerp(wrist, 0.18)
            verts.append(mid)
            edge_ids.append(len(verts) - 1)

        W = 2
        T = [3, 4, 5, 6]
        B = 7
        S = edge_ids
        faces.append((0, 1, W))                       # inner arm web
        faces.append((W, T[0], S[0], T[1]))
        faces.append((W, T[1], S[1], T[2]))
        faces.append((W, T[2], S[2], T[3]))
        faces.append((W, T[3], S[3], B))
        faces.append((0, W, B))                       # web back to the body

        mesh = bpy.data.meshes.new("Membrane")
        mesh.from_pydata([tuple(v) for v in verts], [], faces)
        obj = bpy.data.objects.new("DragonWing_" + ("L" if side > 0 else "R"), mesh)
        bpy.context.collection.objects.link(obj)
        # a little sag so the skin isn't perfectly flat
        sub = obj.modifiers.new("Subdivision", "SUBSURF")
        sub.levels = 2
        sub.render_levels = 3
        sol = obj.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = 0.04
        obj.data.materials.append(mats["membrane"])
        for p in obj.data.polygons:
            p.use_smooth = True
        objs.append(obj)
    return objs


def horn(points, mat, name):
    s = Skeleton()
    s.chain(points)
    return s.build(name, mat, subdiv=2)


def build_details(mats):
    objs = []
    for side in (1, -1):
        def m(co):
            return (co[0] * side, co[1], co[2])

        # big swept-back horns
        objs.append(horn([(m((0.42, -5.2, 8.6)), 0.24), (m((0.75, -4.5, 9.3)), 0.18),
                          (m((1.0, -3.5, 9.65)), 0.11), (m((1.1, -2.6, 9.5)), 0.04)], mats["horn"], "Horn"))
        # smaller cheek horns
        objs.append(horn([(m((0.55, -5.0, 7.9)), 0.13), (m((0.95, -4.4, 8.0)), 0.07),
                          (m((1.2, -3.9, 8.2)), 0.02)], mats["horn"], "CheekHorn"))
        # glowing eye
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=0.12, location=m((0.42, -6.05, 8.38)))
        eye = bpy.context.active_object
        eye.scale = (1.0, 1.6, 0.7)
        eye.data.materials.append(mats["eye"])
        objs.append(eye)
        # teeth along both jaws
        for k in range(5):
            y = -6.0 - k * 0.32
            for z, rot in ((7.95 - k * 0.06, math.pi), (7.2 - k * 0.11, 0.0)):
                bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=0.06, radius2=0.0, depth=0.26,
                                                location=m((0.24 - k * 0.025, y, z)), rotation=(rot, 0, 0))
                tooth = bpy.context.active_object
                tooth.data.materials.append(mats["horn"])
                objs.append(tooth)
        # claws: three per foot
        for foot in ((1.65, -2.8, 0.22), (1.85, 2.3, 0.22)):
            for dx in (-0.2, 0.0, 0.2):
                bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.09, radius2=0.0, depth=0.45,
                                                location=m((foot[0] + dx, foot[1] - 0.45, 0.12)),
                                                rotation=(math.radians(-100), 0, 0))
                claw = bpy.context.active_object
                claw.data.materials.append(mats["horn"])
                objs.append(claw)

    # back spikes, biggest over the shoulders, shrinking down the tail
    spine_path = [(-4.0, 8.2, 0.12), (-3.6, 6.9, 0.16), (-3.2, 5.5, 0.2), (-2.4, 4.6, 0.26), (-1.2, 5.1, 0.34),
                  (0.0, 5.2, 0.36), (1.2, 5.05, 0.34), (2.5, 4.55, 0.3), (3.8, 3.95, 0.25),
                  (5.4, 3.3, 0.2), (7.2, 2.6, 0.16), (9.2, 1.95, 0.12), (11.2, 1.4, 0.09), (13.2, 0.95, 0.06)]
    for y, z, size in spine_path:
        size *= 1.5
        bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=size * 0.5, radius2=0.0, depth=size * 3.4,
                                        location=(0, y, z + size * 0.9), rotation=(math.radians(-28), 0, 0))
        bpy.context.active_object.scale = (0.45, 1.0, 1.0)
        spike = bpy.context.active_object
        spike.data.materials.append(mats["horn"])
        objs.append(spike)

    # spade on the tail tip
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.55, radius2=0.0, depth=1.2,
                                    location=(0, 16.1, 0.35), rotation=(math.radians(-90), 0, 0))
    spade = bpy.context.active_object
    spade.scale = (1.0, 0.25, 1.0)
    spade.data.materials.append(mats["horn"])
    objs.append(spade)

    # fire glowing in the throat
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.32, location=(0, -5.9, 7.62))
    glow = bpy.context.active_object
    glow.scale = (0.8, 1.6, 0.55)
    glow.data.materials.append(mats["fire"])
    objs.append(glow)
    return objs


def aim(obj, direction):
    """Points an object's local +Z along a direction."""
    obj.rotation_euler = Vector(direction).to_track_quat("Z", "Y").to_euler()


def build_more_details(mats, shape):
    objs = []

    def cone(location, direction, r, depth, mat, verts=8, squash=None):
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=0.0, depth=depth, location=location)
        o = bpy.context.active_object
        aim(o, direction)
        if squash:
            o.scale = squash
        o.data.materials.append(mat)
        for p in o.data.polygons:
            p.use_smooth = True
        objs.append(o)
        return o

    # armored belly plates running down the throat and chest
    path = shape["body"][::-1][:2] + shape["neck"]
    radii = shape["body_r"][::-1][:2] + shape["neck_r"]
    for i in range(len(path) - 1):
        a, b = path[i], path[i + 1]
        ra, rb = radii[i][1], radii[i + 1][1]
        tangent = (b - a).normalized()
        front = tangent.cross(Vector((1, 0, 0))).normalized()
        if front.y > 0:
            front = -front
        for t in (0.0, 0.25, 0.5, 0.75):
            c = a.lerp(b, t)
            r = ra + (rb - ra) * t
            # tilted so each plate lies on the throat and overlaps the next, like shingles
            bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=r * 0.5, depth=0.06,
                                                location=c + front * r * 0.9)
            plate = bpy.context.active_object
            aim(plate, (front + tangent * 0.45).normalized())
            plate.scale = (1.25, 0.7, 1.0)
            bev = plate.modifiers.new("Bevel", "BEVEL")
            bev.width = 0.03
            bev.segments = 2
            plate.data.materials.append(mats["plate"])
            for p in plate.data.polygons:
                p.use_smooth = True
            objs.append(plate)

    for side in (1, -1):
        def m(co):
            return Vector((co[0] * side, co[1], co[2]))

        # heavy brow ridge over each eye
        brow = Skeleton()
        brow.chain([(m((0.32, -5.45, 8.65)), 0.2), (m((0.46, -5.95, 8.58)), 0.15), (m((0.44, -6.35, 8.42)), 0.07)])
        objs.append(brow.build("Brow", mats["scales"], subdiv=2))

        # neck frill: bony spines fanning out behind the skull, with skin stretched between
        base = m((0.45, -4.75, 8.25))
        spine_tips = [m((0.95, -4.25, 8.85)), m((1.2, -4.0, 8.4)), m((1.25, -3.85, 7.9)),
                      m((1.05, -3.8, 7.4)), m((0.8, -3.9, 7.0))]
        for tip in spine_tips:
            d = tip - base
            cone(base + d * 0.5, d, 0.07, d.length * 1.05, mats["horn"])
        frill_verts = [base] + spine_tips
        frill_faces = [(0, i, i + 1) for i in range(1, len(spine_tips))]
        # pull the skin edge between spines in a little so it scallops
        mesh = bpy.data.meshes.new("Frill")
        mesh.from_pydata([tuple(v) for v in frill_verts], [], frill_faces)
        frill = bpy.data.objects.new("Frill", mesh)
        bpy.context.collection.objects.link(frill)
        frill.modifiers.new("Sub", "SUBSURF").render_levels = 3
        frill.modifiers.new("Solid", "SOLIDIFY").thickness = 0.025
        frill.data.materials.append(mats["membrane"])
        objs.append(frill)

        # nostrils and a small nose horn
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.06, location=m((0.13, -7.62, 7.84)))
        nostril = bpy.context.active_object
        nostril.scale = (1.4, 1.0, 0.7)
        nostril.data.materials.append(mats["fire"])
        objs.append(nostril)

        # row of small horns down the jaw line
        for k in range(4):
            cone(m((0.42 - k * 0.04, -5.35 - k * 0.42, 7.55 - k * 0.2)), m((0.6, 0.5, -0.4)) - m((0, 0, 0)),
                 0.06, 0.32 - k * 0.04, mats["horn"])

        # hooked thumb claw on each wing wrist
        cone(m((6.75, 0.15, 8.35)), m((0.15, -0.7, -0.5)) - m((0, 0, 0)), 0.09, 0.55, mats["horn"])

        # small spikes down each side of the tail
        tail = [(0.6, 9.5, 1.1, 0.42), (0.4, 7.5, 1.7, 0.6), (0.0, 5.6, 2.4, 0.85)]
        for x, y, z, r in tail:
            cone(m((x + r * 0.85, y, z + r * 0.35)), m((1.0, 0.6, 0.5)) - m((0, 0, 0)), r * 0.18, r * 0.8, mats["horn"])

    cone(Vector((0, -7.45, 8.05)), Vector((0, -0.3, 1)), 0.08, 0.35, mats["horn"])
    return objs


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = {
        "scales": scale_material(),
        "membrane": membrane_material(),
        "horn": horn_material(),
        "eye": simple_material("Dragon_Eye", (1.0, 0.6, 0.1), emission=(1.0, 0.55, 0.08), strength=40.0),
        "plate": simple_material("Dragon_BellyPlate", (0.22, 0.11, 0.05), roughness=0.4, metallic=0.35),
        "fire": simple_material("Dragon_Fire", (1.0, 0.4, 0.05), emission=(1.0, 0.35, 0.04), strength=60.0),
    }
    body, shape = build_body(mats)
    wings = build_membranes(mats)
    details = build_details(mats) + build_more_details(mats, shape)

    root = bpy.data.objects.new("Dragon", None)
    bpy.context.collection.objects.link(root)
    for obj in [body] + wings + details:
        obj.parent = root

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"DRAGON_OK parts={1 + len(wings) + len(details)}")


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
