using HollowFable.Core;
using HollowFable.Gear;
using UnityEngine;

namespace HollowFable.Player
{
    /// <summary>
    /// Agarre a dos manos: con el arma derecha empuñada a dos manos, después de la animación (ClipRig, orden 100) lleva
    /// la mano izquierda a la empuñadura, bajo la derecha, con IK analítica de dos huesos (brazo y antebrazo) y el codo
    /// hacia fuera y abajo. La mano izquierda copia la orientación de la derecha: los huesos del Desnombrado tienen
    /// reposo identidad y los dos encajes de mano el mismo desplazamiento, así que ambos puños quedan sobre la hoja.
    /// Se suelta al rodar, curarse, recoger, tambalearse o morir. A una mano no hace nada.
    /// Orden 150: antes de la física del manto (SpringChains, 200). Lo añade <see cref="PlayerEquipmentVisuals"/>.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class TwoHandGrip : MonoBehaviour
    {
        [Tooltip("Distancia (m) de la mano izquierda bajo la derecha, a lo largo de la empuñadura.")]
        public float gripGap = 0.09f;
        [Tooltip("Lo mismo con el mandoble colosal (empuñadura más larga).")]
        public float colossalGap = 0.11f;
        [Tooltip("Velocidad (peso por segundo) a la que la mano entra y sale del agarre.")]
        public float blendSpeed = 8f;
        [Tooltip("Hacia dónde va el codo izquierdo, en ejes del personaje (fuera, abajo y algo atrás).")]
        public Vector3 elbowHint = new Vector3(-0.6f, -1f, -0.2f);

        PlayerEquipmentVisuals _vis;
        CharacterRig _rig;
        Transform _upper, _fore, _hand, _sock;
        float _w;

        void Start()
        {
            _vis = GetComponent<PlayerEquipmentVisuals>();
            _rig = GetComponent<CharacterRig>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "UpperArm.L" && _upper == null) _upper = t;
                else if (t.name == "Forearm.L" && _fore == null) _fore = t;
                else if (t.name == "Hand.L" && _hand == null) _hand = t;
                else if (t.name == "Socket_Weapon_L" && _sock == null) _sock = t;
            }
            if (_upper == null || _fore == null || _hand == null) enabled = false;
        }

        void LateUpdate()
        {
            if (_vis == null) return;
            Transform w = RightWeapon();
            var g = GearService.Current;
            bool on = w != null && g != null && g.twoHand && Holds();
            _w = Mathf.MoveTowards(_w, on ? 1f : 0f, blendSpeed * Time.deltaTime);
            if (_w <= 0.001f || w == null) return;

            // Muñeca destino: la mano izquierda girada como la derecha y con su encaje sobre la empuñadura (punta en +Z).
            Quaternion rot = w.rotation;
            Vector3 grip = w.position - w.forward * (w.gameObject == _vis.rightColossal ? colossalGap : gripGap);
            Vector3 sockOffset = _sock != null ? rot * Quaternion.Inverse(_hand.rotation) * (_sock.position - _hand.position) : Vector3.zero;

            Quaternion u0 = _upper.localRotation, f0 = _fore.localRotation;
            Solve(grip - sockOffset, _upper.position + transform.TransformDirection(elbowHint));
            _upper.localRotation = Quaternion.Slerp(u0, _upper.localRotation, _w);
            _fore.localRotation = Quaternion.Slerp(f0, _fore.localRotation, _w);
            _hand.rotation = Quaternion.Slerp(_hand.rotation, rot, _w);
        }

        Transform RightWeapon()
        {
            // Sin array: se llama cada frame.
            return Active(_vis.rightShortSword) ?? Active(_vis.rightDagger) ?? Active(_vis.rightRapier)
                ?? Active(_vis.rightLongSword) ?? Active(_vis.rightColossal);
        }

        static Transform Active(GameObject go)
        {
            return go != null && go.activeInHierarchy ? go.transform : null;
        }

        // Poses en las que la izquierda tiene otra tarea o el cuerpo se descompone: se suelta el agarre.
        bool Holds()
        {
            if (_rig == null) return true;
            switch (_rig.Pose)
            {
                case RigPose.Dodge:
                case RigPose.Heal:
                case RigPose.Pickup:
                case RigPose.Stagger:
                case RigPose.Dead:
                    return false;
            }
            return true;
        }

        /// <summary>IK de dos huesos en espacio de mundo: codo por la ley de los cosenos, apuntar el brazo y girar hacia el polo.</summary>
        void Solve(Vector3 target, Vector3 pole)
        {
            Vector3 a = _upper.position, b = _fore.position, c = _hand.position;
            float ab = (b - a).magnitude, bc = (c - b).magnitude;
            if (ab < 1e-4f || bc < 1e-4f) return;
            float at = Mathf.Clamp((target - a).magnitude, Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-3f);
            float want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            // Girar (c-b) sobre n = (c-b)×(a-b) en positivo lo acerca a (a-b): cierra el codo.
            Vector3 n = Vector3.Cross(c - b, a - b);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(c - b, pole - b);   // brazo recto: se dobla hacia el polo
            if (n.sqrMagnitude < 1e-8f) n = transform.right;
            _fore.rotation = Quaternion.AngleAxis(Vector3.Angle(c - b, a - b) - want, n.normalized) * _fore.rotation;

            _upper.rotation = Quaternion.FromToRotation(_hand.position - a, target - a) * _upper.rotation;

            Vector3 axis = (target - a).normalized;
            Vector3 e = Vector3.ProjectOnPlane(_fore.position - a, axis), p = Vector3.ProjectOnPlane(pole - a, axis);
            if (e.sqrMagnitude > 1e-6f && p.sqrMagnitude > 1e-6f)
                _upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e, p, axis), axis) * _upper.rotation;
        }
    }
}
