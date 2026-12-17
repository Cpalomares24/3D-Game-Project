"""
Turns Whelp.blend into a rigged, animated, game-ready model for Unity.
Bakes the materials into textures, adds a skeleton and animations, and shrinks
it to game size (about 1.1 m tall). Uses the dragon's bone conventions and pose
helpers, see rig_dragon.py.

Run from the project root after build_whelp.py:
    blender --background Tools/Blender/Whelp.blend --python Tools/Blender/export_whelp.py

Output:
    Assets/Enemies/EmberWhelp/Models/EmberWhelp.fbx
    Assets/Enemies/EmberWhelp/Models/Textures/EmberWhelp_{Albedo,Emission,Normal}.png
    Tools/Blender/WhelpRigged.blend
"""

import math
import os
import sys

import bpy
from mathutils import Vector
from mathutils.geometry import intersect_point_line

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_whelp import ELBOW, SHOULDER, WING_TIPS  # noqa: E402
from rig_dragon import FPS, clip, sym  # noqa: E402

TOOLS = os.path.dirname(os.path.abspath(__file__))
MODEL_DIR = os.path.join(TOOLS, "..", "..", "Assets", "Enemies", "EmberWhelp", "Models")
TEXTURE_DIR = os.path.join(MODEL_DIR, "Textures")
SIZE = 1024
SCALE = 0.36   # model units to metres

# name, parent, start, end, body thickness there (model units)
BONES = [
    ("Root", None, (0, 0, 0), None, 1),
    ("Hips", "Root", (0, 1.0, 1.2), (0, 0.3, 1.22), 0.6),
    ("Chest", "Hips", (0, 0.2, 1.22), (0, -0.5, 1.35), 0.6),
    ("Neck", "Chest", (0, -0.6, 1.5), (0, -1.1, 2.1), 0.45),
    ("Head", "Neck", (0, -1.2, 2.3), (0, -2.5, 2.4), 0.5),
    ("Jaw", "Head", (0, -1.45, 2.15), (0, -2.35, 1.88), 0.25),
    ("Tail1", "Hips", (0, 1.5, 1.12), (0, 2.1, 1.02), 0.36),
    ("Tail2", "Tail1", (0, 2.1, 1.02), (0, 2.8, 0.92), 0.22),
    ("Tail3", "Tail2", (0, 2.8, 0.92), (0, 3.7, 1.0), 0.15),
]
for tag, side in (("L", 1), ("R", -1)):
    def m(x, y, z):
        return (x * side, y, z)

    BONES += [
        (f"FrontLeg.{tag}", "Chest", m(0.55, -0.5, 1.0), m(0.75, -0.7, 0.58), 0.28),
        (f"FrontFoot.{tag}", f"FrontLeg.{tag}", m(0.75, -0.7, 0.5), m(0.74, -0.95, 0.13), 0.2),
        (f"HindLeg.{tag}", "Hips", m(0.58, 1.0, 1.02), m(0.85, 0.65, 0.62), 0.36),
        (f"HindFoot.{tag}", f"HindLeg.{tag}", m(0.85, 0.7, 0.52), m(0.84, 0.7, 0.13), 0.22),
        (f"Wing.{tag}", "Chest", m(*SHOULDER), m(*ELBOW), 0.1),
        (f"WingTip.{tag}", f"Wing.{tag}", m(*ELBOW), m(*WING_TIPS[1]), 0.1),
    ]


# ---------------------------------------------------------------- mesh and textures

def skin(obj):
    """Solid parts follow their one bone; the body and wings blend between the nearest ones."""
    groups = {name: obj.vertex_groups.new(name=name) for name, *_ in BONES}
    everything = range(len(obj.data.vertices))
    if "bone" in obj:
        groups[obj["bone"]].add(list(everything), 1.0, "REPLACE")
        return

    wing = obj.get("wing")
    if wing:
        allowed = [b for b in BONES if b[0] in (f"Wing.{wing}", f"WingTip.{wing}", "Chest")]
    else:
        allowed = [b for b in BONES if b[3] and not b[0].startswith("Wing")]
    for v in obj.data.vertices:
        p = obj.matrix_world @ v.co
        scored = []
        for name, _, a, b, thickness in allowed:
            a, b = Vector(a), Vector(b)
            # a left leg should never drag the right side of the belly along
            if not wing and name[-2:] in (".L", ".R") and p.x * a.x < 0:
                continue
            closest, t = intersect_point_line(p, a, b)
            closest = a if t < 0 else b if t > 1 else closest
            scored.append(((p - closest).length / thickness, name))
        scored.sort()
        raw = [(1 / (d ** 4 + 1e-4), name) for d, name in scored[:3]]
        total = sum(w for w, _ in raw)
        for w, name in raw:
            if w / total > 0.02:
                groups[name].add([v.index], w / total, "REPLACE")


