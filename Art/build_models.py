"""Generate the original character meshes with Blender 4.3.

Run from the Unity project root with blender -b -t 2 -P Art/build_models.py.
Set EMBER_PREVIEW to a PNG path to also render the characters.
"""
import math
import os
from pathlib import Path
import struct

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources"
PALETTE = {
    "teal": (49, 162, 153), "light": (113, 220, 190),
    "shadow": (25, 68, 80), "skin": (235, 174, 133),
    "leather": (78, 47, 49), "gold": (238, 170, 81),
    "steel": (146, 183, 197), "stone": (95, 98, 119),
    "slate": (60, 67, 87), "amber": (255, 139, 43),
    "core": (255, 226, 129),
}
SLOTS = ("Body", "LeftLeg", "RightLeg", "Weapon", "Cape")
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

materials = {}
for name, rgb in PALETTE.items():
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*[channel / 255 for channel in rgb], 1)
    materials[name] = material

def attach(obj, color, slot, smooth=True):
    obj.data.materials.append(materials[color])
    obj["slot"] = slot
    for polygon in obj.data.polygons:
        polygon.use_smooth = smooth
    parts.append(obj)
    return obj

def ellipsoid(center, radii, color, slot="Body", angle=0, rock=False):
    if rock:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1, location=center)
    else:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=7, radius=1, location=center)
    obj = bpy.context.object
    obj.scale = radii
    obj.rotation_euler.y = angle
    return attach(obj, color, slot)

def segment(start, end, width, color, slot="Body"):
    start, end = Vector(start), Vector(end)
    delta = end - start
    obj = ellipsoid((start + end) / 2, (width, width, delta.length / 2 + width * .55), color, slot)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = delta.to_track_quat("Z", "Y")
    return obj

def cloth():
    vertices = []
    for row in range(5):
        t = row / 4
        for col in range(9):
            u = (col - 4) / 4
            vertices.append((u * (.135 + .13 * t),
                             .09 + .24 * t - .055 * u * u + .024 * math.cos(u * math.tau) * t,
                             .67 - .45 * t + .052 * u * u * t))
    faces = []
    for row in range(4):
        for col in range(8):
            i = row * 9 + col
            faces.append((i, i + 1, i + 10, i + 9))
    mesh = bpy.data.meshes.new("Scalloped cloak")
    mesh.from_pydata(vertices, [], faces)
    obj = bpy.data.objects.new("Scalloped cloak", mesh)
    bpy.context.collection.objects.link(obj)
    solidify = obj.modifiers.new("Cloth thickness", "SOLIDIFY")
    solidify.thickness = .023
    attach(obj, "teal", "Cape")

def ranger():
    ellipsoid((0, 0, .45), (.17, .125, .235), "shadow")
    ellipsoid((0, -.07, .42), (.174, .10, .061), "leather")
    ellipsoid((0, -.16, .43), (.044, .014, .042), "gold")
    ellipsoid((0, 0, .735), (.203, .179, .22), "teal")
    ellipsoid((0, -.139, .728), (.142, .052, .139), "shadow")
    ellipsoid((0, -.173, .721), (.10, .045, .105), "skin")
    ellipsoid((0, -.19, .661), (.104, .04, .057), "light")
    for side in (-1, 1):
        x = .111 * side
        slot = "LeftLeg" if side < 0 else "RightLeg"
        ellipsoid((x, .003, .233), (.085, .083, .16), "shadow", slot)
        ellipsoid((x, -.043, .095), (.082, .131, .094), "leather", slot)
        ellipsoid((.041 * side, -.213, .747), (.018, .012, .023), "shadow")
        ellipsoid((.176 * side, -.004, .54), (.105, .093, .11), "teal", angle=side * .35)
        segment((.185 * side, -.015, .52), (.16 * side, -.17, .411), .059, "shadow")
        ellipsoid((.16 * side, -.175, .419), (.066, .06, .058), "leather")
    ellipsoid((0, -.119, .569), (.049, .025, .04), "gold")
    cloth()
    segment((.105, -.14, .425), (.105, -.42, .425), .043, "leather", "Weapon")
    segment((.105, -.20, .452), (.105, -.45, .452), .020, "steel", "Weapon")
    for side in (-1, 1):
        tip = (.105 + side * .255, -.305, .427)
        segment((.105, -.399, .427), (.105 + side * .15, -.38, .427), .027, "gold", "Weapon")
        segment((.105 + side * .15, -.38, .427), tip, .022, "gold", "Weapon")
        segment(tip, (.105, -.20, .427), .008, "steel", "Weapon")

