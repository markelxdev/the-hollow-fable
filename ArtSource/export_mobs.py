"""
Exporta los modelos 3D de enemigos y fauna de P00 (CAP01_Peregrino, CAP02_FuneralMoth y
CAP05_TumbaErrante) al formato .hfskin.json que lee Editor/SkinnedModel.cs, y guarda sus
texturas N64 limpias en Assets/HollowFable/Art/Textures/.

    blender -b --python ArtSource/export_mobs.py
"""
import bpy, json, os
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEXDIR = os.path.join(HERE, "..", "Assets", "HollowFable", "Art", "Textures")

RENAME = {
    "LowerArm.L": "Forearm.L", "LowerArm.R": "Forearm.R",
    "UpperLeg.L": "Thigh.L", "UpperLeg.R": "Thigh.R",
    "LowerLeg.L": "Shin.L", "LowerLeg.R": "Shin.R",
}
DROP = {"Root"}


def gname(n):
    return RENAME.get(n, n)


def U(c):
    # Blender (-Y delante, +Z arriba, +X izquierda) → Unity (+Z delante, +Y arriba, -X izquierda)
    return [round(-c[0], 5), round(c[2], 5), round(-c[1], 5)]


def save_texture(img, size, out_name):
    os.makedirs(TEXDIR, exist_ok=True)
    small = img.copy()
    small.scale(size, size)
    has_alpha = small.channels == 4
    out = bpy.data.images.new(out_name, size, size, alpha=False)
    px = np.array(small.pixels[:], dtype=np.float32)
    if not has_alpha:
        px = px.reshape(-1, 3)
        px = np.concatenate([px, np.ones((px.shape[0], 1), dtype=np.float32)], axis=1)
    out.pixels.foreach_set(px.ravel())
    out.filepath_raw = os.path.join(TEXDIR, out_name)
    out.file_format = 'PNG'
    out.save()
    print(f"  textura {out_name} ({size}x{size})")


def export_model(src_file, mesh_name, out_json, out_tex, tex_size=512, decimate_tris=None):
    src_path = os.path.join(HERE, src_file)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if src_path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=src_path)
    else:
        bpy.ops.import_scene.gltf(filepath=src_path)

    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    obj = bpy.data.objects.get(mesh_name)
    if obj is None:
        obj = next(o for o in bpy.data.objects if o.type == 'MESH' and o.name != 'Icosphere')

    if decimate_tris is not None:
        cur_tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        if cur_tris > decimate_tris:
            bpy.ops.object.select_all(action='DESELECT')
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            mod = obj.modifiers.new("DecimateN64", 'DECIMATE')
            mod.ratio = decimate_tris / float(cur_tris)
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            print(f"  decimado {obj.name}: {cur_tris} -> {sum(len(p.vertices) - 2 for p in obj.data.polygons)} tris")

    # Huesos en espacio Unity
    W = arm.matrix_world
    bones, index = [], {}
    for b in arm.data.bones:
        if b.name in DROP:
            continue
        parent = b.parent.name if b.parent and b.parent.name not in DROP else ""
        index[gname(b.name)] = len(bones)
        bones.append({
            "name": gname(b.name),
            "parent": gname(parent) if parent else "",
            "head": U(W @ b.head_local),
            "tail": U(W @ b.tail_local),
        })

    # Malla triangulada con normales de esquina, UV y pesos (hasta 4 huesos)
    me = obj.data
    me.calc_loop_triangles()
    cn = me.corner_normals
    uvl = me.uv_layers.active.data if me.uv_layers.active else None
    groups = {g.index: gname(g.name) for g in obj.vertex_groups}
    M = obj.matrix_world
    N = M.to_3x3().inverted().transposed()

    vmap, pos, nrm, uv, bw, tris = {}, [], [], [], [], []
    unweighted = 0
    for lt in me.loop_triangles:
        idx = []
        for li in reversed(lt.loops):  # inversión de giro por cambio de mano
            vi = me.loops[li].vertex_index
            n = (N @ cn[li].vector).normalized()
            t = uvl[li].uv if uvl else Vector((0.0, 0.0))
            key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t.x, 4), round(t.y, 4))
            if key not in vmap:
                vmap[key] = len(vmap)
                pos += U(M @ me.vertices[vi].co)
                nrm += [round(-n.x, 4), round(n.z, 4), round(-n.y, 4)]
                uv += [round(t.x, 5), round(t.y, 5)]
                ws = sorted(
                    ((index[groups[g.group]], g.weight)
                     for g in me.vertices[vi].groups
                     if g.group in groups and groups[g.group] in index and g.weight > 1e-4),
                    key=lambda x: -x[1]
                )[:4]
                if not ws:
                    unweighted += 1
                    ws = [(0, 1.0)]
                tot = sum(w for _, w in ws) or 1.0
                ws = [(i, w / tot) for i, w in ws] + [(0, 0.0)] * (4 - len(ws))
                bw += [i for i, _ in ws] + [round(w, 4) for _, w in ws]
            idx.append(vmap[key])
        tris += idx

    ys = [pos[i] for i in range(1, len(pos), 3)]
    height = round(max(ys) - min(ys), 4)
    out_path = os.path.join(HERE, out_json)
    with open(out_path, "w") as fh:
        json.dump({
            "source": src_file,
            "height": height,
            "bones": bones,
            "meshes": [{"name": "Cuerpo", "pos": pos, "nrm": nrm, "uv": uv, "bw": bw, "tris": tris}],
        }, fh, separators=(",", ":"))
    print(f"  escrito {out_json}: tris={len(tris)//3} verts={len(pos)//3} huesos={len(bones)} altura={height} sin_peso={unweighted}")

    # Textura principal del material
    img = None
    for m in obj.data.materials:
        if m and m.use_nodes and m.node_tree:
            for node in m.node_tree.nodes:
                if node.type == 'TEX_IMAGE' and node.image:
                    img = node.image
                    break
        if img:
            break
    if img is None and bpy.data.images:
        img = bpy.data.images[0]
    if img is not None:
        save_texture(img, tex_size, out_tex)
    else:
        print(f"  AVISO: sin imagen para {src_file}")


print("=== Exportando CAP01_Peregrino ===")
export_model("CAP01_Peregrino.fbx", "CAP01_Peregrino", "cap01_peregrino.hfskin.json", "T_CAP01_Peregrino.png", tex_size=512)

print("=== Exportando CAP02_FuneralMoth ===")
export_model("CAP02_FuneralMoth.fbx", "CAP02_FuneralMoth", "cap02_polilla.hfskin.json", "T_CAP02_Polilla.png", tex_size=512)

print("=== Exportando CAP05_TumbaErrante ===")
export_model("CAP05_TumbaErrante.glb", "CAP05_TumbaErrante", "cap05_tumba.hfskin.json", "T_CAP05_Tumba.png", tex_size=512, decimate_tris=5500)
