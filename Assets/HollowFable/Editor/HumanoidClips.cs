using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HollowFable.Core;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Clips de Mixamo (Art/Animations/Mixamo) importados como Humanoid, con la raíz horneada en la pose para que
    /// se reproduzcan en el sitio (el desplazamiento lo pone el controlador), y avatar Humanoid para el esqueleto
    /// de un <see cref="SkinnedModel"/> (nombres de Blender: Hips, Spine, Chest, Neck, Head, UpperArm.L…).
    /// </summary>
    public static class HumanoidClips
    {
        const string Dir = "Assets/HollowFable/Art/Animations/Mixamo";
        const string Marker = "hf-clip-v6";
        /// <summary>
        /// Personaje del pack en pose T. Casi todos los clips vienen sin malla y, sin él, Unity tomaría su primer
        /// fotograma como pose de referencia: la rodilla izquierda de "Correr" va doblada 110° en ese fotograma y la
        /// espinilla salía torsionada ~45° (el pie torcido al correr). Todos los clips copian su avatar.
        /// </summary>
        const string SourceRig = "XBot";

        static readonly string[] Loops =
            { "Reposo", "Andar", "Correr", "AndarAtras", "CorrerAtras", "LateralIzq", "LateralIzqCorrer", "LateralDer", "LateralDerCorrer" };

        /// <summary>Saltos: la altura la pone el salto físico, así que el clip va referido a los pies (no sube).</summary>
        static readonly string[] Jumps = { "SaltoParado", "SaltoAndando", "SaltoCorriendo" };

        static Avatar SourceAvatar()
        {
            string path = Dir + "/" + SourceRig + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return null;
            if (imp.userData != Marker)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importAnimation = false;
                imp.importBlendShapes = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.userData = Marker;
                imp.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman) Debug.LogError("[HollowFable] El avatar de " + SourceRig + " no es Humanoid.");
            return avatar;
        }

        /// <summary>Configura la importación de un FBX de Mixamo y devuelve su clip (null si no existe).</summary>
        public static AnimationClip Clip(string name)
        {
            string path = Dir + "/" + name + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return null;
            bool loop = Loops.Contains(name), jump = Jumps.Contains(name);
            string marker = Marker + (loop ? ":loop" : jump ? ":jump" : ":once");
            if (imp.userData != marker)
            {
                var source = SourceAvatar();
                imp.animationType = ModelImporterAnimationType.Human;
                if (source != null)
                {
                    imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    imp.sourceAvatar = source;
                }
                else imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importBlendShapes = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
                var clips = imp.defaultClipAnimations;
                if (clips.Length > 0)
                {
                    var c = clips[0];
                    c.name = name;
                    c.loopTime = loop;
                    c.loopPose = false;
                    // Orientación y altura horneadas en la pose (el cuerpo baja al rodar o caer). El avance en el
                    // plano NO: se extrae como movimiento de raíz y se descarta, así el clip va en el sitio.
                    c.lockRootRotation = true;
                    c.keepOriginalOrientation = true;
                    c.lockRootHeightY = !jump;
                    c.keepOriginalPositionY = !jump;
                    c.heightFromFeet = jump; // salto: la subida se extrae y se descarta; pies en el suelo, flexiones intactas
                    c.lockRootPositionXZ = false;
                    c.keepOriginalPositionXZ = false;
                    imp.clipAnimations = new[] { c };
                }
                imp.userData = marker;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        static readonly (string human, string bone)[] Map =
        {
            ("Hips", "Hips"), ("Spine", "Spine"), ("Chest", "Chest"), ("Neck", "Neck"), ("Head", "Head"),
            ("LeftUpperArm", "UpperArm.L"), ("LeftLowerArm", "Forearm.L"), ("LeftHand", "Hand.L"),
            ("RightUpperArm", "UpperArm.R"), ("RightLowerArm", "Forearm.R"), ("RightHand", "Hand.R"),
            ("LeftUpperLeg", "Thigh.L"), ("LeftLowerLeg", "Shin.L"), ("LeftFoot", "Foot.L"),
            ("RightUpperLeg", "Thigh.R"), ("RightLowerLeg", "Shin.R"), ("RightFoot", "Foot.R"),
            // Opcionales: solo si el esqueleto los trae (el Desnombrado riggeado a mano sí).
            ("UpperChest", "UpperChest"), ("LeftShoulder", "Shoulder.L"), ("RightShoulder", "Shoulder.R"),
            ("LeftToes", "Toe.L"), ("RightToes", "Toe.R"),
        };

        /// <summary>
        /// Avatar Humanoid del esqueleto instanciado. Los huesos de Blender tienen rotación de reposo identidad y
        /// el modelo está en pose A; la pose T del avatar se obtiene girando brazos (y piernas) hasta su eje ideal,
        /// sin tocar la malla: la retargetización compara contra esa pose.
        /// </summary>
        public static Avatar BuildAvatar(SkinnedModel model, SkinnedModel.Instance inst, string assetPath)
        {
            var root = inst.Root;
            var tpose = new Dictionary<Transform, Quaternion>();
            var bones = model.Bones.ToDictionary(b => b.Name);

            // Cadena: cada hueso apunta (en mundo del personaje) en la dirección ideal de la pose T.
            void Chain(string[] names, Vector3 dir)
            {
                Quaternion parentWorld = Quaternion.identity;
                foreach (string n in names)
                {
                    var b = bones[n];
                    Vector3 rest = (b.Tail - b.Head).normalized;
                    Quaternion world = Quaternion.FromToRotation(parentWorld * rest, dir) * parentWorld;
                    tpose[inst[n]] = Quaternion.Inverse(parentWorld) * world;
                    parentWorld = world;
                }
            }
            Chain(new[] { "UpperArm.R", "Forearm.R", "Hand.R" }, Vector3.right);
            Chain(new[] { "UpperArm.L", "Forearm.L", "Hand.L" }, Vector3.left);
            Chain(new[] { "Thigh.R", "Shin.R" }, Vector3.down);
            Chain(new[] { "Thigh.L", "Shin.L" }, Vector3.down);

            var skeleton = new List<SkeletonBone>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = tpose.TryGetValue(t, out var q) ? q : t.localRotation,
                    scale = t.localScale,
                });
            }

            var human = Map.Where(m => inst[m.bone] != null).Select(m => new HumanBone
            {
                humanName = m.human,
                boneName = m.bone,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();

            var desc = new HumanDescription
            {
                human = human,
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(root.gameObject, desc);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError("[HollowFable] No se pudo crear el avatar Humanoid de " + root.name);
                return null;
            }
            avatar.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(avatar, assetPath);
            return avatar;
        }

        /// <summary>Animator + clips de espada grande sobre el caballero con esqueleto.</summary>
        public static ClipRig Attach(GameObject owner, CharacterRig rig, SkinnedModel model, SkinnedModel.Instance inst, string avatarPath)
        {
            var avatar = BuildAvatar(model, inst, avatarPath);
            if (avatar == null) return null;
            var anim = inst.Root.gameObject.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var c = owner.AddComponent<ClipRig>();
            c.animator = anim;
            c.rig = rig;
            c.idle = Clip("Reposo");
            c.relax = Clip("ReposoDesdeGuardia");
            c.walk = Clip("Andar");
            c.run = Clip("Correr");
            c.walkBack = Clip("AndarAtras");
            c.runBack = Clip("CorrerAtras");
            c.leftWalk = Clip("LateralIzq");
            c.leftRun = Clip("LateralIzqCorrer");
            c.rightWalk = Clip("LateralDer");
            c.rightRun = Clip("LateralDerCorrer");
            c.slashA = Clip("Tajo1");
            c.slashB = Clip("Tajo2");
            c.slashC = Clip("Tajo3");
            c.heavy = Clip("TajoPesado");
            c.parry = Clip("Parry");
            c.heal = Clip("Curar");
            c.stagger = Clip("Impacto");
            c.roll = Clip("Voltereta");
            c.backstep = Clip("PasoAtras");
            c.death = Clip("Muerte");
            c.jumpStand = Clip("SaltoParado");
            c.jumpWalk = Clip("SaltoAndando");
            c.jumpRun = Clip("SaltoCorriendo");
            c.handClips = null; // locomoción original de Mixamo (las tomas a mano quedan en Desnombrado_Clips.json, sin usar)
            int missing = new[] { c.idle, c.walk, c.run, c.slashA, c.roll, c.death }.Count(x => x == null);
            if (missing > 0) Debug.LogWarning("[HollowFable] Faltan " + missing + " clips de Mixamo.");
            return c;
        }
    }
}
