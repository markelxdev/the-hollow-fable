using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using HollowFable.Core.Retro;

namespace HollowFable.Core
{
    public enum Sfx
    {
        Swing,
        HeavySwing,
        Hit,
        PlayerHurt,
        Parry,
        Dodge,
        Heal,
        Shrine,
        Death,
        EnemyDeath,
        Whisper,
        Pickup,
        UIMove,
        UISelect,
        Gate,
        EnemyAlert,
        Coins,
        Goblin,
        Bell,       // campana funeraria (inarmónica)
        Canvas,     // cruzar un cuadro: roce de pincel y nota de cuerda
    }

    /// <summary>
    /// Audio retro sintetizado por código (22 kHz, ruido y ondas cuadradas), sin assets.
    /// Mezclador Resources/Audio/HF_Mixer (grupos Master, Music, Ambience, SFX, UI y un snapshot por zona),
    /// capas de ambiente en bucle (dron y viento) y reverberación de piedra según el perfil de atmósfera.
    /// Uso: AudioService.Play(Sfx.Hit, posicion).
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        const int Rate = 22050;
        const int Voices = 10;
        const float HearingRange = 30f;

        static AudioService _instance;

        readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        AudioSource[] _voices;
        AudioSource _uiVoice;
        int _nextVoice;
        AudioSource _drone, _wind;
        AudioLowPassFilter _droneFilter;
        AudioReverbZone _reverb;
        AudioMixer _mixer;
        readonly Dictionary<string, AudioMixerGroup> _groups = new Dictionary<string, AudioMixerGroup>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        AtmosphereProfile _zone;

        /// <summary>Reaplica los volúmenes de Opciones a las capas en bucle.</summary>
        public static void RefreshLevels()
        {
            var i = _instance;
            if (i == null) return;
            float wind = i._zone != null ? i._zone.windVolume : 0.3f, drone = i._zone != null ? i._zone.droneVolume : 0.16f;
            i._wind.volume = wind * GameSettings.Volume01("Ambience");
            i._drone.volume = drone * GameSettings.Volume01("Music");
        }

        /// <summary>Mezclador HF_Mixer (null si no se pudo crear).</summary>
        public static AudioMixer Mixer => _instance != null ? _instance._mixer : null;

        /// <summary>Grupo del mezclador por nombre (Music, Ambience, SFX, UI); null si no hay mezclador.</summary>
        public static AudioMixerGroup Group(string name)
        {
            if (_instance == null || _instance._mixer == null) return null;
            if (_instance._groups.TryGetValue(name, out var g)) return g;
            var found = _instance._mixer.FindMatchingGroups("Master/" + name);
            g = found != null && found.Length > 0 ? found[0] : null;
            _instance._groups[name] = g;
            return g;
        }

        /// <summary>Aplica el sonido de la zona: snapshot, capas de ambiente y reverberación.</summary>
        public static void ApplyZone(AtmosphereProfile p, float transition = 1.5f)
        {
            if (_instance == null || p == null) return;
            var i = _instance;
            if (i._mixer != null)
            {
                var snap = i._mixer.FindSnapshot(p.audioSnapshot);
                if (snap != null) snap.TransitionTo(transition);
            }
            i._zone = p;
            RefreshLevels();
            i._reverb.enabled = p.reverb != AudioReverbPreset.Off;
            if (i._reverb.enabled) i._reverb.reverbPreset = p.reverb;
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;

            _mixer = Resources.Load<AudioMixer>("Audio/HF_Mixer");
            if (_mixer == null) Debug.LogWarning("[HollowFable] Sin mezclador Resources/Audio/HF_Mixer: el audio sale sin grupos.");

            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices[i] = src;
            }
            _uiVoice = gameObject.AddComponent<AudioSource>();
            _uiVoice.playOnAwake = false;
            _uiVoice.spatialBlend = 0f;
            _uiVoice.reverbZoneMix = 0f;

            foreach (Sfx s in Enum.GetValues(typeof(Sfx))) _clips[s] = Build(s);

            var droneGo = new GameObject("Drone");
            droneGo.transform.SetParent(transform, false);
            _drone = droneGo.AddComponent<AudioSource>();
            _drone.clip = AmbientLoops.Get(LoopSfx.Drone);
            _drone.loop = true;
            _drone.volume = 0.16f;
            _drone.spatialBlend = 0f;
            _drone.reverbZoneMix = 0f;
            _droneFilter = droneGo.AddComponent<AudioLowPassFilter>();

            var windGo = new GameObject("Viento");
            windGo.transform.SetParent(transform, false);
            _wind = windGo.AddComponent<AudioSource>();
            _wind.clip = AmbientLoops.Get(LoopSfx.Wind);
            _wind.loop = true;
            _wind.volume = 0.3f;
            _wind.spatialBlend = 0f;
            _wind.reverbZoneMix = 0f;

