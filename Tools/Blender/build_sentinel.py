"""
Builds the Sentinel boss model, rig, and animation clips, then exports an FBX for Unity.

Run from the project root:
    blender --background --factory-startup --python Tools/Blender/build_sentinel.py

Outputs:
    Assets/Boss/Models/Sentinel.fbx   (imported by Unity)
    Tools/Blender/Sentinel.blend      (editable source, kept outside Assets so
                                       teammates without Blender get no import errors)

Animation clips (24 fps):
    Idle          0-48   loop   floating bob, plates orbit, core pulse
    Awaken        0-48          rises from the ground, plates gather, core ignites
    Slam          0-40          wind-up 0-16, fists hit the ground on frame 21
    ChargeWindup  0-20          leans back, plates spin up
    Charge        0-24   loop   leaning forward, plates spinning fast
    Shoot         0-24          core pushes forward, projectile fires on frame 12
    Hit           0-12          small flinch
    Death         0-72          shakes, plates fall off, body sinks, core goes dark

The model faces -Y in Blender, which becomes +Z (forward) in Unity.
"""

import math
import os
import sys

import bpy
from mathutils import Euler, Quaternion, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX_PATH = os.path.join(ROOT, "Assets", "Boss", "Models", "Sentinel.fbx")
BLEND_PATH = os.path.join(ROOT, "Tools", "Blender", "Sentinel.blend")

CORE_HEIGHT = 3.0
PLATE_RADIUS = 1.7
PLATE_ANGLES = [45, 135, 225, 315]  # front (-Y) stays open so the core is visible
FIST_OFFSET = Vector((2.4, -0.2, -0.4))  # relative to the core, mirrored for the right side


# ---------------------------------------------------------------- scene setup

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 24
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def make_material(name, color, metallic=0.0, roughness=0.5, emission=None, strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
    mat.diffuse_color = (*(emission or color), 1.0)
    return mat


# ---------------------------------------------------------------- mesh parts

PARTS = []  # (object, bone name)


def finish_part(obj, bone, mat, bevel=0.0, smooth=False):
    obj.data.materials.append(mat)
    if bevel > 0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for poly in obj.data.polygons:
        poly.use_smooth = smooth
    group = obj.vertex_groups.new(name=bone)
    group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    PARTS.append(obj)
    return obj


def box(name, size, location, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return obj


def build_mesh(mats):
    hull, trim, core, glow = mats["hull"], mats["trim"], mats["core"], mats["glow"]
    z = CORE_HEIGHT

    # Core: the glowing eye in the middle
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=0.55, location=(0, 0, z))
    finish_part(bpy.context.active_object, "Core", core, smooth=True)

    # Upper and lower hull (hexagonal, leaving a gap where the core shows)
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=1.0, radius2=0.45, depth=0.9,
                                    location=(0, 0, z + 0.95))
    finish_part(bpy.context.active_object, "Body", hull, bevel=0.04)

    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.35, radius2=1.0, depth=1.3,
                                    location=(0, 0, z - 1.0))
    finish_part(bpy.context.active_object, "Body", hull, bevel=0.04)

    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.35, radius2=0.0, depth=0.6,
                                    location=(0, 0, z - 1.95), rotation=(math.pi, 0, 0))
    finish_part(bpy.context.active_object, "Body", trim, bevel=0.02)

    # Crest on top
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.28, radius2=0.0, depth=0.7,
                                    location=(0, 0, z + 1.75))
    finish_part(bpy.context.active_object, "Body", trim, bevel=0.02)

    # Frame around the eye (facing forward) and an equator ring
    bpy.ops.mesh.primitive_torus_add(major_radius=0.85, minor_radius=0.08,
                                     location=(0, 0, z), rotation=(math.pi / 2, 0, 0))
    finish_part(bpy.context.active_object, "Body", trim, smooth=True)

    bpy.ops.mesh.primitive_torus_add(major_radius=1.05, minor_radius=0.05, location=(0, 0, z))
    finish_part(bpy.context.active_object, "Body", glow, smooth=True)

    # Orbiting armor plates, each with a glowing stripe
    for i, angle in enumerate(PLATE_ANGLES):
        a = math.radians(angle)
        out = Vector((math.cos(a), math.sin(a), 0))
        center = out * PLATE_RADIUS + Vector((0, 0, z))
        plate = box(f"Plate_{i}", (0.16, 0.95, 1.5), center, (0, 0, a))
        finish_part(plate, f"Plate_{i}", hull, bevel=0.05)
        stripe = box(f"PlateStripe_{i}", (0.04, 0.14, 1.05), center + out * 0.09, (0, 0, a))
        finish_part(stripe, f"Plate_{i}", glow)

    # Floating fists with shoulder orbs
    for side, sign in (("L", 1), ("R", -1)):
        bone = f"Arm.{side}"
        fist_pos = Vector((FIST_OFFSET.x * sign, FIST_OFFSET.y, z + FIST_OFFSET.z))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=0.32,
                                             location=(1.3 * sign, 0, z + 0.35))
        finish_part(bpy.context.active_object, "Body", trim, smooth=True)

        fist = box(f"Fist.{side}", (0.8, 0.85, 0.95), fist_pos)
        finish_part(fist, bone, hull, bevel=0.08)
        knuckles = box(f"Knuckles.{side}", (0.84, 0.3, 0.12), fist_pos + Vector((0, -0.3, -0.25)))
        finish_part(knuckles, bone, glow)
        cuff = box(f"Cuff.{side}", (0.6, 0.65, 0.3), fist_pos + Vector((0, 0, 0.6)))
        finish_part(cuff, bone, trim, bevel=0.04)

    # Join everything into one skinned mesh
    bpy.ops.object.select_all(action="DESELECT")
    for obj in PARTS:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    mesh = bpy.context.active_object
    mesh.name = "SentinelMesh"
    mesh.data.name = "SentinelMesh"
    return mesh


