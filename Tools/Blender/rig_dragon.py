"""
Skeleton, skin weights and animations for the Cinder Wyrm.
Used by export_dragon.py, not run on its own.

All bones point along +Y with no roll, so a bone's rotation axes line up with
the world at rest:
    X rotation  = pitch (positive tips the part forward/down, toward -Y)
    Y rotation  = roll  (for a left wing, positive swings it down)
    Z rotation  = yaw   (positive turns toward the dragon's left, +X)
Right-side bones get their Y and Z mirrored automatically by sym().
"""

import math

import bmesh
import bpy
from mathutils import Vector
from mathutils.geometry import intersect_point_line

FPS = 24

# name, parent, head, end of the segment used for skinning, rough body radius there
SPINE = [
    ("Root", None, (0, 0, 0), None, 1),
    ("Hips", "Root", (0, 2.6, 3.35), ((0, 4.0, 3.0), (0, 1.0, 3.55)), 1.45),
    ("Spine", "Hips", (0, 1.0, 3.55), ((0, 1.0, 3.55), (0, -0.6, 3.6)), 1.7),
    ("Chest", "Spine", (0, -0.6, 3.6), ((0, -0.6, 3.6), (0, -1.9, 3.6)), 1.6),
    ("Neck1", "Chest", (0, -1.9, 3.6), ((0, -1.9, 3.6), (0, -2.9, 4.4)), 1.35),
    ("Neck2", "Neck1", (0, -2.9, 4.4), ((0, -2.9, 4.4), (0, -3.4, 5.3)), 1.15),
    ("Neck3", "Neck2", (0, -3.4, 5.3), ((0, -3.4, 5.3), (0, -3.5, 6.2)), 1.0),
    ("Neck4", "Neck3", (0, -3.5, 6.2), ((0, -3.5, 6.2), (0, -3.8, 7.05)), 0.9),
    ("Neck5", "Neck4", (0, -3.8, 7.05), ((0, -3.8, 7.05), (0, -4.4, 7.85)), 0.8),
    ("Head", "Neck5", (0, -4.4, 7.85), ((0, -4.5, 8.1), (0, -7.65, 7.75)), 0.65),
    ("Jaw", "Head", (0, -4.9, 7.75), ((0, -5.1, 7.6), (0, -7.3, 6.7)), 0.4),
    ("Tail1", "Hips", (0, 4.0, 3.0), ((0, 4.0, 3.0), (0, 5.6, 2.4)), 1.0),
    ("Tail2", "Tail1", (0, 5.6, 2.4), ((0, 5.6, 2.4), (0.4, 7.5, 1.7)), 0.7),
    ("Tail3", "Tail2", (0.4, 7.5, 1.7), ((0.4, 7.5, 1.7), (0.6, 9.5, 1.1)), 0.5),
    ("Tail4", "Tail3", (0.6, 9.5, 1.1), ((0.6, 9.5, 1.1), (0.4, 11.5, 0.7)), 0.35),
    ("Tail5", "Tail4", (0.4, 11.5, 0.7), ((0.4, 11.5, 0.7), (0, 13.5, 0.45)), 0.22),
    ("Tail6", "Tail5", (0, 13.5, 0.45), ((0, 13.5, 0.45), (0, 16.6, 0.35)), 0.18),
]

FINGER_TIPS = [(11.8, 1.0, 7.4), (11.0, 4.0, 5.4), (8.8, 6.3, 3.9), (5.6, 6.0, 3.6)]


