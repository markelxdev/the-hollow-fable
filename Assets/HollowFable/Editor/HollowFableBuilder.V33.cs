using HollowFable.World;
using UnityEngine;

namespace HollowFable.EditorTools
{
    /// <summary>
    /// V3.3 fase F: hallazgos de equipo en P00 y P01. Son reliquias normales; lo que entregan está en
    /// <see cref="HollowFable.Gear.Finds"/> según su bandera. Van junto a anclas del layout, sin tocar rutas ni puertas.
    /// </summary>
    public static partial class HollowFableBuilder
    {
        static Relic Find(Transform world, Vector3 pos, string flag, string name, string lore)
        {
            var r = Place(_pRelic, world, pos + Vector3.up * 1.1f).GetComponent<Relic>();
            r.gameObject.name = "Hallazgo_" + flag;
            r.relicId = flag;
            r.displayName = name;
            r.lore = lore;
            r.echoes = 0;
            return r;
        }

        static void BuildFindsP00(Transform world, System.Func<string, Vector3> anchor = null)
        {
            var a = anchor ?? A;
            // C-S1: un arma de ejemplo con requisito (se puede asignar a una ranura sin poder activarla aún).
            Find(world, a("SANT_C_01") + new Vector3(2.2f, 0f, 0.8f), "F_P00_RAPIER", "Estoque gastado",
                "Hoja fina y recta. Pide más Fuerza de la que tienes: guárdalo en una ranura hasta poder empuñarlo.");
            // C02: hierro para la forja.
            Find(world, a("P00-L01") + new Vector3(1.6f, 0f, 0.6f), "F_P00_IRON", "Hierro funerario",
                "Clavos de ataúd fundidos en tosco. El yunque del Atrio sabe qué hacer con ellos.");
            // C04: el hechizo y L2.
            Find(world, a("P00-L02") + new Vector3(1.6f, 0f, -0.6f), "F_P00_FLAME", "Llama Menor",
                "Una brasa que no quema la mano que la sostiene. Con un arma en la derecha, L2 la lanza.");
            // C-S2: práctica segura de un arte.
            Find(world, a("SANT_C_02") + new Vector3(2.2f, 0f, -0.8f), "F_P00_DAGGER", "Daga ceremonial",
                "Hoja de oficio funerario. A dos manos, L2 ejecuta su arte: Paso Hendido.");
        }

        static void BuildFindsP01(Transform world)
        {
            // Torre: un colosal bloqueado (meta de Fuerza) y piedra resonante.
            Find(world, A("P01-L01") + new Vector3(1.6f, 0f, 0.8f), "F_P01_COLOSSAL", "Mandoble gigante rudimentario",
                "Más hierro que espada. Hace falta mucha Fuerza para alzarlo; la piedra que lo calzaba aún vibra.");
            // Cima de la torre: núcleo de campana.
            Find(world, A("SANT_V_03") + new Vector3(2.2f, 0f, -0.8f), "F_P01_CORE", "Núcleo de campana",
                "El corazón de bronce de una campana rajada. Sigue sonando por dentro.");
            // Desafío opcional: el nido de la serpiente de los campos.
            Find(world, new Vector3(197.5f, 4f, 169.5f), "F_P01_NEST", "Fragmento de Fábula",
                "Un trozo de página que no arde. Guardado entre escamas mudadas.");
        }
    }
}
