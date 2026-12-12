using UnityEngine;

namespace HollowFable.Fables
{
    /// <summary>Lista ordenada P00 → P09 (Resources/FableCatalog). Fuente única de los IDs.</summary>
    public sealed class FableCatalog : ScriptableObject
    {
        public const string AtriumScene = "AtrioDeLasFabulas";

        public FableDefinition[] fables = new FableDefinition[0];

        static FableCatalog _current;

        public static FableCatalog Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<FableCatalog>("FableCatalog");
                if (_current == null) _current = CreateInstance<FableCatalog>();
                return _current;
            }
        }

        public FableDefinition Get(string id)
        {
            foreach (var f in fables) if (f != null && f.id == id) return f;
            return null;
        }

        public int IndexOf(string id)
        {
            for (int i = 0; i < fables.Length; i++) if (fables[i] != null && fables[i].id == id) return i;
            return -1;
        }

        public FableDefinition ForScene(string scene)
        {
            foreach (var f in fables) if (f != null && f.HasScene(scene)) return f;
            return null;
        }
    }
}
