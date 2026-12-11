using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowFable.Core
{
    /// <summary>Tramos de Lucidez del GDD.</summary>
    public enum LucidityTier
    {
        Stable,         // 75-100: realidad estable, menor hostilidad anómala
        Altered,        // 40-74: percepción alterada (voces, símbolos, estatuas que observan)
        Disfigured,     // 15-39: desfiguración (entradas imposibles, enemigos extraños)
        DreamThreshold, // 0-14: umbral del sueño (máximo peligro, secretos revelados)
    }

    /// <summary>
    /// Servicio persistente con el estado de la partida: Lucidez (0-100), Ecos,
    /// frascos, santuario actual y flags. Vive en [HollowFable.Services].
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        public const float MaxLucidity = 100f;

        public static GameSession Instance { get; private set; }

        public static event Action<float> LucidityChanged;
        public static event Action<LucidityTier, LucidityTier> TierChanged; // (anterior, nuevo)
        public static event Action<int> EchoesChanged;
        public static event Action<int> FlasksChanged;

        public SaveData Data { get; private set; } = SaveData.NewGame();

        public float Lucidity => Data.lucidity;
        public LucidityTier Tier => TierFor(Data.lucidity);
        public int Echoes => Data.echoes;
        public int Flasks => Data.flasks;
        public int MaxFlasks => Data.maxFlasks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            LucidityChanged = null;
            TierChanged = null;
            EchoesChanged = null;
            FlasksChanged = null;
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

        // ------------------------------------------------------------ Lucidez

        public static LucidityTier TierFor(float lucidity)
        {
            if (lucidity >= 75f) return LucidityTier.Stable;
            if (lucidity >= 40f) return LucidityTier.Altered;
            if (lucidity >= 15f) return LucidityTier.Disfigured;
            return LucidityTier.DreamThreshold;
        }

        public static string TierName(LucidityTier tier)
        {
            switch (tier)
            {
                case LucidityTier.Stable: return "Realidad estable";
                case LucidityTier.Altered: return "Percepción alterada";
                case LucidityTier.Disfigured: return "Desfiguración";
                default: return "Umbral del Sueño";
            }
        }

        public void SetLucidity(float value)
        {
            value = Mathf.Clamp(value, 0f, MaxLucidity);
            if (Mathf.Approximately(value, Data.lucidity)) return;
            var before = Tier;
            Data.lucidity = value;
            LucidityChanged?.Invoke(value);
            var after = Tier;
            if (after != before) TierChanged?.Invoke(before, after);
        }

        public void AddLucidity(float delta) => SetLucidity(Data.lucidity + delta);

        // --------------------------------------------------------------- Ecos

        public void AddEchoes(int amount)
        {
            if (amount == 0) return;
            Data.echoes = Mathf.Max(0, Data.echoes + amount);
            EchoesChanged?.Invoke(Data.echoes);
        }

        public bool TrySpendEchoes(int amount)
        {
            if (Data.echoes < amount) return false;
            AddEchoes(-amount);
            return true;
        }

        // ------------------------------------------------------------ Frascos

        public bool TryConsumeFlask()
        {
            if (Data.flasks <= 0) return false;
            Data.flasks--;
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public void RefillFlasks()
        {
            Data.flasks = Data.maxFlasks;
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
            if (!string.IsNullOrEmpty(id) && !Data.flags.Contains(id)) Data.flags.Add(id);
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
        /// Muerte: los Ecos quedan en el suelo (se pierden los anteriores sin recoger)
        /// y la mente se resquebraja (−10 Lucidez).
        /// </summary>
        public void OnPlayerDeath(Vector3 position)
        {
            Data.hasRemnant = Data.echoes > 0;
            Data.remnantScene = SceneManager.GetActiveScene().name;
            Data.remnantPosition = position;
            Data.remnantEchoes = Data.echoes;
            AddEchoes(-Data.echoes);
            AddLucidity(-10f);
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
            LucidityChanged?.Invoke(Data.lucidity);
            EchoesChanged?.Invoke(Data.echoes);
            FlasksChanged?.Invoke(Data.flasks);
        }

        public bool LoadGame()
        {
            if (!SaveService.TryLoad(out var data)) return false;
            Data = data;
            LucidityChanged?.Invoke(Data.lucidity);
            EchoesChanged?.Invoke(Data.echoes);
            FlasksChanged?.Invoke(Data.flasks);
            return true;
        }

        public void Save() => SaveService.Save(Data);
    }
}
