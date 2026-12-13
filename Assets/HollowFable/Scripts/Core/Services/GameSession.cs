using System;
using HollowFable.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.Core
{
    /// <summary>
    /// Servicio persistente con el estado de la partida: Ecos, frascos,
    /// santuario actual y flags. Vive en [HollowFable.Services].
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        public static event Action<int> EchoesChanged;
        public static event Action<int> FlasksChanged;
        /// <summary>Justo antes de escribir el guardado: el jugador vuelca sus recursos actuales.</summary>
        public static event Action<SaveData> BeforeSave;
        /// <summary>Un flag se activa por primera vez (p. ej. el escudo de C01 pasa al inventario).</summary>
        public static event Action<string> FlagSet;

        public SaveData Data { get; private set; } = SaveData.NewGame();

        public int Echoes => Data.progression.echoes;
        public PlayerProgression Progression => Data.progression;
        public int Flasks => Data.flasks;
        public int MaxFlasks => Data.maxFlasks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            EchoesChanged = null;
            FlasksChanged = null;
            BeforeSave = null;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            // Si se abre una escena de juego directamente, continuamos el guardado existente.
            if (SaveService.TryLoad(out var data)) Data = data;
        }

        void Update()
        {
            Data.playTimeSeconds += Time.unscaledDeltaTime;
        }

        // --------------------------------------------------------------- Ecos

        public void AddEchoes(int amount)
        {
            if (amount == 0) return;
            Data.progression.echoes = Mathf.Max(0, Data.progression.echoes + amount);
            EchoesChanged?.Invoke(Data.progression.echoes);
        }

        public bool TrySpendEchoes(int amount)
        {
            if (Data.progression.echoes < amount) return false;
            AddEchoes(-amount);
            return true;
        }

        // ------------------------------------------------------------ Frascos y consumibles

        public bool HasLifeFlask => Data.HasLifeFlask;

        /// <summary>Concede el Frasco de Vida permanente una sola vez (3 cargas máximas, lleno 3/3 al recogerlo).</summary>
        public bool AcquireLifeFlask(int initialMaxCharges = 3)
        {
            if (Data.maxFlasks > 0) return false;
            Data.maxFlasks = initialMaxCharges;
            Data.flasks = initialMaxCharges;
            if (Data.ConsumableCount(Gear.ItemCatalog.LifeFlask) == 0)
                Data.AddConsumable(Gear.ItemCatalog.LifeFlask, 1);
            Data.AssignFirstFreeConsumableSlot(Gear.ItemCatalog.LifeFlask);
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public bool TryConsumeFlask()
        {
            if (Data.maxFlasks <= 0 || Data.flasks <= 0) return false;
            Data.flasks--;
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public bool TryConsumeManaFlask()
        {
            if (Data.maxManaFlasks <= 0 || Data.manaFlasks <= 0) return false;
            Data.manaFlasks--;
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public bool TryConsumeFiniteConsumable(string itemId)
        {
            if (!Data.ConsumeFinite(itemId)) return false;
            // Si la pila finita se agota, pasar automáticamente a otro consumible asignado con usos si lo hay.
            if (Data.ConsumableCount(itemId) <= 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    string cid = Data.consumableSlots[i];
                    if (string.IsNullOrEmpty(cid) || cid == itemId) continue;
                    if (cid == Gear.ItemCatalog.LifeFlask && Data.flasks > 0) { Data.selectedConsumable = i; break; }
                    if (cid == Gear.ItemCatalog.ManaFlask && Data.manaFlasks > 0) { Data.selectedConsumable = i; break; }
                    if (Data.ConsumableCount(cid) > 0) { Data.selectedConsumable = i; break; }
                }
            }
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        /// <summary>Repone las cargas del Frasco de Vida (solo si se posee) y de Maná (si existe fuera de P00). Los consumibles finitos NO se reponen.</summary>
        public void RefillFlasks()
        {
            if (Data.maxManaFlasks > 0) Data.manaFlasks = Data.maxManaFlasks;
            if (Data.maxFlasks > 0) Data.flasks = Data.maxFlasks;
            Data.EnsureConsumableSlots();
            FlasksChanged?.Invoke(Data.flasks);
        }

        /// <summary>Rellena un frasco (sin superar el máximo). Devuelve false si ya están llenos.</summary>
        public bool AddFlask()
        {
            if (Data.flasks >= Data.maxFlasks) return false;
            Data.flasks++;
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public void AddMaxFlask()
        {
            Data.maxFlasks++;
            RefillFlasks();
        }

        // -------------------------------------------------------------- Flags

        public bool HasFlag(string id) => !string.IsNullOrEmpty(id) && Data.flags.Contains(id);

        public void SetFlag(string id)
        {
            if (string.IsNullOrEmpty(id) || Data.flags.Contains(id)) return;
            Data.flags.Add(id);
            FlagSet?.Invoke(id);
        }

        // ------------------------------------------------ Santuario y muerte

        /// <summary>Descanso en santuario: rellena frascos y guarda la partida.</summary>
        public void RestAt(string shrineId)
        {
            Data.sceneName = SceneManager.GetActiveScene().name;
            Data.shrineId = shrineId;
            RefillFlasks();
            Save();
        }

        /// <summary>
        /// Muerte: los Ecos quedan en el suelo (una segunda muerte sin recogerlos
        /// sustituye el depósito anterior).
        /// </summary>
        public void OnPlayerDeath(Vector3 position)
        {
            Data.hasRemnant = Data.progression.echoes > 0;
            Data.remnantScene = SceneManager.GetActiveScene().name;
            Data.remnantPosition = position;
            Data.remnantEchoes = Data.progression.echoes;
            AddEchoes(-Data.progression.echoes);
            RefillFlasks();
            Save();
        }

        public int CollectRemnant()
        {
            if (!Data.hasRemnant) return 0;
            int n = Data.remnantEchoes;
            Data.hasRemnant = false;
            Data.remnantEchoes = 0;
            AddEchoes(n);
            return n;
        }

        // ------------------------------------------------------------ Partida

        public void NewGame()
        {
            SaveService.Delete();
            Data = SaveData.NewGame();
            EchoesChanged?.Invoke(Data.progression.echoes);
            FlasksChanged?.Invoke(Data.flasks);
        }

        public bool LoadGame()
        {
            if (!SaveService.TryLoad(out var data)) return false;
            Data = data;
            EchoesChanged?.Invoke(Data.progression.echoes);
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public void Save()
        {
            BeforeSave?.Invoke(Data);
            SaveService.Save(Data);
        }
    }
}
