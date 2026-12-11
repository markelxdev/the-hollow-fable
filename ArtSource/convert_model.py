# Convierte un GLB (modelo de alta densidad) en un modelo segmentado estilo N64 para The Hollow Fable.
#
#   blender -b --factory-startup --python ArtSource/convert_model.py -- <entrada.glb> <salida.json> <textura.png> <modo> <tris> <tex_px> <altura_m>
#
# modo: knight | goblin  (define cómo se trocea en piezas y dónde van las articulaciones)
# Salida: JSON con piezas en coordenadas de Unity (Y arriba, mirando a +Z, pies en y=0),
# cada pieza con su pivote (en el espacio de la raíz) y vértices relativos al pivote,
# normales suaves por esquina (con ángulo de corte para conservar aristas de armadura) y UV. El builder de Unity lo convierte en mallas.
import bpy, bmesh, sys, json, math

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_json, out_tex, mode = argv[0], argv[1], argv[2], argv[3]
target_tris, tex_size, height = int(argv[4]), int(argv[5]), float(argv[6])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

SMOOTH_ANGLE = math.radians(55.0)  # caras con más ángulo entre sí mantienen arista dura

# ---- textura reducida (texturas pequeñas pintadas; en Unity con filtrado trilineal, nunca Point)
img = next(n.image for n in obj.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
img.scale(tex_size, tex_size)
img.filepath_raw = out_tex
img.file_format = 'PNG'
img.save()

# ---- regiones (coordenadas Blender: Z arriba, el personaje mira a -Y, su derecha es -X)
def region_knight(c):
    x, y, z = c
    ax = abs(x)
    if z > 0.5 and ax < 0.2: return "Head"
    if 0.2 <= ax <= 0.45 and -0.33 <= z <= 0.48 and y < 0.06: return "ArmR" if x < 0 else "ArmL"
    if z < -0.3 and 0.06 <= ax < 0.3 and y < 0.1: return "LegR" if x < 0 else "LegL"
    return "Torso"

def region_goblin(c):
    x, y, z = c
    if z > 0.36: return "Head"
    if abs(x) > 0.3 and -0.6 < z <= 0.36: return "ArmR" if x < 0 else "ArmL"
    return "Body"

PIVOTS = {
    "knight": {"Head": (0, 0, 0.5), "ArmR": (-0.3, -0.02, 0.38), "ArmL": (0.3, -0.02, 0.38),
               "LegR": (-0.13, 0, -0.3), "LegL": (0.13, 0, -0.3), "Torso": (0, 0, -0.25)},
    "goblin": {"Head": (0, 0, 0.33), "ArmR": (-0.3, 0, 0.24), "ArmL": (0.3, 0, 0.24), "Body": (0, 0, -1.0)},
}[mode]
region = region_knight if mode == "knight" else region_goblin
names = list(PIVOTS.keys())

# ---- reducir polígonos
mesh = obj.data
total = len(mesh.polygons)
mod = obj.modifiers.new("dec", 'DECIMATE')
mod.ratio = min(1.0, target_tris / max(1, total))
mod.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=mod.name)

min_z = min(v.co.z for v in mesh.vertices)
s = height / (max(v.co.z for v in mesh.vertices) - min_z)

def to_unity(v):
    # Blender (x, y, z) → Unity (-x, z, -y), escalado y con los pies en y = 0.
    return (-v[0] * s, (v[2] - min_z) * s, -v[1] * s)

bm = bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
bm.normal_update()
uv_layer = bm.loops.layers.uv.active

def corner_normal(f, v):
    # Media ponderada por área de las caras vecinas que forman menos de SMOOTH_ANGLE con esta.
    acc = f.normal * 0.0
    for g in v.link_faces:
        if g.normal.length > 0 and f.normal.angle(g.normal, 0.0) <= SMOOTH_ANGLE:
            acc += g.normal * max(g.calc_area(), 1e-8)
    if acc.length < 1e-9:
        return f.normal
    return acc.normalized()

parts = {n: {"pos": [], "nrm": [], "uv": []} for n in names}
pivots_u = {n: to_unity(p) for n, p in PIVOTS.items()}
for f in bm.faces:
    name = region(f.calc_center_median())
    p = parts[name]
    piv = pivots_u[name]
    # El cambio de mano (det = -1) invierte el sentido de giro: se recorren los vértices al revés.
    for loop in reversed(f.loops):
        u = to_unity(loop.vert.co)
        nb = corner_normal(f, loop.vert)
        n = (-nb.x, nb.z, -nb.y)
        p["pos"] += [round(u[0] - piv[0], 4), round(u[1] - piv[1], 4), round(u[2] - piv[2], 4)]
        p["nrm"] += [round(n[0], 3), round(n[1], 3), round(n[2], 3)]
        uv = loop[uv_layer].uv
        p["uv"] += [round(uv.x, 4), round(uv.y, 4)]
bm.free()

out = {"source": src.replace("\\", "/").split("/")[-1], "height": height, "parts": []}
for n in names:
    out["parts"].append({"name": n, "pivot": [round(c, 4) for c in pivots_u[n]], **parts[n]})
    print("PART", n, "tris", len(parts[n]["pos"]) // 9, "pivot", [round(c, 3) for c in pivots_u[n]])
with open(out_json, "w") as fh:
    json.dump(out, fh, separators=(",", ":"))
print("WROTE", out_json)
