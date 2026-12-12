using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Personaje con esqueleto exportado por ArtSource/rig_characters.py (Blender): mallas indexadas con
    /// pesos (hasta 4 huesos por vértice) y huesos con posición de reposo y rotación identidad en
    /// coordenadas del personaje (mira a +Z, pies en y = 0). Las mallas se guardan como assets y cada
    /// instancia crea su propia jerarquía de huesos.
    /// </summary>
    public sealed class SkinnedModel
    {
        [Serializable]
        sealed class BoneData
        {
            public string name;
            public string parent;
            public float[] head;
            public float[] tail;
        }

        [Serializable]
        sealed class MeshData
        {
            public string name;
            public float[] pos;
            public float[] nrm;
            public float[] uv;
            public float[] bw;   // por vértice: 4 índices y 4 pesos
            public int[] tris;
        }

        [Serializable]
        sealed class FileData
        {
            public string source;
            public float height;
            public BoneData[] bones;
            public MeshData[] meshes;
        }

        public sealed class Bone
        {
            public string Name, Parent;
            public Vector3 Head, Tail;
            public bool Leaf;
        }

        public readonly List<Bone> Bones = new List<Bone>();
        public readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        public float Height { get; private set; }

        public static SkinnedModel Load(string jsonPath, string meshPrefix, string meshDir)
        {
            if (!File.Exists(jsonPath)) return null;
            var data = JsonUtility.FromJson<FileData>(File.ReadAllText(jsonPath));
            if (data?.bones == null || data.meshes == null || data.meshes.Length == 0) return null;

            var model = new SkinnedModel { Height = data.height };
            foreach (var b in data.bones)
                model.Bones.Add(new Bone { Name = b.name, Parent = b.parent, Head = V(b.head, 0), Tail = V(b.tail, 0) });
            foreach (var b in model.Bones)
                b.Leaf = !model.Bones.Exists(c => c.Parent == b.Name);

            var bind = new Matrix4x4[model.Bones.Count];
            for (int i = 0; i < bind.Length; i++)
                bind[i] = Matrix4x4.Translate(-model.Bones[i].Head);

            RetroAssetKit.EnsureFolder(meshDir);
            foreach (var m in data.meshes)
            {
                int n = m.pos.Length / 3;
                var verts = new Vector3[n];
                var norms = new Vector3[n];
                var uvs = new Vector2[n];
                var weights = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    verts[i] = V(m.pos, i * 3);
                    norms[i] = V(m.nrm, i * 3);
                    uvs[i] = new Vector2(m.uv[i * 2], m.uv[i * 2 + 1]);
                    int o = i * 8;
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = (int)m.bw[o], boneIndex1 = (int)m.bw[o + 1],
                        boneIndex2 = (int)m.bw[o + 2], boneIndex3 = (int)m.bw[o + 3],
                        weight0 = m.bw[o + 4], weight1 = m.bw[o + 5], weight2 = m.bw[o + 6], weight3 = m.bw[o + 7],
                    };
                }

                string path = meshDir + "/" + meshPrefix + "_" + m.name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    mesh = new Mesh();
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.Clear();
                mesh.name = meshPrefix + "_" + m.name;
                mesh.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = verts;
                mesh.normals = norms;
                mesh.uv = uvs;
                mesh.boneWeights = weights;
                mesh.bindposes = bind;
                mesh.triangles = m.tris;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                EditorUtility.SetDirty(mesh);
                model.Meshes[m.name] = mesh;
            }
            return model;
        }

        static Vector3 V(float[] a, int i) => new Vector3(a[i], a[i + 1], a[i + 2]);

        /// <summary>Instancia: crea los huesos (y un nodo "_fin" en la punta de cada hueso hoja) y los renderers.</summary>
        public Instance Spawn(Transform parent, Material material, string name = "Modelo")
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var inst = new Instance { Root = root.transform };
            var heads = new Dictionary<string, Vector3>();
            foreach (var b in Bones)
            {
                var go = new GameObject(b.Name);
                Transform p = string.IsNullOrEmpty(b.Parent) ? root.transform : inst.Bones[b.Parent];
                go.transform.SetParent(p, false);
                Vector3 parentHead = string.IsNullOrEmpty(b.Parent) ? Vector3.zero : heads[b.Parent];
                go.transform.localPosition = b.Head - parentHead;
                heads[b.Name] = b.Head;
                inst.Bones[b.Name] = go.transform;
                if (b.Leaf)
                {
                    var fin = new GameObject(b.Name + "_fin");
                    fin.transform.SetParent(go.transform, false);
                    fin.transform.localPosition = b.Tail - b.Head;
                    inst.Bones[fin.name] = fin.transform;
                }
            }
            var ordered = new Transform[Bones.Count];
            for (int i = 0; i < Bones.Count; i++) ordered[i] = inst.Bones[Bones[i].Name];

            foreach (var kv in Meshes)
            {
                var go = new GameObject(kv.Key);
                go.transform.SetParent(root.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = kv.Value;
                smr.sharedMaterial = material;
                smr.bones = ordered;
                smr.rootBone = ordered[0];
                smr.quality = SkinQuality.Bone4;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
                smr.updateWhenOffscreen = false;
                // Margen amplio: los huesos de la capa y las volteretas se salen de la pose de reposo.
                Vector3 hips = ordered[0].localPosition;
                smr.localBounds = new Bounds(new Vector3(0f, Height * 0.5f, 0f) - hips, new Vector3(Height * 1.6f, Height * 1.5f, Height * 1.6f));
                inst.Renderers[kv.Key] = smr;
            }
            return inst;
        }

        public sealed class Instance
        {
            public Transform Root;
            public readonly Dictionary<string, Transform> Bones = new Dictionary<string, Transform>();
            public readonly Dictionary<string, SkinnedMeshRenderer> Renderers = new Dictionary<string, SkinnedMeshRenderer>();
            public Transform this[string bone] => Bones.TryGetValue(bone, out var t) ? t : null;
        }
    }
}
