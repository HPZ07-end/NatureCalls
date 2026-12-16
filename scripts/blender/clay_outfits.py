"""Blender 4.5: export NatureCalls-Clay-{style}.blend into the ClayImport staging directory.

Pass the four-file directory after --. Keep the intermediate binaries outside Assets.
"""

import struct
import sys
from pathlib import Path

import bpy


DYED_PARTS = {
    "Chest jacket", "Upper sleeve", "Fore sleeve", "Palace long coat",
    "Round work cap", "Rain cap", "Long coat panel", "Tricorne crown", "Upturned brim",
}


def material_slot(style, name, material):
    if style == "Prison":
        if name == "Uniform patch":
            return 3  # The importer routes the number patch to the dyed slot with custom UVs.
        return int(material.startswith("Charcoal"))
    if style == "Space":
        if name == "Clear helmet visor":
            return 2
        return int(material.startswith("Body accent"))
    return int(name in DYED_PARTS and not material.startswith("Antique gold"))


def export_character(stream, objects, style, deps):
    rig = next(obj for obj in objects if obj.type == "ARMATURE")
    for bone in rig.data.bones:
        stream.write(struct.pack("<32s3f", bone.name.encode(), *bone.head_local))
    for obj in objects:
        if obj.type != "MESH" or obj.name.startswith("Patch stitch"):
            continue
        parent = obj
        while parent.parent != rig:
            parent = parent.parent
        bone = parent.parent_bone
        if bone not in rig.data.bones:
            raise ValueError(obj.name)
        evaluated = obj.evaluated_get(deps)
        mesh = evaluated.to_mesh()
        mesh.calc_loop_triangles()
        transform = rig.matrix_world.inverted() @ evaluated.matrix_world
        normal_matrix = transform.to_3x3().inverted().transposed()
        for triangle in mesh.loop_triangles:
            material = mesh.materials[triangle.material_index]
            slot = material_slot(style, obj.name.split(".")[0], material.name)
            stream.write(struct.pack("<32sB3f", bone.encode(), slot, *material.diffuse_color[:3]))
            for loop in triangle.loops:
                vertex = mesh.vertices[mesh.loops[loop].vertex_index]
                point = transform @ vertex.co
                normal = (normal_matrix @ mesh.corner_normals[loop].vector).normalized()
                uv = (0, 0)
                if slot == 3:
                    local = point - transform.translation
                    uv = (.325 + local.x * .95, .652 + local.z * 1.5)
                stream.write(struct.pack("<8f", *point, *normal, *uv))
        evaluated.to_mesh_clear()


directory = Path(sys.argv[-1])
for outfit in ("Daily", "Palace", "Prison", "Space"):
    bpy.ops.wm.open_mainfile(filepath=str(directory / f"NatureCalls-Clay-{outfit}.blend"))
    graph = bpy.context.evaluated_depsgraph_get()
    for body in ("Swift", "Balanced", "Tall"):
        with (directory / f"{body}-{outfit}.bin").open("wb") as output:
            export_character(output, bpy.data.collections[body].objects, outfit, graph)