def golem():
    ellipsoid((0, .022, .48), (.25, .185, .231), "slate", rock=True)
    ellipsoid((0, -.041, .54), (.251, .168, .20), "stone", rock=True)
    ellipsoid((0, -.188, .54), (.116, .040, .122), "slate", rock=True)
    ellipsoid((0, -.218, .54), (.075, .044, .082), "amber", rock=True)
    ellipsoid((0, -.246, .54), (.042, .027, .046), "core", rock=True)
    ellipsoid((0, -.034, .767), (.17, .137, .131), "stone", rock=True)
    ellipsoid((0, -.145, .746), (.13, .033, .045), "slate", rock=True)
    for side in (-1, 1):
        x = .144 * side
        slot = "LeftLeg" if side < 0 else "RightLeg"
        ellipsoid((x, .014, .204), (.118, .11, .143), "slate", slot, rock=True)
        ellipsoid((x, -.059, .091), (.122, .16, .093), "stone", slot, rock=True)
        ellipsoid((.055 * side, -.173, .75), (.023, .013, .015), "core", rock=True)
        ellipsoid((.266 * side, .013, .572), (.153, .15, .16), "stone", angle=side * .4, rock=True)
        ellipsoid((.304 * side, -.002, .388), (.093, .105, .158), "slate", rock=True)
        ellipsoid((.31 * side, -.054, .284), (.132, .144, .133), "stone", rock=True)
        ellipsoid((.316 * side, -.139, .3), (.071, .053, .049), "slate", rock=True)

def export(name, pivots):
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    with (OUT / f"{name}.bytes").open("wb") as stream:
        stream.write(b"EA01")
        for slot in SLOTS:
            vertices = []
            indices = {}
            pivot = Vector(pivots.get(slot, (0, 0, 0)))
            for obj in parts:
                if obj["slot"] != slot:
                    continue
                evaluated = obj.evaluated_get(deps)
                mesh = evaluated.to_mesh()
                mesh.calc_loop_triangles()
                first = len(vertices)
                for vertex in mesh.vertices:
                    pos = evaluated.matrix_world @ vertex.co - pivot
                    vertices.append((pos.x, pos.z, -pos.y))
                color = obj.data.materials[0].name
                triangles = indices.setdefault(color, [])
                for triangle in mesh.loop_triangles:
                    a, b, c = triangle.vertices
                    triangles.extend((first + a, first + b, first + c))
                evaluated.to_mesh_clear()
            stream.write(struct.pack("<HH", len(vertices), len(indices)))
            for vertex in vertices:
                stream.write(struct.pack("<hhh", *(round(value * 10000) for value in vertex)))
            for color, triangles in indices.items():
                stream.write(struct.pack("<BBBH", *PALETTE[color], len(triangles)))
                stream.write(struct.pack("<" + "H" * len(triangles), *triangles))

parts = []
ranger()
export("Ranger", {
    "LeftLeg": (-.111, 0, .33), "RightLeg": (.111, 0, .33),
    "Weapon": (.105, -.16, .425), "Cape": (0, .09, .67),
})
ranger_parts = list(parts)
parts = []
golem()
export("Golem", {"LeftLeg": (-.144, 0, .29), "RightLeg": (.144, 0, .29)})

preview = os.environ.get("EMBER_PREVIEW")
if preview:
    for obj in ranger_parts:
        obj.location.x -= .63
    for obj in parts:
        obj.location.x += .63
    scene = bpy.context.scene
    bpy.ops.object.camera_add(location=(0, -3.2, 3.65))
    scene.camera = bpy.context.object
    scene.camera.rotation_euler = (Vector((0, -.03, .41)) - scene.camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.type = "ORTHO"
    scene.camera.data.ortho_scale = 2.4
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_cavity = True
    scene.display.shading.cavity_type = "BOTH"
    scene.display.shading.background_type = "WORLD"
    scene.world.color = (.055, .074, .1)
    scene.render.resolution_x = 820
    scene.render.resolution_y = 500
    scene.render.resolution_percentage = 100
    scene.render.filepath = preview
    bpy.ops.render.render(write_still=True)
