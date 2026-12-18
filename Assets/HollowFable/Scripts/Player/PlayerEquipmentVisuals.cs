using HollowFable.Core;
using HollowFable.Gear;
using UnityEngine;

namespace HollowFable.Player
{
    /// <summary>
    /// Gestiona las mallas 3D equipadas en las manos del Desnombrado (mano derecha, escudo/arma izquierda y
    /// consumible temporal al curarse), además de la emisión azul pálida (#B7DDF5) del visor en V durante el despertar.
    /// Con manos vacías (Unarmed) no se dibuja ningún arma.
    /// </summary>
    public sealed class PlayerEquipmentVisuals : MonoBehaviour
    {
        [Header("Mano derecha (armas)")]
        public GameObject rightShortSword;
        public GameObject rightDagger;
        public GameObject rightRapier;
        public GameObject rightLongSword;
        public GameObject rightColossal;

        [Header("Mano / antebrazo izquierdo")]
        public GameObject leftWoodShield;
        public GameObject leftShortSword;
        public GameObject leftDagger;
        public GameObject leftRapier;

        [Header("Consumibles en uso (HealState)")]
        public GameObject healFlaskProp;
        public GameObject healBandageProp;

        [Header("Visor en V del yelmo")]
        public Renderer helmetBodyRenderer;
        public Color visorAwakeColor = new Color(0.718f, 0.867f, 0.961f, 1f); // #B7DDF5

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb;
        string _usingConsumableId;
        float _visorFactor = 1f;

        // El agarre a dos manos (mano izquierda en la empuñadura) va aparte, tras la animación.
        void Awake()
        {
            if (GetComponent<TwoHandGrip>() == null) gameObject.AddComponent<TwoHandGrip>();
        }

        void OnEnable()
        {
            GearService.Changed += RefreshEquipment;
            RefreshEquipment();
        }

        void OnDisable()
        {
            GearService.Changed -= RefreshEquipment;
        }

        void Start() => RefreshEquipment();

        public void SetUsingConsumable(string itemId)
        {
            if (_usingConsumableId == itemId) return;
            _usingConsumableId = itemId;
            RefreshEquipment();
        }

        public void SetVisorEmission(float factor01)
        {
            _visorFactor = Mathf.Clamp01(factor01);
            if (helmetBodyRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            helmetBodyRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColorId, Color.Lerp(Color.black, visorAwakeColor, _visorFactor));
            helmetBodyRenderer.SetPropertyBlock(_mpb);
        }

        public void RefreshEquipment()
        {
            var g = GearService.Current;
            var rightDef = GearService.ActiveRightWeaponDef(g);
            var leftDef = GearService.ActiveLeftDef(g);
            bool usingHeal = !string.IsNullOrEmpty(_usingConsumableId);

            string rStyle = WeaponStyle(rightDef);
            SetActiveSafe(rightShortSword, rStyle == "short");
            SetActiveSafe(rightDagger, rStyle == "dagger");
            SetActiveSafe(rightRapier, rStyle == "rapier");
            SetActiveSafe(rightLongSword, rStyle == "long");
            SetActiveSafe(rightColossal, rStyle == "colossal");

            bool showShield = !usingHeal && leftDef != null && leftDef.kind == GearKind.Shield;
            string lStyle = !usingHeal && leftDef != null && leftDef.kind == GearKind.Weapon ? WeaponStyle(leftDef) : null;

            SetActiveSafe(leftWoodShield, showShield);
            SetActiveSafe(leftShortSword, lStyle == "short");
            SetActiveSafe(leftDagger, lStyle == "dagger");
            SetActiveSafe(leftRapier, lStyle == "rapier" || lStyle == "long" || lStyle == "colossal");

            SetActiveSafe(healFlaskProp, usingHeal && (_usingConsumableId == ItemCatalog.LifeFlask || _usingConsumableId == ItemCatalog.ManaFlask));
            SetActiveSafe(healBandageProp, usingHeal && _usingConsumableId == ItemCatalog.LinenBandage);
        }

        public bool HasVisibleRightWeapon =>
            IsOn(rightShortSword) || IsOn(rightDagger) || IsOn(rightRapier) || IsOn(rightLongSword) || IsOn(rightColossal);

        public bool HasVisibleLeftShield => IsOn(leftWoodShield);

        static bool IsOn(GameObject go) => go != null && go.activeSelf;

        static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        static string WeaponStyle(GearDefinition d)
        {
            if (d == null || d.kind != GearKind.Weapon) return null;
            switch (d.familyId)
            {
                case "DAGA": return "dagger";
                case "CORTA": return "short";
                case "FINA": return "rapier";
                case "COLOSAL":
                case "ESPADON": return "colossal";
                default: return "long";
            }
        }
    }
}
