using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Marcador del blockout con el ID del layout (zona, ancla, trigger). El color por rol solo existe
    /// como gizmo del editor: en juego el blockout es piedra neutra.
    /// </summary>
    public sealed class LevelMarker : MonoBehaviour
    {
        public string id;
        public string kind;
        public string notes;
        public Vector3 size = Vector3.one;

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = RoleColor(kind);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * size.y * 0.5f, size);
            UnityEditor.Handles.Label(transform.position + Vector3.up * (size.y + 0.5f), id);
        }

        static Color RoleColor(string role)
        {
            switch (role)
            {
                case "spawn": return Color.white;
                case "main": return new Color(0.6f, 0.7f, 1f);
                case "sanctuary": case "log": return new Color(1f, 0.75f, 0.3f);
                case "shortcut": case "lever": return Color.cyan;
                case "optional": case "branch": case "pickup": return Color.green;
                case "boss": case "trigger": case "bossBell": return Color.red;
                case "repair": case "bell": return new Color(1f, 0.5f, 0f);
                case "portal": case "frame": return Color.magenta;
                case "locked": return Color.gray;
                default: return Color.yellow;
            }
        }
#endif
    }
}
