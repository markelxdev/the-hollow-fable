using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>Estado persistente de la partida (JSON).</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 1;

        // Último santuario donde se descansó.
        public string sceneName = "";
        public string shrineId = "";

        public float lucidity = 80f;
        public int echoes;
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

        public static SaveData NewGame() => new SaveData();
    }

    /// <summary>Guardado y carga en disco (Application.persistentDataPath).</summary>
    public static class SaveService
    {
        const string FileName = "hollowfable_save.json";

        /// <summary>En pruebas automáticas (-hfCapture) se usa un guardado aparte.</summary>
        public static string FilePath => string.IsNullOrEmpty(AutoCapture.Directory)
            ? Path.Combine(Application.persistentDataPath, FileName)
            : Path.Combine(AutoCapture.Directory, FileName);

        public static bool Exists => File.Exists(FilePath);

        public static void Save(SaveData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, true);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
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
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data.flags == null) data.flags = new List<string>();
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveService] Guardado corrupto, se ignora: " + e.Message);
                return false;
            }
        }

        public static void Delete()
        {
            if (Exists) File.Delete(FilePath);
        }
    }
}
