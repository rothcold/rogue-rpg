"""Generate the G4 final low-poly mini-boss and its authored combat clips."""

from __future__ import annotations

import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import generate_g1_player as common


ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "assets" / "models" / "g4"
SOURCE = OUTPUT / "source"
GLB = OUTPUT / "boss_g4.glb"
BLEND = SOURCE / "boss_g4.blend"

TISSUE = (0.035, 0.025, 0.040, 1.0)
TISSUE_MID = (0.17, 0.08, 0.10, 1.0)
CERAMIC = (0.58, 0.50, 0.42, 1.0)
CLAMP = (0.18, 0.15, 0.16, 1.0)
CORE_RED = (0.72, 0.012, 0.025, 1.0)
CORE_DARK = (0.30, 0.008, 0.014, 1.0)


def create_armature() -> bpy.types.Object:
    data = bpy.data.armatures.new("BossRig")
    armature = bpy.data.objects.new("BossRig", data)
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    definitions = {
        "Root": ((0.0, 0.0, 0.0), (0.0, 0.0, 0.30), None),
        "Body": ((0.0, 0.02, 0.42), (0.0, -0.10, 1.25), "Root"),
        "Core": ((0.0, -0.42, 0.88), (0.0, -0.42, 1.16), "Body"),
        "WeaponArm": ((0.0, -0.25, 0.90), (0.0, -0.92, 0.62), "Body"),
        "WeaponTip": ((0.0, -2.18, 0.48), (0.0, -2.30, 0.44), "WeaponArm"),
        "Restraint": ((0.0, 0.10, 1.18), (0.0, 0.12, 1.58), "Body"),
        "CapacitorL": ((-0.38, 0.25, 1.02), (-0.66, 0.48, 1.78), "Body"),
        "CapacitorR": ((0.38, 0.25, 1.02), (0.66, 0.48, 1.78), "Body"),
        "LegFrontL": ((-0.56, -0.24, 0.70), (-0.88, -0.84, 0.08), "Body"),
        "LegFrontR": ((0.56, -0.24, 0.70), (0.88, -0.84, 0.08), "Body"),
        "LegMidL": ((-0.64, 0.02, 0.63), (-1.02, 0.04, 0.08), "Body"),
        "LegMidR": ((0.64, 0.02, 0.63), (1.02, 0.04, 0.08), "Body"),
        "LegRearL": ((-0.50, 0.30, 0.65), (-0.82, 0.82, 0.08), "Body"),
        "LegRearR": ((0.50, 0.30, 0.65), (0.82, 0.82, 0.08), "Body"),
    }
    bones: dict[str, bpy.types.EditBone] = {}
    for name, (head, tail, parent_name) in definitions.items():
        bone = data.edit_bones.new(name)
        bone.head = head
        bone.tail = tail
        bone.use_deform = True
        if parent_name:
            bone.parent = bones[parent_name]
        bones[name] = bone
    bpy.ops.object.mode_set(mode="POSE")
    for bone in armature.pose.bones:
        bone.rotation_mode = "XYZ"
    bpy.ops.object.mode_set(mode="OBJECT")
    armature.select_set(False)
    return armature


def join_meshes(meshes: list[bpy.types.Object], name: str) -> bpy.types.Object:
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    joined = meshes[0]
    joined.name = name
    joined.data.name = f"{name}_Mesh"
    bpy.ops.object.material_slot_remove_unused()
    joined.select_set(False)
    return joined


