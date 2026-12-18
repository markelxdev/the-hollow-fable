using System.Linq;
using HollowFable.Core;
using UnityEditor;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// B01, Sacristán Ciego: modelo con esqueleto Generic y diez clips (Art/Personajes/B01). Mide 4,20 m hasta la
    /// corona y 6,80 m hasta la punta del bastón; se importa sin cambiar la escala. Usa Idle, Walk, Sweep (golpe
    /// ligero), Toll (pesado), Stagger y Defeat mediante <see cref="BossClips"/>.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string B01Dir = Root + "/Art/Personajes/B01";
        const string B01Fbx = B01Dir + "/B01_Sacristan_Ciego.fbx";

        /// <summary>Modelo, rig de poses (desactivado) y clips del Sacristán bajo <paramref name="root"/>; null si falta el FBX.</summary>
        static CharacterRig B01Visual(GameObject root)
        {
            if (!ClipModel(root, B01Fbx, "B01_", "hf-b01-v1", out var anim, out var byName)) return null;
            var model = anim.gameObject;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial = K.TexturedMaterial("B01_Sacristan", B01Dir + "/B01_Atlas.png", 1.15f, 0.1f);
            skin.updateWhenOffscreen = true; // Toll y Echo salen de los límites de la pose de reposo

            var rig = ClipRigFor(root, model);
            var bc = root.AddComponent<BossClips>();
            bc.animator = anim;
            bc.rig = rig;
            bc.body = skin;
            bc.accents = true; // encogerse, ladear la cabeza y soltar con inercia también en los golpes normales
            bc.phaseTwoMaterial = K.TexturedMaterial("B01_SacristanFase2", B01Dir + "/B01_Fase2.png", 1.15f, 0.1f);
            byName.TryGetValue("Idle", out bc.idle);
            byName.TryGetValue("Walk", out bc.walk);
            byName.TryGetValue("Sweep", out bc.light);
            byName.TryGetValue("Toll", out bc.heavy);
            byName.TryGetValue("Stagger", out bc.stagger);
            byName.TryGetValue("Defeat", out bc.death);
            byName.TryGetValue("Sweep", out bc.backSweep);     // barrido trasero: Sweep + giros de torso y brazo
            byName.TryGetValue("Resonance", out bc.bellStrike); // campanazo: campana alzada + bastón superpuesto
            if (bc.idle == null || bc.walk == null || bc.light == null || bc.heavy == null)
                Debug.LogError("[HollowFable] B01: faltan clips (" + string.Join(", ", byName.Keys) + ")");
            return rig;
        }

        /// <summary>
        /// Importa (una vez, marcado con <paramref name="marker"/>) un FBX con esqueleto Generic y clips propios, lo
        /// instancia como "Modelo" bajo <paramref name="root"/> y devuelve sus clips por nombre corto ("Idle", "Walk"…).
        /// Idle y Walk se repiten; el resto se reproduce una vez. Sin cambiar la escala del archivo.
        /// </summary>
        static bool ClipModel(GameObject root, string fbx, string prefix, string marker, out Animator anim,
                              out System.Collections.Generic.Dictionary<string, AnimationClip> byName)
        {
            anim = null; byName = null;
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { Debug.LogError("[HollowFable] Falta " + fbx); return false; }
            if (imp.userData != marker)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importBlendShapes = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
                var clips = imp.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = ClipShortName(c.takeName, prefix);
                    c.loopTime = c.name == "Idle" || c.name == "Walk";
                }
                imp.clipAnimations = clips;
                imp.userData = marker;
                imp.SaveAndReimport();
            }
            byName = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => ClipShortName(c.name, prefix));

            var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), root.transform);
            model.name = "Modelo";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return true;
        }

        /// <summary>CharacterRig sin animación propia (lo desactiva <see cref="BossClips"/>): solo lleva Pose y PoseT de la IA.</summary>
        static CharacterRig ClipRigFor(GameObject root, GameObject model)
        {
            Transform Bone(string n) => model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            var rig = root.AddComponent<CharacterRig>();
            rig.body = Bone("Hips"); rig.torso = Bone("Chest"); rig.head = Bone("Head");
            rig.armL = Bone("UpperArm.L"); rig.armR = Bone("UpperArm.R"); rig.legL = Bone("Thigh.L"); rig.legR = Bone("Thigh.R");
            return rig;
        }

        /// <summary>"B01_Rig|B01_Rig|B01_Idle" → "Idle" (el importador puede añadir prefijos).</summary>
        static string ClipShortName(string take, string prefix)
        {
            string n = take.Substring(take.LastIndexOf('|') + 1);
            return n.StartsWith(prefix) ? n.Substring(prefix.Length) : n;
        }
    }
}
