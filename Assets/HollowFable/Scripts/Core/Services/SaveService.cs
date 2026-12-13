using System;
using System.Collections.Generic;
using System.IO;
using HollowFable.Fables;
using HollowFable.Progression;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Estado persistente de la partida (JSON).
    ///   v1 → v2: se elimina la Lucidez (sin equivalencia: no era comprable ni se convierte en Ecos).
    ///   v2 → v3: los Ecos pasan a <see cref="PlayerProgression"/>, que añade los cuatro rangos (a 0:
    ///            no había puntos comprados que trasladar ni coste que devolver) y los recursos actuales.
    ///   v3 → v4: se añaden el Atrio (hubUnlocked), las fábulas y los jefes vencidos, vacíos: en v3 no
    ///            existían cuadros ni jefes principales, así que la partida sigue en P00 sin nada resuelto.
    ///   v4 → v5: geometría del capítulo I (layout JSON). El Patio desaparece (su zona es la Capilla) y los
    ///            santuarios toman los IDs del layout: arena/chapel → SANT_C_01, atrium → SANT_H_00,
    ///            valle → SANT_V_01. El atajo y la reliquia antiguos no tienen equivalente y se quedan como flags muertos.
    ///   v5 → v6: V3.3, inventario y ranuras (gear). Partida antigua: espada corta inicial en la derecha y,
    ///            si ya recogió el escudo de C01 (C_SHIELD), el escudo en la primera ranura izquierda libre.
    /// JsonUtility ignora los campos desconocidos, así que una partida antigua se lee sin pérdida.
    /// </summary>
    [Serializable]
    public sealed class ConsumableStack
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 10;

        public int version = CurrentVersion;

        // Último santuario donde se descansó (START_C00 hasta descansar en SANT_C_01).
        public string sceneName = "SilentChapel";
        public string shrineId = "START_C00";

        // v10 (Anexo P00 §01–§02): estado de la introducción ilustrada y de la cinemática de despertar en C00.
        public bool introSeen;
        public bool awakeningComplete;
        public bool lidOpened;

        public PlayerProgression progression = new PlayerProgression();

        // Progresión por cuadros (canon V3). El desbloqueo se deduce de las reparaciones.
        public bool hubUnlocked;
        public List<FableRuntimeState> fables = new List<FableRuntimeState>();
        /// <summary>IDs de jefes vencidos (persisten: no reaparecen al descansar).</summary>
        public List<string> bosses = new List<string>();

        // Partida nueva v10: sin frasco preotorgado hasta recoger CNS_P00_LIFE_FLASK en C01.
        public int maxFlasks = 0;
        public int flasks = 0;

        // Atajos abiertos, reliquias recogidas, etc.
        public List<string> flags = new List<string>();

        // v10: pickups de mundo recogidos (persistentes), consumibles finitos, 4 ranuras rápidas y objetos clave narrativos.
        public List<string> collectedPickups = new List<string>();
        public List<ConsumableStack> consumables = new List<ConsumableStack>();
        public List<string> consumableSlots = new List<string> { "", "", "", "" };
        public List<string> keyItems = new List<string>();

        // Ecos perdidos al morir (se pueden recuperar en el lugar de la muerte).
        public bool hasRemnant;
        public string remnantScene = "";
        public Vector3 remnantPosition;
        public int remnantEchoes;

        public float playTimeSeconds;

        /// <summary>v6/v10: inventario, ranuras y agarre (en Nueva Partida empieza vacío / desarmado).</summary>
        public Gear.GearSave gear = Gear.GearSave.NewGame();

        // V3.3 fase E / v10: cero poción de maná ni magia en Nueva Partida ni en P00.
        public int maxManaFlasks = 0;
        public int manaFlasks = 0;
        /// <summary>Índice (0..3) en <see cref="consumableSlots"/>, o -1 si no hay ningún consumible.</summary>
        public int selectedConsumable = -1;
        /// <summary>Fragmentos de Fábula: moneda de habilidades, no se pierde al morir.</summary>
        public int fableShards;
        /// <summary>Recompensas únicas ya entregadas (FF, materiales…), por ID.</summary>
        public List<string> rewards = new List<string>();
        /// <summary>Materiales de herrería y artesanía, uno por unidad.</summary>
        public List<string> materials = new List<string>();

        public bool HasLifeFlask => maxFlasks > 0 || ConsumableCount(Gear.ItemCatalog.LifeFlask) > 0;

        public int ConsumableCount(string id)
        {
            if (string.IsNullOrEmpty(id) || consumables == null) return 0;
            foreach (var c in consumables) if (c != null && c.id == id) return c.count;
            return 0;
        }

        public void AddConsumable(string id, int qty)
        {
            if (string.IsNullOrEmpty(id) || qty <= 0) return;
            if (consumables == null) consumables = new List<ConsumableStack>();
            foreach (var c in consumables)
            {
                if (c == null || c.id != id) continue;
                c.count += qty;
                return;
            }
            consumables.Add(new ConsumableStack { id = id, count = qty });
        }

        public bool ConsumeFinite(string id)
        {
            if (string.IsNullOrEmpty(id) || consumables == null) return false;
            foreach (var c in consumables)
            {
                if (c == null || c.id != id || c.count <= 0) continue;
                c.count--;
                return true;
            }
            return false;
        }

        public void AddKeyItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (keyItems == null) keyItems = new List<string>();
            if (!keyItems.Contains(id)) keyItems.Add(id);
        }

        public bool HasKeyItem(string id) => keyItems != null && keyItems.Contains(id);

        public void EnsureConsumableSlots()
        {
            if (consumableSlots == null) consumableSlots = new List<string>();
            while (consumableSlots.Count < 4) consumableSlots.Add("");
            if (maxFlasks > 0 && !consumableSlots.Contains(Gear.ItemCatalog.LifeFlask))
                AssignFirstFreeConsumableSlot(Gear.ItemCatalog.LifeFlask);
            if (maxManaFlasks > 0 && !consumableSlots.Contains(Gear.ItemCatalog.ManaFlask))
            {
                // Mantener ranura 1 para poción de maná si está libre (compatibilidad con índice 0=Vida, 1=Maná).
                if (string.IsNullOrEmpty(consumableSlots[1])) consumableSlots[1] = Gear.ItemCatalog.ManaFlask;
                else AssignFirstFreeConsumableSlot(Gear.ItemCatalog.ManaFlask);
            }
            if (selectedConsumable < 0 || selectedConsumable >= 4 || string.IsNullOrEmpty(consumableSlots[selectedConsumable]))
            {
                selectedConsumable = -1;
                for (int i = 0; i < 4; i++)
                    if (!string.IsNullOrEmpty(consumableSlots[i])) { selectedConsumable = i; break; }
            }
        }

        public int AssignFirstFreeConsumableSlot(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            if (consumableSlots == null) consumableSlots = new List<string> { "", "", "", "" };
            while (consumableSlots.Count < 4) consumableSlots.Add("");
            int existing = consumableSlots.IndexOf(itemId);
            if (existing >= 0)
            {
                if (selectedConsumable < 0 || selectedConsumable >= 4 || string.IsNullOrEmpty(consumableSlots[selectedConsumable]))
                    selectedConsumable = existing;
                return existing;
            }
            for (int i = 0; i < 4; i++)
            {
                if (!string.IsNullOrEmpty(consumableSlots[i])) continue;
                consumableSlots[i] = itemId;
                if (selectedConsumable < 0 || selectedConsumable >= 4 || string.IsNullOrEmpty(consumableSlots[selectedConsumable]))
                    selectedConsumable = i;
                return i;
            }
            return -1;
        }

        public string ActiveConsumableId
        {
            get
            {
                EnsureConsumableSlots();
                if (selectedConsumable < 0 || selectedConsumable >= 4) return null;
                string id = consumableSlots[selectedConsumable];
                return string.IsNullOrEmpty(id) ? null : id;
            }
        }

        public static SaveData NewGame() => new SaveData();
    }

    /// <summary>
    /// Guardado y carga en disco (Application.persistentDataPath).
    /// Escritura atómica: archivo temporal + reemplazo con copia ".bak" del guardado anterior.
    /// Una partida de versión antigua se respalda (".v1.bak") antes de migrarla; nunca se borra en silencio.
    /// </summary>
    public static class SaveService
    {
        const string FileName = "hollowfable_save.json";

        /// <summary>Carpeta de guardado de las auditorías de editor, para no tocar la partida real.</summary>
        public static string TestDirectory;

        /// <summary>En pruebas automáticas (-hfCapture) se usa un guardado aparte.</summary>
        public static string FilePath => !string.IsNullOrEmpty(TestDirectory) ? Path.Combine(TestDirectory, FileName)
            : string.IsNullOrEmpty(AutoCapture.Directory)
            ? Path.Combine(Application.persistentDataPath, FileName)
            : Path.Combine(AutoCapture.Directory, FileName);

        static string BackupPath => FilePath + ".bak";

        public static bool Exists => File.Exists(FilePath);

        public static void Save(SaveData data)
        {
            try
            {
                data.version = SaveData.CurrentVersion;
                string json = JsonUtility.ToJson(data, true);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, BackupPath);
                else File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveService] No se pudo guardar: " + e.Message);
            }
        }

        public static bool TryLoad(out SaveData data)
        {
            data = null;
            if (!Exists) return false;
            string source = FilePath;
            if (!TryRead(FilePath, out data, out string json))
            {
                // Guardado dañado: se intenta la copia anterior y se conserva el archivo dañado para revisarlo.
                Debug.LogWarning("[SaveService] Guardado dañado; se intenta la copia de seguridad.");
                if (!File.Exists(BackupPath) || !TryRead(BackupPath, out data, out json)) return false;
                File.Copy(FilePath, FilePath + ".corrupt", true);
                source = BackupPath;
            }
            if (data.progression == null) data.progression = new PlayerProgression();
            if (data.version < SaveData.CurrentVersion) Migrate(data, json, source);
            data.EnsureConsumableSlots();
            // Derivados (carga, requisitos) se recalculan siempre desde los datos; un equipo ilegal se corrige con aviso.
            if (Gear.GearService.Repair(data.gear, 1 + data.progression.strengthRank)) Debug.Log("[SaveService] " + Gear.GearService.Notice);
            return true;
        }

        static bool TryRead(string path, out SaveData data, out string json)
        {
            data = null;
            json = null;
            try
            {
                json = File.ReadAllText(path);
                data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;
                if (data.flags == null) data.flags = new List<string>();
                if (data.fables == null) data.fables = new List<FableRuntimeState>();
                if (data.bosses == null) data.bosses = new List<string>();
                if (data.rewards == null) data.rewards = new List<string>();
                if (data.materials == null) data.materials = new List<string>();
                if (data.collectedPickups == null) data.collectedPickups = new List<string>();
                if (data.consumables == null) data.consumables = new List<ConsumableStack>();
                if (data.consumableSlots == null) data.consumableSlots = new List<string> { "", "", "", "" };
                if (data.keyItems == null) data.keyItems = new List<string>();
                if (data.gear == null) data.gear = Gear.GearSave.NewGame();
                if (data.gear.weapons == null) data.gear.weapons = new List<Gear.WeaponInstance>();
                if (data.gear.items == null) data.gear.items = new List<string>();
                if (data.gear.right == null || data.gear.right.Count < Gear.GearSave.SlotsPerHand)
                    data.gear.right = new List<string> { Gear.GearSave.Empty, Gear.GearSave.Unassigned, Gear.GearSave.Unassigned };
                if (data.gear.left == null || data.gear.left.Count < Gear.GearSave.SlotsPerHand)
                    data.gear.left = new List<string> { Gear.GearSave.Empty, Gear.GearSave.Unassigned, Gear.GearSave.Unassigned };
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] No se pudo leer " + Path.GetFileName(path) + ": " + e.Message);
                return false;
            }
        }

        /// <summary>Campos de versiones anteriores que ya no existen en <see cref="SaveData"/>.</summary>
        [Serializable]
        sealed class LegacyFields
        {
            public int echoes = -1; // v1–v2: Ecos en la raíz del guardado
        }

        /// <summary>
        /// Migra a la versión actual (ver <see cref="SaveData"/>); el resto de campos se conserva tal cual.
        /// Se respalda el archivo original antes de reescribirlo.
        /// </summary>
        static void Migrate(SaveData data, string json, string sourcePath)
        {
            int fromVersion = data.version;
            string backup = FilePath + ".v" + fromVersion + ".bak";
            if (data.version < 3)
            {
                // Mismo texto ya leído: no puede fallar aquí si SaveData se pudo leer.
                var legacy = JsonUtility.FromJson<LegacyFields>(json);
                if (legacy != null && legacy.echoes > 0) data.progression.echoes = legacy.echoes;
                data.progression.level = 1 + data.progression.PointsBought;
            }
            if (data.version < 5)
            {
                if (data.sceneName == "PrototypeArena") data.sceneName = "SilentChapel";
                // La geometría cambió: el depósito de Ecos se conserva junto al primer santuario de su región.
                if (data.remnantScene == "PrototypeArena" || data.remnantScene == "SilentChapel")
                { data.remnantScene = "SilentChapel"; data.remnantPosition = new Vector3(30f, 0f, 56f); }
                else if (data.remnantScene == "ValleDeLasCampanas") data.remnantPosition = new Vector3(40f, 2f, 89f);
                switch (data.shrineId)
                {
                    case "arena_shrine": case "chapel_shrine": data.shrineId = "SANT_C_01"; break;
                    case "atrium_shrine": data.shrineId = "SANT_H_00"; break;
                    case "valle_shrine": data.shrineId = "SANT_V_01"; break;
                }
            }
            if (data.version < 6)
            {
                if (data.gear.weapons.Count == 0) data.gear = Gear.GearSave.LegacyStarter();
                if (data.flags.Contains("C_SHIELD")) Gear.GearService.GrantShield(data.gear);
            }
            // v8 → v9: hallazgos de P00/P01 y FF de jefes ya conseguidos antes de existir (recompensas únicas por ID).
            if (data.version < 9) Gear.Finds.GrantExisting(data);
            // v7 → v8: poción de maná heredada en partidas anteriores a v8.
            if (data.version < 8 && data.maxManaFlasks <= 0) { data.maxManaFlasks = 1; data.manaFlasks = 1; }
            // v6 → v7: la forja menor pasa de bandera a mejora +1 de la espada inicial.
            if (data.version < 7 && data.flags.Contains("WEAPON_+1"))
                foreach (var w in data.gear.weapons)
                    if ((w.defId == Gear.GearCatalog.StarterSword || w.defId == Gear.GearCatalog.LegacyStarterSword) && w.upgrade < 1) { w.upgrade = 1; break; }

            // v9 → v10 (Anexo P00 Despertar, Loot y Equipamiento):
            // Normaliza IDs equivalentes, conserva todo el equipo ya poseído y marca despertar completo si ya avanzó.
            if (data.version < 10)
            {
                foreach (var w in data.gear.weapons)
                    if (w.defId == Gear.GearCatalog.LegacyStarterSword) w.defId = Gear.GearCatalog.StarterSword;
                for (int i = 0; i < data.gear.items.Count; i++)
                    if (data.gear.items[i] == Gear.GearCatalog.LegacyShield) data.gear.items[i] = Gear.GearCatalog.Shield;
                for (int i = 0; i < data.gear.left.Count; i++)
                    if (data.gear.left[i] == Gear.GearCatalog.LegacyShield) data.gear.left[i] = Gear.GearCatalog.Shield;
                for (int i = 0; i < data.materials.Count; i++)
                    data.materials[i] = Gear.Smithing.NormalizeId(data.materials[i]);

                bool progressed = data.playTimeSeconds > 0.5f || data.flags.Count > 0 || data.bosses.Count > 0
                                  || data.hubUnlocked || (!string.IsNullOrEmpty(data.shrineId) && data.shrineId != "START_C00");
                if (progressed)
                {
                    data.introSeen = true;
                    data.awakeningComplete = true;
                    data.lidOpened = true;
                }
                if (data.maxFlasks > 0 && data.ConsumableCount(Gear.ItemCatalog.LifeFlask) == 0)
                    data.AddConsumable(Gear.ItemCatalog.LifeFlask, 1);

                bool hasShortSword = data.gear.weapons.Exists(w => w.defId == Gear.GearCatalog.StarterSword);
                if (hasShortSword && !data.collectedPickups.Contains("LOOT_C00_SWORD"))
                    data.collectedPickups.Add("LOOT_C00_SWORD");
                if (data.gear.items.Contains(Gear.GearCatalog.Shield) && data.maxFlasks > 0 && !data.collectedPickups.Contains("C_SHIELD"))
                    data.collectedPickups.Add("C_SHIELD");
                if (data.gear.weapons.Exists(w => w.defId == Gear.GearCatalog.VigilDagger || w.defId == "DAGA_CEREMONIAL")
                    && !data.collectedPickups.Contains("LOOT_C03_DAGGER"))
                    data.collectedPickups.Add("LOOT_C03_DAGGER");
                if (data.gear.weapons.Exists(w => w.defId == Gear.GearCatalog.VigilRapier || w.defId == "ESTOQUE_GASTADO")
                    && !data.collectedPickups.Contains("LOOT_C04_RAPIER"))
                    data.collectedPickups.Add("LOOT_C04_RAPIER");
                if (data.flags.Contains("C02_CONSUMABLE") && !data.collectedPickups.Contains("C02_CONSUMABLE"))
                    data.collectedPickups.Add("C02_CONSUMABLE");
                if (data.flags.Contains("C_CALCIFIED_FRAGMENT") && !data.collectedPickups.Contains("LOOT_C05_FRAGMENT"))
                {
                    data.collectedPickups.Add("LOOT_C05_FRAGMENT");
                    if (!data.materials.Contains(Gear.ItemCatalog.CalcifiedFragment))
                        data.materials.Add(Gear.ItemCatalog.CalcifiedFragment);
                }
                if (data.hubUnlocked || data.fables.Exists(f => f.id == "P00" && f.resolutionCommitted))
                {
                    data.AddKeyItem(Gear.ItemCatalog.P00Resonance);
                    data.AddKeyItem(Gear.ItemCatalog.P00MarginSeal);
                }
                data.EnsureConsumableSlots();
            }

            try
            {
                if (!File.Exists(backup)) File.Copy(sourcePath, backup);
            }
            catch (Exception e)
            {
                // Sin copia no se reescribe el disco; los datos migrados quedan en memoria
                // y el archivo antiguo sigue intacto hasta el próximo guardado del jugador.
                Debug.LogError("[SaveService] No se pudo respaldar la partida antigua; no se reescribe ahora: " + e.Message);
                return;
            }
            Debug.Log("[SaveService] Partida v" + fromVersion + " migrada a v" + SaveData.CurrentVersion + " (copia: " + Path.GetFileName(backup) + ").");
            Save(data);
        }

        /// <summary>Nueva partida: el guardado anterior se conserva como ".prev.bak".</summary>
        public static void Delete()
        {
            if (!Exists) return;
            File.Copy(FilePath, FilePath + ".prev.bak", true);
            File.Delete(FilePath);
        }
    }
}
