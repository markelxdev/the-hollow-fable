using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Core.Retro;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// CAP06, Corista de Espaldas: modelo de 2,20 m con esqueleto Generic y seis clips (Art/Personajes/CAP06). Usa la IA
    /// y el arma del hueco desfigurado; solo cambia el cuerpo. Turn es el golpe ligero (barrido de un brazo), Chant el
    /// pesado (brazos abiertos), Silence el tambaleo y la caída. Listen queda sin usar.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string Cap06Dir = Root + "/Art/Personajes/CAP06";
        const string Cap06Fbx = Cap06Dir + "/CAP06_Corista.fbx";

        static GameObject BuildCorista()
        {
            var root = new GameObject("Corista");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 2.2f; cc.radius = 0.5f; cc.center = new Vector3(0, 1.1f, 0); cc.stepOffset = 0.35f;

            CharacterRig rig = null;
            if (ClipModel(root, Cap06Fbx, "CAP06_", "hf-cap06-v1", out var anim, out var byName))
            {
                var skin = anim.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.sharedMaterial = K.TexturedMaterial("CAP06_Corista", Cap06Dir + "/CAP06_Atlas.png", 1.1f, 0.1f);
                skin.updateWhenOffscreen = true; // Chant abre los brazos fuera de la caja de reposo
                skin.renderingLayerMask = 1u | RimLight.CharacterLayer;
                rig = ClipRigFor(root, anim.gameObject);

                var bc = root.AddComponent<BossClips>();
                bc.animator = anim;
                bc.rig = rig;
                bc.walkReference = 1f;
                bc.lightWindow = new Vector3(0.38f, 0.55f, 0.95f);
                bc.heavyWindow = new Vector3(0.30f, 0.50f, 0.92f);
                byName.TryGetValue("Idle", out bc.idle);
                byName.TryGetValue("Walk", out bc.walk);
                byName.TryGetValue("Turn", out bc.light);
                byName.TryGetValue("Chant", out bc.heavy);
                byName.TryGetValue("Silence", out bc.stagger);
                bc.death = bc.stagger;
                if (bc.idle == null || bc.walk == null || bc.light == null || bc.heavy == null)
                    Debug.LogError("[HollowFable] CAP06: faltan clips (" + string.Join(", ", byName.Keys) + ")");
            }

            var brain = root.AddComponent<EnemyBrain>();
            brain.weapon = _bruteClaw;
            brain.rig = rig;
            brain.echoReward = 80;
            brain.chaseSpeed = 2.6f;
            brain.attackRange = 2.6f;
            brain.heavyChance = 0.45f;

            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Enemy;
            dmg.maxHealth = 110;
            dmg.maxPoise = 70;
            dmg.centerHeight = 1.25f;
            root.GetComponent<Hitbox>().height = 1.25f;
            var per = root.GetComponent<Perception>();
            per.eyeHeight = 1.9f;
            per.sightRange = 13f;
            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            root.GetComponent<BlobShadow>().radius = 0.75f;
            return root;
        }
    }
}
