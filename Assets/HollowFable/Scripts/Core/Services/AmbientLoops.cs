using System;
using System.Collections.Generic;
using UnityEngine;

namespace HollowFable.Core
{
    public enum LoopSfx
    {
        Wind,   // viento nocturno con ráfagas lentas (capa de ambiente 2D)
        Fire,   // crepitar de brasero o antorcha (fuente 3D)
        Water,  // goteo y borboteo de agua quieta (fuente 3D)
        Drone,  // zumbido grave nocturno (provisional de la música)
    }

    /// <summary>
    /// Bucles de ambiente sintetizados (22 kHz, sin assets). Cada bucle cierra sin clic:
    /// se genera más largo y la cola se funde sobre el principio. Se crean una vez y se comparten.
    /// </summary>
    public static class AmbientLoops
    {
        const int Rate = 22050;
        static readonly Dictionary<LoopSfx, AudioClip> Cache = new Dictionary<LoopSfx, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        public static AudioClip Get(LoopSfx kind)
        {
            if (Cache.TryGetValue(kind, out var c) && c != null) return c;
            c = Build(kind);
            Cache[kind] = c;
            return c;
        }

        static AudioClip Build(LoopSfx kind)
        {
            var rng = new System.Random(1996 + (int)kind);
            float R() => (float)(rng.NextDouble() * 2.0 - 1.0);
            switch (kind)
            {
                case LoopSfx.Wind:
                {
                    // Ruido marrón con dos filtros de paso bajo; la intensidad y el "silbido" suben en ráfagas.
                    float len = 12f;
                    float a = 0f, b = 0f, whistle = 0f;
                    return Loop("wind", len, (t, i) =>
                    {
                        float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / len) + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t / len + 1.3f);
                        a += (0.02f + 0.05f * gust) * (R() - a);
                        b += 0.04f * (a - b);
                        whistle += (0.12f * gust) * (R() - whistle);
                        return 1.8f * b * gust + 0.05f * whistle * gust * gust;
                    });
                }
                case LoopSfx.Fire:
                {
                    // Rumor grave de llama + chasquidos breves al azar.
                    float len = 6f;
                    float rumble = 0f, pop = 0f, popTone = 0f;
                    return Loop("fire", len, (t, i) =>
                    {
                        rumble += 0.03f * (R() - rumble);
                        if (rng.NextDouble() < 9.0 / Rate) { pop = 0.5f + 0.5f * (float)rng.NextDouble(); popTone = 0.3f + 0.6f * (float)rng.NextDouble(); }
                        pop *= 0.9965f;
                        float crack = pop * (popTone * R() + (1f - popTone) * (rng.NextDouble() < 0.5 ? 1f : -1f)) * 0.6f;
                        return 1.6f * rumble * (0.8f + 0.2f * Mathf.Sin(t * 7.3f)) + crack * 0.45f;
                    });
                }
                case LoopSfx.Water:
                {
                    // Gotas (tono que sube y cae rápido) sobre un borboteo suave.
                    float len = 7f;
                    float bed = 0f, dropT = 10f, dropF = 600f;
                    return Loop("water", len, (t, i) =>
                    {
                        bed += 0.06f * (R() - bed);
                        if (dropT > 0.12f && rng.NextDouble() < 1.6 / Rate) { dropT = 0f; dropF = 500f + 700f * (float)rng.NextDouble(); }
                        dropT += 1f / Rate;
                        float drop = dropT < 0.12f ? Mathf.Sin(2f * Mathf.PI * dropF * (1f + 3f * dropT) * dropT) * Mathf.Exp(-dropT * 40f) : 0f;
                        return 0.5f * bed * (0.7f + 0.3f * Mathf.Sin(t * 2.1f)) + 0.35f * drop;
                    });
                }
                default:
                {
                    float len = 8f; // múltiplo de los periodos
                    return Loop("drone", len, (t, i) =>
                        0.35f * Sin(t, 55f) +
                        0.25f * Sin(t, 82.5f) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / len * 2f)) +
                        0.12f * Sin(t, 110.25f) +
                        0.05f * R());
                }
            }
        }

        static float Sin(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);

        /// <summary>Genera len + fundido y cruza la cola con el inicio para que el bucle no haga clic.</summary>
        static AudioClip Loop(string name, float len, Func<float, int, float> sample)
        {
            int n = Mathf.CeilToInt(len * Rate);
            int fade = Rate / 2;
            var raw = new float[n + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample((float)i / Rate, i);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float k = (float)i / fade;
                    v = raw[i] * Mathf.Sqrt(k) + raw[n + i] * Mathf.Sqrt(1f - k);
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create("HF_loop_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
