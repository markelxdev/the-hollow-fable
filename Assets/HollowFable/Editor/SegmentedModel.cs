using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Modelo segmentado convertido desde GLB por ArtSource/convert_model.py (Blender).
    /// Cada pieza trae su pivote (espacio de la raíz, coordenadas de Unity) y vértices
    /// relativos a ese pivote, con triángulos planos y UV. Aquí se guardan como Mesh assets.
    /// </summary>
    public sealed class SegmentedModel
    {
        [Serializable]
        sealed class PartData
        {
            public string name;
            public float[] pivot;
            public float[] pos;
            public float[] nrm;
            public float[] uv;
        }

        [Serializable]
        sealed class FileData
        {
            public string source;
            public float height;
            public PartData[] parts;
        }

        public sealed class Part
        {
            public string Name;
            public Vector3 Pivot;   // espacio de la raíz del modelo
            public Mesh Mesh;
        }

        public readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>();
        public float Height { get; private set; }

        /// <summary>Carga el JSON (relativo a la carpeta del proyecto) o devuelve null si no existe.</summary>
        public static SegmentedModel Load(string jsonPath, string meshPrefix, string meshDir)
        {
            if (!File.Exists(jsonPath)) return null;
            var data = JsonUtility.FromJson<FileData>(File.ReadAllText(jsonPath));
            if (data?.parts == null || data.parts.Length == 0) return null;

            RetroAssetKit.EnsureFolder(meshDir);
            var model = new SegmentedModel { Height = data.height };
            foreach (var p in data.parts)
            {
                int n = p.pos.Length / 3;
                var verts = new Vector3[n];
                var norms = new Vector3[n];
                var uvs = new Vector2[n];
                var tris = new int[n];
                for (int i = 0; i < n; i++)
                {
                    verts[i] = new Vector3(p.pos[i * 3], p.pos[i * 3 + 1], p.pos[i * 3 + 2]);
                    norms[i] = new Vector3(p.nrm[i * 3], p.nrm[i * 3 + 1], p.nrm[i * 3 + 2]);
                    uvs[i] = new Vector2(p.uv[i * 2], p.uv[i * 2 + 1]);
                    tris[i] = i;
                }

                string path = meshDir + "/" + meshPrefix + "_" + p.name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    mesh = new Mesh();
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.Clear();
                mesh.name = meshPrefix + "_" + p.name;
                mesh.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = verts;
                mesh.normals = norms;
                mesh.uv = uvs;
                mesh.triangles = tris;
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);

                model.Parts[p.name] = new Part
                {
                    Name = p.name,
                    Pivot = new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]),
                    Mesh = mesh,
                };
            }
            return model;
        }

        public Part this[string name] => Parts.TryGetValue(name, out var p) ? p : null;

        /// <summary>
        /// Crea el nodo de una pieza bajo <paramref name="parent"/>, cuyo pivote (en espacio de la raíz) es
        /// <paramref name="parentPivot"/>. El nodo queda en la articulación y lleva la malla.
        /// </summary>
        public GameObject Spawn(string name, Transform parent, Vector3 parentPivot, Material material)
        {
            var part = this[name];
            if (part == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = part.Pivot - parentPivot;
            go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }
    }
}
