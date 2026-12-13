using UnityEngine;

namespace HollowFable.Progression
{
    /// <summary>
    /// Datos de balance de los cuatro atributos (canon V3, Parte I §Atributos).
    /// Las cifras son las de prototipo del canon ("ilustrativas, balance por pruebas"): escalado lineal.
    /// El asset vive en Resources/ProgressionBalance; si falta se usan estos valores por defecto.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Fable/Balance de progresión", fileName = "ProgressionBalance")]
    public sealed class ProgressionBalance : ScriptableObject
    {
        [Header("Valores a nivel 1")]
        public float baseHealth = 100f;
        public float baseStamina = 100f;
        public float baseMana = 60f;

        [Header("Por punto de atributo")]
        [Tooltip("Vida: salud máxima por punto.")]
        public float healthPerRank = 10f;
        [Tooltip("Fuerza: daño físico por punto (0.005 = +0,5 %), V3.3 §07.")]
        public float physicalPerPoint = 0.005f;
        [Tooltip("Fuerza: tope del bonus de daño físico (0.15 = +15 %).")]
        public float physicalCap = 0.15f;
        [Tooltip("Resistencia: estamina máxima por punto.")]
        public float staminaPerRank = 5f;
        [Tooltip("Magia: maná máximo por punto.")]
        public float manaPerRank = 5f;
        [Tooltip("Magia: fracción de potencia mágica base por punto (0.03 = +3 %).")]
        public float spellPowerPerRank = 0.03f;

        [Header("Coste del siguiente punto: E(n) = base + lineal × n + cuadrático × n², n = puntos ya comprados")]
        public int costBase = 100;
        public int costLinear = 50;
        public int costQuadratic = 10;

        static ProgressionBalance _current;

        public static ProgressionBalance Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<ProgressionBalance>("ProgressionBalance");
                if (_current == null) _current = CreateInstance<ProgressionBalance>();
                return _current;
            }
        }
    }
}
