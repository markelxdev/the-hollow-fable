# Prepara los personajes de The Hollow Fable en Blender: limpieza, separación de la capa,
# optimización, esqueleto con pesos suaves y exportación a Unity.
#
#   blender -b --factory-startup --python ArtSource/rig_characters.py -- <caballero|duende|todos> [--debug <carpeta>]
#
# Resultado por personaje:
#   ArtSource/<nombre>_rig.blend            fuente editable (malla limpia + Armature + grupos de vértices)
#   ArtSource/<nombre>.hfskin.json          mallas indexadas con pesos y huesos, en coordenadas de Unity
#   Assets/HollowFable/Art/Textures/T_<Nombre>.png   textura reducida (256 px, filtrado trilineal en Unity)
#
# Convenciones: en Blender el personaje mira a -Y y su derecha es -X (sufijo .R). En Unity mira a +Z,
# su derecha es +X, pies en y = 0. Los huesos se exportan con rotación de reposo identidad
# (solo posición), así la animación procedural de CharacterRig trabaja en ejes del personaje.
import sys, os, json, math
import bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rig_common as rc

PROJECT = os.path.dirname(HERE)
TEXDIR = os.path.join(PROJECT, "Assets", "HollowFable", "Art", "Textures")
SMOOTH_ANGLE = math.radians(55.0)

# ------------------------------------------------------------------ configuración
# Huesos en coordenadas normalizadas del GLB (alto ≈ 2, de z = -1 a 1). Solo se dan los del lado derecho
# (.R, x < 0); los .L se reflejan. y=None → se ajusta al centro de la malla a esa altura.
CHARACTERS = {
    "caballero": {
        "glb": "caballero.glb", "tex": "T_Caballero.png", "height": 1.85, "tex_px": 256,
        "body_tris": 4200, "cape_tris": 1100, "cape": True,
        "bones": [
            # nombre, padre, cabeza (x, y, z), cola (x, y, z)
            ("Hips", None, (0, None, -0.14), (0, None, 0.0)),
            ("Spine", "Hips", (0, None, 0.0), (0, None, 0.17)),
            ("Chest", "Spine", (0, None, 0.17), (0, None, 0.42)),
            ("Neck", "Chest", (0, None, 0.42), (0, None, 0.52)),
            ("Head", "Neck", (0, None, 0.52), (0, None, 0.88)),
            ("UpperArm.R", "Chest", (-0.29, None, 0.31), (-0.32, None, 0.09)),
            ("Forearm.R", "UpperArm.R", (-0.32, None, 0.09), (-0.33, None, -0.07)),
            ("Hand.R", "Forearm.R", (-0.33, None, -0.07), (-0.335, None, -0.2)),
            ("Thigh.R", "Hips", (-0.105, None, -0.17), (-0.11, None, -0.39)),
            ("Shin.R", "Thigh.R", (-0.11, None, -0.39), (-0.115, None, -0.8)),
            ("Foot.R", "Shin.R", (-0.115, None, -0.8), (-0.115, -0.27, -0.95)),
        ],
        # Capa: cinco tiras (x de cada tira) con tres segmentos; cuelgan del pecho.
        "cape_chains": [0.0, -0.2, -0.38, 0.2, 0.38],
        "cape_levels": [0.36, 0.02, -0.36, -0.72],
        "cape_parent": "Chest",
    },
    "duende": {
        "glb": "duende.glb", "tex": "T_Duende.png", "height": 1.2, "tex_px": 256,
        "body_tris": 4200, "cape": False,
        "bones": [
            ("Hips", None, (0, None, -0.4), (0, None, -0.18)),
            ("Spine", "Hips", (0, None, -0.18), (0, None, 0.06)),
            ("Chest", "Spine", (0, None, 0.06), (0, None, 0.3)),
            ("Neck", "Chest", (0, None, 0.3), (0, None, 0.42)),
            ("Head", "Neck", (0, None, 0.42), (0, None, 0.82)),
            ("Ear.R", "Head", (-0.3, None, 0.72), (-0.5, None, 0.84)),
            ("EarTip.R", "Ear.R", (-0.5, None, 0.84), (-0.68, None, 0.96)),
            ("UpperArm.R", "Chest", (-0.27, None, 0.25), (-0.46, None, 0.02)),
            ("Forearm.R", "UpperArm.R", (-0.46, None, 0.02), (-0.62, None, -0.2)),
            ("Hand.R", "Forearm.R", (-0.62, None, -0.2), (-0.71, None, -0.4)),
            ("Thigh.R", "Hips", (-0.16, None, -0.44), (-0.17, None, -0.68)),
            ("Shin.R", "Thigh.R", (-0.17, None, -0.68), (-0.17, None, -0.88)),
            ("Foot.R", "Shin.R", (-0.17, None, -0.88), (-0.2, -0.2, -0.98)),
        ],
    },
}


