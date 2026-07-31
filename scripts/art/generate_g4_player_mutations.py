"""Generate the three authored G4 player mutation mesh branches.

Run with:
    blender --background --factory-startup --python scripts/art/generate_g4_player_mutations.py

The parts deliberately share the player body material family. They are static
authored meshes mounted to dedicated bones in Main.tscn; gameplay still owns
all hit timing, damage, and existing VFX.
"""

from __future__ import annotations

import math
from pathlib import Path

import bpy
from mathutils import Vector


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
OUTPUT_DIRECTORY = REPOSITORY_ROOT / "assets" / "models" / "g4" / "player_mutations"
SOURCE_DIRECTORY = OUTPUT_DIRECTORY / "source"
BLEND_PATH = SOURCE_DIRECTORY / "player_mutations_g4.blend"

BODY_DARK = (0.018, 0.028, 0.045, 1.0)
BODY_MID = (0.11, 0.14, 0.17, 1.0)
CERAMIC = (0.64, 0.61, 0.53, 1.0)
CLAMP = (0.19, 0.21, 0.22, 1.0)


def clear_scene() -> None:
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for collection in (bpy.data.meshes, bpy.data.materials):
        for block in list(collection):
            collection.remove(block)


def principled_input(node: bpy.types.Node, *names: str):
    for name in names:
        if name in node.inputs:
            return node.inputs[name]
    raise KeyError(f"Missing Principled input: {names}")


def create_material() -> bpy.types.Material:
    material = bpy.data.materials.new("MAT_PlayerBodyAtlas")
    material.use_nodes = True
    material.diffuse_color = BODY_DARK
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    principled = nodes.get("Principled BSDF")
    vertex_color = nodes.new("ShaderNodeVertexColor")
    vertex_color.layer_name = "Color"
    links.new(vertex_color.outputs["Color"], principled_input(principled, "Base Color"))
    principled_input(principled, "Roughness").default_value = 0.68
    principled_input(principled, "Metallic").default_value = 0.12
    return material


def apply_vertex_color(mesh: bpy.types.Mesh, color: tuple[float, float, float, float]) -> None:
    attribute = mesh.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
    for datum in attribute.data:
        if hasattr(datum, "color_srgb"):
            datum.color_srgb = color
        else:
            datum.color = color