            // Reverberación de piedra: zona que sigue al oyente (se activa en interiores).
            var revGo = new GameObject("Reverberacion");
            revGo.transform.SetParent(transform, false);
            _reverb = revGo.AddComponent<AudioReverbZone>();
            _reverb.minDistance = 500f;
            _reverb.maxDistance = 600f;
            _reverb.enabled = false;

            foreach (var v in _voices) v.outputAudioMixerGroup = Group("SFX");
            _uiVoice.outputAudioMixerGroup = Group("UI");
            _drone.outputAudioMixerGroup = Group("Music");
            _wind.outputAudioMixerGroup = Group("Ambience");
            _drone.Play();
            _wind.Play();
        }

        void Start()
        {
            // Dron nocturno constante: grave y discreto (sin dependencia de ninguna estadística).
            _droneFilter.cutoffFrequency = 900f;
            _drone.pitch = 0.95f;
            if (SceneAtmosphere.Current != null) ApplyZone(SceneAtmosphere.Current.profile, 0f);
            GameSettings.ApplyVolumes(); // SetFloat del mezclador no funciona en Awake
        }

        void LateUpdate()
        {
            var listener = Camera.main;
            if (listener != null) _reverb.transform.position = listener.transform.position;
        }

        /// <summary>Reproduce un efecto. Con posición, se atenúa con la distancia a la cámara.</summary>
        public static void Play(Sfx sfx, Vector3? position = null, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (_instance == null) return;
            float v = volume;
            if (position.HasValue)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    float d = Vector3.Distance(cam.transform.position, position.Value);
                    v *= Mathf.Clamp01(1f - d / HearingRange);
                    if (v <= 0.01f) return;
                }
            }
            bool ui = sfx == Sfx.UIMove || sfx == Sfx.UISelect;
            var src = ui ? _instance._uiVoice : _instance._voices[_instance._nextVoice];
            if (!ui) _instance._nextVoice = (_instance._nextVoice + 1) % Voices;
            src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            src.PlayOneShot(_instance._clips[sfx], v * GameSettings.Volume01("SFX"));
        }

        // ---------------------------------------------------------- síntesis

        static AudioClip Build(Sfx s)
        {
            switch (s)
            {
                case Sfx.Swing: return Noise("swing", 0.18f, 0.5f, t => Env(t, 0.02f, 0.18f), t => Mathf.Lerp(0.15f, 0.55f, t));
                case Sfx.HeavySwing: return Noise("heavyswing", 0.32f, 0.6f, t => Env(t, 0.06f, 0.32f), t => Mathf.Lerp(0.08f, 0.35f, t));
                case Sfx.Hit: return Mix("hit", 0.22f, (t, i) => 0.6f * Square(i, Mathf.Lerp(140f, 55f, t / 0.22f)) * Env(t, 0.003f, 0.22f) + 0.45f * Rand() * Env(t, 0.001f, 0.06f));
                case Sfx.PlayerHurt: return Mix("hurt", 0.3f, (t, i) => 0.55f * Square(i, Mathf.Lerp(220f, 70f, t / 0.3f)) * Env(t, 0.003f, 0.3f) + 0.3f * Rand() * Env(t, 0.001f, 0.1f));
                case Sfx.Parry: return Mix("parry", 0.5f, (t, i) => 0.35f * (Sine(i, 1320f) + 0.6f * Sine(i, 1980f) + 0.3f * Sine(i, 2640f)) * Env(t, 0.001f, 0.5f));
                case Sfx.Dodge: return Noise("dodge", 0.25f, 0.4f, t => Env(t, 0.05f, 0.25f), t => Mathf.Lerp(0.4f, 0.1f, t));
                case Sfx.Heal: return Mix("heal", 0.7f, (t, i) => 0.3f * Sine(i, Mathf.Lerp(330f, 660f, t / 0.7f)) * Env(t, 0.1f, 0.7f));
                case Sfx.Shrine: return Mix("shrine", 1.6f, (t, i) => 0.22f * (Sine(i, 261.6f) * Env(t, 0.01f, 1.6f) + Sine(i, 392f) * Env(t - 0.18f, 0.01f, 1.4f) + Sine(i, 523.2f) * Env(t - 0.36f, 0.01f, 1.2f)));
                case Sfx.Death: return Mix("death", 2.2f, (t, i) => 0.4f * Square(i, Mathf.Lerp(110f, 30f, t / 2.2f)) * Env(t, 0.05f, 2.2f) * 0.6f + 0.15f * Rand() * Env(t, 0.01f, 1.0f));
                case Sfx.EnemyDeath: return Mix("edeath", 0.8f, (t, i) => 0.4f * Square(i, Mathf.Lerp(90f, 40f, t / 0.8f)) * Env(t, 0.01f, 0.8f));
                case Sfx.Whisper: return Noise("whisper", 1.4f, 0.25f, t => Env(t, 0.5f, 1.4f) * (0.6f + 0.4f * Mathf.Sin(t * 37f)), t => 0.05f + 0.04f * Mathf.Sin(t * 11f));
                case Sfx.Pickup: return Mix("pickup", 0.35f, (t, i) => 0.3f * Square(i, t < 0.12f ? 660f : 990f) * Env(t, 0.005f, 0.35f));
                case Sfx.UIMove: return Mix("uimove", 0.05f, (t, i) => 0.18f * Square(i, 880f) * Env(t, 0.001f, 0.05f));
                case Sfx.UISelect: return Mix("uiselect", 0.14f, (t, i) => 0.22f * Square(i, t < 0.05f ? 660f : 1320f) * Env(t, 0.001f, 0.14f));
                case Sfx.Gate: return Mix("gate", 1.2f, (t, i) => 0.3f * Square(i, 48f + 6f * Mathf.Sin(t * 30f)) * Env(t, 0.05f, 1.2f) + 0.2f * Rand() * Env(t, 0.01f, 1.2f));
                case Sfx.Coins: return Mix("coins", 0.45f, (t, i) => 0.2f * (Square(i, 1568f) * Env(t, 0.001f, 0.12f) + Square(i, 2093f) * Env(t - 0.09f, 0.001f, 0.14f) + Square(i, 2637f) * Env(t - 0.2f, 0.001f, 0.25f)));
                // Parloteo del duende: sílabas cuadradas con tono que salta.
                case Sfx.Goblin: return Mix("goblin", 0.6f, (t, i) => 0.2f * Square(i, 300f + 180f * Mathf.Sin(t * 41f) + 90f * Mathf.Sin(t * 13f)) * Env(Mathf.Repeat(t, 0.12f), 0.005f, 0.1f) * Env(t, 0.01f, 0.6f));
                // Campana: parciales inarmónicos de bronce con caída larga.
                case Sfx.Bell: return Mix("bell", 3.2f, (t, i) => 0.16f * (Sine(i, 220f) * Env(t, 0.002f, 3.2f) + 0.7f * Sine(i, 528f) * Env(t, 0.002f, 2.2f)
                                                                  + 0.5f * Sine(i, 667f) * Env(t, 0.002f, 1.5f) + 0.35f * Sine(i, 1101f) * Env(t, 0.002f, 0.8f)));
                // Lienzo: roce de pincel (ruido filtrado) y una nota de cuerda que se apaga.
                case Sfx.Canvas: return Mix("canvas", 1.4f, (t, i) => 0.12f * Rand() * Env(t, 0.15f, 0.7f) * (0.5f + 0.5f * Mathf.Sin(t * 23f))
                                                                    + 0.2f * Sine(i, 196f) * Env(t - 0.35f, 0.01f, 1.0f));
                case Sfx.EnemyAlert: return Mix("alert", 0.4f, (t, i) => 0.3f * Square(i, Mathf.Lerp(180f, 120f, t / 0.4f)) * Env(t, 0.02f, 0.4f));
            }
            return Mix("silence", 0.05f, (t, i) => 0f);
        }

        // Ruido filtrado (paso bajo de un polo) con envolvente y "brillo" variable.
        static AudioClip Noise(string name, float dur, float gain, Func<float, float> env, Func<float, float> brightness)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float a = Mathf.Clamp01(brightness(t / dur));
                y += a * (Rand() - y);
                data[i] = gain * y * 2.5f * env(t);
            }
            return Clip(name, data);
        }

        static AudioClip Mix(string name, float dur, Func<float, int, float> sample)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp(sample((float)i / Rate, i), -1f, 1f);
            return Clip(name, data);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create("HF_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Env(float t, float attack, float length)
        {
            if (t < 0f || t > length) return 0f;
            if (t < attack) return t / attack;
            float r = (t - attack) / Mathf.Max(0.0001f, length - attack);
            return (1f - r) * (1f - r);
        }

        static float Sine(int i, float freq) => Mathf.Sin(2f * Mathf.PI * freq * i / Rate);
        static float Square(int i, float freq) => Mathf.Repeat(freq * i / Rate, 1f) < 0.5f ? 1f : -1f;

        static readonly System.Random Rng = new System.Random(1998);
        static float Rand() => (float)(Rng.NextDouble() * 2.0 - 1.0);
    }
}