def to_single_mesh():
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for obj in meshes:
        for mod in obj.modifiers:
            if mod.type == "SUBSURF":
                mod.levels = 2 if obj.name == "WhelpBody" else 1
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.convert(target="MESH")
    bpy.context.view_layer.update()
    for obj in meshes:
        skin(obj)
    bpy.context.view_layer.objects.active = bpy.data.objects["WhelpBody"]
    bpy.ops.object.join()
    whelp = bpy.context.active_object
    whelp.name = whelp.data.name = "EmberWhelp"
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    return whelp


def bake(obj, name, kind, colorspace="sRGB", **settings):
    image = bpy.data.images.new("EmberWhelp_" + name, SIZE, SIZE)
    image.colorspace_settings.name = colorspace
    for slot in obj.material_slots:
        nodes = slot.material.node_tree.nodes
        target = nodes.get("BakeTarget") or nodes.new("ShaderNodeTexImage")
        target.name = "BakeTarget"
        target.image = image
        nodes.active = target
    options = bpy.context.scene.render.bake
    options.margin = 8
    for key, value in settings.items():
        setattr(options, key, value)
    bpy.ops.object.bake(type=kind)
    image.filepath_raw = os.path.join(TEXTURE_DIR, image.name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def baked_material(albedo, emission, normal):
    mat = bpy.data.materials.new("EmberWhelp")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]

    def texture(image):
        n = nodes.new("ShaderNodeTexImage")
        n.image = image
        return n.outputs["Color"]

    links.new(texture(albedo), bsdf.inputs["Base Color"])
    links.new(texture(emission), bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.0
    bump = nodes.new("ShaderNodeNormalMap")
    links.new(texture(normal), bump.inputs["Color"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


# ---------------------------------------------------------------- skeleton and animations

def build_rig(mesh):
    data = bpy.data.armatures.new("WhelpRig")
    rig = bpy.data.objects.new("WhelpRig", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, *_ in BONES:
        b = data.edit_bones.new(name)
        b.head = Vector(head) * SCALE
        b.tail = b.head + Vector((0, 0.1, 0))
        b.roll = 0
        if parent:
            b.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
    mesh.parent = rig
    mesh.modifiers.new("Armature", "ARMATURE").object = rig
    return rig


def pose(wings=0.0, tail=0.0, tail_lift=0.0, jaw=-12.0, **bones):
    """wings: degrees swept up/down from rest. tail: sideways swing. jaw: positive opens."""
    p = {"Jaw": (jaw, 0, 0)}
    sym(p, "Wing", 0, -wings, 0)
    sym(p, "WingTip", 0, -wings * 0.6, 0)
    for i in (1, 2, 3):
        p[f"Tail{i}"] = (tail_lift, 0, tail * i * 0.5)
    for name, value in bones.items():
        p[name] = value if isinstance(value, tuple) else (value, 0, 0)
    return p


def at(x=0.0, y=0.0, z=0.0):
    return (x * SCALE, y * SCALE, z * SCALE)


def animate(rig):
    rig.animation_data_create()
    rest = pose()
    turn = 2 * math.pi

    # Idle: quick excited breathing, looking about, wings twitching
    keys = []
    for f in range(0, 41, 4):
        t = f / 40 * turn
        keys.append((f, pose(wings=6 * math.sin(2 * t), tail=14 * math.sin(t), jaw=-10 + 5 * math.sin(2 * t),
                             Chest=2.5 * math.sin(2 * t), Head=(3 * math.sin(2 * t), 6 * math.sin(t), 12 * math.sin(t)))))
    clip(rig, "Idle", 40, keys, loop=True)

    # Run: a bounding gallop, front legs together then back legs, body rocking between them
    keys = []
    for f in range(0, 11):
        t = f / 10 * turn
        p = pose(wings=14 * math.sin(t), tail=6 * math.sin(t), tail_lift=10 * math.sin(t + 1), jaw=2,
                 Hips=7 * math.sin(t), Chest=-5 * math.sin(t + 0.6), Neck=-6 * math.sin(t), Head=4 * math.sin(t))
        for tag, lag in (("L", 0.0), ("R", 0.5)):
            front, hind = t - lag, t - lag + 2.6
            p[f"FrontLeg.{tag}"] = (42 * math.sin(front), 0, 0)
            p[f"FrontFoot.{tag}"] = (35 * max(0.0, -math.cos(front)), 0, 0)
            p[f"HindLeg.{tag}"] = (42 * math.sin(hind), 0, 0)
            p[f"HindFoot.{tag}"] = (35 * max(0.0, -math.cos(hind)), 0, 0)
        keys.append((f, p, at(z=0.12 + 0.12 * math.cos(t))))
    clip(rig, "Run", 10, keys, loop=True)

    # Bite: the damage lands as this starts, so it strikes at once and recovers slowly
    strike = pose(wings=40, tail_lift=12, jaw=30, Chest=6, Neck=16, Head=-14)
    sym(strike, "FrontLeg", -30)
    sym(strike, "HindLeg", 30)
    snap = pose(wings=20, tail_lift=6, jaw=-14, Chest=8, Neck=22, Head=10)
    sym(snap, "FrontLeg", -15)
    sym(snap, "HindLeg", 15)
    clip(rig, "Bite", 16, [(0, rest), (2, strike, at(y=-0.7, z=0.25)), (4, snap, at(y=-0.9, z=0.05)),
                           (7, snap, at(y=-0.8)), (16, rest)])

    # Hit: knocked back with its head thrown aside
    flinch = pose(wings=30, tail=-20, jaw=20, Chest=-8, Neck=-14, Head=(-12, 0, 20))
    clip(rig, "Hit", 8, [(0, rest), (2, flinch, at(y=0.3, z=0.1)), (8, rest)])

    # Death: pops up, tips over and goes limp on its side
    pop = pose(wings=45, tail_lift=20, jaw=30, Root=(-15, 10, 0), Neck=-15, Head=-15)
    side = pose(wings=-10, tail=10, jaw=24, Root=(0, 88, 0), Neck=14, Head=(12, 0, 10))
    sym(side, "FrontLeg", -25)
    sym(side, "HindLeg", 25)
    limp = dict(side)
    limp["Head"] = (20, 0, 14)
    clip(rig, "Death", 30, [(0, rest), (4, pop, at(z=0.6)), (11, side, at(x=-1.1, z=0.75)),
                            (14, limp, at(x=-1.1, z=0.85)), (17, limp, at(x=-1.1, z=0.75)),
                            (30, limp, at(x=-1.1, z=0.75))])


def main():
    os.makedirs(TEXTURE_DIR, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 8
    scene.render.fps = FPS

    whelp = to_single_mesh()
    albedo = bake(whelp, "Albedo", "DIFFUSE", use_pass_direct=False, use_pass_indirect=False, use_pass_color=True)
    emission = bake(whelp, "Emission", "EMIT")
    normal = bake(whelp, "Normal", "NORMAL", colorspace="Non-Color", normal_space="TANGENT")
    whelp.data.materials.clear()
    whelp.data.materials.append(baked_material(albedo, emission, normal))

    whelp.data.transform(whelp.matrix_world)
    whelp.matrix_world.identity()
    whelp.data.transform(whelp.matrix_world.Scale(SCALE, 4))
    rig = build_rig(whelp)
    animate(rig)

    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.location = pb.rotation_euler = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    whelp.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODEL_DIR, "EmberWhelp.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
        mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        bake_anim=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
        bake_anim_simplify_factor=0.0, path_mode="STRIP")
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(TOOLS, "WhelpRigged.blend"), compress=True)
    print("EXPORT_OK tris=%d clips=%s" % (sum(len(p.vertices) - 2 for p in whelp.data.polygons),
                                          [a.name for a in bpy.data.actions]))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
