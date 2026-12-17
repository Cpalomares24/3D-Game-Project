"""
Turns Skeleton.blend into a rigged, animated, game-ready model for Unity.
Bakes the painted look into one texture, adds a skeleton and animations.
Nothing bends, so every part simply follows one bone.

Run from the project root after build_skeleton.py:
    blender --background Tools/Blender/Skeleton.blend --python Tools/Blender/export_skeleton.py

Output:
    Assets/Enemies/Skeleton/Models/Skeleton.fbx
    Assets/Enemies/Skeleton/Models/Textures/Skeleton_Albedo.png
    Tools/Blender/SkeletonRigged.blend
"""

import math
import os
import random
import sys

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_skeleton import ANKLE, ELBOW, HIP, KNEE, NECK, PELVIS, SHOULDER, WRIST  # noqa: E402
from rig_dragon import FPS, clip  # noqa: E402

TOOLS = os.path.dirname(os.path.abspath(__file__))
MODEL_DIR = os.path.join(TOOLS, "..", "..", "Assets", "Enemies", "Skeleton", "Models")
TEXTURE_DIR = os.path.join(MODEL_DIR, "Textures")
SIZE = 1024

# name, parent, joint position
BONES = [
    ("Root", None, (0, 0, 0)), ("Hips", "Root", PELVIS), ("Chest", "Hips", (0, 0.13, 0.75)),
    ("Neck", "Chest", NECK), ("Head", "Neck", (0, -0.13, 1.12)), ("Jaw", "Head", (0, -0.39, 1.16)),
]
for tag, side in (("L", 1), ("R", -1)):
    for name, parent, at in (("Arm", "Chest", SHOULDER), ("Forearm", "Arm", ELBOW), ("Hand", "Forearm", WRIST),
                             ("Thigh", "Hips", HIP), ("Shin", "Thigh", KNEE), ("Foot", "Shin", ANKLE)):
        BONES.append((f"{name}.{tag}", parent if parent in ("Chest", "Hips") else f"{parent}.{tag}",
                      (at[0] * side, at[1], at[2])))


# ---------------------------------------------------------------- mesh and texture

def to_single_mesh():
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for obj in meshes:
        group = obj.vertex_groups.new(name=obj["bone"])
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects["Skull"]
    bpy.ops.object.join()
    mesh = bpy.context.active_object
    mesh.name = mesh.data.name = "Skeleton"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    return mesh


