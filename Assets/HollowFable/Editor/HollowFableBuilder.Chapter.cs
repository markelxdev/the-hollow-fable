using System.Collections.Generic;
using System.Linq;
using HollowFable.AI;
using HollowFable.Combat;
using HollowFable.Core.Retro;
using HollowFable.Fables;
using HollowFable.World;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// Capítulo I sobre la geometría del layout (HollowFableBuilder.Layout.cs): bloque C (P00 jugable),
    /// el Atrio mínimo para el recorrido (marcos, mesa, Maevra, santuario, tienda) y P01 con su umbral de retorno.
    /// Todo se coloca en las anclas del JSON por ID.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        // ============================================================ atmósferas

        static AtmosphereProfile ChapelProfile() => Profile("Capilla", p =>
        {
            p.fogColor = H(0x2E1A47); p.fogStart = 18f; p.fogEnd = 70f;
            p.ambientSky = H(0x6A46A4); p.ambientEquator = H(0x46306E); p.ambientGround = H(0x1C1228);
            p.skyZenith = H(0x120A2E); p.skyMid = H(0x2A1440); p.skyGround = H(0x0E0911);
            p.cloudShadow = H(0x24112E); p.cloudLit = H(0x3F154D); p.cloudRim = H(0x93403E); p.cobalt = H(0x3A1A8C);
            p.nebulaAmount = 0.5f;
            p.moonDirection = new Vector3(0.3f, 0.6f, 0.7f);
            p.moonLight = H(0x9A8CF0); p.moonLightIntensity = 0.6f;
            p.rimColor = H(0x9088FF);
            p.audioSnapshot = "Interior"; p.windVolume = 0.12f; p.reverb = AudioReverbPreset.StoneCorridor;
        });

        static AtmosphereProfile AtriumProfile() => Profile("Atrio", p =>
        {
            p.fogColor = H(0x1B1450); p.fogStart = 24f; p.fogEnd = 90f;
            p.ambientSky = H(0x5E50C2); p.ambientEquator = H(0x3A2C70); p.ambientGround = H(0x161226);
            p.nebula = H(0x5020D2); p.nebulaAmount = 0.45f; p.stars = 1f; p.cloudCover = 0.58f;
            p.moonDirection = new Vector3(0.2f, 0.55f, 0.8f);
            p.moonLightIntensity = 0.6f;
            p.audioSnapshot = "Atrio"; p.windVolume = 0.18f; p.reverb = AudioReverbPreset.Hallway;
        });

        static AtmosphereProfile ValleyProfile() => Profile("Valle", p =>
        {
            p.fogColor = H(0x262844); p.fogStart = 30f; p.fogEnd = 120f;
            p.ambientSky = H(0x646896); p.ambientEquator = H(0x44465E); p.ambientGround = H(0x222218);
            p.skyZenith = H(0x0A072B); p.skyMid = H(0x19144D); p.skyGround = H(0x0E1012);
            p.cloudShadow = H(0x1A1C3A); p.cloudLit = H(0x3A3E7A); p.cloudRim = H(0xA4AAE8); p.cobalt = H(0x2A2C8A);
            p.nebulaAmount = 0.08f; p.stars = 0.45f; p.cloudCover = 0.38f;
            p.moonDirection = new Vector3(-0.3f, 0.35f, 0.9f); p.moonSize = 0.0042f;
            p.moonLight = H(0xA6ACD8); p.moonLightIntensity = 0.85f;
            p.windVolume = 0.45f;
        });

        // ============================================================ piezas

        static Inscription Log(Transform parent, string id, string title, string text, string verb = "Leer")
        {
            var go = Node("Registro_" + id, parent, A(id));
            Solid("Atril", go.transform, B(0.5f, 1.0f, 0.4f), "WoodDark", new Vector3(0, 0.5f, 0));
            Part("Libro", go.transform, B(0.45f, 0.05f, 0.32f), "Bone", new Vector3(0, 1.04f, 0), new Vector3(-15, 0, 0));
            var ins = go.AddComponent<Inscription>();
            ins.title = title; ins.text = text; ins.verb = verb; ins.radius = 1.8f; ins.record = true;
            return ins;
        }

        static FlagSwitch Lever(Transform parent, string anchor, string flag, string message)
        {
            var go = Node("Palanca_" + anchor, parent, A(anchor));
            Solid("Base", go.transform, B(0.6f, 0.4f, 0.6f, 1f), "StoneDark", new Vector3(0, 0.2f, 0));
            var pivot = Node("Pivote", go.transform, new Vector3(0, 0.4f, 0));
            Part("Brazo", pivot.transform, B(0.1f, 1.1f, 0.1f), "IronDark", new Vector3(0, 0.55f, 0));
            Part("Pomo", pivot.transform, B(0.2f, 0.2f, 0.2f), "Bronze", new Vector3(0, 1.1f, 0));
            pivot.transform.localEulerAngles = new Vector3(0, 0, 35f);
            var sw = go.AddComponent<FlagSwitch>();
            sw.flagId = flag; sw.moving = pivot.transform; sw.onEuler = new Vector3(0, 0, -70f);
            sw.doneMessage = message; sw.radius = 2f;
            return sw;
        }

        static FlagSwitch GateBell(Transform parent, string anchor, string flag, string message)
        {
            var go = Node("Campana_" + anchor, parent, A(anchor));
            Solid("Poste", go.transform, K.Prism(6, 0.08f, 0.08f, 2.2f, 2f), "IronDark", Vector3.zero, default, false);
            Part("Travesano", go.transform, B(0.9f, 0.08f, 0.08f), "IronDark", new Vector3(0, 2.2f, 0));
            var pivot = Node("Pivote", go.transform, new Vector3(0.3f, 2.15f, 0));
            Part("Campana", pivot.transform, K.Prism(8, 0.1f, 0.3f, 0.45f, 2f), "Bronze", new Vector3(0, -0.48f, 0));
            var sw = go.AddComponent<FlagSwitch>();
            sw.flagId = flag; sw.moving = pivot.transform; sw.bell = true; sw.verb = "Tocar la campana";
            sw.doneMessage = message; sw.radius = 2.2f;
            return sw;
        }

        static GameObject Enemy(Transform parent, GameObject prefab, string name, Vector3 pos, float yaw)
        {
            var e = Place(prefab, parent, pos, yaw);
            e.name = name;
            return e;
        }

        // Ángulos (respecto a la mirada del original) que se prueban para colocar acompañantes: primero a los flancos traseros.
        static readonly float[] CompanionAngles = { 135f, 225f, 90f, 270f, 180f, 45f, 315f };

        /// <summary>
        /// Triplica a un enemigo común: dos copias (sufijos _b y _c) en un anillo de ~2 m alrededor del original,
        /// con su misma vida, ecos y alcance. Solo se coloca una copia si hay suelo a menos de 0,5 m de la cota del
        /// original, nada se interpone entre ambos a 1 m de altura y cabe un cuerpo. Las copias no llevan patrulla
        /// (vagan en torno a su sitio) y reaparecen como cualquier enemigo. Llamar antes de añadir banderas o patrullas.
        /// </summary>
        static List<EnemyBrain> Companions(GameObject original)
        {
            var made = new List<EnemyBrain>();
            Physics.SyncTransforms();
            var t = original.transform;
            Vector3 o = t.position;
            float yaw = t.eulerAngles.y;
            var spots = new List<Vector3>();
            foreach (var a in CompanionAngles)
            {
                if (spots.Count == 2) break;
                Vector3 c = o + Quaternion.Euler(0f, yaw + a, 0f) * Vector3.forward * 2f;
                if (!WorldHit(c + Vector3.up * 1.5f, Vector3.down, 3f, out var floor) || Mathf.Abs(floor.y - o.y) > 0.5f) continue;
                c.y = floor.y;
                Vector3 from = o + Vector3.up, to = c + Vector3.up;
                if (WorldHit(from, to - from, (to - from).magnitude, out _)) continue;
                if (Physics.CheckCapsule(c + Vector3.up * 0.55f, c + Vector3.up * 1.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                spots.Add(c);
            }
            if (spots.Count < 2) Debug.LogWarning("[Enemigos] " + original.name + ": solo caben " + spots.Count + " acompañantes.");
            for (int i = 0; i < spots.Count; i++)
            {
                var copy = Object.Instantiate(original, t.parent);
                copy.name = original.name + (i == 0 ? "_b" : "_c");
                copy.transform.SetPositionAndRotation(spots[i], Quaternion.Euler(0f, yaw + (i == 0 ? -20f : 20f), 0f));
                made.Add(copy.GetComponent<EnemyBrain>());
            }
            return made;
        }

        /// <summary>Primer impacto contra el escenario (ignora disparadores y cuerpos de enemigos).</summary>
        static bool WorldHit(Vector3 from, Vector3 dir, float dist, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || h.collider.GetComponentInParent<EnemyBrain>() != null) continue;
                best = h.distance;
                point = h.point;
            }
            return best < float.MaxValue;
        }

        // ================================================== P00: Capilla del Silencio

        /// <summary>
        /// Bloque C: cripta del despertar, escudo en C01, peregrino aislado, osario con acólitos y la campana
        /// menor (abre la reja hacia C06), palanca del atajo en la sacristía, élite opcional en el nicho,
        /// corista y peregrino en el corredor, Sacristán en dos fases, campana funeraria y marco de salida.
        /// </summary>
        static void BuildChapelContent(Transform world)
        {
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "P00";
            BuildSkyEyes(world, new Vector3(60, 0, 108)); // centro de P00

            // C00: sarcófago abierto y la lápida (C_GRAVE).
            var crypt = Node("Sarcofago", world, new Vector3(60, -4, 12)).transform;
            Solid("Caja", crypt, B(1.4f, 0.9f, 2.6f, 1f), "StoneDark", new Vector3(0, 0.45f, 0));
            Part("Tapa", crypt, B(1.5f, 0.15f, 2.7f, 1f), "Stone", new Vector3(1.1f, 0.2f, 0.2f), new Vector3(0, 12, 70));
            Log(world, "C_GRAVE", "Lápida sin nombre", "Alguien raspó el nombre con cuidado, letra a letra. Debajo queda una fecha que nadie terminó de grabar.", "Examinar");

            // C01: el escudo (sin él no hay bloqueo ni parry).
            var shield = Place(_pRelic, world, A("C_SHIELD") + Vector3.up * 1.1f).GetComponent<Relic>();
            shield.relicId = "C_SHIELD";
            shield.displayName = "Escudo de la cripta";
            shield.lore = "Madera negra con un aro de hierro. Pulsa el botón de parry justo antes del golpe para desviarlo.";
            shield.echoes = 0;
            BuildFindsP00(world);

            Log(world, "P00-L01", "Hoja suelta del claustro", "«Las velas siguen encendidas bajo el agua. El hermano portero dice que es una señal; yo creo que nadie les ha dicho que paren».");
            Log(world, "P00-L02", "Códice de funerales", "«La última campanada se reserva a quien ya no puede responder. Hasta entonces, el oficio no termina».");

            // C03: campana menor → reja hacia el corredor violeta (C_GATE_BELL).
            GateBell(world, "C_BELL", "C_GATE_BELL", "Al fondo del osario, una reja se levanta con un chirrido.");
            // C04: palanca del atajo hacia el Claustro (solo desde este lado: la palanca está aquí).
            Lever(world, "C_SHORTCUT_LEVER", "C_GATE_SHORTCUT", "La reja de la escalera baja hacia el Claustro. Atajo abierto.");

            var enemies = Node("Enemigos", world, Vector3.zero).transform;
            // CAP01 peregrino aislado (C02) y CAP03 acólitos del osario (C03).
            Enemy(enemies, _pHollow, "CAP01_Peregrino", new Vector3(68, 0, 60), 200f);
            Enemy(enemies, _pHollow, "CAP03_Acolito", new Vector3(54, 0, 96), 160f);
            Enemy(enemies, _pHollow, "CAP03_Acolito", new Vector3(67, 0, 94), 200f);
            // CAP06 corista y peregrino en el corredor (C06).
            Enemy(enemies, _pCorista, "CAP06_Corista", new Vector3(57, 0, 119), 180f);
            Enemy(enemies, _pHollow, "CAP01_Peregrino", new Vector3(64, 0, 113), 180f);
            // CAP05 élite opcional en el nicho (C05): Tumba Errante, único, no reaparece.
            var elite = Enemy(enemies, _pBrute, "CAP05_SepulcroDeParpados", new Vector3(96, 0, 93), 270f);
            elite.transform.localScale = Vector3.one * 1.05f;
            elite.GetComponent<Damageable>().maxHealth *= 2.2f;
            elite.GetComponent<EnemyBrain>().echoReward = 350;
            elite.AddComponent<UniqueEnemy>().flagId = "C_ELITE_DEFEATED";

            // CAP02 Polillas Funerarias (fauna ambiental neutral en C02 Claustro y C05 Nicho).
            var fauna = Node("Fauna", world, Vector3.zero).transform;
            var moth1 = Place(_pMoth, fauna, new Vector3(47, 0, 52), 45f);
            moth1.name = "CAP02_PolillaClaustro";
            var moth2 = Place(_pMoth, fauna, new Vector3(55, 0, 55), 140f);
            moth2.name = "CAP02_PolillaPatio";
            moth2.GetComponent<FuneralMoth>().hoverHeight = 2.0f;
            var moth3 = Place(_pMoth, fauna, new Vector3(90, 0, 86), 310f);
            moth3.name = "CAP02_PolillaNicho";
            moth3.GetComponent<FuneralMoth>().orbitRadius = 1.0f;

            // C07: Sacristán Ciego entre cuatro columnas.
            var arena = Node("Catedral", world, new Vector3(60, 0, 161)).transform;
            foreach (var c in new[] { new Vector3(-10, 0, -8), new Vector3(10, 0, -8), new Vector3(-10, 0, 8), new Vector3(10, 0, 8) })
                Solid("Columna", arena, K.Prism(8, 0.8f, 0.7f, 10f, 0.5f), "Stone", c, default, false);
            var boss = Place(_pSacristan, enemies, new Vector3(60, 0, 166), 180f).GetComponent<BossEncounter>();
            boss.arenaRadius = 17f;
            boss.phaseTwoLine = "La campana... ya no me deja oír.";
            var remains = Node("CampanaCaida", world, new Vector3(61.6f, 0, 165f));
            Solid("Campana", remains.transform, K.Prism(8, 0.25f, 0.62f, 0.9f, 1f), "Bronze", Vector3.zero, default, false);
            remains.SetActive(false);
            boss.remains = remains;

            // C08: campana funeraria (conclusión) → C_RITE_DONE abre C09; el marco aparece al tocarla.
            var stand = Node("CampanaFuneraria", world, A("C_FINAL_BELL"));
            Solid("Poste", stand.transform, K.Prism(6, 0.05f, 0.05f, 1.3f, 2f), "IronDark", Vector3.zero, default, false);
            Part("Travesano", stand.transform, B(0.5f, 0.05f, 0.05f), "IronDark", new Vector3(0, 1.3f, 0));
            var pivot = Node("Pivote", stand.transform, new Vector3(0.18f, 1.28f, 0));
            Part("Campana", pivot.transform, K.Prism(8, 0.05f, 0.14f, 0.22f, 2f), "Bronze", new Vector3(0, -0.24f, 0));
            var bell = stand.AddComponent<FableBell>();
            bell.fableId = "P00";
            bell.bell = pivot.transform;
            bell.radius = 2.2f;
            var exit = BuildFrame(world, "MarcoSalida", A("C_PORTAL"), 180f, "P00", FramePortal.Kind.ConclusionExit, "Atrio");
            bell.revealed = new[] { exit };
            Spawn(world, "frame_return", new Vector3(60, 1, 201), 180f); // llegada desde el Atrio (portalLinks H01→C09)
        }

        // ======================================================== Atrio de las Fábulas

        static void BuildAtriumContent(Transform world)
        {
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "";
            world.gameObject.AddComponent<AtriumIntro>();

            // Marcos: P00 en H01 (mira al este), galería de la Tierra P01–P03 (miran al oeste), P04 sellado en H06.
            BuildFrame(world, "Cuadro_P00", new Vector3(12.5f, 0, 35), 90f, "P00", FramePortal.Kind.AtriumFrame);
            Spawn(world, "frame_P00", new Vector3(22, 0, 35), 90f);
            foreach (var (id, anchor) in new[] { ("P01", "FRAME_P01"), ("P02", "FRAME_P02"), ("P03", "FRAME_P03") })
            {
                BuildFrame(world, "Cuadro_" + id, A(anchor), 270f, id, FramePortal.Kind.AtriumFrame);
                Spawn(world, "frame_" + id, A(anchor) + new Vector3(-7f, 0, 0), 270f);
            }
            BuildFrame(world, "Cuadro_P04", new Vector3(45, 0, 67.5f), 180f, "P04", FramePortal.Kind.AtriumFrame);
            Spawn(world, "atrium_center", new Vector3(45, 0, 28), 0f);

            BuildMarginTable(world, A("TABLE_BOOK"));

            // Maevra: túnica negra, máscara lisa. Se gira al jugador y habla (Maevra.cs).
            var maevra = Node("Maevra", world, A("MAEVRA"), new Vector3(0, 200, 0));
            Solid("Tunica", maevra.transform, K.Prism(6, 0.42f, 0.18f, 1.45f, 1f), "ClothRag", Vector3.zero, default, false);
            Part("Torso", maevra.transform, K.Prism(6, 0.2f, 0.16f, 0.3f, 1f), "ClothRag", new Vector3(0, 1.45f, 0));
            Part("Capucha", maevra.transform, K.Prism(6, 0.2f, 0.08f, 0.42f, 1f), "ClothRag", new Vector3(0, 1.68f, -0.03f));
            Part("Mascara", maevra.transform, B(0.17f, 0.22f, 0.04f), "Bone", new Vector3(0, 1.86f, 0.13f));
            maevra.AddComponent<Maevra>().radius = 2.6f;

            // H04 forja menor: yunque sin herrero (servicio esencial) y Nym, mercader pequeño con máscara.
            var forge = Node("ForjaMenor", world, A("H_FORGE"), new Vector3(0, 90, 0));
            Solid("Base", forge.transform, B(0.9f, 0.6f, 0.6f, 1f), "StoneDark", new Vector3(0, 0.3f, 0));
            Solid("Yunque", forge.transform, B(1.2f, 0.3f, 0.45f, 2f), "IronDark", new Vector3(0, 0.75f, 0));
            Part("Cuerno", forge.transform, K.Prism(4, 0.2f, 0.02f, 0.5f, 2f), "IronDark", new Vector3(0.6f, 0.75f, 0), new Vector3(0, 0, -90));
            PointGlow(forge.transform, new Vector3(-1.2f, 0.6f, 0), new Color(1f, 0.45f, 0.2f), 6f, 1.6f, "GlowFire", 0.5f, 0.2f);
            forge.AddComponent<Forge>().radius = 2.2f;
            var nym = Place(_pStall, world, A("NYM"), 90f).GetComponentInChildren<Merchant>();
            nym.displayName = "Nym";
            nym.greetings = new[] { "No compro nombres. Pesan demasiado poco.", "Trae lo que puedas soltar." };
            nym.shopLine = "No compro nombres. Pesan demasiado poco.";
            nym.farewell = "Trae lo que puedas soltar.";
            nym.metFlag = "NYM_MET";

            // H05 patio nocturno: fuente pequeña y un muñeco que no da Ecos.
            var patio = Node("Patio", world, new Vector3(65, 0, 61)).transform;
            Solid("Pila", patio, K.Prism(8, 1.6f, 1.6f, 0.5f, 1f), "Stone", Vector3.zero, default, false);
            Part("Agua", patio, K.Prism(8, 1.4f, 1.4f, 0.04f, 1f), "GlowSpectral", new Vector3(0, 0.46f, 0));
            Solid("Columna", patio, K.Prism(4, 0.22f, 0.16f, 1.4f, 1f), "Stone", new Vector3(0, 0.5f, 0), default, false);
            var dummy = Node("Muneco", patio, new Vector3(5, 0, -3), new Vector3(0, 220, 0));
            Solid("Poste", dummy.transform, B(0.2f, 1.6f, 0.2f, 1f), "WoodDark", new Vector3(0, 0.8f, 0));
            Solid("Saco", dummy.transform, B(0.6f, 0.8f, 0.4f, 1f), "ClothRag", new Vector3(0, 1.3f, 0));
            Part("Brazos", dummy.transform, B(1.3f, 0.15f, 0.15f, 1f), "WoodDark", new Vector3(0, 1.45f, 0));
            var dd = dummy.AddComponent<HollowFable.Combat.Damageable>();
            dd.maxHealth = 100000f;
            dd.maxPoise = 100000f;
            dummy.AddComponent<TrainingDummy>();

            var osricHub = Figure(world, "Osric", new Vector3(61, 0, 58), 30f, "IronDark", true);
            Talker(osricHub, "Osric", "", "«Hace tanto que no oía el viento sin esa campana».", null, null);
            var osricHere = world.gameObject.AddComponent<FlagGate>();
            osricHere.gateId = "OSRIC_INVITED";
            osricHere.blocker = osricHub;
            osricHere.showWhenOpen = true;

            Log(world, "ATR-L01", "Libro de testimonios", "Firmas que no se parecen entre sí y una sola frase repetida con letras distintas: «Volví».");
        }

        /// <summary>
        /// Mesa de los Márgenes (H00): octogonal, dos tonos, cuatro velas y una quinta que se enciende al reparar P01,
        /// diez asientos irregulares sin nombre (salvo donde están el santuario y Maevra) y el libro en el borde oeste.
        /// </summary>
        static void BuildMarginTable(Transform world, Vector3 center)
        {
            var table = Node("MesaDeLosMargenes", world, center).transform;
            Solid("Pie", table, K.Prism(8, 1.2f, 0.9f, 0.9f, 1f), "StoneDark", Vector3.zero, default, false);
            Solid("Tablero", table, K.Prism(8, 3.4f, 3.4f, 0.2f, 1f), "WoodDark", new Vector3(0, 0.9f, 0), default, false);
            Part("Damero", table, K.Prism(8, 2.2f, 2.2f, 0.02f, 1f), "Bone", new Vector3(0, 1.1f, 0), new Vector3(0, 22.5f, 0));
            Part("Centro", table, K.Prism(8, 1.1f, 1.1f, 0.03f, 1f), "ClothViolet", new Vector3(0, 1.1f, 0));
            for (int i = 0; i < 4; i++)
            {
                var a = (45f + 90f * i) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.7f;
                Part("Vela", table, K.Prism(6, 0.06f, 0.06f, 0.3f, 2f), "Bone", p + Vector3.up * 1.1f);
                PointGlow(table, p + Vector3.up * 1.5f, new Color(1f, 0.72f, 0.4f), 5f, 1.1f, "GlowFire", 0.16f, 0.15f);
            }
            var fifth = Node("VelaNueva", table, new Vector3(2.7f, 1.1f, 0));
            Part("Vela", fifth.transform, K.Prism(6, 0.06f, 0.06f, 0.3f, 2f), "Bone", Vector3.zero);
            PointGlow(fifth.transform, new Vector3(0, 0.4f, 0), new Color(1f, 0.8f, 0.5f), 5f, 1.4f, "GlowFire", 0.18f, 0.15f);
            var candleGate = table.gameObject.AddComponent<FlagGate>();
            candleGate.gateId = "V_ROPE_RELEASED";
            candleGate.blocker = fifth;
            candleGate.showWhenOpen = true;

            var keepClear = new[] { A("SANT_H_00"), A("MAEVRA"), center + new Vector3(-4.6f, 0, 0) }; // y el paso al libro
            for (int i = 0; i < 10; i++)
            {
                float ang = 36f * i, a = ang * Mathf.Deg2Rad;
                var p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.6f;
                if (keepClear.Any(k => Vector3.Distance(new Vector3(k.x, 0, k.z), p) < 1.6f)) continue;
                var seat = Node("Asiento_" + i, table, p - center, new Vector3(0, 270f - ang + (i * 37 % 11 - 5), 0)).transform;
                float back = 1.1f + (i * 53 % 7) * 0.12f; // irregulares
                Solid("Asiento", seat, B(0.8f, 0.5f, 0.7f, 1f), "StoneDark", new Vector3(0, 0.25f, 0));
                Solid("Respaldo", seat, B(0.8f, back, 0.15f, 1f), "StoneDark", new Vector3(0, 0.5f + back / 2f, -0.3f));
            }

            var book = Node("Libro", table, new Vector3(-2.6f, 1.1f, 0), new Vector3(0, -90, 0));
            Part("Tapas", book.transform, B(0.7f, 0.07f, 0.5f, 2f), "Bone", new Vector3(0, 0.04f, 0), new Vector3(-8, 0, 0));
            Part("Lomo", book.transform, B(0.06f, 0.09f, 0.52f, 2f), "ClothRed", new Vector3(0, 0.05f, 0));
            book.AddComponent<MarginBook>().radius = 2.4f;
        }

        // ======================================================== P01: Valle de las Campanas

        static void BuildValleyContent(Transform world)
        {
            world.gameObject.AddComponent<FableSceneGuard>().fableId = "P01";
            BuildFrame(world, "UmbralRetorno", A("V_RETURN_ENTRY"), 0f, "P01", FramePortal.Kind.ReturnThreshold, "Atrio");
            Spawn(world, "from_atrium", new Vector3(50, 0, 25), 0f);
            var title = world.gameObject.AddComponent<SceneTitle>();
            title.flag = "V_INTRO";
            title.title = "Valle de las Campanas";
            title.subtitle = "La campana que no calla — Busca el origen de la procesión.";

            // V01: Osric junto al mojón de las tres marcas.
            var stone = Node("Mojon", world, new Vector3(57, 1, 57)).transform;
            Solid("Piedra", stone, B(0.7f, 1.6f, 0.5f, 1f), "Stone", new Vector3(0, 0.8f, 0));
            for (int i = 0; i < 3; i++) Part("Marca", stone, B(0.5f, 0.05f, 0.02f), "Bone", new Vector3(0, 1.0f + i * 0.08f, -0.26f), new Vector3(0, 0, -12 + i * 12));
            var osric = Figure(world, "Osric", A("OSRIC"), 200f, "IronDark", true);
            var osricGone = world.gameObject.AddComponent<FlagGate>(); // invitado: pasa al patio del Atrio
            osricGone.gateId = "OSRIC_INVITED";
            osricGone.blocker = osric;
            Part("Espada", osric.transform, B(0.06f, 1.1f, 0.12f), "IronDark", new Vector3(0.45f, 0.55f, 0.2f), new Vector3(0, 0, -12));
            Talker(osric, "Osric", "OSRIC_MET",
                "«He llegado a esta aldea tantas veces que ya no sé si alguna vez salí de ella».",
                "«Mira hacia la torre, no hacia sus pies».",
                new[] { O("V_ROPE_RELEASED", "«Hace tanto que no oía el viento sin esa campana».") },
                T("¿Vienes al Atrio?", "«Si queda un sitio junto al fuego... quizá».", requires: "V_ROPE_RELEASED", hiddenIf: "OSRIC_INVITED", sets: "OSRIC_INVITED"),
                T("¿La campana?", "«Su rey prometió que nadie volvería a perderse. Ahora caminan incluso quienes llegaron».", sets: "K_OSRIC_ROAD"),
                T("¿Por qué no te vas?", "«La última vez dejé una marca en esa piedra. La encontré delante de mí».", sets: "K_OSRIC_ROAD"),
                T("¿Quieres venir conmigo?", "«No todavía. Quiero oír cómo suena el valle cuando calla».", hiddenIf: "V_ROPE_RELEASED"));

            // V02: plaza con pozo octogonal, la aldeana y el vendedor.
            var well = Node("Pozo", world, new Vector3(80, 2, 86)).transform;
            Solid("Brocal", well, K.Prism(8, 1.3f, 1.3f, 0.8f, 1f), "Stone", Vector3.zero, default, false);
            Part("Agua", well, K.Prism(8, 1.05f, 1.05f, 0.02f, 1f), "GlowSpectral", new Vector3(0, 0.5f, 0));
            var villager = Figure(world, "Aldeana", A("V_VILLAGER"), 30f, "ClothRag", false);
            Part("Insignia", villager.transform, B(0.14f, 0.18f, 0.03f), "Wood", new Vector3(0, 1.35f, 0.19f));
            Talker(villager, "Aldeana", "V_VILLAGER_MET",
                "«¿Has visto a mi marido? Llevaba la marca de nuestro umbral».", null,
                new[] { O("V_ROPE_RELEASED+V_TOKEN_SHOWN", "«Seguiré mirando las puertas»."), O("V_ROPE_RELEASED", "«Algunos han regresado. Otros se han sentado en el camino».") },
                T("No", "«Entonces aún esperaré»."),
                T("He visto una marca igual", "«Era una marca de muchas casas. Quisiera que fuera la suya».",
                  requires: "V_TOKEN_PICKED", hiddenIf: "V_TOKEN_SHOWN", sets: "V_TOKEN_SHOWN", echoes: 60),
                T("¿Qué sucede aquí?", "«Las ventanas están abiertas desde hace años. Nadie sabe cuándo volverán»."));
            var trader = Place(_pStall, world, A("V_TRADER"), 90f).GetComponentInChildren<Merchant>();
            trader.displayName = "Vendedor de la plaza";
            trader.greetings = new[] { "Si la torre suena, cierra la puerta. Si no suena, también." };
            trader.shopLine = "Si la torre suena, cierra la puerta. Si no suena, también.";
            trader.farewell = "Cierra la puerta al salir.";

            // V03: procesión de tres peregrinos (dos hostiles según el ciclo, uno orante) y la campanilla del portón.
            var foes = Node("Enemigos", world, Vector3.zero).transform;
            var e01 = Foe(foes, _pHollow, "V_E01_Peregrino", new Vector3(124, 3, 114), 200f, 85f, 50);
            var e02 = Foe(foes, _pHollow, "V_E02_Peregrino", new Vector3(135, 3, 116), 200f, 85f, 50);
            var n01 = Foe(foes, _pHollow, "V_N01_Orante", new Vector3(142, 3, 120), 230f, 85f, 0);
            n01.passive = true;
            var procession = Node("Procesion", world, new Vector3(130, 3, 115)).AddComponent<Procession>();
            procession.pilgrims = new[] { e01, e02 };
            var gateBell = Bell(world, "V_FIELD_BELL", "V_GATE_FIELD",
                "La campanilla abre la reja de los campos. Los peregrinos se arrodillan.");
            gateBell.procession = procession;
            procession.bell = gateBell.swing;
            var token = Node("Insignia", world, A("V_TOKEN") + Vector3.up * 0.5f).AddComponent<Relic>();
            Part("Tabla", token.transform, B(0.22f, 0.3f, 0.04f), "Wood", Vector3.zero);
            token.relicId = "V_TOKEN_PICKED";
            token.displayName = "Insignia de madera";
            token.lore = "Una marca de umbral tallada en dos líneas, caída junto a unas huellas.";
            token.echoes = 0;
            BuildFindsP01(world);

            // V04: campos de bronce. Campanero, peregrino y serpiente por sectores; la campana de campo solo cambia conducta.
            // El triple de enemigos comunes (Companions): no la procesión de V03, ni la serpiente, ni orantes ni convocados.
            Companions(Foe(foes, _pBrute, "V_E03_CampaneroSinCuello", new Vector3(162, 4, 143), 180f, 130f, 85).gameObject);
            var e04 = Foe(foes, _pHollow, "V_E04_Peregrino", new Vector3(180, 4, 137), 270f, 85f, 50);
            Companions(e04.gameObject); // los acompañantes no acuden a la campana de campo: solo e04 está en fieldBell.movers
            var serpent = Foe(foes, _pBrute, "V_E05_Serpiente", new Vector3(188, 4, 160), 200f, 170f, 110);
            serpent.transform.localScale = new Vector3(1.1f, 0.7f, 1.4f);
            var fieldBell = Bell(world, "V_LOCAL_BELL", null, "Un peregrino acude a la llamada; la serpiente se repliega a su nido.");
            fieldBell.movers = new[] { e04, serpent };
            fieldBell.moveTo = new[] { new Vector3(175, 4, 148), new Vector3(196, 4, 168) };
            var chest = Node("Cofre", world, new Vector3(184, 4, 142)).transform;
            Solid("Caja", chest, B(1.0f, 0.6f, 0.6f, 1f), "WoodDark", new Vector3(0, 0.3f, 0));
            var loot = Node("Contenido", chest, new Vector3(0, 0.9f, 0)).AddComponent<Relic>();
            Part("Brillo", loot.transform, B(0.2f, 0.2f, 0.2f), "Bronze", Vector3.zero);
            loot.relicId = "V_CHEST_V04";
            loot.displayName = "Escama sonora";
            loot.lore = "Vibra un poco cuando suena una campana lejos. Alguien pagaría por ella.";
            loot.echoes = 120;

            // V-S2: molino quieto y la palanca del puente (V06).
            var mill = Node("Molino", world, new Vector3(126, 4, 173)).transform;
            Solid("Torre", mill, K.Prism(8, 2.2f, 1.6f, 7f, 1f), "Stone", Vector3.zero, default, false);
            for (int i = 0; i < 4; i++) Part("Aspa", mill, B(0.4f, 5f, 0.1f), "WoodDark", new Vector3(0, 6.2f, -1.9f), new Vector3(0, 0, 20 + 90 * i));
            Lever(world, "V_BRIDGE_LEVER", "V_BRIDGE_OPEN", "El puente del molino baja. Ya se puede volver al refugio por arriba.");

            // V05: Pastor de Hueso, tres ovejas esqueléticas, cercado y campana pastoral.
            var pastor = Figure(world, "PastorDeHueso", new Vector3(72, 3, 171), 200f, "Bone", false);
            Part("Cayado", pastor.transform, B(0.06f, 2.2f, 0.06f), "WoodDark", new Vector3(0.45f, 1.1f, 0.1f));
            Talker(pastor, "Pastor de Hueso", "V_PASTOR_MET",
                "«No se han perdido. Solo siguen un sonido que no les pertenece».", null,
                new[] { O("V_ROPE_RELEASED", "«Ahora escuchan mejor»."), O(Sheep.Reunited, "«Ya recuerdan dónde dormir».") },
                T("¿Cómo las reúno?", "«Toca la campana del prado. Las que la oigan volverán al cercado»."));
            var pen = new Vector3(70, 3, 165);
            var fence = Node("Cercado", world, pen).transform;
            foreach (var (pos, size) in new[] { (new Vector3(0, 0.4f, 3), new Vector3(6, 0.8f, 0.12f)), (new Vector3(-3, 0.4f, 0), new Vector3(0.12f, 0.8f, 6)),
                                                (new Vector3(3, 0.4f, 0), new Vector3(0.12f, 0.8f, 6)), (new Vector3(-2, 0.4f, -3), new Vector3(2, 0.8f, 0.12f)),
                                                (new Vector3(2, 0.4f, -3), new Vector3(2, 0.8f, 0.12f)) })
                Part("Valla", fence, B(size.x, size.y, size.z, 1f), "WoodDark", pos);
            var penSpots = new[] { new Vector3(-1.4f, 0, 0.8f), new Vector3(1.4f, 0, 0.8f), new Vector3(0, 0, -0.8f) };
            var sheepAt = new[] { new Vector3(56, 3, 152), new Vector3(80, 3, 151), new Vector3(93, 3, 178) };
            for (int i = 0; i < 3; i++)
            {
                var sh = Node("Oveja_V_N0" + (3 + i), world, sheepAt[i], new Vector3(0, i * 120, 0));
                Part("Cuerpo", sh.transform, B(0.5f, 0.35f, 0.8f), "Bone", new Vector3(0, 0.55f, 0));
                Part("Cabeza", sh.transform, B(0.22f, 0.26f, 0.3f), "Bone", new Vector3(0, 0.75f, 0.5f));
                foreach (var x in new[] { -0.17f, 0.17f })
                foreach (var z in new[] { -0.28f, 0.28f })
                    Part("Pata", sh.transform, B(0.06f, 0.4f, 0.06f), "Bone", new Vector3(x, 0.2f, z));
                var sheep = sh.AddComponent<Sheep>();
                sheep.sheepId = "V_N0" + (3 + i);
                sheep.pen = pen + penSpots[i];
            }
            var pastoral = Bell(world, "V_PASTOR_BELL", null, null);
            pastoral.callsSheep = true;
            pastoral.cooldown = 3f;

            // V13 y V07.
            Log(world, "P01-L03", "Tablilla de caminante",
                "«Desde aquí se ven las casas. Mi hermano pasó tres veces por delante de la suya sin detenerse. Cuando le llamé, me pidió que esperara a la campana».");
            Companions(Foe(foes, _pHollow, "V_E06_Viuda", new Vector3(187, 7, 187), 180f, 125f, 90).gameObject);
            Companions(Foe(foes, _pHollow, "V_E07_Viuda", new Vector3(212, 7, 194), 250f, 125f, 90).gameObject);

            // V08 / T0–T3: campanario. T0 cartel y dos enemigos; T1 archivo con P01-L01/L02 y un orante;
            // T2 campana que abre la pasarela (V_TOWER_GATE); T3 palanca del ascensor (V_LIFT_OPEN).
            Companions(Foe(foes, _pHollow, "V_E08_Peregrino", new Vector3(250, 8, 192), 90f, 85f, 50).gameObject);
            Companions(Foe(foes, _pBrute, "V_E09_Campanero", new Vector3(259, 8, 210), 180f, 130f, 85).gameObject);
            var sign = Node("Cartel_Ascensor", world, new Vector3(260.5f, 8, 203.5f), new Vector3(0, 90, 0));
            Solid("Tabla", sign.transform, B(0.9f, 0.6f, 0.08f, 2f), "WoodDark", new Vector3(0, 1.4f, 0));
            Solid("Pata", sign.transform, B(0.1f, 1.1f, 0.1f, 1f), "WoodDark", new Vector3(0, 0.55f, 0));
            var signText = sign.AddComponent<Inscription>();
            signText.title = "Cartel del ascensor";
            signText.text = "«La plataforma se gobierna desde arriba».";
            signText.radius = 2f;
            Log(world, "P01-L01", "Orden de la corona", "«La corona exige que ninguna procesión se disuelva antes del toque real».");
            Log(world, "P01-L02", "Lista de la vigilia",
                "«Eran, 3.ª vigilia; Mera, 3.ª vigilia; [tachado], 3.ª vigilia». La misma lista se copia al día siguiente. Al margen, de otra mano: «No anotar ausencias».");
            var relief = Node("Relieve", world, new Vector3(254, 14, 209.5f)).transform;
            Solid("Losa", relief, B(3.2f, 2.2f, 0.3f, 1f), "Stone", new Vector3(0, 1.6f, 0));
            Part("Corona", relief, K.Prism(8, 0.35f, 0.42f, 0.3f, 2f), "Gold", new Vector3(0, 2.2f, -0.2f), new Vector3(90, 0, 0));
            Foe(foes, _pHollow, "V_N07_Orante", new Vector3(244, 14, 209), 90f, 85f, 0).passive = true;
            Companions(Foe(foes, _pBrute, "V_E10_Campanero", new Vector3(260, 20, 206), 270f, 130f, 85).gameObject);
            Bell(world, "V_TOWER_BELL", "V_TOWER_GATE", "La pasarela se ha abierto.").cooldown = 8f;
            var liftLever = Lever(world, "V_LIFT_LEVER", "V_LIFT_OPEN", "La plataforma responde: el ascensor une la base y el rellano.");
            liftLever.transform.position = new Vector3(259, 26, 203.5f); // a un lado de la pasarela que sale por z = 200

            // V10: Patio de la Corona. Rey con su llamada (KingRite) y las campanas BELL_A/B que la interrumpen.
            var court = Node("PatioDeLaCorona", world, new Vector3(304, 12, 292)).transform;
            foreach (var c in new[] { new Vector3(-26, 0, -14), new Vector3(26, 0, -14), new Vector3(-26, 0, 16), new Vector3(26, 0, 16) })
                Solid("Columna", court, K.Prism(8, 0.8f, 0.7f, 8f, 0.5f), "Stone", c, default, false);
            var king = Place(_pKing, foes, new Vector3(304, 12, 301), 180f).GetComponent<BossEncounter>();
            king.arenaRadius = 22f;
            king.phaseTwoLine = "El camino... no ha terminado.";
            var rite = king.GetComponent<KingRite>();
            var calls = new List<EnemyBrain>();
            for (int i = 0; i < 4; i++)
            {
                var add = Foe(foes, _pHollow, "V_Convocado" + i, new Vector3(292 + 24 * (i % 2), 12, 304), 180f, 85f, 0);
                add.respawns = false;
                add.gameObject.SetActive(false);
                calls.Add(add);
            }
            rite.adds = calls.ToArray();
            rite.markers = new[] { new Vector3(292, 12, 304), new Vector3(316, 12, 304) };
            foreach (var id in new[] { "BELL_A", "BELL_B" })
            {
                var go = Node("Campana_" + id, world, A(id));
                Solid("Base", go.transform, K.Prism(8, 1f, 1f, 0.4f, 1f), "StoneDark", Vector3.zero, default, false);
                Solid("Poste", go.transform, K.Prism(6, 0.08f, 0.08f, 2.4f, 2f), "IronDark", new Vector3(0, 0.4f, 0), default, false);
                var pivot = Node("Pivote", go.transform, new Vector3(0.3f, 2.75f, 0));
                Part("Campana", pivot.transform, K.Prism(8, 0.1f, 0.32f, 0.5f, 2f), "Bronze", new Vector3(0, -0.52f, 0));
                var kb = go.AddComponent<KingBell>();
                kb.rite = rite;
                kb.swing = pivot.transform;
                kb.radius = 2f;
            }

            // V11: cuerda mayor. Liberarla es la conclusión y confirma la reparación de P01 en el mismo paso.
            var rope = Node("CuerdaMayor", world, A("V_MAIN_ROPE"));
            Solid("Marco", rope.transform, B(2.4f, 0.4f, 1.2f, 1f), "StoneDark", new Vector3(0, 0.2f, 0));
            Solid("Contrapeso", rope.transform, B(0.8f, 1.2f, 0.8f, 1f), "IronDark", new Vector3(-1.6f, 0.6f, 0));
            var taut = Node("Tirante", rope.transform, Vector3.zero);
            Part("Cuerda", taut.transform, B(0.16f, 30f, 0.16f, 1f), "ClothRag", new Vector3(0, 14f, -6f), new Vector3(-24, 0, 0));
            var plate = Node("Placa", rope.transform, new Vector3(1.6f, 0, 0));
            Solid("Losa", plate.transform, B(1.2f, 1.4f, 0.12f, 1f), "Stone", new Vector3(0, 0.9f, 0));
            foreach (var (x, m) in new[] { (-0.35f, "Gold"), (0f, "Bronze"), (0.35f, "Bone") })
                Part("Pictograma", plate.transform, B(0.22f, 0.22f, 0.02f), m, new Vector3(x, 1.1f, 0.07f));
            var release = rope.AddComponent<FableBell>();
            release.fableId = "P01";
            release.verb = "Liberar la cuerda";
            release.commitNow = true;
            release.passageWall = taut;
            release.lockedText = "La cuerda está tensa. Algo en el patio aún la sostiene.";
            release.doneText = "La cuerda descansa en el pozo.";
            release.actedTitle = "La fábula ha encontrado su curso";
            release.actedText = "Sello de Caminos · Sello del Margen P01. La campana real se aquieta. «La campana real dirigía la marcha incluso después de que ya no hubiera destino».";
            release.radius = 2.6f;
            var keep = Node("MecanismoMenor", world, A("V_KEEP_RITE"));
            Solid("Poste", keep.transform, K.Prism(6, 0.08f, 0.08f, 1.8f, 2f), "IronDark", Vector3.zero, default, false);
            Part("Campana", keep.transform, K.Prism(8, 0.06f, 0.18f, 0.28f, 2f), "Bronze", new Vector3(0.2f, 1.4f, 0));
            var keepTalk = Talker(keep, "Mecanismo menor", "", "Una campana pequeña cuelga aún de un tirante aparte.", null,
                new[] { O("BELL_KEEP_RITE", "La campana pequeña sigue en su sitio, quieta.") },
                T("Dejar una campana para avisos de la aldea", "La campana queda colgada. Sonará si alguien la necesita.",
                  requires: "V_ROPE_RELEASED", hiddenIf: "BELL_KEEP_RITE", sets: "BELL_KEEP_RITE"));
            keepTalk.verb = "Examinar";

            // V12: marco de regreso al Atrio (llega a ARRIVAL_P01), cerrado por reja hasta liberar la cuerda.
            BuildFrame(world, "MarcoFinal", A("V_RETURN_FINAL"), 270f, "P01", FramePortal.Kind.ReturnThreshold, "Atrio");
        }

        // ------------------------------------------------------------- ayudas del Valle

        static EnemyBrain Foe(Transform parent, GameObject prefab, string name, Vector3 pos, float yaw, float hp, int echoes)
        {
            var e = Enemy(parent, prefab, name, pos, yaw);
            e.GetComponent<Damageable>().maxHealth = hp;
            var brain = e.GetComponent<EnemyBrain>();
            brain.echoReward = echoes;
            return brain;
        }

        /// <summary>Figura de bloque para NPC (sentado o de pie) con su color de ropa.</summary>
        static GameObject Figure(Transform parent, string name, Vector3 pos, float yaw, string cloth, bool seated)
        {
            var go = Node(name, parent, pos, new Vector3(0, yaw, 0));
            float y = seated ? -0.5f : 0f;
            if (seated) Solid("Asiento", go.transform, B(0.8f, 0.45f, 0.6f, 1f), "Stone", new Vector3(0, 0.22f, -0.1f));
            Solid("Cuerpo", go.transform, K.Prism(6, 0.34f, 0.2f, 1.3f, 1f), cloth, new Vector3(0, 0.15f + y + 0.35f, 0), default, false);
            Part("Cabeza", go.transform, B(0.22f, 0.26f, 0.24f), "Bone", new Vector3(0, 1.95f + y, 0));
            return go;
        }

        static DialogueNPC.Topic T(string label, string line, string requires = null, string hiddenIf = null, string sets = null, int echoes = 0) =>
            new DialogueNPC.Topic { label = label, line = line, requires = requires, hiddenIf = hiddenIf, sets = sets, echoes = echoes };

        static DialogueNPC.Override O(string flag, string line) => new DialogueNPC.Override { flag = flag, line = line };

        static DialogueNPC Talker(GameObject go, string name, string metFlag, string greeting, string repeat,
                                  DialogueNPC.Override[] overrides, params DialogueNPC.Topic[] topics)
        {
            var d = go.AddComponent<DialogueNPC>();
            d.displayName = name;
            d.metFlag = metFlag;
            d.greeting = greeting;
            d.repeat = repeat ?? "";
            d.overrides = overrides ?? new DialogueNPC.Override[0];
            d.topics = topics;
            d.radius = 2.4f;
            return d;
        }

        /// <summary>Campana local repetible en un ancla del layout (poste, travesaño y campana que se balancea).</summary>
        static LocalBell Bell(Transform parent, string anchor, string flag, string message)
        {
            var go = Node("Campana_" + anchor, parent, A(anchor));
            Solid("Poste", go.transform, K.Prism(6, 0.08f, 0.08f, 2.2f, 2f), "IronDark", Vector3.zero, default, false);
            Part("Travesano", go.transform, B(0.9f, 0.08f, 0.08f), "IronDark", new Vector3(0, 2.2f, 0));
            var pivot = Node("Pivote", go.transform, new Vector3(0.3f, 2.15f, 0));
            Part("Campana", pivot.transform, K.Prism(8, 0.1f, 0.3f, 0.45f, 2f), "Bronze", new Vector3(0, -0.48f, 0));
            var b = go.AddComponent<LocalBell>();
            b.flagId = flag;
            b.message = message;
            b.swing = pivot.transform;
            b.radius = 2.2f;
            return b;
        }
    }
}
