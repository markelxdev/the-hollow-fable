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
        MenuMusic, // tema melancólico del menú: pad en la menor y campanillas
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
                case LoopSfx.MenuMusic:
                    return MenuTheme();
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

        // Tema del menú (32 s): Lam – Fa – Do – Mim, 8 s por acorde con fundidos de 2 s, y una melodía
        // de campanillas inarmónicas que cae lentamente. Todo periódico en 32 s para que el bucle cierre.
        static readonly float[][] Chords =
        {
            new[] { 110f, 130.81f, 164.81f, 220f },
            new[] { 87.31f, 110f, 130.81f, 174.61f },
            new[] { 130.81f, 164.81f, 196f, 261.63f },
            new[] { 82.41f, 98f, 123.47f, 164.81f },
        };
        static readonly float[] BellTimes = { 0f, 3f, 6f, 8f, 11f, 14f, 16f, 19f, 22f, 24f, 27f, 30f };
        static readonly float[] BellNotes = { 659.25f, 523.25f, 440f, 523.25f, 440f, 349.23f, 392f, 659.25f, 523.25f, 493.88f, 392f, 329.63f };

        static float Pad(float[] chord, float t)
        {
            float v = 0f;
            foreach (float f in chord)
                v += Sin(t, f) + 0.3f * Sin(t, f * 2.003f) + 0.12f * Sin(t, f * 3f) + 0.5f * Sin(t, f * 1.004f);
            return v / chord.Length;
        }

        static float Bell(float t, float f)
        {
            if (t < 0f) return 0f;
            float env = Mathf.Exp(-t * 1.3f) * Mathf.Clamp01(t * 200f);
            return env * (Sin(t, f) + 0.45f * Sin(t, f * 2.01f) * Mathf.Exp(-t * 2f) + 0.25f * Sin(t, f * 2.76f) * Mathf.Exp(-t * 3f)
                          + 0.1f * Sin(t, f * 5.4f) * Mathf.Exp(-t * 6f));
        }

        static AudioClip MenuTheme()
        {
            const float len = 32f;
            return Loop("menu", len, (t, i) =>
            {
                float tm = t % len;
                int c = Mathf.FloorToInt(tm / 8f);
                float u = tm - c * 8f;
                float k = Mathf.SmoothStep(0f, 1f, u / 2f);
                float pad = Pad(Chords[c], t) * k + Pad(Chords[(c + 3) % 4], t) * (1f - k);
                pad *= 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * t / 4f);
                float bells = 0f;
                for (int n = 0; n < BellTimes.Length; n++)
                {
                    float dt = tm - BellTimes[n];
                    if (dt < 0f) dt += len; // la cola de las últimas notas suena sobre el inicio
                    if (dt < 6f) bells += Bell(dt, BellNotes[n]);
                }
                return 0.22f * pad + 0.16f * bells;
            });
        }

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
