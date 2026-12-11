using UnityEngine;
using UnityEngine.UI;

namespace HollowFable.Core.Retro
{
    /// <summary>
    /// Renderiza la cámara a resolución interna baja (320x240 / 640x480) con filtrado Point
    /// y la escala a pantalla. Funciona igual en URP y en el pipeline integrado.
    /// 16:9 nativo por defecto; con forceFourThree, 4:3 con bandas negras.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class RetroCamera : MonoBehaviour
    {
        [Tooltip("Altura interna: 240 (look PS1/N64) o 480.")]
        public int internalHeight = 240;
        public bool forceFourThree;

        Camera _cam;
        RenderTexture _rt;
        GameObject _canvasGo;
        RawImage _image;
        AspectRatioFitter _fitter;
        int _w, _h;

        void OnEnable()
        {
            _cam = GetComponent<Camera>();
            _cam.allowMSAA = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            BuildCanvas();
            Rebuild();
        }

        void OnDisable()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); Destroy(_rt); _rt = null; }
            if (_canvasGo != null) Destroy(_canvasGo);
        }

        void LateUpdate()
        {
            _cam.backgroundColor = LucidityDirector.FogColor;
            int h = Mathf.Max(120, internalHeight);
            int w = TargetWidth(h);
            if (_rt == null || w != _w || h != _h) Rebuild();
            ApplyAspectMode();
        }

        void ApplyAspectMode()
        {
            if (_fitter.enabled == forceFourThree) return;
            _fitter.enabled = forceFourThree;
            // Al desactivar el fitter, el rect se queda con el tamaño 4:3: lo devolvemos a pantalla completa.
            if (!forceFourThree) Stretch(_image.rectTransform);
        }

        int TargetWidth(int h)
        {
            float aspect = forceFourThree ? 4f / 3f : (float)Screen.width / Mathf.Max(1, Screen.height);
            return Mathf.Max(1, Mathf.RoundToInt(h * aspect));
        }

        void Rebuild()
        {
            _h = Mathf.Max(120, internalHeight);
            _w = TargetWidth(_h);

            if (_rt != null)
            {
                _cam.targetTexture = null;
                _rt.Release();
                Destroy(_rt);
            }
            _rt = new RenderTexture(_w, _h, 24)
            {
                name = "HF_RetroRT",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
                useMipMap = false,
            };
            _rt.Create();
            _cam.targetTexture = _rt;
            _image.texture = _rt;
            _fitter.aspectRatio = 4f / 3f;
        }

        void BuildCanvas()
        {
            _canvasGo = new GameObject("RetroScreen");
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;

            // Fondo negro (bandas en modo 4:3).
            var bg = new GameObject("Black").AddComponent<RawImage>();
            bg.transform.SetParent(_canvasGo.transform, false);
            bg.color = Color.black;
            Stretch(bg.rectTransform);

            _image = new GameObject("Frame").AddComponent<RawImage>();
            _image.transform.SetParent(_canvasGo.transform, false);
            Stretch(_image.rectTransform);
            _fitter = _image.gameObject.AddComponent<AspectRatioFitter>();
            _fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            _fitter.aspectRatio = 4f / 3f;
            _fitter.enabled = forceFourThree;
            Stretch(_image.rectTransform);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