def side_bones(s, tag):
    def m(x, y, z):
        return (x * s, y, z)

    bones = [
        (f"FrontLeg.{tag}", "Chest", m(1.25, -1.7, 3.0), (m(1.25, -1.7, 3.0), m(1.75, -2.4, 1.85)), 0.6),
        (f"FrontShin.{tag}", f"FrontLeg.{tag}", m(1.75, -2.4, 1.85), (m(1.75, -2.4, 1.85), m(1.6, -2.1, 0.6)), 0.42),
        (f"FrontFoot.{tag}", f"FrontShin.{tag}", m(1.6, -2.1, 0.6), (m(1.6, -2.1, 0.6), m(1.65, -3.4, 0.12)), 0.3),
        (f"HindLeg.{tag}", "Hips", m(1.35, 2.8, 2.9), (m(1.35, 2.8, 2.9), m(1.95, 1.7, 1.7)), 0.8),
        (f"HindShin.{tag}", f"HindLeg.{tag}", m(1.95, 1.7, 1.7), (m(1.95, 1.7, 1.7), m(1.85, 3.2, 0.75)), 0.5),
        (f"HindFoot.{tag}", f"HindShin.{tag}", m(1.85, 3.2, 0.75), (m(1.85, 3.2, 0.75), m(1.85, 1.7, 0.12)), 0.35),
        (f"WingArm.{tag}", "Chest", m(1.0, -1.2, 4.6), (m(1.0, -1.2, 4.6), m(3.6, -0.6, 6.9)), 0.4),
        (f"WingFore.{tag}", f"WingArm.{tag}", m(3.6, -0.6, 6.9), (m(3.6, -0.6, 6.9), m(6.6, 0.6, 8.6)), 0.25),
    ]
    for i, tip in enumerate(FINGER_TIPS, start=1):
        bones.append((f"Finger{i}.{tag}", f"WingFore.{tag}", m(6.6, 0.6, 8.6), (m(6.6, 0.6, 8.6), m(*tip)), 0.18))
    return bones


BONES = SPINE + side_bones(1, "L") + side_bones(-1, "R")


# ---------------------------------------------------------------- skeleton