def bake_color(obj):
    image = bpy.data.images.new("Skeleton_Albedo", SIZE, SIZE)
    for slot in obj.material_slots:
        nodes = slot.material.node_tree.nodes
        target = nodes.new("ShaderNodeTexImage")
        target.image = image
        nodes.active = target
    options = bpy.context.scene.render.bake
    options.margin = 8
    options.use_pass_direct = options.use_pass_indirect = False
    options.use_pass_color = True
    bpy.ops.object.bake(type="DIFFUSE")
    image.filepath_raw = os.path.join(TEXTURE_DIR, "Skeleton_Albedo.png")
    image.file_format = "PNG"
    image.save()

    mat = bpy.data.materials.new("Skeleton")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = image
    links.new(texture.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])
    nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def build_rig(mesh):
    data = bpy.data.armatures.new("SkeletonRig")
    rig = bpy.data.objects.new("SkeletonRig", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head in BONES:
        b = data.edit_bones.new(name)
        b.head = head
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


# ---------------------------------------------------------------- animations

def stance(**changes):
    """Hunched forward with its head up and the sword arm a little ahead. Hanging limbs swing
    forward with negative X. Use _L / _R for left and right bones."""
    p = {"Hips": (6, 0, 0), "Chest": (14, 0, 0), "Neck": (6, 0, 0), "Head": (-20, 0, 0), "Jaw": (4, 0, 0),
         "Thigh.L": (-18, 0, 0), "Thigh.R": (-4, 0, 0), "Shin.L": (12, 0, 0), "Shin.R": (-2, 0, 0),
         "Arm.L": (-10, 8, 0), "Arm.R": (-25, -6, 0), "Forearm.L": (-15, 0, 0), "Forearm.R": (-10, 0, 0)}
    for name, value in changes.items():
        p[name.replace("_", ".")] = value if isinstance(value, tuple) else (value, 0, 0)
    return p


def animate(rig, mesh):
    rig.animation_data_create()
    rest = stance()
    turn = 2 * math.pi

    # Idle: swaying, head cocking from side to side, jaw clacking
    keys = []
    for f in range(0, 49, 4):
        t = f / 48 * turn
        keys.append((f, stance(Chest=(14 + 2.5 * math.sin(t), 0, 3 * math.sin(t)), Head=(-20 - 2 * math.sin(t), 9 * math.sin(t), 5 * math.sin(t)),
                               Jaw=14 if f in (28, 36) else 3, Arm_L=(-10 + 4 * math.sin(t), 8, 0), Arm_R=(-25 - 4 * math.sin(t), -6, 0))))
    clip(rig, "Idle", 48, keys, loop=True)

    # Run: loping jog, head bobbing because it's far too heavy
    keys = []
    for f in range(0, 17):
        t = f / 16 * turn
        s = math.sin(t)
        p = stance(Hips=(10, 0, 8 * s), Chest=(16, 0, -14 * s), Neck=6, Head=(-24 + 5 * math.cos(2 * t), 6 * s, 6 * s),
                   Jaw=8 + 6 * math.cos(2 * t), Arm_L=(-15 + 35 * s, 10, 0), Forearm_L=-40,
                   Arm_R=(-30 - 22 * s, -8, 0), Forearm_R=-25)
        for tag, phase in (("L", 0), ("R", math.pi)):
            p[f"Thigh.{tag}"] = (-12 - 38 * math.sin(t + phase), 0, 0)
            p[f"Shin.{tag}"] = (8 + 48 * max(0.0, math.cos(t + phase)), 0, 0)
            p[f"Foot.{tag}"] = (12 * math.sin(t + phase), 0, 0)
        keys.append((f, p, (0, 0, 0.03 * abs(s) - 0.01)))
    clip(rig, "Run", 16, keys, loop=True)

    # Attack: the damage lands as this starts, so the sword snaps up and chops straight away
    up = stance(Chest=(-4, 0, -18), Head=(-8, 0, 10), Jaw=26, Arm_R=(-150, -10, 0), Forearm_R=-35, Arm_L=(20, 14, 0))
    chop = stance(Hips=(14, 0, 10), Chest=(30, 0, 22), Head=(-34, 0, -20), Jaw=2, Arm_R=(-62, 14, 0), Forearm_R=-8,
                  Hand_R=10, Arm_L=(35, 16, 0), Thigh_L=-42, Shin_L=34, Thigh_R=14)
    low = dict(chop)
    low["Arm.R"] = (-30, 24, 0)
    clip(rig, "Attack", 20, [(0, rest), (2, up), (5, chop, (0, -0.16, -0.04)), (7, low, (0, -0.18, -0.06)),
                             (11, low, (0, -0.16, -0.05)), (20, rest)])

    # Hit: rattled, the head snaps back
    flinch = stance(Chest=(-6, 0, 12), Neck=-10, Head=(-34, 14, 10), Jaw=24, Arm_L=(15, 25, 0), Arm_R=(0, -25, 0))
    clip(rig, "Hit", 9, [(0, rest), (2, flinch, (0, 0.08, 0)), (9, rest)])

    fall_apart(rig, mesh)


def fall_apart(rig, mesh):
    """Death: every bone drops on its own, tumbles and comes to rest flat on the floor."""
    random.seed(4)
    action = bpy.data.actions.new("Death")
    action.use_fake_user = True
    rig.animation_data.action = action
    names = {g.index: g.name for g in mesh.vertex_groups}
    parts = {}
    for v in mesh.data.vertices:
        parts.setdefault(names[v.groups[0].group], []).append(v.co.copy())

    plans = {}
    for name, verts in parts.items():
        centre = sum(verts, Vector()) / len(verts)
        outward = Vector((centre.x * 0.9 + random.uniform(-0.12, 0.12), random.uniform(-0.2, 0.25), 0))
        tumble = Euler((math.radians(random.choice((-80, 80))), math.radians(random.uniform(-30, 30)),
                        math.radians(random.uniform(-70, 70)))).to_quaternion()
        hop = random.uniform(0.2, 0.9)
        if name == "Head":      # the skull pops up, then lands in front looking at you
            outward, tumble, hop = Vector((0.1, -0.2, 0)), Euler((0.15, 0.3, 0.3)).to_quaternion(), 1.8
        if name == "Jaw":
            outward = Vector((-0.5, -0.3, 0))   # clear of the skull
        plans[name] = ([v - centre for v in verts], centre, outward, tumble, hop)

    frames = 30
    for f in range(frames + 1):
        t = f / FPS * 1.25
        for name, _, _ in BONES:
            pb = rig.pose.bones[name]
            if name in plans:
                verts, centre, outward, tumble, hop = plans[name]
                landing = (hop + math.sqrt(hop * hop + 19.6 * centre.z)) / 9.8
                progress = min(1.0, t / landing)
                turn = Quaternion().slerp(tumble, progress)
                floor = -min((turn @ v).z for v in verts)
                height = centre.z + hop * t - 4.9 * t * t
                if t > landing:     # one small bounce
                    late = (t - landing) / 0.22
                    height = floor + max(0.0, 0.05 * 4 * late * (1 - late))
                spot = centre + outward * progress
                spot.z = max(floor, height)
                pb.matrix = (Matrix.Translation(spot) @ turn.to_matrix().to_4x4()
                             @ Matrix.Translation(-centre) @ pb.bone.matrix_local)
            else:
                pb.matrix = pb.bone.matrix_local.copy()
            bpy.context.view_layer.update()
            for path in ("location", "rotation_euler", "scale"):
                pb.keyframe_insert(path, frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames


def main():
    os.makedirs(TEXTURE_DIR, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    scene.render.fps = FPS

    mesh = to_single_mesh()
    bake_color(mesh)
    rig = build_rig(mesh)
    animate(rig, mesh)

    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.location = pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(MODEL_DIR, "Skeleton.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
        mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        bake_anim=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
        bake_anim_simplify_factor=0.0, path_mode="STRIP")
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(TOOLS, "SkeletonRigged.blend"), compress=True)
    print("EXPORT_OK tris=%d clips=%s" % (sum(len(p.vertices) - 2 for p in mesh.data.polygons),
                                          [a.name for a in bpy.data.actions]))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
