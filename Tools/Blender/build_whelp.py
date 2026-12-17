"""
Builds the Ember Whelp, a hatchling of the Cinder Wyrm: big head, stubby horns,
tiny wings and a short tail. Shares the dragon's materials and helpers.

Run from the project root:
    blender --background --factory-startup --python Tools/Blender/build_whelp.py

Output:
    Tools/Blender/Whelp.blend   (model + materials, no lights or camera)

The whelp faces -Y (Unity +Z) and stands on z = 0. It is modelled about 3 units
tall so the dragon's scale pattern fits; export_whelp.py shrinks it to game size.

Every part that shouldn't bend (horns, teeth, eyes...) stores the bone it
follows in a "bone" property, which export_whelp.py reads when skinning.
"""

import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_dragon import Skeleton, aim, horn_material, scale_material, simple_material  # noqa: E402

BLEND_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Whelp.blend")

# wing joints for the left side, also used by the rig
SHOULDER, ELBOW = (0.42, -0.2, 1.8), (1.05, 0.1, 2.5)
WING_TIPS = [(2.05, 0.55, 2.75), (1.95, 1.2, 2.15), (1.35, 1.5, 1.7)]
WING_ROOT = (0.35, 0.8, 1.6)


def side_point(co, side):
    return (co[0] * side, co[1], co[2])


def build_body(mat):
    s = Skeleton()
    body = s.chain([
        ((0, 1.0, 1.2), (0.6, 0.55)), ((0, 0.25, 1.22), (0.66, 0.62)), ((0, -0.5, 1.35), (0.58, 0.58)),
    ])
    s.chain([
        ((0, 1.7, 1.1), 0.38), ((0, 2.4, 0.95), 0.25), ((0, 3.1, 0.9), 0.15), ((0, 3.7, 1.0), 0.07),
    ], start=body[0])
    neck = s.chain([((0, -0.95, 1.85), (0.42, 0.42)), ((0, -1.2, 2.3), (0.48, 0.46))], start=body[-1])
    # oversized skull, short snout
    s.chain([
        ((0, -1.55, 2.55), (0.62, 0.5)), ((0, -2.05, 2.45), (0.42, 0.3)), ((0, -2.5, 2.32), (0.26, 0.17)),
    ], start=neck[-1])
    s.chain([
        ((0, -1.6, 2.08), (0.4, 0.2)), ((0, -2.0, 1.95), (0.3, 0.13)), ((0, -2.35, 1.88), (0.19, 0.08)),
    ], start=neck[-1])

    for side in (1, -1):
        def m(*co):
            return side_point(co, side)

        s.chain([(m(0.55, -0.5, 1.0), 0.32), (m(0.75, -0.7, 0.58), 0.22),
                 (m(0.72, -0.6, 0.25), 0.17), (m(0.74, -1.15, 0.13), (0.22, 0.13))], start=body[-1])
        s.chain([(m(0.58, 1.0, 1.02), 0.42), (m(0.85, 0.65, 0.62), 0.28),
                 (m(0.82, 1.1, 0.3), 0.17), (m(0.84, 0.5, 0.13), (0.23, 0.13))], start=body[0])
    return s.build("WhelpBody", mat, subdiv=2)


def build_wing(side, mats):
    """Wing bones are their own mesh so the skin modifier doesn't tangle them with the body."""
    shoulder, elbow = side_point(SHOULDER, side), side_point(ELBOW, side)
    tips = [side_point(t, side) for t in WING_TIPS]
    tag = "L" if side > 0 else "R"

    s = Skeleton()
    arm = s.chain([(shoulder, 0.17), (elbow, 0.09)])
    for tip in tips:
        s.chain([(tuple(Vector(elbow).lerp(Vector(tip), 0.5)), 0.055), (tip, 0.02)], start=arm[-1])
    bones = s.build("WingBones." + tag, mats["scales"], subdiv=1)

    edge = [Vector(p) for p in tips + [side_point(WING_ROOT, side)]]
    verts = [Vector(shoulder), Vector(elbow)] + edge
    faces = []
    for a, b in zip(range(2, 5), range(3, 6)):
        verts.append(verts[a].lerp(verts[b], 0.5).lerp(Vector(elbow), 0.22))   # scalloped edge
        faces.append((1, a, len(verts) - 1, b))
    faces.append((0, 1, 5))
    mesh = bpy.data.meshes.new("WingSkin")
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    skin = bpy.data.objects.new("WingSkin." + tag, mesh)
    bpy.context.collection.objects.link(skin)
    sub = skin.modifiers.new("Subdivision", "SUBSURF")
    sub.subdivision_type = "SIMPLE"   # keeps the corners on the finger tips
    sub.levels = sub.render_levels = 2
    skin.modifiers.new("Solidify", "SOLIDIFY").thickness = 0.03
    skin.data.materials.append(mats["membrane"])
    for obj in (bones, skin):
        obj["wing"] = tag


def finish(obj, mat, bone):
    obj.data.materials.append(mat)
    obj["bone"] = bone
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def cone(location, direction, radius, length, mat, bone, flat=1.0):
    bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=radius, radius2=0, depth=length, location=location)
    obj = bpy.context.active_object
    aim(obj, direction)
    obj.scale = (flat, 1, 1)
    return finish(obj, mat, bone)


def ball(location, scale, mat, bone):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, radius=1, location=location)
    obj = bpy.context.active_object
    obj.scale = scale
    return finish(obj, mat, bone)


