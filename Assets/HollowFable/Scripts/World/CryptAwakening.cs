using HollowFable.Core;
using HollowFable.Core.Retro;
using HollowFable.Input;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    /// <summary>
    /// Secuencia cinemática in-engine de despertar en la cripta C00 (Anexo P00 §02):
    /// 12,0 s deterministas sobre el mismo <see cref="PlayerController"/> real (nunca dos protagonistas en escena),
    /// deslizando <c>SARC_C00_LID</c> hacia el sur (-Z) hasta posarse en el suelo, encendiendo el visor en V (#B7DDF5),
    /// incorporándose, sacando las piernas hacia el norte hasta <c>START_C00 (60, -4, 15)</c> yaw 0° y entregando el control.
    /// Incluye salto manteniendo Confirmar con <see cref="FinalizeAwakening"/> 100 % idempotente.
    /// </summary>
    public sealed class CryptAwakening : MonoBehaviour
    {
        public static CryptAwakening Instance { get; private set; }
        public static bool IsPlaying => Instance != null && Instance._playing;

        public const float TotalDuration = 12.0f;
        const float HoldToSkipSeconds = 0.60f;

        [Header("Geometría del sarcófago hueco C00")]
        public Transform lidTransform;
        public Vector3 lidClosedPosition = new Vector3(60f, -3.00f, 12.0f);
        public Vector3 lidClosedEuler = Vector3.zero;
        public Vector3 lidOpenPosition = new Vector3(60f, -3.90f, 8.80f);
        public Vector3 lidOpenEuler = new Vector3(-3.5f, 1.5f, 0f);

        [Header("Anclas del protagonista (1,70 m rig real)")]
        public Vector3 lieAnchorPosition = new Vector3(60f, -3.55f, 12.05f);
        public Vector3 stepOutNorthPosition = new Vector3(60f, -4.0f, 14.05f);
        public Vector3 finalSpawnPosition = new Vector3(60f, -4.0f, 15.0f);
        public float finalSpawnYaw = 0f;

        [Header("Planos de cámara con comprobación de colisión")]
        public Vector3 camAPosition = new Vector3(63.0f, -1.2f, 11.0f);
        public Vector3 camALookAt = new Vector3(60.0f, -3.0f, 12.0f);
        public Vector3 camBPosition = new Vector3(63.0f, -1.6f, 15.8f);
        public Vector3 camBLookAt = new Vector3(60.0f, -2.8f, 13.0f);

        bool _playing;
        bool _finalized;
        bool _slideSfxPlayed;
        bool _thudSfxPlayed;
        float _elapsed;
        float _skipHold;
        float _fadeBlack = 1f;

        PlayerController _player;
        PlayerEquipmentVisuals _equipVis;
        ClipRig _clipRig;
        Animator _animator;
        CharacterController _cc;

        // Rotaciones/posiciones base del esqueleto para restaurarlas al milímetro al terminar o saltar.
        Vector3 _hipsBaseLocalPos;
        Quaternion _hipsBaseLocalRot;
        Quaternion _spineBaseRot, _chestBaseRot, _headBaseRot;
        Quaternion _armLBaseRot, _armRBaseRot, _foreLBaseRot, _foreRBaseRot;
        Quaternion _legLBaseRot, _legRBaseRot, _shinLBaseRot, _shinRBaseRot;
        bool _bonesCaptured;

        GUIStyle _glyphLight, _glyphDark;
        float _glyphScale = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var s = GameSession.Instance;
            if (s == null)
            {
                ApplyLidState(open: true);
                return;
            }

            if (s.Data.awakeningComplete)
            {
                _finalized = true;
                s.Data.lidOpened = true;
                ApplyLidState(open: true);
                return;
            }

            _player = PlayerController.Instance;
            if (_player == null)
            {
                ApplyLidState(open: s.Data.lidOpened);
                return;
            }

            // En ejecución de captura desatendida (-hfCapture), no bloquear si el arnés espera control inmediato tras su espera,
            // pero reproducir los primeros segundos reales si se observa la escena.
            BeginSequence();
        }

        public void BeginSequence()
        {
            _player = PlayerController.Instance;
            if (_player == null) return;

            _equipVis = _player.GetComponent<PlayerEquipmentVisuals>();
            _clipRig = _player.GetComponent<ClipRig>();
            _animator = _clipRig != null ? _clipRig.animator : _player.GetComponentInChildren<Animator>();
            _cc = _player.GetComponent<CharacterController>();

            CaptureBaseBones(_player.rig);

            _playing = true;
            _finalized = false;
            _slideSfxPlayed = false;
            _thudSfxPlayed = false;
            _elapsed = 0f;
            _skipHold = 0f;
            _fadeBlack = 1f;

            InputRouter.SetGameplayEnabled(false);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.enabled = false;

            // Desactivar CharacterController y Animator mientras yace y sale de la piedra para evitar empujes físicos.
            if (_cc != null) _cc.enabled = false;
            if (_clipRig != null) _clipRig.enabled = false;
            if (_animator != null) _animator.enabled = false;
            if (_player.rig != null) _player.rig.enabled = false;

            _player.Machine.Change(new AwakeningState(_player));
            if (_equipVis != null)
            {
                _equipVis.RefreshEquipment();
                _equipVis.SetVisorEmission(0f);
            }

            ApplyLidProgress(0f);
            EvaluateTimeline(0f);
        }

        void CaptureBaseBones(CharacterRig r)
        {
            if (r == null || _bonesCaptured) return;
            _bonesCaptured = true;
            if (r.body != null) { _hipsBaseLocalPos = r.body.localPosition; _hipsBaseLocalRot = r.body.localRotation; }
            if (r.torso != null) _spineBaseRot = r.torso.localRotation;
            if (r.chest != null) _chestBaseRot = r.chest.localRotation;
            if (r.head != null) _headBaseRot = r.head.localRotation;
            if (r.armL != null) _armLBaseRot = r.armL.localRotation;
            if (r.armR != null) _armRBaseRot = r.armR.localRotation;
            if (r.forearmL != null) _foreLBaseRot = r.forearmL.localRotation;
            if (r.forearmR != null) _foreRBaseRot = r.forearmR.localRotation;
            if (r.legL != null) _legLBaseRot = r.legL.localRotation;
            if (r.legR != null) _legRBaseRot = r.legR.localRotation;
            if (r.shinL != null) _shinLBaseRot = r.shinL.localRotation;
            if (r.shinR != null) _shinRBaseRot = r.shinR.localRotation;
        }

        void RestoreBaseBones(CharacterRig r)
        {
            if (r == null || !_bonesCaptured) return;
            if (r.body != null) { r.body.localPosition = _hipsBaseLocalPos; r.body.localRotation = _hipsBaseLocalRot; }
            if (r.torso != null) r.torso.localRotation = _spineBaseRot;
            if (r.chest != null) r.chest.localRotation = _chestBaseRot;
            if (r.head != null) r.head.localRotation = _headBaseRot;
            if (r.armL != null) r.armL.localRotation = _armLBaseRot;
            if (r.armR != null) r.armR.localRotation = _armRBaseRot;
            if (r.forearmL != null) r.forearmL.localRotation = _foreLBaseRot;
            if (r.forearmR != null) r.forearmR.localRotation = _foreRBaseRot;
            if (r.legL != null) r.legL.localRotation = _legLBaseRot;
            if (r.legR != null) r.legR.localRotation = _legRBaseRot;
            if (r.shinL != null) r.shinL.localRotation = _shinLBaseRot;
            if (r.shinR != null) r.shinR.localRotation = _shinRBaseRot;
        }

        void Update()
        {
            if (!_playing) return;
            if (SceneTransition.IsBusy) return;

            // Mantener Confirmar / Submit para saltar en cualquier fotograma (nunca L2).
            if (InputRouter.Submit.IsPressed())
            {
                _skipHold += Time.unscaledDeltaTime;
                if (_skipHold >= HoldToSkipSeconds)
                {
                    FinalizeAwakening();
                    return;
                }
            }
            else
            {
                _skipHold = Mathf.MoveTowards(_skipHold, 0f, Time.unscaledDeltaTime * 2f);
            }

            _elapsed += Time.deltaTime;
            if (_elapsed >= TotalDuration)
            {
                FinalizeAwakening();
                return;
            }

            EvaluateTimeline(_elapsed);
        }

        /// <summary>Evalúa de forma puramente determinista la pose del protagonista, la losa y la cámara en el segundo <paramref name="t"/>.</summary>
        public void EvaluateTimeline(float t)
        {
            _fadeBlack = t < 0.80f ? 1f - Smooth01(t / 0.80f) : 0f;

            // 1. Losa SARC_C00_LID: cerrada 0..1.70 s, empuje y caída hacia el sur (-Z) en 1.70..4.00 s, reposo desde 4.00 s.
            float lidK = Smooth01((t - 1.70f) / 2.30f);
            ApplyLidProgress(lidK);

            if (!_slideSfxPlayed && t >= 1.75f)
            {
                _slideSfxPlayed = true;
                AudioService.Play(Sfx.Gate, lidClosedPosition, 0.85f);
            }
            if (!_thudSfxPlayed && t >= 3.82f)
            {
                _thudSfxPlayed = true;
                AudioService.Play(Sfx.HeavySwing, lidOpenPosition, 0.70f);
                if (GameSession.Instance != null) GameSession.Instance.Data.lidOpened = true;
            }

            // 2. Visor en V (#B7DDF5): apagado hasta 4.00 s, encendido progresivo 4.00..4.85 s.
            if (_equipVis != null)
            {
                float visorK = Smooth01((t - 4.00f) / 0.85f);
                _equipVis.SetVisorEmission(visorK);
            }

            // 3. Pose y trayectoria del protagonista real (yaw = 0° constante -> cero giros bruscos de 180°).
            if (_player != null && _player.rig != null)
                ApplyProtagonistPose(_player, _player.rig, t);

            // 4. Cámaras A (0..4.0 s), B (4.0..9.2 s) y transición suave a cámara jugable en 3.ª persona (9.2..11.2 s).
            ApplyCamera(t);
        }

        void ApplyLidProgress(float k)
        {
            if (lidTransform == null) return;
            if (k <= 0.001f)
            {
                lidTransform.position = lidClosedPosition;
                lidTransform.rotation = Quaternion.Euler(lidClosedEuler);
                return;
            }
            if (k >= 0.999f)
            {
                lidTransform.position = lidOpenPosition;
                lidTransform.rotation = Quaternion.Euler(lidOpenEuler);
                return;
            }

            // Primera mitad (0..0.68): desliza horizontalmente sobre el borde hacia -Z; segunda mitad (0.68..1): bascula y apoya en el suelo Y=-4.
            Vector3 pos;
            Vector3 eul;
            if (k < 0.68f)
            {
                float s = Smooth01(k / 0.68f);
                pos = new Vector3(
                    Mathf.Lerp(lidClosedPosition.x, lidOpenPosition.x, s),
                    lidClosedPosition.y,
                    Mathf.Lerp(lidClosedPosition.z, 9.55f, s));
                eul = new Vector3(Mathf.Lerp(0f, -8f, s), Mathf.Lerp(0f, 1.0f, s), 0f);
            }
            else
            {
                float d = Smooth01((k - 0.68f) / 0.32f);
                pos = new Vector3(
                    lidOpenPosition.x,
                    Mathf.Lerp(lidClosedPosition.y, lidOpenPosition.y, d * d),
                    Mathf.Lerp(9.55f, lidOpenPosition.z, d));
                eul = Vector3.Lerp(new Vector3(-8f, 1.0f, 0f), lidOpenEuler, d);
            }
            lidTransform.position = pos;
            lidTransform.rotation = Quaternion.Euler(eul);
        }

        public void ApplyLidState(bool open) => ApplyLidProgress(open ? 1f : 0f);

        void ApplyProtagonistPose(PlayerController p, CharacterRig r, float t)
        {
            // Mantener orientación norte (yaw = 0°) durante toda la secuencia: cabeza al sur (-Z) cuando Hips está a -86° en X.
            Quaternion rootRot = Quaternion.Euler(0f, finalSpawnYaw, 0f);

            if (t < 9.20f)
            {
                Vector3 rootPos;
                float hipsPitch;
                float spinePitch = 0f, chestPitch = 0f;
                Vector3 headEuler = Vector3.zero;
                Vector3 armLEuler = new Vector3(6f, 0f, 8f), armREuler = new Vector3(6f, 0f, -8f);
                Vector3 foreLEuler = new Vector3(-18f, 0f, 0f), foreREuler = new Vector3(-18f, 0f, 0f);
                Vector3 legLEuler = Vector3.zero, legREuler = Vector3.zero;
                Vector3 shinLEuler = Vector3.zero, shinREuler = Vector3.zero;

                if (t < 0.80f)
                {
                    // 0.00–0.80 s: tumbado inmóvil dentro de la cavidad hueca.
                    rootPos = lieAnchorPosition;
                    hipsPitch = -86f;
                }
                else if (t < 1.70f)
                {
                    // 0.80–1.70 s: leve respiración y tensión en manos/antebrazos bajo la losa.
                    float k = Smooth01((t - 0.80f) / 0.90f);
                    rootPos = lieAnchorPosition;
                    hipsPitch = -86f;
                    chestPitch = Mathf.Sin(k * Mathf.PI) * 3.5f;
                    armLEuler = Vector3.Lerp(new Vector3(6f, 0f, 8f), new Vector3(-38f, 10f, 12f), k);
                    armREuler = Vector3.Lerp(new Vector3(6f, 0f, -8f), new Vector3(-38f, -10f, -12f), k);
                    foreLEuler = Vector3.Lerp(new Vector3(-18f, 0f, 0f), new Vector3(-68f, 0f, 0f), k);
                    foreREuler = Vector3.Lerp(new Vector3(-18f, 0f, 0f), new Vector3(-68f, 0f, 0f), k);
                }
                else if (t < 4.00f)
                {
                    // 1.70–4.00 s: ambas manos empujan la tapa hacia arriba y hacia el sur (-Z) hasta despejarla.
                    float k = Smooth01((t - 1.70f) / 2.30f);
                    rootPos = lieAnchorPosition + new Vector3(0f, 0.03f * Mathf.Sin(k * Mathf.PI), 0f);
                    hipsPitch = Mathf.Lerp(-86f, -80f, k);
                    spinePitch = Mathf.Lerp(0f, 8f, k);
                    armLEuler = Vector3.Lerp(new Vector3(-42f, 10f, 12f), new Vector3(-118f, 8f, 6f), Smooth01(k * 1.25f));
                    armREuler = Vector3.Lerp(new Vector3(-42f, -10f, -12f), new Vector3(-118f, -8f, -6f), Smooth01(k * 1.25f));
                    foreLEuler = Vector3.Lerp(new Vector3(-68f, 0f, 0f), new Vector3(-16f, 0f, 0f), k);
                    foreREuler = Vector3.Lerp(new Vector3(-68f, 0f, 0f), new Vector3(-16f, 0f, 0f), k);
                }
                else if (t < 5.10f)
                {
                    // 4.00–5.10 s: visor encendido; baja brazos, alza la cabeza y mira levemente a los lados.
                    float k = Smooth01((t - 4.00f) / 1.10f);
                    rootPos = lieAnchorPosition;
                    hipsPitch = Mathf.Lerp(-80f, -72f, k);
                    spinePitch = Mathf.Lerp(8f, 14f, k);
                    headEuler = new Vector3(Mathf.Lerp(0f, 22f, k), Mathf.Sin(k * Mathf.PI) * 12f, 0f);
                    armLEuler = Vector3.Lerp(new Vector3(-118f, 8f, 6f), new Vector3(-24f, 6f, 14f), k);
                    armREuler = Vector3.Lerp(new Vector3(-118f, -8f, -6f), new Vector3(-24f, -6f, -14f), k);
                    foreLEuler = new Vector3(-32f, 0f, 0f);
                    foreREuler = new Vector3(-32f, 0f, 0f);
                }
                else if (t < 7.40f)
                {
                    // 5.10–7.40 s: incorpora el torso apoyando manos en los bordes del sarcófago y recoge rodillas para salir al norte.
                    float k = Smooth01((t - 5.10f) / 2.30f);
                    rootPos = Vector3.Lerp(lieAnchorPosition, new Vector3(60f, -3.32f, 12.60f), k);
                    hipsPitch = Mathf.Lerp(-72f, -10f, k);
                    spinePitch = Mathf.Lerp(14f, 16f, Mathf.Sin(k * Mathf.PI));
                    chestPitch = Mathf.Lerp(0f, 8f, k);
                    headEuler = new Vector3(Mathf.Lerp(22f, 6f, k), 0f, 0f);
                    armLEuler = Vector3.Lerp(new Vector3(-24f, 6f, 14f), new Vector3(24f, 0f, 22f), k);
                    armREuler = Vector3.Lerp(new Vector3(-24f, -6f, -14f), new Vector3(24f, 0f, -22f), k);
                    foreLEuler = Vector3.Lerp(new Vector3(-32f, 0f, 0f), new Vector3(-22f, 0f, 0f), k);
                    foreREuler = Vector3.Lerp(new Vector3(-32f, 0f, 0f), new Vector3(-22f, 0f, 0f), k);
                    legLEuler = new Vector3(Mathf.Lerp(0f, -62f, k), 0f, 0f);
                    legREuler = new Vector3(Mathf.Lerp(0f, -54f, k), 0f, 0f);
                    shinLEuler = new Vector3(Mathf.Lerp(0f, 78f, k), 0f, 0f);
                    shinREuler = new Vector3(Mathf.Lerp(0f, 68f, k), 0f, 0f);
                }
                else
                {
                    // 7.40–9.20 s: salva el borde norte (Y=-3.06) elevando cadera y planta las botas en el suelo de C00 (60, -4, 14.05).
                    float k = Smooth01((t - 7.40f) / 1.80f);
                    float arcY = Mathf.Sin(k * Mathf.PI) * 0.42f; // pasa limpio por encima del borde norte sin clipping
                    rootPos = Vector3.Lerp(new Vector3(60f, -3.32f, 12.60f), stepOutNorthPosition, k) + new Vector3(0f, arcY, 0f);
                    hipsPitch = Mathf.Lerp(-10f, 0f, k);
                    spinePitch = Mathf.Lerp(12f, 2f, k);
                    float stepWave = Mathf.Sin(k * Mathf.PI);
                    legLEuler = new Vector3(Mathf.Lerp(-62f, 0f, k) - stepWave * 24f, 0f, 0f);
                    legREuler = new Vector3(Mathf.Lerp(-54f, 0f, k) + stepWave * 16f, 0f, 0f);
                    shinLEuler = new Vector3(Mathf.Lerp(78f, 0f, k) + stepWave * 22f, 0f, 0f);
                    shinREuler = new Vector3(Mathf.Lerp(68f, 0f, k), 0f, 0f);
                    armLEuler = new Vector3(Mathf.Lerp(24f, 0f, k), 0f, Mathf.Lerp(22f, 6f, k));
                    armREuler = new Vector3(Mathf.Lerp(24f, 0f, k), 0f, Mathf.Lerp(-22f, -6f, k));
                    foreLEuler = new Vector3(Mathf.Lerp(-22f, -8f, k), 0f, 0f);
                    foreREuler = new Vector3(Mathf.Lerp(-22f, -8f, k), 0f, 0f);
                }

                p.transform.SetPositionAndRotation(rootPos, rootRot);
                if (r.body != null)
                {
                    r.body.localPosition = _hipsBaseLocalPos;
                    r.body.localRotation = _hipsBaseLocalRot * Quaternion.Euler(hipsPitch, 0f, 0f);
                }
                if (r.torso != null) r.torso.localRotation = _spineBaseRot * Quaternion.Euler(spinePitch, 0f, 0f);
                if (r.chest != null) r.chest.localRotation = _chestBaseRot * Quaternion.Euler(chestPitch, 0f, 0f);
                if (r.head != null) r.head.localRotation = _headBaseRot * Quaternion.Euler(headEuler);
                if (r.armL != null) r.armL.localRotation = _armLBaseRot * Quaternion.Euler(armLEuler);
                if (r.armR != null) r.armR.localRotation = _armRBaseRot * Quaternion.Euler(armREuler);
                if (r.forearmL != null) r.forearmL.localRotation = _foreLBaseRot * Quaternion.Euler(foreLEuler);
                if (r.forearmR != null) r.forearmR.localRotation = _foreRBaseRot * Quaternion.Euler(foreREuler);
                if (r.legL != null) r.legL.localRotation = _legLBaseRot * Quaternion.Euler(legLEuler);
                if (r.legR != null) r.legR.localRotation = _legRBaseRot * Quaternion.Euler(legREuler);
                if (r.shinL != null) r.shinL.localRotation = _shinLBaseRot * Quaternion.Euler(shinLEuler);
                if (r.shinR != null) r.shinR.localRotation = _shinRBaseRot * Quaternion.Euler(shinREuler);
            }
            else
            {
                // 9.20–12.00 s: da un paso firme hasta START_C00 (60, -4, 15) y respira en idle desarmado con su Animator real.
                RestoreBaseBones(r);
                if (_animator != null && !_animator.enabled) _animator.enabled = true;
                if (_clipRig != null && !_clipRig.enabled) _clipRig.enabled = true;
                if (r != null && !r.enabled) r.enabled = true;

                float walkK = Smooth01((t - 9.20f) / 1.50f);
                Vector3 pos = Vector3.Lerp(stepOutNorthPosition, finalSpawnPosition, walkK);
                p.transform.SetPositionAndRotation(pos, rootRot);
                if (r != null)
                {
                    r.Pose = RigPose.Locomotion;
                    r.Speed01 = t < 10.70f ? 0.38f * (1f - walkK * 0.5f) : 0f;
                }
            }
        }

        void ApplyCamera(float t)
        {
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 gameplayPivot = finalSpawnPosition + Vector3.up * 1.45f;
            Quaternion gameplayRot = Quaternion.Euler(14f, finalSpawnYaw, 0f);
            Vector3 gameplayPos = ResolveCameraCollision(gameplayPivot, gameplayPivot + gameplayRot * Vector3.back * 5.1f);

            Vector3 safeA = ResolveCameraCollision(camALookAt, camAPosition);
            Vector3 safeB = ResolveCameraCollision(camBLookAt, camBPosition);

            if (t < 4.00f)
            {
                Vector3 drift = new Vector3(0f, 0.04f * Smooth01(t / 4f), 0.12f * Smooth01(t / 4f));
                Vector3 p = safeA + drift;
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(camALookAt - p));
            }
            else if (t < 9.10f)
            {
                float k = Smooth01((t - 4.00f) / 5.10f);
                Vector3 look = Vector3.Lerp(camBLookAt, (_player != null ? _player.transform.position : stepOutNorthPosition) + Vector3.up * 1.15f, k * 0.55f);
                Vector3 p = safeB + new Vector3(-0.18f * k, 0.10f * k, -0.25f * k);
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p));
            }
            else
            {
                float k = Smooth01((t - 9.10f) / 2.10f);
                Vector3 lookB = stepOutNorthPosition + Vector3.up * 1.15f;
                Quaternion rotB = Quaternion.LookRotation(lookB - safeB);
                Vector3 p = Vector3.Lerp(safeB, gameplayPos, k);
                Quaternion rot = Quaternion.Slerp(rotB, gameplayRot, k);
                cam.transform.SetPositionAndRotation(p, rot);
            }
        }

        static Vector3 ResolveCameraCollision(Vector3 lookTarget, Vector3 desiredCamPos)
        {
            Vector3 dir = desiredCamPos - lookTarget;
            float dist = dir.magnitude;
            if (dist < 0.25f) return desiredCamPos;
            if (Physics.SphereCast(lookTarget, 0.22f, dir / dist, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<HollowFable.Combat.Damageable>() == null)
                    return lookTarget + (dir / dist) * Mathf.Max(0.65f, hit.distance - 0.10f);
            }
            return desiredCamPos;
        }

        /// <summary>
        /// Cierre 100 % idempotente del despertar (Anexo P00 §02.5): seguro de invocar en t = 0, 3, 5, 8, 11 o 12 s,
        /// o múltiples veces seguidas. Coloca tapa y jugador en su estado final exacto sin otorgar ningún objeto.
        /// </summary>
        public void FinalizeAwakening()
        {
            _playing = false;
            _fadeBlack = 0f;
            _skipHold = 0f;

            ApplyLidState(open: true);

            var p = _player != null ? _player : PlayerController.Instance;
            if (p != null)
            {
                if (p.rig != null)
                {
                    RestoreBaseBones(p.rig);
                    p.rig.enabled = true;
                    p.rig.Pose = RigPose.Locomotion;
                    p.rig.Speed01 = 0f;
                }
                if (_animator == null) _animator = p.GetComponentInChildren<Animator>();
                if (_clipRig == null) _clipRig = p.GetComponent<ClipRig>();
                if (_cc == null) _cc = p.GetComponent<CharacterController>();
                if (_equipVis == null) _equipVis = p.GetComponent<PlayerEquipmentVisuals>();

                if (_animator != null) _animator.enabled = true;
                if (_clipRig != null) _clipRig.enabled = true;
                if (_cc != null) _cc.enabled = true;
                if (_equipVis != null)
                {
                    _equipVis.SetVisorEmission(1f);
                    _equipVis.RefreshEquipment();
                }

                p.Motor.Teleport(finalSpawnPosition, Quaternion.Euler(0f, finalSpawnYaw, 0f));
                p.ClearBuffer();
                if (!(p.Machine.Current is LocomotionState))
                    p.Machine.Change(new LocomotionState(p));
            }

            if (PlayerCamera.Instance != null)
            {
                PlayerCamera.Instance.enabled = true;
                PlayerCamera.Instance.SnapBehindTarget();
            }

            var s = GameSession.Instance;
            if (s != null)
            {
                bool alreadyCommitted = _finalized && s.Data.awakeningComplete && s.Data.lidOpened;
                s.Data.introSeen = true;
                s.Data.lidOpened = true;
                s.Data.awakeningComplete = true;
                if (string.IsNullOrEmpty(s.Data.shrineId)) s.Data.shrineId = "START_C00";
                if (string.IsNullOrEmpty(s.Data.sceneName)) s.Data.sceneName = "SilentChapel";
                if (!alreadyCommitted) s.Save();
            }

            _finalized = true;
            if (!MenuState.AnyOpen) InputRouter.SetGameplayEnabled(true);
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void OnGUI()
        {
            if (!_playing) return;
            GUI.depth = 2;
            float vw = RetroGUI.VW, vh = RetroGUI.VH;

            if (_fadeBlack > 0.005f)
            {
                var c = RetroPalette.AbyssBlack;
                c.a = Mathf.Clamp01(_fadeBlack);
                RetroGUI.Fill(new Rect(0, 0, vw, vh), c);
            }

            // Indicación discreta "Mantener para saltar" con el glifo real de Confirmar (nunca L2).
            EnsureGlyphStyles();
            float sc = RetroGUI.Scale;
            var scheme = InputDeviceTracker.Current;
            var glyph = ControlGlyphs.ForAction(InputRouter.Submit, scheme);
            string label = Loc.T("Mantener para saltar");
            float gw = ControlGlyphs.MeasureWidth(glyph, _glyphLight, sc);
            float tw = RetroGUI.TextWidth(label, 8);
            float totalW = gw + 5f + tw;
            float px = vw - totalW - 16f;
            float py = vh - 28f;

            ControlGlyphs.Draw(px, py, 18f, glyph, _glyphLight, _glyphDark, sc);
            RetroGUI.Text(new Rect(px + gw + 5f, py, tw + 8f, 18f), label, 8, ControlGlyphs.Bone * 0.85f);

            if (_skipHold > 0.02f)
            {
                float pct = Mathf.Clamp01(_skipHold / HoldToSkipSeconds);
                RetroGUI.Fill(new Rect(px, py + 19f, totalW, 2f), new Color(0f, 0f, 0f, 0.65f));
                RetroGUI.Fill(new Rect(px, py + 19f, totalW * pct, 2f), RetroPalette.SpectralWhite);
            }
        }

        void EnsureGlyphStyles()
        {
            float s = RetroGUI.Scale;
            if (_glyphLight != null && Mathf.Approximately(_glyphScale, s)) return;
            _glyphScale = s;
            _glyphLight = new GUIStyle(RetroGUI.Style(8, TextAnchor.MiddleCenter, FontStyle.Bold));
            _glyphLight.normal.textColor = ControlGlyphs.Bone;
            _glyphDark = new GUIStyle(_glyphLight);
            _glyphDark.normal.textColor = ControlGlyphs.Ink;
        }
    }
}
