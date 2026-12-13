using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Modelos 3D del equipo del P00 (Art/Equipo): W01 espada corta gastada, W02 daga y W03 estoque de vigilia y G01
    /// escudo de madera gastado. Cada uno es una malla estática con un material y su pivote en la empuñadura; sustituye a
    /// las piezas de bloques de <see cref="BuildP00ItemMesh"/> en la mano y en el suelo. Se orienta igual que aquellas:
    /// armas con la punta hacia +Z y el canto fino en Y; escudo con la altura en Y y la cara exterior hacia +Z.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string EquipoDir = Root + "/Art/Equipo";

        static readonly Dictionary<string, (string id, float length, bool shield)> ItemModels = new Dictionary<string, (string, float, bool)>
        {
            { "short_sword", ("WPN_P00_SHORT_SWORD", 0.92f, false) },
            { "vigil_dagger", ("WPN_P00_VIGIL_DAGGER", 0.46f, false) },
            { "vigil_rapier", ("WPN_P00_VIGIL_RAPIER", 1.15f, false) },
            { "wood_shield", ("SHD_P00_WOOD", 0.86f, true) },
        };

        /// <summary>Pone bajo <paramref name="parent"/> el modelo importado de <paramref name="style"/>; false si no hay.</summary>
        static bool ImportedItemMesh(Transform parent, string style)
        {
            if (!ItemModels.TryGetValue(style, out var m)) return false;
            string fbx = EquipoDir + "/" + m.id + ".fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { Debug.LogWarning("[HollowFable] Falta " + fbx + ": se usan piezas de bloques."); return false; }
            const string marker = "hf-equipo-v1";
            if (imp.userData != marker)
            {
                imp.animationType = ModelImporterAnimationType.None;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importBlendShapes = false;
                imp.addCollider = false;
                imp.userData = marker;
                imp.SaveAndReimport();
            }
            var mesh = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().FirstOrDefault();
            if (mesh == null) { Debug.LogError("[HollowFable] " + fbx + " no tiene malla."); return false; }

            // Ejes de la malla tal como la deja el importador: el más largo, el más fino y hacia qué lado.
            var v = mesh.vertices;
            var b = mesh.bounds;
            int longI = 0, thinI = 0;
            for (int i = 1; i < 3; i++)
            {
                if (b.size[i] > b.size[longI]) longI = i;
                if (b.size[i] < b.size[thinI]) thinI = i;
            }
            Vector3 Axis(int i, bool positive) { var a = Vector3.zero; a[i] = positive ? 1f : -1f; return a; }
            // Desde la empuñadura, la punta y la cara exterior (umbo) son el lado más lejano.
            Vector3 thinDir = Axis(thinI, Mathf.Abs(b.max[thinI]) >= Mathf.Abs(b.min[thinI]));
            Vector3 longDir;
            if (!m.shield) longDir = Axis(longI, Mathf.Abs(b.max[longI]) >= Mathf.Abs(b.min[longI]));
            else
            {
                // El escudo acaba en punta por abajo: arriba es el extremo más ancho.
                int wideI = 3 - longI - thinI;
                float span = b.size[longI] * 0.15f;
                float WidthNear(float edge) =>
                    v.Where(p => Mathf.Abs(p[longI] - edge) < span).Select(p => p[wideI]).DefaultIfEmpty(0f)
                     .Aggregate((lo: float.MaxValue, hi: float.MinValue), (a, x) => (Mathf.Min(a.lo, x), Mathf.Max(a.hi, x)), a => a.hi - a.lo);
                longDir = Axis(longI, WidthNear(b.max[longI]) >= WidthNear(b.min[longI]));
            }

            float measured = b.size[longI];
            if (Mathf.Abs(measured - m.length) > m.length * 0.03f)
                Debug.LogWarning($"[HollowFable] {m.id} mide {measured:0.000} m y la ficha dice {m.length} m.");

            var go = Node("Modelo_" + m.id, parent, Vector3.zero);
            go.transform.localRotation = m.shield
                ? Quaternion.Inverse(Quaternion.LookRotation(thinDir, longDir))   // exterior → +Z, arriba → +Y
                : Quaternion.Inverse(Quaternion.LookRotation(longDir, thinDir));  // punta → +Z, canto → +Y
            // Vienen a tamaño real para el Desnombrado de 1,70 m: se anula la escala de los encajes (KnightProportion).
            go.transform.localScale = Vector3.one / Mathf.Max(0.01f, parent.lossyScale.x);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = K.TexturedMaterial("Equipo_" + m.id, EquipoDir + "/" + m.id + "_BaseColor.png", 1f, 0f, cullOff: true);
            return true;
        }
    }
}
