# Utilidades compartidas por rig_characters.py (Blender 5.3).
import bpy, bmesh, math, mathutils
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def import_glb(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return obj


def merge_seams(obj, dist=0.0005):
    """Los GLB vienen partidos por costuras UV: se sueldan (las UV son por esquina, no se pierden)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bm.to_mesh(obj.data)
    bm.free()


def face_components(faces, allowed):
    """Componentes conexas (por aristas) de las caras de `allowed` (set de índices)."""
    seen, comps = set(), []
    for f in faces:
        if f.index not in allowed or f.index in seen:
            continue
        comp, stack = [], [f]
        seen.add(f.index)
        while stack:
            g = stack.pop()
            comp.append(g.index)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index in allowed and h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    return comps


def split_faces(obj, face_ids, new_name):
    """Saca las caras indicadas a un objeto nuevo; cierra los agujeros de ambos lados."""
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.mesh.select_all(action='DESELECT')
    bm = bmesh.from_edit_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    for i in face_ids:
        bm.faces[i].select_set(True)
    bmesh.update_edit_mesh(obj.data)
    bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    new = [o for o in bpy.context.selected_objects if o != obj][0]
    new.name = new_name
    new.data.name = new_name
    for o in (obj, new):
        close_holes(o)
    return new


def close_holes(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # Bordes pequeños sueltos (astillas del corte) fuera; luego se rellenan los agujeros.
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()


def decimate(obj, target_tris, symmetric=True):
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    mod = obj.modifiers.new("dec", 'DECIMATE')
    mod.ratio = min(1.0, target_tris / max(1, tris))
    mod.use_collapse_triangulate = True
    mod.use_symmetry = symmetric
    mod.symmetry_axis = 'X'
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def debug_render(objs_colors, path, angle_deg=0, scale=2.3, size=512, center_z=0.0):
    """Render rápido (Workbench) con colores planos por objeto, para revisar recortes y pesos."""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'OBJECT'
    sc.render.resolution_x = sc.render.resolution_y = size
    for o, c in objs_colors:
        o.color = (*c, 1.0)
    cam = sc.camera
    if cam is None:
        cd = bpy.data.cameras.new("DbgCam")
        cd.type = 'ORTHO'
        cam = bpy.data.objects.new("DbgCam", cd)
        sc.collection.objects.link(cam)
        sc.camera = cam
    cam.data.ortho_scale = scale
    a = math.radians(angle_deg)
    cam.location = (math.sin(a) * 6, -math.cos(a) * 6, center_z)
    cam.rotation_euler = (math.radians(90), 0, a)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
