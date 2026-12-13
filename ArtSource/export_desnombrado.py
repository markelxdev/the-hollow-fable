"""
Exporta el Desnombrado ya riggeado (ArtSource/desnombrado_rig.blend, hecho a mano en Blender) al formato
.hfskin.json que lee el constructor del juego (Editor/SkinnedModel.cs).

    blender -b ArtSource/desnombrado_rig.blend --python ArtSource/export_desnombrado.py

- Huesos renombrados a la convención del juego (Forearm, Thigh, Shin, Cape<c>_<k>); el hueso Root se quita.
- Se añaden puntas de pie (Toe.L/R, sin peso) para que el avatar Humanoid sepa hacia dónde mira el pie.
- Dos mallas: "Cuerpo" (atlas de obsidiana, con las hombreras) y "Capa" (terciopelo, una sola cara).
- Texturas: T_Caballero.png (atlas, 1024), T_CaballeroCapa.png (512x256) y T_Caballero_Emision.png
  (solo la rendija en V del yelmo, para que brille en la noche), en ArtSource.
- Las tomas hechas a mano solo se exportan si el .blend las trae (el juego usa Mixamo).
"""
import bpy, bmesh, json, os
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
# Las texturas quedan en ArtSource (Art/Textures es de generados): el constructor las copia al importar.
TEXDIR = HERE
OUT = os.path.join(HERE, "desnombrado.hfskin.json")

RENAME = {
    "LowerArm.L": "Forearm.L", "LowerArm.R": "Forearm.R",
    "UpperLeg.L": "Thigh.L", "UpperLeg.R": "Thigh.R",
    "LowerLeg.L": "Shin.L", "LowerLeg.R": "Shin.R",
}
for k in range(1, 6):
    for side, c in (("R", 0), ("C", 1), ("L", 2)):
        RENAME["Cape%02d.%s" % (k, side)] = "Cape%d_%d" % (c, k)
DROP = {"Root"}


def gname(n):
    return RENAME.get(n, n)


arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
arm.data.pose_position = 'REST'
bpy.context.view_layer.update()
body_src = bpy.data.objects["Desnombrado"]
cape_src = bpy.data.objects["Manto y hombreras"]

# --- huesos (en coordenadas de Unity: x = -x, y = z, z = -y; el personaje mira a +Z)
W = arm.matrix_world
U = lambda c: [round(-c[0], 5), round(c[2], 5), round(-c[1], 5)]
bones, index = [], {}
for b in arm.data.bones:
    if b.name in DROP:
        continue
    parent = b.parent.name if b.parent and b.parent.name not in DROP else ""
    index[gname(b.name)] = len(bones)
    bones.append({"name": gname(b.name), "parent": gname(parent) if parent else "",
                  "head": U(W @ b.head_local), "tail": U(W @ b.tail_local)})
for side in "LR":
    foot = next(x for x in bones if x["name"] == "Foot." + side)
    h, t = Vector(foot["head"]), Vector(foot["tail"])
    # Punta: del final del hueso del pie, hacia delante y a ras de suelo.
    toe_h = Vector((t.x, max(t.y, 0.04), t.z))
    toe_t = toe_h + Vector((0, 0, 0.07))
    index["Toe." + side] = len(bones)
    bones.append({"name": "Toe." + side, "parent": "Foot." + side,
                  "head": [round(v, 5) for v in toe_h], "tail": [round(v, 5) for v in toe_t]})