def create_meshes(
    armature: bpy.types.Object,
    body_material: bpy.types.Material,
    core_material: bpy.types.Material,
) -> list[bpy.types.Object]:
    entries: list[tuple[bpy.types.Object, str]] = []

    def add(obj: bpy.types.Object, bone: str) -> None:
        entries.append((obj, bone))

    add(common.add_ico("BodyMass", (0.0, 0.05, 0.88), (0.94, 0.76, 0.50),
                        body_material, TISSUE, 2), "Body")
    add(common.add_ico("ForwardMass", (0.0, -0.42, 0.86), (1.02, 0.46, 0.38),
                        body_material, TISSUE_MID, 2), "Body")
    add(common.add_cube("BackCarapace", (0.0, 0.45, 1.02), (0.72, 0.27, 0.17),
                         (-0.10, 0.0, 0.0), body_material, CERAMIC), "Body")
    for side in (-1.0, 1.0):
        suffix = "L" if side < 0 else "R"
        add(common.add_cube(
            f"ShoulderPlate{suffix}", (0.66 * side, -0.28, 1.00),
            (0.34, 0.22, 0.14), (0.02, 0.14 * side, -0.10 * side),
            body_material, CERAMIC), "Body")

    add(common.add_ico("PrimaryCore", (0.0, -0.79, 0.94), (0.27, 0.14, 0.23),
                        core_material, None, 2), "Core")
    add(common.add_ico("CoreBeacon", (0.0, 0.05, 1.42), (0.18, 0.14, 0.10),
                        core_material, None, 2), "Core")
    for side in (-1.0, 1.0):
        add(common.add_ico(
            f"SecondaryCore{'L' if side < 0 else 'R'}",
            (0.58 * side, 0.04, 1.08), (0.13, 0.09, 0.15),
            core_material, CORE_DARK, 1), "Body")

    add(common.add_segment("RestraintYoke", (-0.78, 0.08, 1.38),
                            (0.78, 0.08, 1.38), 0.075, body_material, CLAMP, 8),
        "Restraint")
    add(common.add_segment("RestraintSpine", (0.0, 0.12, 0.92),
                            (0.0, 0.12, 1.70), 0.065, body_material, CLAMP, 8),
        "Restraint")

    legs = {
        "LegFrontL": ((-0.54, -0.23, 0.70), (-0.90, -0.84, 0.09)),
        "LegFrontR": ((0.54, -0.23, 0.70), (0.90, -0.84, 0.09)),
        "LegMidL": ((-0.66, 0.00, 0.64), (-1.04, 0.02, 0.09)),
        "LegMidR": ((0.66, 0.00, 0.64), (1.04, 0.02, 0.09)),
        "LegRearL": ((-0.50, 0.29, 0.65), (-0.83, 0.83, 0.09)),
        "LegRearR": ((0.50, 0.29, 0.65), (0.83, 0.83, 0.09)),
    }
    for bone, (start, end) in legs.items():
        add(common.add_segment(f"{bone}Tissue", start, end, 0.15,
                                body_material, TISSUE, 10), bone)
        midpoint = tuple(Vector(start).lerp(Vector(end), 0.52))
        add(common.add_cube(f"{bone}JointClamp", midpoint, (0.18, 0.14, 0.12),
                             (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), bone)
        add(common.add_cube(f"{bone}Foot", end, (0.23, 0.31, 0.065),
                             (0.0, 0.0, 0.0), body_material, CERAMIC, 0.025), bone)

    add(common.add_segment("RamTendon", (0.0, -0.28, 0.88),
                            (0.0, -1.00, 0.61), 0.21, body_material, TISSUE_MID, 10),
        "WeaponArm")
    for side in (-1.0, 1.0):
        suffix = "L" if side < 0 else "R"
        add(common.add_segment(
            f"InnerRam{suffix}", (0.30 * side, -0.55, 0.72),
            (0.30 * side, -1.38, 0.54), 0.13, body_material, CLAMP, 8),
            "WeaponArm")
        add(common.add_segment(
            f"OuterRam{suffix}", (0.30 * side, -1.02, 0.60),
            (0.30 * side, -2.18, 0.46), 0.12, body_material, CERAMIC, 8),
            "WeaponTip")
    add(common.add_cube("RamCrossClamp", (0.0, -1.04, 0.62), (0.48, 0.13, 0.11),
                         (0.0, 0.0, 0.0), body_material, CLAMP), "WeaponArm")

    for side in (-1.0, 1.0):
        bone = "CapacitorL" if side < 0 else "CapacitorR"
        suffix = "L" if side < 0 else "R"
        add(common.add_segment(
            f"CapacitorStalk{suffix}", (0.36 * side, 0.22, 1.02),
            (0.67 * side, 0.48, 1.76), 0.11, body_material, TISSUE_MID, 8), bone)
        add(common.add_cube(
            f"CapacitorPlate{suffix}", (0.67 * side, 0.48, 1.60),
            (0.22, 0.13, 0.42), (0.10, 0.0, -0.16 * side),
            body_material, CERAMIC, 0.035), bone)
        add(common.add_segment(
            f"CapacitorClamp{suffix}", (0.50 * side, 0.36, 1.31),
            (0.79 * side, 0.54, 1.90), 0.045, body_material, CLAMP, 6), bone)

    output: list[bpy.types.Object] = []
    for obj, bone in entries:
        common.bind_to_bone(obj, armature, bone)
        output.append(obj)
    body_meshes = [obj for obj in output if obj.data.materials[0] == body_material]
    core_meshes = [obj for obj in output if obj.data.materials[0] == core_material]
    return [
        join_meshes(body_meshes, "BossBody"),
        join_meshes(core_meshes, "CoreBeacon"),
    ]


def create_animations(armature: bpy.types.Object) -> list[bpy.types.Action]:
    armature.animation_data_create()
    actions = [
        common.create_action(
            armature, "idle",
            [(1, {"Body": (0.02, 0.0, 0.0)}, {}),
             (16, {"Body": (-0.02, 0.0, 0.0)}, {"Body": (0.0, 0.0, 0.035)}),
             (31, {"Body": (0.02, 0.0, 0.0)}, {})], True),
        common.create_action(
            armature, "move",
            [(1, {"LegFrontL": (0.18, 0.0, 0.0), "LegMidR": (0.15, 0.0, 0.0),
                  "LegRearL": (0.12, 0.0, 0.0),
                  "LegFrontR": (-0.16, 0.0, 0.0), "LegMidL": (-0.13, 0.0, 0.0),
                  "LegRearR": (-0.11, 0.0, 0.0)}, {}),
             (10, {"LegFrontL": (-0.16, 0.0, 0.0), "LegMidR": (-0.13, 0.0, 0.0),
                   "LegRearL": (-0.11, 0.0, 0.0),
                   "LegFrontR": (0.18, 0.0, 0.0), "LegMidL": (0.15, 0.0, 0.0),
                   "LegRearR": (0.12, 0.0, 0.0)}, {"Body": (0.0, 0.0, 0.04)}),
             (19, {"LegFrontL": (0.18, 0.0, 0.0), "LegMidR": (0.15, 0.0, 0.0),
                   "LegRearL": (0.12, 0.0, 0.0),
                   "LegFrontR": (-0.16, 0.0, 0.0), "LegMidL": (-0.13, 0.0, 0.0),
                   "LegRearR": (-0.11, 0.0, 0.0)}, {})], True),
        common.create_action(
            armature, "melee_windup",
            [(1, {}, {}), (11, {"Body": (0.13, 0.0, 0.0),
                                "WeaponArm": (0.18, 0.0, 0.0)},
                            {"WeaponTip": (0.0, 0.36, 0.0)}),
             (22, {"Body": (0.20, 0.0, 0.0), "WeaponArm": (0.26, 0.0, 0.0)},
              {"WeaponTip": (0.0, 0.36, 0.0)})], False),
        common.create_action(
            armature, "melee_attack",
            [(1, {"Body": (-0.10, 0.0, 0.0)}, {}),
             (4, {"Body": (-0.17, 0.0, 0.0), "WeaponArm": (-0.12, 0.0, 0.0)}, {}),
             (8, {"Body": (-0.05, 0.0, 0.0)}, {}), (13, {}, {})], False),
        common.create_action(
            armature, "ranged_windup",
            [(1, {}, {}),
             (10, {"CapacitorL": (0.0, -0.18, -0.28),
                   "CapacitorR": (0.0, 0.18, 0.28),
                   "Restraint": (-0.08, 0.0, 0.0)}, {}),
             (22, {"CapacitorL": (0.0, -0.32, -0.48),
                   "CapacitorR": (0.0, 0.32, 0.48),
                   "Restraint": (-0.16, 0.0, 0.0)}, {})], False),
        common.create_action(
            armature, "ranged_fire",
            [(1, {"CapacitorL": (0.0, -0.32, -0.48),
                  "CapacitorR": (0.0, 0.32, 0.48)}, {}),
             (3, {"Body": (0.10, 0.0, 0.0),
                  "CapacitorL": (0.0, -0.18, -0.24),
                  "CapacitorR": (0.0, 0.18, 0.24)}, {}),
             (8, {}, {})], False),
        common.create_action(
            armature, "hurt",
            [(1, {}, {}), (4, {"Body": (0.08, 0.0, 0.18),
                               "Restraint": (0.0, 0.0, 0.20)}, {}), (10, {}, {})],
            False),
        common.create_action(
            armature, "death",
            [(1, {}, {}),
             (15, {"Body": (0.0, 1.08, 0.20),
                   "CapacitorL": (0.0, 0.0, -0.45),
                   "CapacitorR": (0.0, 0.0, 0.45)}, {"Body": (0.0, 0.0, -0.18)}),
             (30, {"Body": (0.0, 1.42, 0.28),
                   "CapacitorL": (0.0, 0.0, -0.72),
                   "CapacitorR": (0.0, 0.0, 0.72)}, {"Body": (0.0, 0.0, -0.40)})],
            False),
    ]
    armature.animation_data.action = None
    return actions


def main() -> None:
    common.clear_scene()
    body, core = common.create_materials()
    body.name = "MAT_BossBodyAtlas"
    core.name = "MAT_BossCore"
    core.diffuse_color = CORE_RED
    principled = core.node_tree.nodes.get("Principled BSDF")
    common.principled_input(principled, "Base Color").default_value = CORE_RED
    common.principled_input(principled, "Emission Color", "Emission").default_value = CORE_RED
    armature = create_armature()
    meshes = create_meshes(armature, body, core)
    actions = create_animations(armature)
    armature.rotation_euler[2] = math.pi
    common.OUTPUT_DIRECTORY = OUTPUT
    common.SOURCE_DIRECTORY = SOURCE
    common.GLB_PATH = GLB
    common.BLEND_PATH = BLEND
    common.save_and_export(armature, meshes)
    triangles = 0
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangles += len(obj.data.loop_triangles)
    print(
        "G4_BOSS_EXPORT_PASS "
        f"glb={GLB} blend={BLEND} meshes={len(meshes)} triangles={triangles} "
        f"bones={len(armature.data.bones)} materials={len(bpy.data.materials)} "
        f"animations={len(actions)}"
    )


if __name__ == "__main__":
    main()