# ---------------------------------------------------------------- rig

def bone_heads():
    z = CORE_HEIGHT
    heads = {
        "Root": ((0, 0, 0), None),
        "Body": ((0, 0, z), "Root"),
        "Core": ((0, 0, z), "Body"),
        "Ring": ((0, 0, z), "Body"),
        "Arm.L": ((FIST_OFFSET.x, FIST_OFFSET.y, z + FIST_OFFSET.z), "Body"),
        "Arm.R": ((-FIST_OFFSET.x, FIST_OFFSET.y, z + FIST_OFFSET.z), "Body"),
    }
    for i, angle in enumerate(PLATE_ANGLES):
        a = math.radians(angle)
        heads[f"Plate_{i}"] = ((math.cos(a) * PLATE_RADIUS, math.sin(a) * PLATE_RADIUS, z), "Ring")
    return heads


def build_rig(mesh):
    arm_data = bpy.data.armatures.new("SentinelRig")
    rig = bpy.data.objects.new("SentinelRig", arm_data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    # Every bone points along +Y with no roll, so pose-space axes match world axes.
    for name, (head, parent) in bone_heads().items():
        bone = arm_data.edit_bones.new(name)
        bone.head = head
        bone.tail = Vector(head) + Vector((0, 0.4, 0))
        bone.roll = 0
        if parent:
            bone.parent = arm_data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")

    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"

    mesh.parent = rig
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    return rig


# ---------------------------------------------------------------- animation

def deg(x, y=0, z=0):
    return (math.radians(x), math.radians(y), math.radians(z))


def plate_out(i):
    a = math.radians(PLATE_ANGLES[i])
    return Vector((math.cos(a), math.sin(a), 0))


def plate_tip_out(i, degrees):
    """Rotation that tips a plate outward around its tangent axis."""
    a = math.radians(PLATE_ANGLES[i])
    tangent = Vector((-math.sin(a), math.cos(a), 0))
    e = Quaternion(tangent, math.radians(degrees)).to_euler("XYZ")
    return (e.x, e.y, e.z)


def key_pose(rig, frame, pose):
    """Keys every bone at this frame. Bones not listed in `pose` are keyed at rest,
    so every clip has a full set of curves and Unity clips never leak into each other."""
    for pb in rig.pose.bones:
        values = pose.get(pb.name, {})
        pb.location = values.get("loc", (0, 0, 0))
        pb.rotation_euler = values.get("rot", (0, 0, 0))
        s = values.get("scl", 1.0)
        pb.scale = (s, s, s) if isinstance(s, (int, float)) else s
        pb.keyframe_insert("location", frame=frame)
        pb.keyframe_insert("rotation_euler", frame=frame)
        pb.keyframe_insert("scale", frame=frame)


def action_fcurves(action):
    if hasattr(action, "layers") and len(action.layers):
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    yield from bag.fcurves
    elif hasattr(action, "fcurves"):
        yield from action.fcurves


def make_linear(action, bone):
    for fc in action_fcurves(action):
        if f'pose.bones["{bone}"]' in fc.data_path:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"


def new_clip(rig, name, start, end, keys, linear_bones=()):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    for frame, pose in keys:
        key_pose(rig, frame, pose)
    action.use_frame_range = True
    action.frame_start = start
    action.frame_end = end
    for bone in linear_bones:
        make_linear(action, bone)
    return action


def build_clips(rig):
    rig.animation_data_create()
    clips = []

    # Idle: bob, slow orbit (90 degrees is a full cycle for 4 plates), core pulse
    clips.append(new_clip(rig, "Idle", 0, 48, [
        (0, {}),
        (24, {"Body": {"loc": (0, 0, 0.15)}, "Core": {"scl": 1.1}, "Ring": {"rot": deg(0, 0, 45)},
              "Arm.L": {"loc": (0, 0, -0.1)}, "Arm.R": {"loc": (0, 0, 0.1)}}),
        (48, {"Ring": {"rot": deg(0, 0, 90)}}),
    ], linear_bones=["Ring"]))

    # Awaken: rises out of the ground for the start of the boss fight
    gathered = {f"Plate_{i}": {"loc": tuple(plate_out(i) * 1.5)} for i in range(4)}
    clips.append(new_clip(rig, "Awaken", 0, 48, [
        (0, {"Root": {"loc": (0, 0, -3.2)}, "Core": {"scl": 0.05}, **gathered,
             "Arm.L": {"loc": (0.6, 0, -0.8)}, "Arm.R": {"loc": (-0.6, 0, -0.8)}}),
        (24, {"Root": {"loc": (0, 0, -0.4)}, "Core": {"scl": 0.4}, **gathered,
              "Arm.L": {"loc": (0.6, 0, -0.5)}, "Arm.R": {"loc": (-0.6, 0, -0.5)}}),
        (36, {"Core": {"scl": 1.35}, "Body": {"loc": (0, 0, 0.25)}, "Ring": {"rot": deg(0, 0, 60)},
              "Arm.L": {"loc": (0, 0, 0.4)}, "Arm.R": {"loc": (0, 0, 0.4)}}),
        (48, {"Ring": {"rot": deg(0, 0, 90)}}),
    ]))

    # Slam: telegraphed wind-up, impact on frame 21, recovery
    up = {"Body": {"loc": (0, 0.2, 0.4), "rot": deg(-10)}, "Core": {"scl": 1.35},
          "Arm.L": {"loc": (-0.3, 0.4, 1.6), "rot": deg(-30)},
          "Arm.R": {"loc": (0.3, 0.4, 1.6), "rot": deg(-30)}}
    down = {"Body": {"loc": (0, -0.3, -0.6), "rot": deg(12)}, "Core": {"scl": 0.9},
            "Arm.L": {"loc": (-0.4, -0.9, -2.0), "rot": deg(20)},
            "Arm.R": {"loc": (0.4, -0.9, -2.0), "rot": deg(20)}}
    clips.append(new_clip(rig, "Slam", 0, 40, [
        (0, {}), (16, up), (18, up), (21, down), (26, down), (40, {}),
    ]))

    # ChargeWindup: leans back and spins the plates up before dashing
    clips.append(new_clip(rig, "ChargeWindup", 0, 20, [
        (0, {}),
        (20, {"Body": {"loc": (0, 0.3, 0.2), "rot": deg(-15)}, "Core": {"scl": 1.25},
              "Ring": {"rot": deg(0, 0, 180)},
              "Arm.L": {"loc": (0, 0.6, 0.5)}, "Arm.R": {"loc": (0, 0.6, 0.5)}}),
    ]))

    # Charge: loops while dashing; plates spin fast
    lean = {"Body": {"loc": (0, 0, -0.3), "rot": deg(18)}, "Core": {"scl": 1.15},
            "Arm.L": {"loc": (0, 0.6, 0.3), "rot": deg(-15)},
            "Arm.R": {"loc": (0, 0.6, 0.3), "rot": deg(-15)}}
    clips.append(new_clip(rig, "Charge", 0, 24, [
        (0, {**lean, "Ring": {"rot": deg(0, 0, 0)}}),
        (24, {**lean, "Ring": {"rot": deg(0, 0, 180)}}),
    ], linear_bones=["Ring"]))

    # Shoot: core swells and pushes forward, fires on frame 12
    opened = {f"Plate_{i}": {"loc": tuple(plate_out(i) * 0.35)} for i in range(4)}
    clips.append(new_clip(rig, "Shoot", 0, 24, [
        (0, {}),
        (10, {"Core": {"loc": (0, -0.35, 0), "scl": 1.3}, **opened}),
        (13, {"Core": {"loc": (0, 0.2, 0), "scl": 0.9}, "Body": {"loc": (0, 0.15, 0)}, **opened}),
        (24, {}),
    ]))

    # Hit: quick flinch
    clips.append(new_clip(rig, "Hit", 0, 12, [
        (0, {}),
        (3, {"Body": {"loc": (0, 0.15, 0.1), "rot": deg(-8)}, "Core": {"scl": 0.85}}),
        (12, {}),
    ]))

    # Death: shake, plates fall off, body sinks, core goes dark
    body_drop = -1.3
    fallen = {f"Plate_{i}": {"loc": tuple(plate_out(i) * 1.0 + Vector((0, 0, -2.92 - body_drop))),
                             "rot": plate_tip_out(i, 90)} for i in range(4)}
    shake = lambda y: {"Body": {"rot": deg(0, y, 0)}, "Core": {"scl": 1.3}}
    clips.append(new_clip(rig, "Death", 0, 72, [
        (0, {}), (3, shake(6)), (6, shake(-6)), (9, shake(6)), (12, shake(-6)),
        (14, {"Core": {"scl": 1.45}}),
        (40, {"Body": {"loc": (0, 0, body_drop), "rot": deg(6, 0, 0)}, "Core": {"scl": 0.3},
              **fallen,
              "Arm.L": {"loc": (0.4, 0, -0.85), "rot": deg(0, 20, 0)},
              "Arm.R": {"loc": (-0.4, 0, -0.85), "rot": deg(0, -20, 0)}}),
        (72, {"Body": {"loc": (0, 0, body_drop), "rot": deg(6, 0, 0)}, "Core": {"scl": 0.3},
              **fallen,
              "Arm.L": {"loc": (0.4, 0, -0.85), "rot": deg(0, 20, 0)},
              "Arm.R": {"loc": (-0.4, 0, -0.85), "rot": deg(0, -20, 0)}}),
    ]))

    rig.animation_data.action = bpy.data.actions["Idle"]
    return clips


# ---------------------------------------------------------------- export

def export(rig, mesh):
    os.makedirs(os.path.dirname(FBX_PATH), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
    )
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)


def main():
    reset_scene()
    mats = {
        "hull": make_material("Sentinel_Hull", (0.07, 0.08, 0.10), metallic=0.85, roughness=0.35),
        "trim": make_material("Sentinel_Trim", (0.30, 0.32, 0.36), metallic=0.9, roughness=0.3),
        "core": make_material("Sentinel_Core", (1.0, 0.3, 0.05), emission=(1.0, 0.25, 0.04), strength=12.0),
        "glow": make_material("Sentinel_Glow", (1.0, 0.45, 0.1), emission=(1.0, 0.4, 0.08), strength=6.0),
    }
    mesh = build_mesh(mats)
    rig = build_rig(mesh)
    clips = build_clips(rig)
    export(rig, mesh)
    print(f"SENTINEL_OK verts={len(mesh.data.vertices)} clips={[c.name for c in clips]}")


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
