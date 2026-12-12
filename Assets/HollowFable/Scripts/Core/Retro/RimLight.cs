using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Luz de contorno del Desnombrado: una luz puntual fría que se coloca detrás del personaje
    /// (en el lado opuesto a la cámara) y solo ilumina la capa de render "Personaje" (bit 1),
    /// para separar la armadura negra del fondo oscuro como en las referencias. Color e intensidad
    /// del perfil de atmósfera de la escena.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class RimLight : MonoBehaviour
    {
        public const uint CharacterLayer = 1u << 1;

        public Transform target;
        public float height = 1.75f;
        public float behind = 1.1f;
        public float side = 0.35f;

        Light _light;

        void Awake()
        {
            _light = GetComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.range = 3.2f;
            _light.renderingLayerMask = (int)CharacterLayer;
            var data = _light.GetUniversalAdditionalLightData();
            if (data != null) data.renderingLayers = CharacterLayer;
        }

        void LateUpdate()
        {
            var p = SceneAtmosphere.Current != null ? SceneAtmosphere.Current.profile : null;
            if (p != null)
            {
                _light.color = p.rimColor;
                _light.intensity = p.rimIntensity;
            }
            var cam = Camera.main;
            if (target == null || cam == null) return;
            Vector3 f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = target.forward;
            f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            transform.position = target.position + Vector3.up * height + f * behind + r * side;
        }
    }
}