def build_rig(mesh):
    data = bpy.data.armatures.new("DragonRig")
    rig = bpy.data.objects.new("DragonRig", data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, _, _ in BONES:
        b = data.edit_bones.new(name)
        b.head = head
        b.tail = Vector(head) + Vector((0, 0.3, 0))
        b.roll = 0
        if parent:
            b.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"

    skin(mesh)
    mesh.parent = rig
    mesh.modifiers.new("Armature", "ARMATURE").object = rig
    return rig


def skin(mesh):
    """Weights each vertex to the nearest few bones. Distances are divided by how
    thick the body is around each bone, so a fat chest doesn't lose to a thin leg.
    Small loose parts (horns, teeth, spikes, plates) follow one spot so they don't bend apart."""
    skinned = [(name, Vector(seg[0]), Vector(seg[1]), radius)
               for name, _, _, seg, radius in BONES if seg]
    groups = {name: mesh.vertex_groups.new(name=name) for name, *_ in skinned}

    def weights_at(point, only=None, by_thickness=True):
        scored = []
        for name, a, b, radius in skinned:
            if only and name not in only:
                continue
            closest, t = intersect_point_line(point, a, b)
            if t < 0:
                closest = a
            elif t > 1:
                closest = b
            d = (point - closest).length
            scored.append((d / radius if by_thickness else d, name))
        scored.sort()
        top = scored[:4]
        raw = [(1.0 / (d ** 4 + 1e-4), name) for d, name in top]
        total = sum(w for w, _ in raw)
        return [(w / total, name) for w, name in raw if w / total > 0.01]

    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    bm.verts.ensure_lookup_table()
    seen = set()
    for start in bm.verts:
        if start.index in seen:
            continue
        island, stack = [], [start]
        seen.add(start.index)
        while stack:
            v = stack.pop()
            island.append(v)
            for e in v.link_edges:
                o = e.other_vert(v)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
        centre = sum((v.co for v in island), Vector()) / len(island)
        if len(island) >= 30 and abs(centre.x) > 3:
            # wing skin: only the wing bones (plus the back where it joins the body),
            # measured by plain distance so the thick body bones don't pull it along
            tag = "L" if centre.x > 0 else "R"
            wing = {n for n, *_ in skinned if n.endswith("." + tag) and (n.startswith("Wing") or n.startswith("Finger"))}
            wing |= {"Spine", "Hips"}
            for v in island:
                for w, name in weights_at(v.co, only=wing, by_thickness=False):
                    groups[name].add([v.index], w, "REPLACE")
        elif len(island) < 1500:
            shared = weights_at(centre)
            for w, name in shared:
                groups[name].add([v.index for v in island], w, "REPLACE")
        else:
            for v in island:
                for w, name in weights_at(v.co):
                    groups[name].add([v.index], w, "REPLACE")
    bm.free()


# ---------------------------------------------------------------- pose helpers

def sym(pose, bone, x=0.0, y=0.0, z=0.0):
    """Sets a left/right pair. Values are for the left side; the right is mirrored."""
    pose[f"{bone}.L"] = (x, y, z)
    pose[f"{bone}.R"] = (x, -y, -z)


def wings_folded(p, amount=1.0, flutter=0.0):
    """Tucks the wings along the back. amount 0 = spread (rest), 1 = fully folded."""
    # arm swings back, forearm folds forward along it, fingers fold back again (like a bat)
    a = amount
    sym(p, "WingArm", -20 * a, 35 * a + flutter, 85 * a)
    sym(p, "WingFore", 0, 20 * a, -155 * a)
    for i in range(1, 5):
        sym(p, f"Finger{i}", 0, 15 * a, (160 + 4 * i) * a)


def tail_wave(p, phase, size=6.0, lift=0.0):
    for i in range(1, 7):
        p[f"Tail{i}"] = (lift, 0, size * math.sin(phase - i * 0.7) * (0.5 + i * 0.15))


def key_pose(rig, frame, pose, root_loc=(0, 0, 0)):
    for pb in rig.pose.bones:
        x, y, z = pose.get(pb.name, (0, 0, 0))
        pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
        pb.location = root_loc if pb.name == "Root" else (0, 0, 0)
        pb.scale = (1, 1, 1)
        pb.keyframe_insert("rotation_euler", frame=frame)
        pb.keyframe_insert("location", frame=frame)
        pb.keyframe_insert("scale", frame=frame)


def clip(rig, name, end, keys, loop=False):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    for frame, pose, *loc in keys:
        key_pose(rig, frame, pose, loc[0] if loc else (0, 0, 0))
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, end
    action.use_cyclic = loop
    return name


# ---------------------------------------------------------------- the poses

def standing(breath=0.0, look=0.0, jaw=-14.0, fold=1.0, tail=0.0):
    p = {}
    p["Spine"] = (breath, 0, 0)
    p["Chest"] = (-breath, 0, 0)
    p["Neck2"] = (-3, 0, look * 0.3)
    p["Neck4"] = (3, 0, look * 0.4)
    p["Head"] = (4, 0, look * 0.3)
    p["Jaw"] = (jaw, 0, 0)
    wings_folded(p, fold)
    tail_wave(p, tail)
    return p


def animate(rig):
    rig.animation_data_create()
    clips = []

    # Idle: slow breathing, head looks around, tail drifts
    keys = []
    for f in range(0, 61, 6):
        t = f / 60 * 2 * math.pi
        keys.append((f, standing(breath=2.5 * math.sin(t), look=8 * math.sin(t * 0.5 + 1),
                                 jaw=-14 + 3 * math.sin(t), tail=t), (0, 0, 0.05 * math.sin(t))))
    clips.append(clip(rig, "Idle", 60, keys, loop=True))

    # Walk: diagonal gait, front-left moves with hind-right
    keys = []
    for f in range(0, 33, 2):
        t = f / 32 * 2 * math.pi
        p = standing(look=0, tail=t * 1.0)
        swing, lift = math.sin(t), max(0.0, math.cos(t))
        for side, phase in (("L", 0.0), ("R", math.pi)):
            s = math.sin(t + phase)
            l = max(0.0, math.cos(t + phase))
            p[f"FrontLeg.{side}"] = (-22 * s, 0, 0)
            p[f"FrontShin.{side}"] = (-25 * l, 0, 0)
            p[f"FrontFoot.{side}"] = (30 * l, 0, 0)
        for side, phase in (("R", 0.0), ("L", math.pi)):
            s = math.sin(t + phase)
            l = max(0.0, math.cos(t + phase))
            p[f"HindLeg.{side}"] = (-20 * s, 0, 0)
            p[f"HindShin.{side}"] = (20 * l, 0, 0)
            p[f"HindFoot.{side}"] = (-15 * l, 0, 0)
        p["Hips"] = (0, 3 * swing, 4 * swing)
        p["Chest"] = (0, -3 * swing, -4 * swing)
        p["Neck2"] = (-3 + 3 * abs(swing), 0, 3 * swing)
        keys.append((f, p, (0, 0, 0.12 * abs(math.cos(t)) - 0.06)))
    clips.append(clip(rig, "Walk", 32, keys, loop=True))

    # Bite: pull the head back, then snap forward and down
    rest = standing()
    wind = standing(jaw=8)
    for b, v in (("Neck1", -10), ("Neck2", -12), ("Neck3", -8), ("Head", -18)):
        wind[b] = (v, 0, 0)
    strike = standing(jaw=14)
    for b, v in (("Neck1", 18), ("Neck2", 18), ("Neck3", 14), ("Neck4", 10), ("Head", 22), ("Chest", 6)):
        strike[b] = (v, 0, 0)
    snap = dict(strike)
    snap["Jaw"] = (-22, 0, 0)
    clips.append(clip(rig, "Bite", 30, [(0, rest), (10, wind), (14, strike), (16, snap), (21, snap), (30, rest)]))

    # TailSwipe: twist the body one way, then whip the tail across
    load = standing(fold=0.8)
    load["Hips"] = (0, 0, -18)
    load["Chest"] = (0, 0, 10)
    for i in range(1, 7):
        load[f"Tail{i}"] = (0, 0, 12)
    whip = standing(fold=0.8)
    whip["Hips"] = (0, 0, 22)
    whip["Chest"] = (0, 0, -12)
    whip["Neck2"] = (0, 0, -10)
    for i in range(1, 7):
        whip[f"Tail{i}"] = (0, 0, -16 - i * 2)
    follow = standing(fold=0.8)
    follow["Hips"] = (0, 0, 12)
    for i in range(1, 7):
        follow[f"Tail{i}"] = (0, 0, -8)
    clips.append(clip(rig, "TailSwipe", 40, [(0, rest), (12, load), (19, whip), (26, follow), (40, rest)]))

    # FireBreath: rear back with the throat glowing, then breathe at the ground ahead
    inhale = standing(jaw=-20, fold=0.4)
    for b, v in (("Chest", -10), ("Neck1", -14), ("Neck2", -12), ("Neck3", -8), ("Head", -22)):
        inhale[b] = (v, 0, 0)
    breathe = standing(jaw=20, fold=0.5)
    for b, v in (("Chest", 4), ("Neck1", 10), ("Neck2", 12), ("Neck3", 8), ("Neck4", 6), ("Head", 26)):
        breathe[b] = (v, 0, 0)
    keys = [(0, rest), (14, inhale, (0, 0, 0.25)), (20, breathe)]
    for f in range(24, 49, 6):
        p = dict(breathe)
        p["Neck2"] = (12, 0, 6 * math.sin(f * 0.4))
        p["Head"] = (26 + 2 * math.sin(f * 0.9), 0, 0)
        keys.append((f, p))
    keys.append((60, rest))
    clips.append(clip(rig, "FireBreath", 60, keys))

    # Roar: rear up on the back legs, wings flared, head thrown back
    rear = standing(jaw=30, fold=0.0)
    rear["Root"] = (-18, 0, 0)
    for b, v in (("Neck1", -6), ("Neck2", -8), ("Neck3", -6), ("Head", -24)):
        rear[b] = (v, 0, 0)
    sym(rear, "FrontLeg", -45, 0, 0)
    sym(rear, "FrontShin", -40, 0, 0)
    sym(rear, "HindLeg", 18, 0, 0)
    sym(rear, "WingArm", -10, -20, 0)
    for i in range(1, 7):
        rear[f"Tail{i}"] = (4, 0, 0)
    shake = dict(rear)
    shake["Head"] = (-24, 0, 8)
    shake2 = dict(rear)
    shake2["Head"] = (-24, 0, -8)
    lift = (0, 0, 0.9)
    clips.append(clip(rig, "Roar", 48, [(0, rest), (12, rear, lift), (20, shake, lift), (28, shake2, lift),
                                        (34, rear, lift), (48, rest)]))

    # Fly: big wing beats, legs tucked, tail trailing
    keys = []
    for f in range(0, 25, 2):
        t = f / 24 * 2 * math.pi
        p = {}
        beat = math.cos(t)              # 1 = wings up, -1 = wings down
        sym(p, "WingArm", 0, -30 * beat + 5, 8 * math.sin(t))
        sym(p, "WingFore", 0, -18 * math.cos(t - 0.6), 0)
        for i in range(1, 5):
            sym(p, f"Finger{i}", 0, -10 * math.cos(t - 1.0), 0)
        sym(p, "FrontLeg", 35, 0, 0)
        sym(p, "FrontShin", -50, 0, 0)
        sym(p, "HindLeg", 55, 0, 0)
        sym(p, "HindShin", 20, 0, 0)
        p["Neck1"] = (-8, 0, 0)
        p["Neck3"] = (6, 0, 0)
        p["Head"] = (10, 0, 0)
        p["Jaw"] = (-16, 0, 0)
        tail_wave(p, t, size=4, lift=-3)
        keys.append((f, p, (0, 0, 6 + 0.5 * beat)))
    clips.append(clip(rig, "Fly", 24, keys, loop=True))

    # Hit: flinch away and back
    flinch = standing(jaw=10, fold=0.85)
    for b, v in (("Chest", -6), ("Neck2", -10), ("Neck4", -8), ("Head", -16)):
        flinch[b] = (v, 0, 0)
    flinch["Neck3"] = (0, 0, 10)
    clips.append(clip(rig, "Hit", 12, [(0, rest), (3, flinch, (0, 0.3, 0.1)), (12, rest)]))

    # Death: stagger, rear up one last time, then roll onto its side
    stagger = standing(jaw=25, fold=0.6)
    stagger["Root"] = (-8, 0, 0)
    for b, v in (("Neck2", -10), ("Head", -20)):
        stagger[b] = (v, 0, 0)
    fall = standing(jaw=30, fold=0.4)
    fall["Root"] = (0, 72, 0)
    for b, v in (("Neck1", 8), ("Neck2", 12), ("Neck3", 10), ("Head", 18)):
        fall[b] = (v, 0, 8)
    sym(fall, "FrontLeg", -20, 10, 0)
    sym(fall, "HindLeg", 15, 10, 0)
    for i in range(1, 7):
        fall[f"Tail{i}"] = (0, 0, 6)
    still = dict(fall)
    still["Jaw"] = (34, 0, 0)
    clips.append(clip(rig, "Death", 72, [(0, rest), (14, stagger, (0, 0, 0.3)), (40, fall, (0, 0, 0.7)),
                                         (48, still, (0, 0, 0.55)), (72, still, (0, 0, 0.55))]))

    # the plain rest pose (wings spread), so Unity can put the model back into it
    # when it lines up the hit zones with the bones
    clips.append(clip(rig, "Rest", 1, [(0, {}), (1, {})]))

    rig.animation_data.action = bpy.data.actions["Idle"]
    return clips
