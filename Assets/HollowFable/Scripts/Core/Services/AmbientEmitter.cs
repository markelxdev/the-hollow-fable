using UnityEngine;

namespace HollowFable.Core
{
    /// <summary>
    /// Fuente de ambiente 3D en bucle (fuego de braseros y antorchas, agua). Atenuación lineal
    /// de minDistance a maxDistance y salida al grupo Ambience del mezclador.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AmbientEmitter : MonoBehaviour
    {
        public LoopSfx kind = LoopSfx.Fire;
        [Range(0f, 1f)] public float volume = 0.5f;
        public float minDistance = 1.5f;
        public float maxDistance = 9f;

        void Start()
        {
            var src = GetComponent<AudioSource>();
            src.clip = AmbientLoops.Get(kind);
            src.loop = true;
            src.playOnAwake = false;
            src.volume = volume * GameSettings.Volume01("Ambience");
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.pitch = 0.94f + 0.12f * Random.value;
            src.outputAudioMixerGroup = AudioService.Group("Ambience");
            src.timeSamples = Random.Range(0, src.clip.samples);
            src.Play();
        }
    }
}
