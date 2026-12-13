using System;
using System.Collections.Generic;
using HollowFable.Core;
using UnityEngine;

namespace HollowFable.Progression
{
    public sealed class SkillNode
    {
        public string id, branch, name, effect, prereq;
        public int cost;
    }

    /// <summary>
    /// Árbol de habilidades con Fragmentos de Fábula (V3.3 §08): cuatro ramas abiertas de tres nodos, sin clases ni
    /// puntos automáticos. Un nodo comprado se guarda como la bandera «SK_&lt;id&gt;» (no hay reinicio en el prototipo).
    /// Los efectos se leen de aquí y se aplican una sola vez en los derivados del jugador.
    /// </summary>
    public static class SkillTree
    {
        public const string PasoLigero = "PASO_LIGERO", CarreraFluida = "CARRERA_FLUIDA", DobleSalto = "DOBLE_SALTO";
        public const string Encadenamiento = "ENCADENAMIENTO", Contraataque = "CONTRAATAQUE", Remate = "REMATE";
        public const string Reserva = "RESERVA", Canalizacion = "CANALIZACION", LlamaII = "LLAMA_II";
        public const string Temple = "TEMPLE", PielDeHierro = "PIEL_DE_HIERRO", SegundoAliento = "SEGUNDO_ALIENTO";

        public static readonly SkillNode[] Nodes =
        {
            N(PasoLigero, "Movilidad", "Paso Ligero", "+5 % de velocidad", 1, null),
            N(CarreraFluida, "Movilidad", "Carrera Fluida", "−10 % de gasto al correr", 2, PasoLigero),
            N(DobleSalto, "Movilidad", "Doble Salto", "un impulso en el aire", 3, CarreraFluida),
            N(Encadenamiento, "Técnica", "Encadenamiento", "tercer golpe ligero", 1, null),
            N(Contraataque, "Técnica", "Contraataque", "golpe ligero reforzado tras un parry", 2, Encadenamiento),
            N(Remate, "Técnica", "Remate", "ligero, ligero, pesado: remate reforzado", 3, Contraataque),
            N(Reserva, "Arcana", "Reserva", "+10 de maná", 1, null),
            N(Canalizacion, "Arcana", "Canalización", "−10 % de coste de artes y hechizos", 2, Reserva),
            N(LlamaII, "Arcana", "Llama II", "+15 % de potencia; requiere Llama Menor", 3, Canalizacion),
            N(Temple, "Fortaleza", "Temple", "+10 de postura", 1, null),
            N(PielDeHierro, "Fortaleza", "Piel de Hierro", "−5 % de daño físico recibido", 2, Temple),
            N(SegundoAliento, "Fortaleza", "Segundo Aliento", "+10 % de recuperación de estamina", 3, PielDeHierro),
        };

        static SkillNode N(string id, string branch, string name, string effect, int cost, string prereq) =>
            new SkillNode { id = id, branch = branch, name = name, effect = effect, cost = cost, prereq = prereq };

        /// <summary>Se emite tras comprar un nodo.</summary>
        public static event Action<string> Bought;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Bought = null;

        public static SkillNode Node(string id) => Array.Find(Nodes, n => n.id == id);
        public static string Flag(string id) => "SK_" + id;

        static SaveData Data => GameSession.Instance != null ? GameSession.Instance.Data : null;

        public static bool Has(SaveData d, string id) => d != null && d.flags.Contains(Flag(id));
        public static bool Has(string id) => Has(Data, id);

        // ------------------------------------------------------------ efectos

        public static float SpeedMultiplier => Has(PasoLigero) ? 1.05f : 1f;
        public static float SprintCostMultiplier => Has(CarreraFluida) ? 0.9f : 1f;
        public static float ManaBonus => Has(Reserva) ? 10f : 0f;
        public static float SpecialCostMultiplier => Has(Canalizacion) ? 0.9f : 1f;
        public static float SpellPowerMultiplier => Has(LlamaII) ? 1.15f : 1f;
        public static float PoiseBonus => Has(Temple) ? 10f : 0f;
        /// <summary>Reducción física derivada, limitada al 25 % (§08).</summary>
        public static float PhysicalTakenMultiplier => 1f - Mathf.Min(0.25f, Has(PielDeHierro) ? 0.05f : 0f);
        public static float StaminaRegenMultiplier => Has(SegundoAliento) ? 1.1f : 1f;

        // ------------------------------------------------------------- compra

        /// <summary>
        /// Motivo por el que no se puede comprar, o null si se puede. <paramref name="safe"/>: fuera de combate y en
        /// suelo seguro (lo decide quien abre el menú).
        /// </summary>
        public static string Blocker(SaveData d, string id, bool safe)
        {
            var n = Node(id);
            if (d == null || n == null) return "Nodo desconocido.";
            if (Has(d, id)) return "Ya aprendida.";
            if (n.prereq != null && !Has(d, n.prereq)) return Loc.F("Requiere {0}.", Loc.T(Node(n.prereq).name));
            if (id == LlamaII && !d.gear.items.Contains(Gear.GearCatalog.MinorFlame)) return "Requiere Llama Menor.";
            if (!safe) return "Solo fuera de combate y en suelo firme.";
            if (d.fableShards < n.cost) return Loc.F("Necesitas {0} FF (tienes {1}).", n.cost, d.fableShards);
            return null;
        }

        /// <summary>Compra atómica: o se descuenta el coste y se aprende el nodo, o no cambia nada.</summary>
        public static bool TryBuy(SaveData d, string id, bool safe)
        {
            if (Blocker(d, id, safe) != null) return false;
            d.fableShards -= Node(id).cost;
            d.flags.Add(Flag(id));
            Bought?.Invoke(id);
            return true;
        }

        /// <summary>Entrega una recompensa única de FF; repetirla no da nada.</summary>
        public static bool GrantShards(SaveData d, string rewardId, int amount)
        {
            if (d == null || string.IsNullOrEmpty(rewardId) || d.rewards.Contains(rewardId)) return false;
            d.rewards.Add(rewardId);
            d.fableShards += amount;
            return true;
        }
    }
}
