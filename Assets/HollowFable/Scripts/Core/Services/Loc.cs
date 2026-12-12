using System.Collections.Generic;
using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Localización ES/EN (canon V3). El español es el texto fuente; las traducciones viven fuera del
    /// código en Resources/Localization/en.txt, una por línea: «español || inglés». Lo que no esté en
    /// la tabla se muestra en español. Para textos con números se traduce el formato: Loc.F("Nivel {0}", n).
    /// </summary>
    public static class Loc
    {
        static Dictionary<string, string> _en;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _en = null; Seen = null; }

        /// <summary>QA: si no es null, guarda cada texto español que se muestra (para ver cuáles no tienen inglés).</summary>
        public static HashSet<string> Seen;

        public static bool English => GameSettings.Language == "en";

        public static string T(string es)
        {
            if (string.IsNullOrEmpty(es)) return es;
            Seen?.Add(es);
            if (!English) return es;
            Load();
            return _en.TryGetValue(es, out var en) ? en : es;
        }

        public static string F(string esFormat, params object[] args) => string.Format(T(esFormat), args);

        /// <summary>Entradas que faltan (para la QA).</summary>
        public static bool Has(string es)
        {
            Load();
            return _en.ContainsKey(es);
        }

        static void Load()
        {
            if (_en != null) return;
            _en = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>("Localization/en");
            if (asset == null) return;
            foreach (var raw in asset.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int i = line.IndexOf("||", System.StringComparison.Ordinal);
                if (i < 0) continue;
                _en[line.Substring(0, i).Trim()] = line.Substring(i + 2).Trim();
            }
        }
    }
}