# --- mallas
def tri_mesh(obj, keep_mat=None):
    """Triángulos del objeto (opcionalmente solo de un material) con normales de esquina, UV y pesos."""
    me = obj.data
    me.calc_loop_triangles()
    cn = me.corner_normals
    uvl = me.uv_layers.active.data
    groups = {g.index: gname(g.name) for g in obj.vertex_groups}
    M = obj.matrix_world
    N = M.to_3x3().inverted().transposed()
    vmap, pos, nrm, uv, bw, tris = {}, [], [], [], [], []
    for lt in me.loop_triangles:
        if keep_mat is not None and lt.material_index not in keep_mat:
            continue
        idx = []
        for li in reversed(lt.loops):          # cambio de mano: invertir el giro
            vi = me.loops[li].vertex_index
            n = (N @ cn[li].vector).normalized()
            t = uvl[li].uv
            key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(t.x, 4), round(t.y, 4))
            if key not in vmap:
                vmap[key] = len(vmap)
                pos += U(M @ me.vertices[vi].co)
                nrm += [round(-n.x, 4), round(n.z, 4), round(-n.y, 4)]
                uv += [round(t.x, 5), round(t.y, 5)]
                ws = sorted(((index[groups[g.group]], g.weight) for g in me.vertices[vi].groups
                             if g.group in groups and groups[g.group] in index and g.weight > 1e-4),
                            key=lambda x: -x[1])[:4]
                tot = sum(w for _, w in ws) or 1.0
                if not ws:
                    print("  AVISO: vértice sin peso", obj.name, vi)
                ws = [(i, w / tot) for i, w in ws] + [(0, 0.0)] * (4 - len(ws))
                bw += [i for i, _ in ws] + [round(w, 4) for _, w in ws]
            idx.append(vmap[key])
        tris += idx
    return {"pos": pos, "nrm": nrm, "uv": uv, "bw": bw, "tris": tris}


def merge(a, b):
    off = len(a["pos"]) // 3
    return {"pos": a["pos"] + b["pos"], "nrm": a["nrm"] + b["nrm"], "uv": a["uv"] + b["uv"],
            "bw": a["bw"] + b["bw"], "tris": a["tris"] + [i + off for i in b["tris"]]}


mat_idx = {m.name: i for i, m in enumerate(cape_src.data.materials)}
velvet = {i for n, i in mat_idx.items() if n.startswith("Terciopelo")}
armour = set(mat_idx.values()) - velvet
cuerpo = merge(tri_mesh(body_src), tri_mesh(cape_src, armour))
capa = tri_mesh(cape_src, velvet)
meshes = []
for name, m in (("Cuerpo", cuerpo), ("Capa", capa)):
    m["name"] = name
    meshes.append(m)
    print("  %-6s tris %5d  verts %5d" % (name, len(m["tris"]) // 3, len(m["pos"]) // 3))

ys = [cuerpo["pos"][i] for i in range(1, len(cuerpo["pos"]), 3)] + [capa["pos"][i] for i in range(1, len(capa["pos"]), 3)]
height = round(max(ys) - min(ys), 4)
with open(OUT, "w") as fh:
    json.dump({"source": "desnombrado_rig.blend", "height": height, "bones": bones, "meshes": meshes}, fh,
              separators=(",", ":"))
print("  escrito", OUT, "altura", height)


# --- texturas
def save(img, w, h, name, pixels=None):
    out = bpy.data.images.new(name, w, h, alpha=False)
    if pixels is None:
        small = img.copy()
        small.scale(w, h)
        pixels = np.array(small.pixels[:], dtype=np.float32)
    out.pixels.foreach_set(np.asarray(pixels, dtype=np.float32).ravel())
    out.filepath_raw = os.path.join(TEXDIR, name)
    out.file_format = 'PNG'
    out.save()
    print("  textura", name, w, h)


atlas = bpy.data.images["Atlas.png"]
tejido = bpy.data.images["Tejido.png"]
save(atlas, 1024, 1024, "T_Caballero.png")
save(tejido, 512, 256, "T_CaballeroCapa.png")

# Emisión: solo lo casi blanco y frío (la V del yelmo); las estrellas doradas y el resto quedan en negro.
small = atlas.copy()
small.scale(1024, 1024)
px = np.array(small.pixels[:], dtype=np.float32).reshape(1024, 1024, 4)
lum = px[..., :3].mean(axis=2)
cold = px[..., 2] - px[..., 0]
mask = np.clip((lum - 0.62) / 0.2, 0, 1) * np.clip((cold + 0.04) / 0.08, 0, 1)
em = px.copy()
em[..., :3] *= mask[..., None]
em[..., 3] = 1
save(atlas, 1024, 1024, "T_Caballero_Emision.png", em)
print("  píxeles emisivos:", int((mask > 0.5).sum()))


# --- tomas hechas a mano (Idle, Walk, Run, Air, Land), horneadas a 30 fps en el espacio de Unity
# Rotación local de cada hueso (el reposo es identidad en Unity) y posición de Hips. JumpStart se omite: el
# juego no tiene salto.
CLIPS = [("Idle", True), ("Walk", True), ("Run", True), ("Air", True), ("Land", False)]
if not all(c in bpy.data.actions for c, _ in CLIPS):
    print("  sin tomas hechas a mano en el .blend: se conserva Desnombrado_Clips.json")
    raise SystemExit(0)
CLIP_OUT = os.path.join(HERE, "..", "Assets", "HollowFable", "Art", "Animations", "Desnombrado_Clips.json")
P = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))          # Blender → Unity (x = -x, y = z, z = -y)
anim_bones = [b for b in arm.data.bones if b.name not in DROP]
parent_of = {b.name: (b.parent.name if b.parent and b.parent.name not in DROP else None) for b in anim_bones}
rest_head = {b.name: Vector(U(W @ b.head_local)) for b in anim_bones}
arm.data.pose_position = 'POSE'
if arm.animation_data is None:
    arm.animation_data_create()
