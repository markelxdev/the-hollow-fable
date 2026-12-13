using System.Collections.Generic;
using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Incremento D del canon V3: datos de las diez fábulas, marcos, el Sacristán Ciego
    /// y los ojos del cielo. Las escenas del capítulo I están en .Layout.cs y .Chapter.cs.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string FableDir = Root + "/ScriptableObjects/Fables";
        const string AtriumScene = FableCatalog.AtriumScene;
        const string ValleyScene = "ValleDeLasCampanas";

        static WeaponData _bossBell;
        static GameObject _pSacristan, _pKing;
        static WeaponData _kingStaff;
        static FableCatalog _catalog;

        // ============================================================ datos

        static void BuildFableData()
        {
            RetroAssetKit.EnsureFolder(FableDir);
            RetroAssetKit.EnsureFolder(Root + "/Resources");

            var list = new List<FableDefinition>
            {
                Fable("P00", "Capilla del Silencio", "Capilla", "SilentChapel", "frame_return",
                      new[] { "SilentChapel" },
                      new[] { Sh("SANT_C_01", "SilentChapel", "Claustro"), Sh("SANT_C_02", "SilentChapel", "Antesala"), Sh("SANT_C_03", "SilentChapel", "Sacristía final") },
                      "boss_sacristan", "Sacristán Ciego", "Tocar la campana funeraria del altar",
                      "Una capilla de piedra gris. Las velas arden bajo el agua.",
                      new Color(0.32f, 0.38f, 0.62f), new Color(0.08f, 0.08f, 0.12f), new Color(0.7f, 0.85f, 1f)),
                Fable("P01", "Valle de las Campanas", "Valle", ValleyScene, "from_atrium",
                      new[] { ValleyScene },
                      new[] { Sh("SANT_V_01", ValleyScene, "Refugio"), Sh("SANT_V_02", ValleyScene, "Molino"), Sh("SANT_V_03", ValleyScene, "Campanario"), Sh("SANT_V_04", ValleyScene, "Santuario") },
                      "boss_pilgrim_king", "Rey de los Peregrinos", "Liberar la cuerda de la campana real",
                      "Torres altas sobre caminos de piedra. Una procesión que no se disuelve.",
                      new Color(0.5f, 0.52f, 0.5f), new Color(0.22f, 0.26f, 0.16f), new Color(0.95f, 0.85f, 0.6f)),
                Sealed("P02", "Bosque de los Mil Rostros", "Bajo la tela se adivinan troncos con algo parecido a párpados.",
                       new Color(0.12f, 0.35f, 0.5f), new Color(0.08f, 0.2f, 0.1f), new Color(0.6f, 0.3f, 1f)),
                Sealed("P03", "Jardín Invertido", "Huele a tierra húmeda que cae hacia arriba.",
                       new Color(0.35f, 0.55f, 0.4f), new Color(0.3f, 0.2f, 0.25f), new Color(1f, 0.7f, 0.8f)),
                Sealed("P04", "Vhaldria", "Un puente y torres cónicas bajo un cielo rojo-violeta.",
                       new Color(0.6f, 0.2f, 0.35f), new Color(0.15f, 0.08f, 0.12f), new Color(1f, 0.6f, 0.3f)),
                Sealed("P05", "Palacio de los Sueños", "Una fuente octogonal sobre un suelo de damero.",
                       new Color(0.4f, 0.25f, 0.7f), new Color(0.18f, 0.1f, 0.3f), new Color(0.9f, 0.9f, 1f)),
                Sealed("P06", "Mar de Vidrio", "Agua sólida, turquesa, y una sombra muy grande debajo.",
                       new Color(0.2f, 0.65f, 0.7f), new Color(0.05f, 0.25f, 0.3f), new Color(0.85f, 1f, 1f)),
                Sealed("P07", "Montañas Vivientes", "Dos perfiles dormidos en la cordillera.",
                       new Color(0.2f, 0.22f, 0.5f), new Color(0.12f, 0.12f, 0.18f), new Color(0.95f, 0.95f, 0.85f)),
                Sealed("P08", "Entrañas de Eidral", "Piedra rojiza y una puerta de cadenas.",
                       new Color(0.45f, 0.15f, 0.12f), new Color(0.15f, 0.06f, 0.05f), new Color(0.9f, 0.85f, 0.7f)),
                Sealed("P09", "Trono Hueco", "Una tela oscura que nadie ha levantado.",
                       new Color(0.12f, 0.1f, 0.12f), new Color(0.04f, 0.03f, 0.04f), new Color(1f, 0.8f, 0.35f)),
            };
            string catPath = Root + "/Resources/FableCatalog.asset";
            _catalog = AssetDatabase.LoadAssetAtPath<FableCatalog>(catPath);
            if (_catalog == null)
            {
                _catalog = ScriptableObject.CreateInstance<FableCatalog>();
                AssetDatabase.CreateAsset(_catalog, catPath);
            }
            list[1].inspectLine = "Un camino que no llega a su fin.";
            _catalog.fables = list.ToArray();
            // Lienzo de los umbrales que llevan al Atrio: una sala iluminada.
            K.Painting("Atrio", new Color(0.95f, 0.75f, 0.45f), new Color(0.35f, 0.2f, 0.15f), new Color(1f, 0.95f, 0.8f));
            EditorUtility.SetDirty(_catalog);
        }

        static FableShrine Sh(string id, string scene, string name) => new FableShrine { shrineId = id, scene = scene, displayName = name };

        static FableDefinition Fable(string id, string name, string region, string entryScene, string entrySpawn,
                                     string[] scenes, FableShrine[] shrines, string bossId, string bossName, string conclusion,
                                     string hint, Color top, Color bottom, Color accent)
        {
            string path = FableDir + "/" + id + ".asset";
            var f = AssetDatabase.LoadAssetAtPath<FableDefinition>(path);
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<FableDefinition>();
                AssetDatabase.CreateAsset(f, path);
            }
            f.id = id;
            f.order = int.Parse(id.Substring(1));
            f.displayName = name;
            f.region = region;
            f.entryScene = entryScene;
            f.entrySpawnId = entrySpawn;
            f.scenes = scenes;
            f.shrines = shrines;
            f.bossId = bossId;
            f.bossName = bossName;
            f.conclusion = conclusion;
            f.sealName = "Sello del Margen " + id;
            f.sealedHint = hint;
            f.paintingTop = top;
            f.paintingBottom = bottom;
            EditorUtility.SetDirty(f);
            K.Painting(id, top, bottom, accent);
            return f;
        }

        /// <summary>Cuadros aún sin escena: solo existen como marco sellado.</summary>
        static FableDefinition Sealed(string id, string name, string hint, Color top, Color bottom, Color accent) =>
            Fable(id, name, name, "", "from_atrium", new string[0], new FableShrine[0], "", "", "", hint, top, bottom, accent);

        // ====================================================== jefe de P00

        static void BuildBossWeapons()
        {
            _bossBell = Weapon("CampanaDelSacristan", "Campana del Sacristán", "Toca el suelo antes de tocar a nadie.",
                new AttackData { damage = 34, poiseDamage = 45, staminaCost = 0, windup = 0.95f, active = 0.2f, recovery = 0.9f, reach = 3.0f, radius = 1.4f, lunge = 0.9f },
                new AttackData { damage = 62, poiseDamage = 90, staminaCost = 0, windup = 1.55f, active = 0.26f, recovery = 1.3f, reach = 3.6f, radius = 1.9f, lunge = 1.6f });
            // KING_STAFF (estocada) y KING_SWEEP (barrido), valores de la sección 08.
            _kingStaff = Weapon("BastonDelRey", "Bastón de procesión", "Señala el camino antes de golpear.",
                new AttackData { damage = 29, poiseDamage = 40, staminaCost = 0, windup = 0.72f, active = 0.2f, recovery = 0.9f, reach = 3.8f, radius = 1.1f, lunge = 1.2f },
                new AttackData { damage = 34, poiseDamage = 60, staminaCost = 0, windup = 0.92f, active = 0.3f, recovery = 1.0f, reach = 3.4f, radius = 2.2f, lunge = 0.6f });
        }

        /// <summary>
        /// Rey de los Peregrinos (4,8 m, provisional de bloques): ropajes en capas triangulares, corona con campanitas,
        /// bastón de procesión alto, rostro oscuro. Marcha ceremonial; el ritual de llamada va en <see cref="KingRite"/>.
        /// </summary>
        static GameObject BuildKing()
        {
            const float s = 2.75f;
            var root = new GameObject("ReyDeLosPeregrinos");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f * s; cc.radius = 0.33f * s; cc.center = new Vector3(0, 0.875f * s, 0); cc.stepOffset = 0.4f;

            var body = Node("Body", root.transform, new Vector3(0, 0.92f * s, 0));
            body.transform.localScale = Vector3.one * s;
            var torso = Node("Torso", body.transform, new Vector3(0, 0.02f, 0));
            for (int i = 0; i < 3; i++)
                Part("Capa" + i, torso.transform, K.Prism(3, 0.42f - i * 0.08f, 0.12f, 0.75f, 1f), i % 2 == 0 ? "ClothRag" : "ClothViolet",
                     new Vector3(0, -0.5f + i * 0.28f, 0), new Vector3(0, 60 * i, 0));
            Part("Pecho", torso.transform, K.Prism(6, 0.22f, 0.26f, 0.45f, 1f), "ClothRag", new Vector3(0, 0.1f, 0));

            var head = Node("Head", torso.transform, new Vector3(0, 0.62f, 0.04f));
            Part("Rostro", head.transform, B(0.2f, 0.26f, 0.2f), "Abyss", new Vector3(0, 0.1f, 0.04f));
            Part("Corona", head.transform, K.Prism(8, 0.16f, 0.19f, 0.12f, 2f), "Gold", new Vector3(0, 0.24f, 0.02f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Part("Campanita", head.transform, K.Prism(6, 0.015f, 0.04f, 0.05f, 2f), "Bronze",
                     new Vector3(Mathf.Cos(a) * 0.18f, 0.2f, Mathf.Sin(a) * 0.18f + 0.02f));
            }

            Transform Arm(string n, float x, bool staff)
            {
                var arm = Node(n, torso.transform, new Vector3(x, 0.45f, 0));
                Part("Manga", arm.transform, K.Prism(3, 0.07f, 0.12f, 0.7f, 2f), "ClothViolet", new Vector3(0, -0.7f, 0));
                Part("Mano", arm.transform, B(0.1f, 0.14f, 0.1f), "Hollow", new Vector3(0, -0.76f, 0.02f));
                if (staff)
                {
                    Part("Baston", arm.transform, K.Prism(4, 0.025f, 0.025f, 1.9f, 2f), "WoodDark", new Vector3(0, -1.5f, 0.06f));
                    Part("Remate", arm.transform, K.Prism(8, 0.03f, 0.08f, 0.12f, 2f), "Bronze", new Vector3(0, 0.38f, 0.06f));
                }
                return arm.transform;
            }
            var armL = Arm("ArmL", -0.34f, false);
            var armR = Arm("ArmR", 0.34f, true);
            Transform Leg(string n, float x)
            {
                var leg = Node(n, body.transform, new Vector3(x, -0.05f, 0));
                Part("Pierna", leg.transform, B(0.14f, 0.86f, 0.15f), "ClothRag", new Vector3(0, -0.43f, 0));
                return leg.transform;
            }
            var legL = Leg("LegL", -0.12f);
            var legR = Leg("LegR", 0.12f);

            var rig = root.AddComponent<CharacterRig>();
            rig.body = body.transform; rig.torso = torso.transform; rig.head = head.transform;
            rig.armL = armL; rig.armR = armR; rig.legL = legL; rig.legR = legR;
            rig.hunch = 6f;
            rig.strideDegrees = 26f;

            var brain = root.AddComponent<EnemyBrain>();
            brain.weapon = _kingStaff;
            brain.rig = rig;
            brain.echoReward = 900;
            brain.walkSpeed = 1.2f;
            brain.chaseSpeed = 2.7f;
            brain.attackRange = 3.6f;
            brain.heavyChance = 0.35f;
            brain.leashRange = 26f;

            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Enemy;
            dmg.maxHealth = 1200;
            dmg.maxPoise = 145;
            dmg.centerHeight = 1.1f * s;
            root.GetComponent<Hitbox>().height = 1.0f * s;
            var per = root.GetComponent<Perception>();
            per.eyeHeight = 1.5f * s;
            per.sightRange = 16f;
            per.fieldOfView = 100f;
            per.hearingRange = 10f;

            var boss = root.AddComponent<BossEncounter>();
            boss.fableId = "P01";
            boss.bossId = "boss_pilgrim_king";
            boss.displayName = "Rey de los Peregrinos";
            boss.introLine = "Nadie abandonará el camino antes de llegar.";
            boss.deathLine = "";
            root.AddComponent<KingRite>();

            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            root.GetComponent<BlobShadow>().radius = 0.5f * s;
            return root;
        }

        /// <summary>
        /// Sacristán Ciego (4,2 m): capucha, máscara agrietada sin ojos y una campana por arma.
        /// Busca por sonido: oído amplio, vista casi nula.
        /// </summary>
        static GameObject BuildSacristan()
        {
            const float s = 2.4f;
            var root = new GameObject("SacristanCiego");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f * s; cc.radius = 0.33f * s; cc.center = new Vector3(0, 0.875f * s, 0); cc.stepOffset = 0.4f;

            var body = Node("Body", root.transform, new Vector3(0, 0.92f * s, 0));
            body.transform.localScale = Vector3.one * s;
            var torso = Node("Torso", body.transform, new Vector3(0, 0.02f, 0));
            // Hábito vino/borgoña ajado en pliegues escalonados + escapulario oscuro y estola dorada desgastada (como C07_Catedral.jpg)
            Part("SotanaBase", torso.transform, K.Prism(8, 0.40f, 0.27f, 0.92f, 1f), "P00_WineCloth", new Vector3(0, -0.44f, 0));
            Part("PliegueIzq", torso.transform, B(0.11f, 0.84f, 0.14f), "P00_WineCloth", new Vector3(-0.22f, -0.05f, 0.10f), new Vector3(0, 0, -7f));
            Part("PliegueDer", torso.transform, B(0.11f, 0.84f, 0.14f), "P00_WineCloth", new Vector3(0.22f, -0.05f, 0.10f), new Vector3(0, 0, 7f));
            Part("Pecho", torso.transform, K.Prism(7, 0.30f, 0.36f, 0.58f, 1f), "P00_WineCloth", new Vector3(0, 0.04f, 0));
            Part("Escapulario", torso.transform, K.Prism(6, 0.38f, 0.24f, 0.30f, 1f), "ClothRag", new Vector3(0, 0.38f, -0.02f));
            Part("EstolaIzq", torso.transform, B(0.065f, 0.88f, 0.04f), "Gold", new Vector3(-0.09f, 0.04f, 0.21f), new Vector3(-3f, 0, 3f));
            Part("EstolaDer", torso.transform, B(0.065f, 0.88f, 0.04f), "Gold", new Vector3(0.09f, 0.04f, 0.21f), new Vector3(-3f, 0, -3f));

            var head = Node("Head", torso.transform, new Vector3(0, 0.60f, 0.09f));
            Part("Capucha", head.transform, K.Prism(7, 0.28f, 0.09f, 0.48f, 1f), "P00_WineCloth", new Vector3(0, 0.01f, -0.04f));
            // Máscara ovalada pálida esculpida con cuencas oscuras ciegas hundidas y grieta vertical
            Part("Mascara", head.transform, K.Prism(8, 0.145f, 0.125f, 0.33f, 1f), "P00_SacristanMask", new Vector3(0, 0.04f, 0.13f));
            Part("Menton", head.transform, K.Prism(6, 0.10f, 0.045f, 0.10f, 1f), "P00_SacristanMask", new Vector3(0, 0.04f, 0.13f), new Vector3(180f, 0f, 0f));
            Part("CuencaIzq", head.transform, B(0.052f, 0.040f, 0.035f), "Abyss", new Vector3(-0.052f, 0.21f, 0.245f), new Vector3(0, -10f, -8f));
            Part("CuencaDer", head.transform, B(0.052f, 0.040f, 0.035f), "Abyss", new Vector3(0.052f, 0.21f, 0.245f), new Vector3(0, 10f, 8f));
            Part("BocaHundida", head.transform, B(0.048f, 0.022f, 0.03f), "Abyss", new Vector3(0f, 0.07f, 0.242f));
            Part("Grieta", head.transform, B(0.014f, 0.24f, 0.025f), "Abyss", new Vector3(0.035f, 0.16f, 0.252f), new Vector3(0, 0, 16f));

            Transform Arm(string n, float x, bool bell)
            {
                float splay = x < 0 ? -18f : 14f;
                var arm = Node(n, torso.transform, new Vector3(x, 0.48f, 0.03f), new Vector3(-8f, 0f, splay));
                Part("MangaAncha", arm.transform, K.Prism(6, 0.15f, 0.10f, 0.46f, 1.5f), "P00_WineCloth", new Vector3(0, -0.46f, 0));
                // Antebrazo y mano huesuda pálida alargada muy visible a distancia
                Part("Antebrazo", arm.transform, K.Prism(6, 0.048f, 0.062f, 0.48f, 1.5f), "P00_SacristanSkin", new Vector3(0, -0.90f, 0.02f));
                Part("Mano", arm.transform, B(0.095f, 0.15f, 0.07f), "P00_SacristanSkin", new Vector3(0, -0.96f, 0.03f));
                for (int f = -1; f <= 1; f++)
                    Part("Dedo" + (f + 1), arm.transform, B(0.022f, 0.14f, 0.022f), "P00_SacristanSkin",
                         new Vector3(f * 0.032f, -1.07f, 0.04f), new Vector3(bell ? 24f : -10f, 0f, f * 8f));
                if (bell)
                {
                    // Gran campana ritual de bronce reluciente sostenida por el asa
                    Part("Mango", arm.transform, K.Prism(6, 0.032f, 0.032f, 0.34f, 2f), "IronDark", new Vector3(0, -1.24f, 0.06f));
                    Part("Corona", arm.transform, K.Prism(8, 0.11f, 0.07f, 0.10f, 1f), "Bronze", new Vector3(0, -1.32f, 0.06f));
                    Part("CuerpoCampana", arm.transform, K.Prism(12, 0.22f, 0.14f, 0.34f, 1f), "Bronze", new Vector3(0, -1.66f, 0.06f));
                    Part("FaldaCampana", arm.transform, K.Prism(12, 0.34f, 0.22f, 0.18f, 1f), "Gold", new Vector3(0, -1.84f, 0.06f));
                    Part("Badajo", arm.transform, K.Prism(8, 0.055f, 0.035f, 0.18f, 1f), "IronDark", new Vector3(0, -1.94f, 0.06f));
                }
                return arm.transform;
            }
            var armL = Arm("ArmL", -0.40f, false);
            var armR = Arm("ArmR", 0.40f, true);

            Transform Leg(string n, float x)
            {
                var leg = Node(n, body.transform, new Vector3(x, -0.05f, 0));
                Part("Pierna", leg.transform, B(0.15f, 0.86f, 0.16f), "ClothRag", new Vector3(0, -0.43f, 0));
                return leg.transform;
            }
            var legL = Leg("LegL", -0.13f);
            var legR = Leg("LegR", 0.13f);

            var rig = root.AddComponent<CharacterRig>();
            rig.body = body.transform; rig.torso = torso.transform; rig.head = head.transform;
            rig.armL = armL; rig.armR = armR; rig.legL = legL; rig.legR = legR;
            rig.hunch = 20f;
            rig.strideDegrees = 20f;

            var brain = root.AddComponent<EnemyBrain>();
            brain.weapon = _bossBell;
            brain.rig = rig;
            brain.echoReward = 1500;
            brain.walkSpeed = 1.1f;
            brain.chaseSpeed = 2.4f;
            brain.attackRange = 3.2f;
            brain.heavyChance = 0.4f;
            brain.leashRange = 18f;

            var dmg = root.GetComponent<Damageable>();
            dmg.team = Team.Enemy;
            dmg.maxHealth = 700;
            dmg.maxPoise = 160;
            dmg.centerHeight = 1.1f * s;
            root.GetComponent<Hitbox>().height = 1.0f * s;
            var per = root.GetComponent<Perception>();
            per.eyeHeight = 1.5f * s;
            per.sightRange = 4f;        // ciego
            per.fieldOfView = 60f;
            per.hearingRange = 7f;      // oye pasos; correr se oye el doble

            var boss = root.AddComponent<BossEncounter>();
            boss.fableId = "P00";
            boss.bossId = "boss_sacristan";
            boss.displayName = "Sacristán Ciego";
            boss.introLine = "Oigo lo que no debería respirar.";
            boss.deathLine = "¿Ya... es la última?";

            root.AddComponent<BlobShadow>().material = K.BlobShadow;
            root.GetComponent<BlobShadow>().radius = 0.5f * s;
            return root;
        }
        // ============================================================ marcos

        /// <summary>Marco dorado con lienzo, cortina (sellado), sello de cera (reparado) y luz. Mira a +Z local.</summary>
        static GameObject BuildFrame(Transform parent, string name, Vector3 pos, float yaw, string fableId, FramePortal.Kind kind, string painting = null)
        {
            var root = Node(name, parent, pos, new Vector3(0, yaw, 0));
            var t = root.transform;
            const float w = 2.6f, h = 3.4f, y0 = 0.8f;
            Solid("MarcoIzq", t, B(0.3f, h + 0.6f, 0.3f, 1f), "Gold", new Vector3(-w * 0.5f - 0.15f, y0 + h * 0.5f, 0));
            Solid("MarcoDer", t, B(0.3f, h + 0.6f, 0.3f, 1f), "Gold", new Vector3(w * 0.5f + 0.15f, y0 + h * 0.5f, 0));
            Part("MarcoSup", t, B(w + 0.6f, 0.3f, 0.3f, 1f), "Gold", new Vector3(0, y0 + h + 0.15f, 0));
            Part("MarcoInf", t, B(w + 0.6f, 0.3f, 0.3f, 1f), "Gold", new Vector3(0, y0 - 0.15f, 0));
            Part("Remate", t, K.Prism(4, 0.3f, 0f, 0.5f, 1f), "Gold", new Vector3(0, y0 + h + 0.5f, 0), new Vector3(0, 45, 0));

            var canvas = Node("Lienzo", t, new Vector3(0, y0 + h * 0.5f, -0.02f));
            canvas.transform.localScale = new Vector3(w, h, 1);
            canvas.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
            var mr = canvas.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(RetroAssetKit.MatDir + "/M_Cuadro_" + (painting ?? fableId) + ".mat");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            canvas.transform.localEulerAngles = new Vector3(0, 180, 0); // el quad mira a −Z; el lienzo, a +Z

            var curtain = Part("Cortina", t, B(w + 0.2f, h + 0.2f, 0.12f, 1f), "Curtain", new Vector3(0, y0 + h * 0.5f, 0.12f));
            Part("Lazo", curtain.transform, B(w + 0.3f, 0.12f, 0.06f, 1f), "Wax", new Vector3(0, 0.2f, 0.08f));
            var wax = Part("SelloCera", t, K.Prism(10, 0.16f, 0.16f, 0.05f, 2f), "Wax", new Vector3(w * 0.5f - 0.3f, y0 + 0.3f, 0.06f), new Vector3(90, 0, 0));
            var light = Node("Luz", t, new Vector3(0, y0 + h * 0.5f, 1.4f)).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.55f);
            light.range = 5f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;

            var portal = root.AddComponent<FramePortal>();
            portal.kind = kind;
            portal.fableId = fableId;
            portal.canvas = mr;
            portal.curtain = kind == FramePortal.Kind.AtriumFrame ? curtain : null;
            portal.waxSeal = kind == FramePortal.Kind.AtriumFrame ? wax : null;
            portal.glow = light;
            portal.radius = 2.3f;
            if (kind != FramePortal.Kind.AtriumFrame) { curtain.SetActive(false); wax.SetActive(false); }
            return root;
        }

        // ===================================================== ojos del cielo

        /// <summary>Seis ojos enormes en el cielo del Patio, lejos de la luna, que siguen al jugador.</summary>
        static void BuildSkyEyes(Transform world, Vector3 center = default)
        {
            // Ojo pintado por el usuario (cuenca + iris aparte); si faltan las texturas, el ojo procedural.
            var art = K.SkyEyeArt();
            var violet = art != null ? art : K.SkyEye("Violeta", new Color(0.85f, 0.4f, 1f), new Color(0.25f, 0.05f, 0.4f), new Color(0.5f, 0.25f, 1f));
            var amber = art != null ? art : K.SkyEye("Ambar", new Color(1f, 0.7f, 0.2f), new Color(0.4f, 0.12f, 0.02f), new Color(1f, 0.5f, 0.2f));
            var cyan = art != null ? art : K.SkyEye("Cian", new Color(0.4f, 0.95f, 1f), new Color(0.03f, 0.2f, 0.35f), new Color(0.3f, 0.6f, 1f));
            var root = Node("OjosDelCielo", world, center);
            var eyes = root.AddComponent<SkyEyes>();
            //            azimut, elevación, tamaño, material
            var spec = new (float az, float el, float size, Material mat)[]
            {
                // Bajos sobre los muros: se ven con la cámara normal, no solo mirando arriba.
                (0f, 15f, 36f, violet), (58f, 19f, 26f, amber), (118f, 13f, 32f, violet),
                (180f, 17f, 34f, cyan), (236f, 22f, 24f, amber), (292f, 14f, 30f, violet),
                (90f, 38f, 18f, cyan), (205f, 42f, 16f, violet),
            };
            var renderers = new List<Renderer>();
            const float dist = 125f;
            for (int i = 0; i < spec.Length; i++)
            {
                float az = spec[i].az * Mathf.Deg2Rad, el = spec[i].el * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist;
                var eye = Node("Ojo" + i, root.transform, pos);
                // El ojo pintado es un cuadrado con la almendra dentro; el procedural, una almendra 1 : 0,62.
                eye.transform.localScale = art != null ? new Vector3(spec[i].size * 1.15f, spec[i].size * 1.15f, 1f)
                                                       : new Vector3(spec[i].size, spec[i].size * 0.62f, 1f);
                eye.AddComponent<MeshFilter>().sharedMesh = K.GlowQuad();
                var mr = eye.AddComponent<MeshRenderer>();
                mr.sharedMaterial = spec[i].mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                renderers.Add(mr);
            }
            eyes.eyes = renderers.ToArray();
        }
    }
}
