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

            Log(world, "P00-L01", "Hoja suelta del claustro", "«Las velas siguen encendidas bajo el agua. El hermano portero dice que es una señal; yo creo que nadie les ha dicho que paren».");
            Log(world, "P00-L02", "Códice de funerales", "«La última campanada se reserva a quien ya no puede responder. Hasta entonces, el oficio no termina».");

            // C03: campana menor → reja hacia el corredor violeta (C_GATE_BELL).
            GateBell(world, "C_BELL", "C_GATE_BELL", "Al fondo del osario, una reja se levanta con un chirrido.");
            // C04: palanca del atajo hacia el Claustro (solo desde este lado: la palanca está aquí).
            Lever(world, "C_SHORTCUT_LEVER", "C_GATE_SHORTCUT", "La reja de la escalera baja hacia el Claustro. Atajo abierto.");

            var enemies = Node("Enemigos", world, Vector3.zero).transform;
            // CAP01 peregrino aislado (C02) y CAP03 acólitos del osario (C03). Placeholders con el rig del Hueco.
            Enemy(enemies, _pHollow, "CAP01_Peregrino", new Vector3(68, 0, 60), 200f);
            Enemy(enemies, _pHollow, "CAP03_Acolito", new Vector3(54, 0, 96), 160f);
            Enemy(enemies, _pHollow, "CAP03_Acolito", new Vector3(67, 0, 94), 200f);
            // CAP06 corista y peregrino en el corredor (C06).
            Enemy(enemies, _pBrute, "CAP06_Corista", new Vector3(57, 0, 119), 180f);
            Enemy(enemies, _pHollow, "CAP01_Peregrino", new Vector3(64, 0, 113), 180f);
            // CAP05 élite opcional en el nicho (C05): único, no reaparece.
            var elite = Enemy(enemies, _pBrute, "CAP05_SepulcroDeParpados", new Vector3(96, 0, 93), 270f);
            elite.transform.localScale = Vector3.one * 1.25f;
            elite.GetComponent<Damageable>().maxHealth *= 2.2f;
            elite.GetComponent<EnemyBrain>().echoReward = 350;
            elite.AddComponent<UniqueEnemy>().flagId = "C_ELITE_DEFEATED";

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
        }
    }
}
