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
    public sealed class SaveData
    {
        public const int CurrentVersion = 9;

        public int version = CurrentVersion;

        // Último santuario donde se descansó.
        public string sceneName = "";
        public string shrineId = "";

        public PlayerProgression progression = new PlayerProgression();

        // Progresión por cuadros (canon V3). El desbloqueo se deduce de las reparaciones.
        public bool hubUnlocked;
        public List<FableRuntimeState> fables = new List<FableRuntimeState>();
        /// <summary>IDs de jefes vencidos (persisten: no reaparecen al descansar).</summary>
        public List<string> bosses = new List<string>();

        public int maxFlasks = 3;
        public int flasks = 3;

        // Atajos abiertos, reliquias recogidas, etc.
        public List<string> flags = new List<string>();

        // Ecos perdidos al morir (se pueden recuperar en el lugar de la muerte).
        public bool hasRemnant;
        public string remnantScene = "";
        public Vector3 remnantPosition;
        public int remnantEchoes;

        public float playTimeSeconds;

        /// <summary>v6 (V3.3): inventario, ranuras y agarre. Sin derivados: carga y requisitos se recalculan.</summary>
        public Gear.GearSave gear = Gear.GearSave.NewGame();

        // V3.3 fase E (v8).
        /// <summary>Cargas de poción de maná (+30); se reponen al descansar como los frascos.</summary>
        public int maxManaFlasks = 1;
        public int manaFlasks = 1;
        /// <summary>Consumible elegido con la cruceta abajo: 0 = Vida, 1 = Maná.</summary>
        public int selectedConsumable;
        /// <summary>Fragmentos de Fábula: moneda de habilidades, no se pierde al morir.</summary>
        public int fableShards;
        /// <summary>Recompensas únicas ya entregadas (FF, materiales…), por ID.</summary>
        public List<string> rewards = new List<string>();
        /// <summary>Materiales de herrería, uno por unidad.</summary>
        public List<string> materials = new List<string>();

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

        /// <summary>En pruebas automáticas (-hfCapture) se usa un guardado aparte.</summary>
        public static string FilePath => string.IsNullOrEmpty(AutoCapture.Directory)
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
                if (data.gear == null || data.gear.weapons == null || data.gear.weapons.Count == 0) data.gear = Gear.GearSave.NewGame();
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
            string backup = FilePath + ".v" + data.version + ".bak";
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
            if (data.version < 6 && data.flags.Contains("C_SHIELD")) Gear.GearService.GrantShield(data.gear);
            // v8 → v9: hallazgos de P00/P01 y FF de jefes ya conseguidos antes de existir (recompensas únicas por ID).
            if (data.version < 9) Gear.Finds.GrantExisting(data);
            // v7 → v8: poción de maná inicial (1 carga). FF, recompensas y materiales empiezan vacíos.
            if (data.version < 8 && data.maxManaFlasks <= 0) { data.maxManaFlasks = 1; data.manaFlasks = 1; }
            // v6 → v7: la forja menor pasa de bandera a mejora +1 de la espada inicial.
            if (data.version < 7 && data.flags.Contains("WEAPON_+1"))
                foreach (var w in data.gear.weapons)
                    if (w.defId == Gear.GearCatalog.StarterSword && w.upgrade < 1) { w.upgrade = 1; break; }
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
            Debug.Log("[SaveService] Partida v" + data.version + " migrada a v" + SaveData.CurrentVersion + " (copia: " + Path.GetFileName(backup) + ").");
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
