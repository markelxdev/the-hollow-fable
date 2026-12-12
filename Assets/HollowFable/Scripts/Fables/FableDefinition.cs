using System;
using UnityEngine;

namespace HollowFable.Fables
{
    /// <summary>Santuario de una fábula (para "Viajar" dentro de ella).</summary>
    [Serializable]
    public struct FableShrine
    {
        public string shrineId;
        public string scene;
        public string displayName;
    }

    /// <summary>
    /// Datos fijos de un cuadro/fábula del Atrio (canon V3): ID estable, orden, escenas, encuentro principal,
    /// acción de conclusión y aspecto del marco. El estado de partida vive en <see cref="FableRuntimeState"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Fable/Fábula", fileName = "Fable")]
    public sealed class FableDefinition : ScriptableObject
    {
        [Tooltip("ID estable: P00 … P09. El orden de desbloqueo es el de este número.")]
        public string id = "P00";
        public int order;
        public string displayName = "Capilla del Silencio";
        public string region = "";

        [Header("Escenas")]
        [Tooltip("Escena de entrada desde el Atrio (vacía = aún no construida).")]
        public string entryScene = "";
        public string entrySpawnId = "from_atrium";
        [Tooltip("Todas las escenas que pertenecen a esta fábula (para el guardián y el viaje).")]
        public string[] scenes = new string[0];
        public FableShrine[] shrines = new FableShrine[0];

        [Header("Encuentro principal y conclusión")]
        public string bossId = "";
        public string bossName = "";
        [Tooltip("Acción de conclusión local que repara la fábula.")]
        public string conclusion = "";
        public string sealName = "Sello del Margen";

        [Header("Marco en el Atrio")]
        [TextArea] public string sealedHint = "";
        [Tooltip("Texto al inspeccionar el cuadro abierto (si vacío, sealedHint).")]
        [TextArea] public string inspectLine = "";
        public Color paintingTop = new Color(0.2f, 0.2f, 0.4f);
        public Color paintingBottom = new Color(0.05f, 0.05f, 0.1f);

        public bool HasScene(string scene) => Array.IndexOf(scenes, scene) >= 0;
        public bool IsPlayable => !string.IsNullOrEmpty(entryScene);
    }
}