sc = bpy.context.scene
clips_out = []
for cname, loop in CLIPS:
    act = bpy.data.actions[cname]
    arm.animation_data.action = act
    if getattr(act, "slots", None):
        arm.animation_data.action_slot = act.slots[0]
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    frames = range(f0, f1) if loop else range(f0, f1 + 1)
    rot, hips, err, foot = [], [], 0.0, []
    for fr in frames:
        sc.frame_set(fr)
        world = {}
        for b in anim_bones:
            pb = arm.pose.bones[b.name]
            R = (W.to_3x3() @ pb.matrix.to_3x3()) @ (W.to_3x3() @ b.matrix_local.to_3x3()).inverted()
            world[b.name] = (P @ R @ P.transposed()).normalized()
        heads = {}
        for b in anim_bones:
            par = parent_of[b.name]
            local = world[b.name] if par is None else world[par].transposed() @ world[b.name]
            q = local.to_quaternion()
            rot += [round(q.x, 5), round(q.y, 5), round(q.z, 5), round(q.w, 5)]
            # Autocomprobación: cinemática directa en Unity contra la cabeza del hueso en Blender.
            real = Vector(U(W @ arm.pose.bones[b.name].head))
            heads[b.name] = real if par is None else heads[par] + world[par] @ (rest_head[b.name] - rest_head[par])
            err = max(err, (heads[b.name] - real).length)
        hips += [round(v, 5) for v in heads["Hips"]]
        # Pie apoyado (el más bajo): en un clip in situ resbala hacia atrás a la velocidad de la marcha.
        feet = sorted((Vector(U(W @ arm.pose.bones[n].tail)) for n in ("Foot.L", "Foot.R")), key=lambda v: v.y)
        foot.append(feet[0])
    assert err < 2e-3, "%s: la cinemática directa no cuadra (%.4f m)" % (cname, err)
    steps = [(Vector((a.x, 0, a.z)) - Vector((b.x, 0, b.z))).length * 30 for a, b in zip(foot[1:], foot[:-1])]
    ref = round(sorted(steps)[len(steps) // 2], 3) if cname in ("Walk", "Run") else 0.0
    n = len(frames)
    clips_out.append({"name": cname, "loop": loop, "frames": n, "length": round((f1 - f0) / 30, 4),
                      "reference": ref, "rot": rot, "hips": hips})
    print("  toma %-5s %3d fotogramas  %.3f s  error FK %.5f m  ref %.2f m/s" % (cname, n, (f1 - f0) / 30, err, ref))
arm.data.pose_position = 'REST'
with open(CLIP_OUT, "w") as fh:
    json.dump({"fps": 30, "bones": [gname(b.name) for b in anim_bones], "clips": clips_out}, fh, separators=(",", ":"))
print("  escrito", CLIP_OUT)