def mirror_bones(bones):
    out = []
    for name, parent, h, t in bones:
        out.append((name, parent, h, t))
        if name.endswith(".R"):
            m = lambda p: (-p[0], p[1], p[2])
            out.append((name[:-2] + ".L", parent[:-2] + ".L" if parent and parent.endswith(".R") else parent, m(h), m(t)))
    return out


# ------------------------------------------------------------------ capa del caballero
def cape_faces(obj):
    """Caras de la capa: lámina fina (≈1 cm) por detrás y a los lados, conectada a una semilla en la espalda."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    cand = set()
    for f in bm.faces:
        c, n = f.calc_center_median(), f.normal
        if c.z > 0.47 or not (c.y > 0.03 or abs(c.x) > 0.39):
            continue
        h = bvh.ray_cast(c - n * 1e-4, -n)
        if h[0] is not None and h[3] < 0.035:
            cand.add(f.index)
    seed = next(f.index for f in bm.faces
                if abs(f.calc_center_median().x) < 0.05 and -0.55 < f.calc_center_median().z < -0.45 and f.calc_center_median().y > 0.2)
    comps = rc.face_components(bm.faces, cand)
    cape = set(next(c for c in comps if seed in c))
    # Astillas sueltas que quedan en la zona de la capa (bordes del dobladillo) se van con ella.
    rest = rc.face_components(bm.faces, set(range(len(bm.faces))) - cape)
    for comp in rest[1:]:
        cy = sum(bm.faces[i].calc_center_median().y for i in comp) / len(comp)
        if cy > 0.0:
            cape |= set(comp)
    bm.free()
    return cape


def drop_small_islands(obj, keep_ratio=0.02):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    comps = rc.face_components(bm.faces, set(f.index for f in bm.faces))
    big = len(comps[0])
    bm.faces.ensure_lookup_table()
    kill = [bm.faces[i] for comp in comps[1:] if len(comp) < big * keep_ratio for i in comp]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(obj.data)
    bm.free()
    return len(kill)


# ------------------------------------------------------------------ esqueleto
def snap_y(verts, x, z, r=0.06):
    near = [v.y for v in verts if abs(v.x - x) < r and abs(v.z - z) < r]
    if not near:
        near = [v.y for v in verts if abs(v.z - z) < r]
    return (min(near) + max(near)) * 0.5 if near else 0.0


def build_armature(cfg, body, cape=None):
    verts = [v.co.copy() for v in body.data.vertices]
    arm_data = bpy.data.armatures.new("Esqueleto")
    arm = bpy.data.objects.new("Esqueleto", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    arm.show_in_front = True
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones
    for name, parent, h, t in mirror_bones(cfg["bones"]):
        b = eb.new(name)
        hy = h[1] if h[1] is not None else snap_y(verts, h[0], h[2])
        ty = t[1] if t[1] is not None else snap_y(verts, t[0], t[2])
        b.head = Vector((h[0], hy, h[2]))
        b.tail = Vector((t[0], ty, t[2]))
        if parent:
            b.parent = eb[parent]
            b.use_connect = (eb[parent].tail - b.head).length < 1e-4
    chains = []
    if cape is not None:
        cverts = [v.co.copy() for v in cape.data.vertices]
        for ci, cx in enumerate(cfg["cape_chains"]):
            pts = []
            for z in cfg["cape_levels"]:
                near = [v for v in cverts if abs(v.x - cx) < 0.06 and abs(v.z - z) < 0.06]
                if not near:
                    break
                pts.append(sum(near, Vector()) / len(near))
            # punto final: dobladillo de esa tira
            col = [v for v in cverts if abs(v.x - cx) < 0.06]
            low = min(col, key=lambda v: v.z)
            pts.append(Vector((cx, sum(v.y for v in col if v.z < low.z + 0.06) / max(1, len([v for v in col if v.z < low.z + 0.06])), low.z)))
            names = []
            prev = eb[cfg["cape_parent"]]
            for k in range(len(pts) - 1):
                nm = "Cape%d_%d" % (ci, k + 1)
                b = eb.new(nm)
                b.head, b.tail = pts[k], pts[k + 1]
                b.parent = prev
                b.use_connect = k > 0
                prev = b
                names.append(nm)
            chains.append((cx, [p.copy() for p in pts], names))
    bpy.ops.object.mode_set(mode='OBJECT')
    return arm, chains


def weight_body(body, arm, deform_names):
    """Pesos automáticos (calor) solo con los huesos del cuerpo; lo que quede sin peso va al hueso más cercano."""
    for b in arm.data.bones:
        b.use_deform = b.name in deform_names
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    for b in arm.data.bones:
        b.use_deform = True
    fix_unweighted(body, arm, deform_names)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.5, repeat=2)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    bpy.ops.object.mode_set(mode='OBJECT')


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length


def fix_unweighted(obj, arm, names):
    groups = {g.index: g.name for g in obj.vertex_groups}
    bones = [(n, arm.data.bones[n].head_local, arm.data.bones[n].tail_local) for n in names]
    fixed = 0
    for v in obj.data.vertices:
        if sum(g.weight for g in v.groups if g.group in groups) > 1e-4:
            continue
        best = min(bones, key=lambda b: seg_dist(v.co, b[1], b[2]))[0]
        vg = obj.vertex_groups.get(best) or obj.vertex_groups.new(name=best)
        vg.add([v.index], 1.0, 'REPLACE')
        fixed += 1
    print("  sin peso tras el calor:", fixed)


def weight_cape(cape, arm, chains, parent):
    """La capa: mezcla horizontal entre las dos tiras más próximas y vertical entre segmentos; arriba, rígida al pecho."""
    for g in list(cape.vertex_groups):
        cape.vertex_groups.remove(g)
    vg = {}
    def group(n):
        if n not in vg:
            vg[n] = cape.vertex_groups.new(name=n)
        return vg[n]
    order = sorted(range(len(chains)), key=lambda i: chains[i][0])
    xs = [chains[i][0] for i in order]
    for v in cape.data.vertices:
        p = v.co
        # tiras vecinas por x
        if p.x <= xs[0]:
            pairs = [(order[0], 1.0)]
        elif p.x >= xs[-1]:
            pairs = [(order[-1], 1.0)]
        else:
            k = max(i for i in range(len(xs) - 1) if xs[i] <= p.x)
            t = (p.x - xs[k]) / (xs[k + 1] - xs[k])
            pairs = [(order[k], 1 - t), (order[k + 1], t)]
        w = {}
        for ci, hw in pairs:
            _, pts, names = chains[ci]
            zs = [q.z for q in pts]
            # parámetro vertical u (0 en el primer nudo, n en el dobladillo)
            if p.z >= zs[0]:
                u = (p.z - zs[0]) / -0.15
            else:
                u = len(names)
                for k in range(len(names)):
                    if zs[k + 1] <= p.z <= zs[k]:
                        u = k + (zs[k] - p.z) / max(zs[k] - zs[k + 1], 1e-6)
                        break
            if u < 0.35:
                rigid = 1.0 - max(0.0, u) / 0.35
                w[parent] = w.get(parent, 0) + hw * rigid
                hw *= 1 - rigid
            for k, nm in enumerate(names):
                tw = max(0.0, 1.0 - abs(u - (k + 0.5)))
                if k == len(names) - 1 and u > k + 0.5:
                    tw = 1.0
                if k == 0 and u < 0.5:
                    tw = 1.0
                if tw > 0:
                    w[nm] = w.get(nm, 0) + hw * tw
        tot = sum(w.values())
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        tot = sum(x for _, x in top) or 1.0
        for n, x in top:
            if x / tot > 1e-3:
                group(n).add([v.index], x / tot, 'REPLACE')
    mod = cape.modifiers.new("Esqueleto", 'ARMATURE')
    mod.object = arm
    cape.parent = arm


# ------------------------------------------------------------------ exportación
def export(cfg, name, arm, objs, out_json):
    body = objs[0][1]
    zs = [v.co.z for _, o in objs for v in o.data.vertices]
    min_z, max_z = min(zs), max(zs)
    s = cfg["height"] / (max_z - min_z)
    U = lambda c: [round(-c[0] * s, 5), round((c[2] - min_z) * s, 5), round(-c[1] * s, 5)]
    bones = []
    index = {}
    for b in arm.data.bones:
        index[b.name] = len(bones)
        bones.append({"name": b.name, "parent": b.parent.name if b.parent else "",
                      "head": U(b.head_local), "tail": U(b.tail_local)})
    meshes = []
    for label, o in objs:
        me = o.data
        me.set_sharp_from_angle(angle=SMOOTH_ANGLE)
        me.calc_loop_triangles()
        cn = me.corner_normals
        uvl = me.uv_layers.active.data
        gname = {g.index: g.name for g in o.vertex_groups}
        vmap, pos, nrm, uv, bw = {}, [], [], [], []
        tris = []
        for lt in me.loop_triangles:
            idx = []
            for li in reversed(lt.loops):   # cambio de mano: invertir el giro
                vi = me.loops[li].vertex_index
                n = cn[li].vector
                t = uvl[li].uv
                key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t.x, 4), round(t.y, 4))
                if key not in vmap:
                    vmap[key] = len(vmap)
                    pos += U(me.vertices[vi].co)
                    nrm += [round(-n.x, 4), round(n.z, 4), round(-n.y, 4)]
                    uv += [round(t.x, 5), round(t.y, 5)]
                    ws = sorted(((index[gname[g.group]], g.weight) for g in me.vertices[vi].groups
                                 if g.group in gname and gname[g.group] in index and g.weight > 1e-4), key=lambda x: -x[1])[:4]
                    tot = sum(w for _, w in ws) or 1.0
                    ws = [(i, w / tot) for i, w in ws] + [(0, 0.0)] * (4 - len(ws))
                    bw += [i for i, _ in ws] + [round(w, 4) for _, w in ws]
                idx.append(vmap[key])
            tris += idx
        meshes.append({"name": label, "pos": pos, "nrm": nrm, "uv": uv, "bw": bw, "tris": tris})
        print("  %-6s tris %5d  verts %5d" % (label, len(tris) // 3, len(vmap)))
    out = {"source": cfg["glb"], "height": cfg["height"], "bones": bones, "meshes": meshes}
    with open(out_json, "w") as fh:
        json.dump(out, fh, separators=(",", ":"))
    print("  escrito", out_json)


def save_texture(body, cfg):
    img = next(n.image for n in body.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
    small = img.copy()
    small.scale(cfg["tex_px"], cfg["tex_px"])
    small.filepath_raw = os.path.join(TEXDIR, cfg["tex"])
    small.file_format = 'PNG'
    small.save()


# ------------------------------------------------------------------ principal
def process(name, debug_dir=None):
    cfg = CHARACTERS[name]
    print("==", name)
    body = rc.import_glb(os.path.join(HERE, cfg["glb"]))
    body.name = body.data.name = "Cuerpo"
    rc.merge_seams(body)
    save_texture(body, cfg)

    cape = None
    if cfg.get("cape"):
        cape = rc.split_faces(body, cape_faces(body), "Capa")
        print("  astillas quitadas del cuerpo:", drop_small_islands(body))
        rc.decimate(cape, cfg["cape_tris"])
    rc.decimate(body, cfg["body_tris"])
    for o in [body] + ([cape] if cape else []):
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.shade_smooth_by_angle(angle=SMOOTH_ANGLE)

    arm, chains = build_armature(cfg, body, cape)
    deform = [b.name for b in arm.data.bones if not b.name.startswith("Cape")]
    weight_body(body, arm, deform)
    if cape:
        weight_cape(cape, arm, chains, cfg["cape_parent"])

    objs = [("Cuerpo", body)] + ([("Capa", cape)] if cape else [])
    export(cfg, name, arm, objs, os.path.join(HERE, name + ".hfskin.json"))

    if debug_dir:
        debug(name, body, cape, arm, debug_dir)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, name + "_rig.blend"))
    print("  guardado", name + "_rig.blend")


def debug(name, body, cape, arm, d):
    """Renders de control: articulaciones (esferas) sobre la malla y una pose de prueba."""
    marks = []
    mat_cols = []
    for b in arm.data.bones:
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.025, location=b.head_local)
        m = bpy.context.active_object
        m.show_in_front = True
        marks.append(m)
    cols = [(body, (0.7, 0.7, 0.72))] + ([(cape, (0.8, 0.2, 0.2))] if cape else []) + [(m, (0.1, 0.9, 0.2)) for m in marks]
    for o, c in cols:
        o.color = (*c, 1)
    sc = bpy.context.scene
    sc.display.shading.show_xray = True
    sc.display.shading.xray_alpha = 0.6
    rc.debug_render(cols, os.path.join(d, name + "_joints_front.png"), 0)
    rc.debug_render(cols, os.path.join(d, name + "_joints_side.png"), 90)
    sc.display.shading.show_xray = False
    for m in marks:
        bpy.data.objects.remove(m)
    # Pose de prueba: paso de carrera + brazo en alto, para revisar deformaciones.
    pb = arm.pose.bones
    def rot(n, x=0, y=0, z=0):
        if n in pb:
            pb[n].rotation_mode = 'XYZ'
            pb[n].rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
    rot("Thigh.L", 40); rot("Shin.L", -60); rot("Thigh.R", -30); rot("Shin.R", -20)
    rot("UpperArm.R", 70); rot("Forearm.R", 60); rot("UpperArm.L", -30); rot("Forearm.L", 40)
    rot("Spine", 0, 0, 12); rot("Head", 0, 0, -20)
    for i in range(5):
        rot("Cape%d_1" % i, -25); rot("Cape%d_2" % i, -10)
    bpy.context.view_layer.update()
    cols = [(body, (0.7, 0.7, 0.72))] + ([(cape, (0.8, 0.2, 0.2))] if cape else [])
    rc.debug_render(cols, os.path.join(d, name + "_pose_front.png"), 0)
    rc.debug_render(cols, os.path.join(d, name + "_pose_side.png"), 90)
    rc.debug_render(cols, os.path.join(d, name + "_pose_back.png"), 160)
    for p in pb:
        p.rotation_euler = (0, 0, 0)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["todos"]
    debug_dir = argv[argv.index("--debug") + 1] if "--debug" in argv else None
    who = argv[0]
    for n in (CHARACTERS if who == "todos" else [who]):
        process(n, debug_dir)