def build_details(mats):
    horn, plate = mats["horn"], mats["plate"]
    for side in (1, -1):
        tag = "L" if side > 0 else "R"

        def m(*co):
            return side_point(co, side)

        # stubby horns that curve back, still growing in
        stub = Skeleton()
        stub.chain([(m(0.24, -1.5, 2.65), 0.17), (m(0.36, -1.25, 3.05), 0.12), (m(0.45, -0.85, 3.25), 0.03)])
        stub.build("Horn." + tag, horn, subdiv=1)["bone"] = "Head"
        cone(m(0.6, -1.25, 2.45), m(0.8, 0.9, 0.15), 0.1, 0.45, horn, "Head")
        cone(m(0.55, -1.2, 2.2), m(0.8, 0.9, -0.2), 0.07, 0.32, horn, "Head")

        # big eyes, with a slit pupil and a brow that makes it look cross
        ball(m(0.42, -1.84, 2.64), (0.1, 0.16, 0.13), mats["eye"], "Head")
        ball(m(0.49, -1.9, 2.64), (0.04, 0.035, 0.105), mats["pupil"], "Head")
        brow = Skeleton()
        brow.chain([(m(0.36, -1.45, 2.84), 0.11), (m(0.42, -1.8, 2.79), 0.09), (m(0.32, -2.12, 2.6), 0.05)])
        brow.build("Brow." + tag, mats["scales"], subdiv=1)["bone"] = "Head"
        ball(m(0.1, -2.4, 2.43), (0.045, 0.04, 0.035), mats["fire"], "Head")

        for k in range(4):
            cone(m(0.27 - k * 0.04, -1.88 - k * 0.13, 2.23), (0, 0, -1), 0.045, 0.2, horn, "Head")
        for k in range(3):
            cone(m(0.22 - k * 0.04, -1.88 - k * 0.12, 2.04 - k * 0.03), (0, 0, 1), 0.04, 0.16, horn, "Jaw")

        for dx in (-0.12, 0, 0.12):
            cone(m(0.74 + dx, -1.08, 0.08), (0, -1, -0.15), 0.055, 0.24, horn, "FrontFoot." + tag)
            cone(m(0.84 + dx, 0.57, 0.08), (0, -1, -0.15), 0.055, 0.24, horn, "HindFoot." + tag)

    # soft back spikes, shrinking toward the tail
    for y, z, size, bone in ((-1.0, 2.4, 0.2, "Neck"), (-0.65, 2.02, 0.24, "Neck"), (-0.2, 1.96, 0.28, "Chest"),
                             (0.3, 1.9, 0.28, "Hips"), (0.8, 1.82, 0.25, "Hips"), (1.35, 1.6, 0.21, "Tail1"),
                             (1.85, 1.43, 0.17, "Tail1"), (2.4, 1.22, 0.14, "Tail2"), (2.9, 1.08, 0.11, "Tail3")):
        cone((0, y, z), (0, 0.55, 1), size * 0.55, size * 1.7, horn, bone, flat=0.45)

    # tail ends in a burning ember instead of the dragon's spade
    ball((0, 3.72, 1.02), (0.13, 0.22, 0.14), mats["fire"], "Tail3")
    for x, z in ((0, 1), (0.8, -0.5), (-0.8, -0.5)):
        cone((x * 0.1, 3.75, 1.02 + z * 0.1), (x * 0.5, 1, z * 0.5), 0.08, 0.5, horn, "Tail3")

    # belly plates and the fire inside its mouth
    for y, z, size, tilt, bone in ((-0.98, 1.42, 0.3, -0.6, "Neck"), (-0.9, 1.15, 0.36, -0.1, "Chest"),
                                   (-0.68, 0.9, 0.38, 0.5, "Chest")):
        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=size, depth=0.07, location=(0, y, z))
        obj = bpy.context.active_object
        aim(obj, (0, -1, -0.4 - tilt))
        obj.scale = (1, 0.62, 1)
        finish(obj, plate, bone)
    ball((0, -1.72, 2.2), (0.24, 0.34, 0.12), mats["fire"], "Head")


def whelp_scales():
    """The dragon's scales, but with more lava showing: it hasn't cooled down yet."""
    mat = scale_material()
    mat.name = "Whelp_Scales"
    for n in mat.node_tree.nodes:
        if n.type != "VALTORGB":
            continue
        stops = n.color_ramp.elements
        if abs(stops[0].position - 0.55) < 0.001 and abs(stops[1].position - 0.68) < 0.001:
            stops[0].position, stops[1].position = 0.42, 0.55      # cracks cover more of the body
        elif abs(stops[1].position - 0.022) < 0.001:
            stops[1].position = 0.03                               # and are wider
        elif abs(stops[1].position - 0.55) < 0.001:
            stops[0].color, stops[1].color = (0.3, 0.1, 0.03, 1), (0.06, 0.028, 0.025, 1)
    return mat


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = {
        "scales": whelp_scales(),
        "horn": horn_material(),
        "membrane": simple_material("Whelp_Membrane", (0.5, 0.07, 0.02), emission=(1, 0.16, 0.02), strength=0.25),
        "eye": simple_material("Whelp_Eye", (1, 0.6, 0.1), emission=(1, 0.5, 0.06), strength=3.0),
        "pupil": simple_material("Whelp_Pupil", (0.01, 0.005, 0.005), roughness=0.2),
        "plate": simple_material("Whelp_BellyPlate", (0.34, 0.16, 0.06), roughness=0.45),
        "fire": simple_material("Whelp_Fire", (1, 0.4, 0.05), emission=(1, 0.35, 0.04), strength=8.0),
    }
    build_body(mats["scales"])
    build_wing(1, mats)
    build_wing(-1, mats)
    build_details(mats)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True)
    print("WHELP_OK parts=%d" % len(bpy.data.objects))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
