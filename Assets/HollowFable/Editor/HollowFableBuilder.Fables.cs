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
    /// Incremento D del canon V3: datos de las diez fábulas, el Atrio de las Fábulas (greybox),
    /// el cuadro P01 (Valle, fragmento), el encuentro principal y la conclusión de P00,
    /// y los ojos del cielo del Patio.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        const string FableDir = Root + "/ScriptableObjects/Fables";
        const string AtriumScene = FableCatalog.AtriumScene;
        const string ValleyScene = "ValleDeLasCampanas";

        static WeaponData _bossBell;
        static GameObject _pSacristan;
        static FableCatalog _catalog;

        // ============================================================ datos

        static void BuildFableData()
        {
            RetroAssetKit.EnsureFolder(FableDir);
            RetroAssetKit.EnsureFolder(Root + "/Resources");

            var list = new List<FableDefinition>
            {
                Fable("P00", "Capilla del Silencio", "Capilla", "SilentChapel", "frame_return",
                      new[] { "PrototypeArena", "SilentChapel" },
                      new[] { Sh("arena_shrine", "PrototypeArena", "Santuario del Patio"), Sh("chapel_shrine", "SilentChapel", "Santuario de la Capilla") },
                      "boss_sacristan", "Sacristán Ciego", "Tocar la campana funeraria del altar",
                      "Una capilla de piedra gris. Las velas arden bajo el agua.",
                      new Color(0.32f, 0.38f, 0.62f), new Color(0.08f, 0.08f, 0.12f), new Color(0.7f, 0.85f, 1f)),
                Fable("P01", "Valle de las Campanas", "Valle", ValleyScene, "from_atrium",
                      new[] { ValleyScene }, new[] { Sh("valle_shrine", ValleyScene, "Santuario del Camino") },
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
            Part("Sotana", torso.transform, K.Prism(6, 0.36f, 0.24f, 0.95f, 1f), "ClothViolet", new Vector3(0, -0.35f, 0));
            Part("Pecho", torso.transform, K.Prism(6, 0.26f, 0.3f, 0.55f, 1f), "ClothRag", new Vector3(0, 0.05f, 0));
            Part("Estola", torso.transform, B(0.12f, 0.9f, 0.05f), "Gold", new Vector3(0, 0.05f, 0.2f));

            var head = Node("Head", torso.transform, new Vector3(0, 0.62f, 0.06f));
            Part("Capucha", head.transform, K.Prism(6, 0.24f, 0.05f, 0.5f, 1f), "ClothViolet", new Vector3(0, 0.02f, -0.02f));
            Part("Mascara", head.transform, B(0.22f, 0.28f, 0.06f), "Bone", new Vector3(0, 0.12f, 0.15f));
            Part("Grieta", head.transform, B(0.015f, 0.2f, 0.02f), "Abyss", new Vector3(0.03f, 0.12f, 0.185f), new Vector3(0, 0, 18));

            Transform Arm(string n, float x, bool bell)
            {
                var arm = Node(n, torso.transform, new Vector3(x, 0.45f, 0));
                Part("Manga", arm.transform, K.Prism(5, 0.08f, 0.11f, 0.7f, 2f), "ClothViolet", new Vector3(0, -0.7f, 0));
                Part("Mano", arm.transform, B(0.1f, 0.14f, 0.1f), "Hollow", new Vector3(0, -0.76f, 0.02f));
                if (bell)
                {
                    Part("Mango", arm.transform, K.Prism(4, 0.025f, 0.025f, 0.5f, 2f), "WoodDark", new Vector3(0, -1.05f, 0.04f));
                    Part("Campana", arm.transform, K.Prism(8, 0.1f, 0.26f, 0.36f, 1f), "Bronze", new Vector3(0, -1.5f, 0.04f));
                }
                return arm.transform;
            }
            var armL = Arm("ArmL", -0.36f, false);
            var armR = Arm("ArmR", 0.36f, true);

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

        /// <summary>
        /// Encuentro y conclusión de P00 en la capilla: el Sacristán en la nave, su campana (en pie tras caer),
        /// la campana funeraria del altar, el pasaje tras el altar y el marco de salida en la cripta.
        /// </summary>
        static void BuildChapelFable(Transform world, Transform enemies)
        {
            var boss = Place(_pSacristan, enemies, new Vector3(0, 0, 8.5f), 180f);
            var remains = Node("CampanaCaida", world, new Vector3(1.6f, 0, 7.6f));
            Solid("Campana", remains.transform, K.Prism(8, 0.25f, 0.62f, 0.9f, 1f), "Bronze", Vector3.zero, default, false);
            Part("Mano", remains.transform, B(0.26f, 0.2f, 0.36f), "Hollow", new Vector3(-0.8f, 0.1f, -0.2f), new Vector3(0, 30, 0));
            remains.SetActive(false);
            boss.GetComponent<BossEncounter>().remains = remains;

            // Campana funeraria pequeña junto al altar.
            var stand = Node("CampanaFuneraria", world, new Vector3(-2.4f, 0.6f, 13.2f));
            Solid("Poste", stand.transform, K.Prism(6, 0.05f, 0.05f, 1.3f, 2f), "IronDark", Vector3.zero, default, false);
            Part("Travesano", stand.transform, B(0.5f, 0.05f, 0.05f), "IronDark", new Vector3(0, 1.3f, 0));
            var pivot = Node("Pivote", stand.transform, new Vector3(0.18f, 1.28f, 0));
            Part("Campana", pivot.transform, K.Prism(8, 0.05f, 0.14f, 0.22f, 2f), "Bronze", new Vector3(0, -0.24f, 0));
            var bell = stand.AddComponent<FableBell>();
            bell.fableId = "P00";
            bell.bell = pivot.transform;
            bell.radius = 2.2f;

            // Muro del pasaje (se retira al tocar la campana) y lo que se revela.
            var wall = Node("PasajeSellado", world, new Vector3(-3f, 4.5f, 17.8f));
            WallBox(wall.transform, "Muro", Vector3.zero, new Vector3(4, 9, 1), "StoneDark");
            bell.passageWall = wall;

            var drawing = Part("DibujoPuerta", world, B(1.2f, 1.6f, 0.02f), "Spectral", new Vector3(-5.6f, 2.2f, 17.28f));
            var passLight = PointGlow(world, new Vector3(-3f, 2.6f, 20.5f), new Color(1f, 0.85f, 0.6f), 10f, 2.4f, "GlowFire", 1.4f, 0.05f);
            var exit = BuildFrame(world, "MarcoSalida", new Vector3(-3f, 0, 23.6f), 180f, "P00", FramePortal.Kind.ConclusionExit, "Atrio");
            bell.revealed = new[] { drawing, passLight, exit };
            Spawn(world, "frame_return", new Vector3(-3f, 0, 20.8f), 180f);

            // Códice de funerales (P00-L02).
            var codex = Node("Codice", world, new Vector3(2.4f, 0.6f, 12.6f));
            Solid("Atril", codex.transform, B(0.5f, 1.0f, 0.4f), "WoodDark", new Vector3(0, 0.5f, 0));
            Part("Libro", codex.transform, B(0.45f, 0.05f, 0.32f), "Bone", new Vector3(0, 1.04f, 0), new Vector3(-15, 0, 0));
            var ins = codex.AddComponent<Inscription>();
            ins.title = "Códice de funerales";
            ins.text = "«La última campanada se reserva a quien ya no puede responder».";
            ins.radius = 1.8f;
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

        // ========================================================== el Atrio

        static string BuildAtrium()
        {
            var scene = NewScene("AtrioDeLasFabulas", out var world);
            // Atrio: cielo estrellado con nebulosa y pocas nubes (image y los vídeos de referencia).
            Atmosphere(Profile("Atrio", p =>
            {
                p.fogColor = H(0x1B1450); p.fogStart = 20f; p.fogEnd = 70f;
                p.ambientSky = H(0x5E50C2); p.ambientEquator = H(0x3A2C70); p.ambientGround = H(0x161226);
                p.nebula = H(0x5020D2); p.nebulaAmount = 0.45f; p.stars = 1f; p.cloudCover = 0.58f;
                p.moonDirection = new Vector3(0.2f, 0.55f, 0.8f);
                p.moonLightIntensity = 0.6f;
                p.audioSnapshot = "Atrio"; p.windVolume = 0.18f; p.reverb = AudioReverbPreset.Hallway;
            }));
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "";
            world.gameObject.AddComponent<AtriumIntro>();
            // Constelaciones de motas (image7, vídeos): el Atrio es el lugar más "estrellado".
            Stardust(world, new Vector3(0, 3.5f, 0), new Vector3(22f, 6f, 38f), 22f, H(0xA4AAE8), H(0xE1A049));

            // Galería: nave de mármol, muros altos y cielo abierto.
            Solid("Suelo", world, K.Box(new Vector3(24, 1, 40), 0.25f), "FloorCobalt", new Vector3(0, -0.5f, 0));
            WallBox(world, "MuroO", new Vector3(-12.5f, 5f, 0), new Vector3(1, 10, 40));
            WallBox(world, "MuroE", new Vector3(12.5f, 5f, 0), new Vector3(1, 10, 40));
            WallBox(world, "MuroN", new Vector3(0, 5f, 20.5f), new Vector3(26, 10, 1));
            WallBox(world, "MuroS", new Vector3(0, 5f, -20.5f), new Vector3(26, 10, 1));
            Part("Alfombra", world, K.Box(new Vector3(3.2f, 0.03f, 34), 1f), "ClothViolet", new Vector3(0, 0.015f, 0));

            // Cuadros: P00, P02… a la izquierda; P01, P03… a la derecha, en orden desde la entrada.
            var fables = _catalog.fables;
            for (int i = 0; i < fables.Length; i++)
            {
                bool west = i % 2 == 0;
                float z = -14f + (i / 2) * 7f;
                float x = west ? -11.8f : 11.8f;
                float yaw = west ? 90f : -90f;
                string id = fables[i].id;
                BuildFrame(world, "Cuadro_" + id, new Vector3(x, 0, z), yaw, id, FramePortal.Kind.AtriumFrame);
                Spawn(world, "frame_" + id, new Vector3(west ? -8.6f : 8.6f, 0, z), west ? 90f : -90f);
                if (i % 2 == 0) Place(_pBrazier, world, new Vector3(-6.5f, 0, z + 3.5f));
                else Place(_pBrazier, world, new Vector3(6.5f, 0, z - 3.5f));
            }

            // Mesa de los Márgenes con el libro, y Maevra.
            var table = Node("MesaDeLosMargenes", world, new Vector3(0, 0, 2f));
            Solid("Tablero", table.transform, B(4.4f, 0.2f, 2.2f, 1f), "Wood", new Vector3(0, 1.0f, 0));
            foreach (var p in new[] { new Vector3(-2, 0, -0.9f), new Vector3(2, 0, -0.9f), new Vector3(-2, 0, 0.9f), new Vector3(2, 0, 0.9f) })
                Solid("Pata", table.transform, B(0.2f, 0.9f, 0.2f, 1f), "WoodDark", p + Vector3.up * 0.45f);
            Part("Libro", table.transform, B(0.9f, 0.08f, 0.6f, 2f), "Bone", new Vector3(0, 1.14f, 0));
            Part("Lomo", table.transform, B(0.06f, 0.1f, 0.62f, 2f), "ClothRed", new Vector3(0, 1.16f, 0));
            for (int i = 0; i < 3; i++)
                Part("Vela" + i, table.transform, B(0.08f, 0.3f, 0.08f, 2f), "Bone", new Vector3(-1.4f + i * 1.4f, 1.25f, 0.7f));
            PointGlow(table.transform, new Vector3(0, 1.9f, 0.6f), new Color(1f, 0.75f, 0.45f), 8f, 2f, "GlowFire", 0.8f, 0.1f);
            var book = table.AddComponent<Inscription>();
            book.title = "El libro de la Mesa";
            book.text = "Una página en blanco. Al lado, con otra tinta: «Capilla del Silencio».";
            book.verb = "Mirar el libro";
            book.radius = 2.6f;

            var maevra = Node("Maevra", world, new Vector3(1.2f, 0, 4.2f), new Vector3(0, 200, 0));
            Part("Manto", maevra.transform, K.Prism(6, 0.42f, 0.18f, 1.45f, 1f), "ClothViolet", Vector3.zero);
            Part("Torso", maevra.transform, K.Prism(6, 0.2f, 0.16f, 0.3f, 1f), "ClothRag", new Vector3(0, 1.45f, 0));
            Part("Cabeza", maevra.transform, B(0.2f, 0.24f, 0.22f), "Bone", new Vector3(0, 1.85f, 0));
            Part("Velo", maevra.transform, K.Prism(6, 0.17f, 0.02f, 0.45f, 1f), "Curtain", new Vector3(0, 1.8f, -0.02f));

            // Santuario del Atrio al fondo.
            var shrine = Place(_pShrine, world, new Vector3(0, 0, 16f), 180f).GetComponent<Shrine>();
            shrine.shrineId = "atrium_shrine";
            shrine.displayName = "Santuario del Atrio";
            Spawn(world, "atrium_shrine", new Vector3(0, 0, 12.6f), 180f);
            Spawn(world, "atrium_center", new Vector3(0, 0, -2f), 0f);
            Spawn(world, SpawnPoint.DefaultId, new Vector3(0, 0, -16f), 0f);

            for (int i = 0; i < 4; i++)
            {
                Pillar(world, new Vector3(-6.5f, 0, -12f + i * 8f), 8f, false, i);
                Pillar(world, new Vector3(6.5f, 0, -12f + i * 8f), 8f, false, i + 4);
            }

            PlayerAndCamera(world, new Vector3(0, 0, -16f), 0f);
            return Save(scene, AtriumScene);
        }

        // ================================================= P01: el Valle (fragmento)

        static string BuildValley()
        {
            var scene = NewScene("ValleDeLasCampanas", out var world);
            // Valle: aldea bajo nubes cobalto con ventanas cálidas (LmpwZw1); canon gris, marrón y verde apagado.
            Atmosphere(Profile("Valle", p =>
            {
                p.fogColor = H(0x262844); p.fogStart = 18f; p.fogEnd = 70f;
                p.ambientSky = H(0x646896); p.ambientEquator = H(0x44465E); p.ambientGround = H(0x222218);
                p.skyZenith = H(0x0A072B); p.skyMid = H(0x19144D); p.skyGround = H(0x0E1012);
                p.cloudShadow = H(0x1A1C3A); p.cloudLit = H(0x3A3E7A); p.cloudRim = H(0xA4AAE8); p.cobalt = H(0x2A2C8A);
                p.nebulaAmount = 0.08f; p.stars = 0.45f; p.cloudCover = 0.38f;
                p.moonDirection = new Vector3(-0.3f, 0.35f, 0.9f); p.moonSize = 0.0042f;
                p.moonLight = H(0xA6ACD8); p.moonLightIntensity = 0.85f;
                p.windVolume = 0.45f;
            }));
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "P01";

            Solid("Suelo", world, K.Box(new Vector3(70, 1, 70), 0.2f), "Grass", new Vector3(0, -0.5f, 0));
            Part("Camino", world, K.Box(new Vector3(4, 0.04f, 52), 0.5f), "Path", new Vector3(0, 0.02f, 2));
            WallBox(world, "LindeO", new Vector3(-34.5f, 1.5f, 0), new Vector3(1, 3, 70), "StoneDark");
            WallBox(world, "LindeE", new Vector3(34.5f, 1.5f, 0), new Vector3(1, 3, 70), "StoneDark");
            WallBox(world, "LindeN", new Vector3(0, 1.5f, 34.5f), new Vector3(70, 3, 1), "StoneDark");
            WallBox(world, "LindeS", new Vector3(0, 1.5f, -34.5f), new Vector3(70, 3, 1), "StoneDark");

            // Umbral de retorno al Atrio, junto a la llegada.
            BuildFrame(world, "UmbralRetorno", new Vector3(0, 0, -30f), 0f, "P01", FramePortal.Kind.ReturnThreshold, "Atrio");
            Spawn(world, "from_atrium", new Vector3(0, 0, -24f), 0f);
            Spawn(world, SpawnPoint.DefaultId, new Vector3(0, 0, -24f), 0f);

            var shrine = Place(_pShrine, world, new Vector3(-6f, 0, -16f), 60f).GetComponent<Shrine>();
            shrine.shrineId = "valle_shrine";
            shrine.displayName = "Santuario del Camino";
            Spawn(world, "valle_shrine", new Vector3(-3.6f, 0, -13.6f), 30f);

            // Torres de campanas y casas bajas.
            void Tower(Vector3 p, float h)
            {
                var t = Node("Torre", world, p).transform;
                Solid("Fuste", t, K.Prism(4, 1.6f, 1.3f, h, 0.5f), "Stone", Vector3.zero, new Vector3(0, 45, 0), false);
                Part("Tejado", t, K.Prism(4, 1.6f, 0f, 2.2f, 0.5f), "WoodDark", new Vector3(0, h, 0), new Vector3(0, 45, 0));
                Part("Campana", t, K.Prism(8, 0.3f, 0.7f, 0.9f, 1f), "Bronze", new Vector3(0, h - 1.4f, 0));
            }
            Tower(new Vector3(-12, 0, 6), 13f);
            Tower(new Vector3(14, 0, -4), 10f);
            Tower(new Vector3(9, 0, 22), 17f);
            foreach (var p in new[] { new Vector3(-16, 0, -12), new Vector3(16, 0, 10), new Vector3(-9, 0, 20), new Vector3(20, 0, -18) })
            {
                // Casita de piedra con tejado de pizarra y ventanas encendidas (LmpwZw1).
                Solid("Casa", world, B(5f, 3f, 4f, 0.5f), "Flagstone", p + Vector3.up * 1.5f);
                Part("Techo", world, K.Prism(4, 3.6f, 0f, 2f, 0.5f), "RoofSlate", p + Vector3.up * 3f, new Vector3(0, 45, 0));
                float face = p.x < 0 ? 1f : -1f;
                foreach (float dz in new[] { -0.9f, 0.9f })
                    Part("Ventana", world, B(0.06f, 0.7f, 0.55f), "WindowWarm", p + new Vector3(face * 2.52f, 1.7f, dz));
                PointGlow(world, p + new Vector3(face * 3.2f, 1.7f, 0), new Color(1f, 0.6f, 0.3f), 5f, 1f, "GlowFire", 0.01f, 0f);
            }
            foreach (var p in new[] { new Vector3(-3.5f, 0, -8f), new Vector3(3.5f, 0, 8f), new Vector3(-3.5f, 0, 20f) })
                Place(_pBrazier, world, p);

            var enemies = Node("Enemigos", world, Vector3.zero).transform;
            foreach (var p in new[] { new Vector3(4, 0, 2), new Vector3(-6, 0, 12) })
                Place(_pHollow, enemies, p, 180f);

            // Cierre explícito del fragmento: la Torre Real sigue cerrada.
            var gate = Node("TorreReal", world, new Vector3(0, 0, 30f)).transform;
            Solid("Muro", gate, B(10f, 7f, 1.5f, 0.5f), "StoneDark", new Vector3(0, 3.5f, 0));
            Part("Puerta", gate, B(3f, 4.5f, 0.2f, 1f), "Wood", new Vector3(0, 2.25f, -0.8f));
            var sign = gate.gameObject.AddComponent<Inscription>();
            sign.title = "La Torre Real está cerrada";
            sign.text = "Fin del fragmento de P01 en este prototipo: el Rey de los Peregrinos y la reparación del Valle aún no están construidos, así que P02 sigue sellado. Vuelve al Atrio por el marco de la llegada.";
            sign.verb = "Examinar la puerta";
            sign.radius = 3.5f;

            Place(_pRemnant, world, Vector3.zero);
            PlayerAndCamera(world, new Vector3(0, 0, -24f), 0f);
            return Save(scene, ValleyScene);
        }

        // ===================================================== ojos del cielo

        /// <summary>Seis ojos enormes en el cielo del Patio, lejos de la luna, que siguen al jugador.</summary>
        static void BuildSkyEyes(Transform world)
        {
            // Ojo pintado por el usuario (cuenca + iris aparte); si faltan las texturas, el ojo procedural.
            var art = K.SkyEyeArt();
            var violet = art != null ? art : K.SkyEye("Violeta", new Color(0.85f, 0.4f, 1f), new Color(0.25f, 0.05f, 0.4f), new Color(0.5f, 0.25f, 1f));
            var amber = art != null ? art : K.SkyEye("Ambar", new Color(1f, 0.7f, 0.2f), new Color(0.4f, 0.12f, 0.02f), new Color(1f, 0.5f, 0.2f));
            var cyan = art != null ? art : K.SkyEye("Cian", new Color(0.4f, 0.95f, 1f), new Color(0.03f, 0.2f, 0.35f), new Color(0.3f, 0.6f, 1f));
            var root = Node("OjosDelCielo", world, Vector3.zero);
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