def finish_mesh(
    obj: bpy.types.Object,
    name: str,
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
) -> bpy.types.Object:
    obj.name = name
    obj.data.name = f"{name}_Mesh"
    obj.data.materials.append(material)
    apply_vertex_color(obj.data, color)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def add_cube(
    name: str,
    location: tuple[float, float, float],
    scale: tuple[float, float, float],
    rotation: tuple[float, float, float],
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
    bevel: float = 0.025,
) -> bpy.types.Object:
    bpy.ops.mesh.primitive_cube_add(size=2.0, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0.0:
        modifier = obj.modifiers.new("EdgeSoftening", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    return finish_mesh(obj, name, material, color)


def add_segment(
    name: str,
    start: tuple[float, float, float],
    end: tuple[float, float, float],
    radius: float,
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
    vertices: int = 8,
) -> bpy.types.Object:
    start_vector = Vector(start)
    end_vector = Vector(end)
    direction = end_vector - start_vector
    midpoint = (start_vector + end_vector) * 0.5
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices,
        radius=radius,
        depth=direction.length,
        location=midpoint,
    )
    obj = bpy.context.object
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    obj.rotation_mode = "XYZ"
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish_mesh(obj, name, material, color)


def add_wedge(
    name: str,
    profile: list[tuple[float, float]],
    half_width: float,
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
) -> bpy.types.Object:
    vertices = [(x, y, z) for x in (-half_width, half_width) for y, z in profile]
    count = len(profile)
    faces: list[tuple[int, ...]] = [
        tuple(range(count)),
        tuple(range(count, count * 2)),
    ]
    for index in range(count):
        next_index = (index + 1) % count
        faces.append((index, next_index, count + next_index, count + index))
    mesh = bpy.data.meshes.new(f"{name}_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bevel = obj.modifiers.new("ForgedEdge", "BEVEL")
    bevel.width = 0.025
    bevel.segments = 1
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    obj.select_set(False)
    return finish_mesh(obj, name, material, color)


def make_root(name: str) -> bpy.types.Object:
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    root.rotation_euler[2] = math.pi
    return root


def parent_all(root: bpy.types.Object, objects: list[bpy.types.Object]) -> None:
    for obj in objects:
        obj.parent = root


def create_whirling(material: bpy.types.Material) -> tuple[bpy.types.Object, list[bpy.types.Object]]:
    root = make_root("WhirlingBlade")
    objects = [
        add_segment("WhirlTendon", (0.0, 0.02, 0.0), (0.0, -0.58, -0.03), 0.105, material, BODY_DARK, 8),
        add_cube("WhirlHinge", (0.0, -0.52, -0.02), (0.17, 0.13, 0.12), (0.0, 0.0, 0.0), material, CLAMP),
        add_wedge(
            "SecondaryCeramicBlade",
            [
                (-0.42, 0.18),
                (-0.70, 0.30),
                (-1.50, 0.25),
                (-2.45, 0.07),
                (-2.75, -0.02),
                (-1.46, 0.05),
                (-0.64, 0.08),
            ],
            0.16,
            material,
            CERAMIC,
        ),
        add_cube("WhirlBladeClamp", (0.0, -0.72, 0.12), (0.21, 0.15, 0.08), (0.08, 0.0, 0.0), material, CLAMP),
    ]
    parent_all(root, objects)
    return root, objects


def create_aftershock(material: bpy.types.Material) -> tuple[bpy.types.Object, list[bpy.types.Object]]:
    root = make_root("Aftershock")
    objects = [
        add_cube("EmitterSpine", (0.0, -0.10, 0.0), (0.20, 0.32, 0.10), (0.18, 0.0, 0.0), material, BODY_DARK),
        add_cube("EmitterClampL", (-0.24, -0.12, 0.04), (0.08, 0.25, 0.08), (0.22, 0.14, -0.10), material, CLAMP),
        add_cube("EmitterClampR", (0.24, -0.12, 0.04), (0.08, 0.25, 0.08), (0.22, -0.14, 0.10), material, CLAMP),
        add_wedge(
            "EmitterFinL",
            [(-0.02, 0.02), (-0.36, 0.32), (-0.74, 0.12), (-0.34, -0.04)],
            0.055,
            material,
            CERAMIC,
        ),
        add_wedge(
            "EmitterFinR",
            [(-0.02, 0.02), (-0.36, 0.32), (-0.74, 0.12), (-0.34, -0.04)],
            0.055,
            material,
            CERAMIC,
        ),
        add_segment("EmitterCoilL", (-0.17, -0.32, 0.02), (-0.17, -0.66, 0.10), 0.045, material, BODY_MID, 6),
        add_segment("EmitterCoilR", (0.17, -0.32, 0.02), (0.17, -0.66, 0.10), 0.045, material, BODY_MID, 6),
    ]
    objects[4].location.x += 0.42
    objects[3].location.x -= 0.21
    objects[4].location.x += 0.21
    parent_all(root, objects)
    return root, objects


def create_piercing(material: bpy.types.Material) -> tuple[bpy.types.Object, list[bpy.types.Object]]:
    root = make_root("PiercingThrust")
    objects = [
        add_segment("PierceTendon", (0.0, 0.04, 0.0), (0.0, -0.72, 0.0), 0.085, material, BODY_DARK, 8),
        add_cube("PierceCollar", (0.0, -0.62, 0.0), (0.14, 0.20, 0.11), (0.0, 0.0, 0.0), material, CLAMP),
        add_wedge(
            "NeedleCeramic",
            [
                (-0.54, 0.12),
                (-0.88, 0.15),
                (-1.68, 0.07),
                (-1.92, 0.0),
                (-1.68, -0.07),
                (-0.88, -0.11),
            ],
            0.105,
            material,
            CERAMIC,
        ),
        add_cube("PierceGuideL", (-0.13, -0.96, 0.02), (0.045, 0.34, 0.055), (0.0, 0.0, 0.04), material, CLAMP, 0.015),
        add_cube("PierceGuideR", (0.13, -0.96, 0.02), (0.045, 0.34, 0.055), (0.0, 0.0, -0.04), material, CLAMP, 0.015),
    ]
    parent_all(root, objects)
    return root, objects


def export_part(root: bpy.types.Object, objects: list[bpy.types.Object], path: Path) -> None:
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root

    properties = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
    arguments = {
        "filepath": str(path),
        "export_format": "GLB",
        "use_selection": True,
        "export_yup": True,
        "export_apply": False,
        "export_animations": False,
        "export_morph": False,
        "export_cameras": False,
        "export_lights": False,
    }
    arguments = {key: value for key, value in arguments.items() if key in properties or key == "filepath"}
    bpy.ops.export_scene.gltf(**arguments)


def main() -> None:
    clear_scene()
    OUTPUT_DIRECTORY.mkdir(parents=True, exist_ok=True)
    SOURCE_DIRECTORY.mkdir(parents=True, exist_ok=True)
    material = create_material()
    parts = {
        "whirling_blade_g4.glb": create_whirling(material),
        "aftershock_g4.glb": create_aftershock(material),
        "piercing_thrust_g4.glb": create_piercing(material),
    }
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_PATH))

    triangle_counts: dict[str, int] = {}
    for filename, (root, objects) in parts.items():
        export_part(root, objects, OUTPUT_DIRECTORY / filename)
        triangle_count = 0
        for obj in objects:
            obj.data.calc_loop_triangles()
            triangle_count += len(obj.data.loop_triangles)
        triangle_counts[filename] = triangle_count

    print(
        "G4_PLAYER_MUTATIONS_EXPORT_PASS "
        f"blend={BLEND_PATH} parts={len(parts)} material_families=1 "
        + " ".join(
            f"{filename.removesuffix('.glb')}_triangles={count}"
            for filename, count in triangle_counts.items()
        )
    )


if __name__ == "__main__":
    main()
