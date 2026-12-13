using System;
using System.Collections.Generic;
using HollowFable.Core;
using HollowFable.Fables;
using HollowFable.Gear;
using HollowFable.Player;
using HollowFable.UI;
using UnityEngine;

namespace HollowFable.World
{
    [Serializable]
    public struct PickupGrant
    {
        public string itemId;
        public int quantity;
    }

    public struct PickupResult
    {
        public bool success;
        public string primaryTitle;
        public string subtitle;
        public string lockBadge;
        public string tutorialHint;
        public bool autoEquippedRight;
    }

    /// <summary>
    /// Transacción pura y atómica de recogida de objetos de mundo (Anexo P00 §03–§07).
    /// Se puede ejecutar directamente sobre <see cref="SaveData"/> en pruebas unitarias sin escena.
    /// </summary>
    public static class PickupService
    {
        public static bool IsCollected(SaveData d, string pickupId) =>
            d != null && !string.IsNullOrEmpty(pickupId)
            && ((d.collectedPickups != null && d.collectedPickups.Contains(pickupId)) || d.flags.Contains("PICKUP:" + pickupId));

        public static bool IsUnlocked(SaveData d, string requiredFlag)
        {
            if (string.IsNullOrEmpty(requiredFlag)) return true;
            if (FableProgressionService.Flag(requiredFlag)) return true;
            return d != null && d.flags != null && d.flags.Contains(requiredFlag);
        }

        public static bool TryCollect(
            SaveData d,
            string pickupId,
            PickupGrant[] grants,
            bool autoEquipWhenUnarmed,
            out PickupResult result,
            string requiredFlag = null,
            bool enforceP00ZeroMagic = true)
        {
            result = default;
            if (d == null || string.IsNullOrEmpty(pickupId) || grants == null || grants.Length == 0) return false;
            if (IsCollected(d, pickupId)) return false;
            if (!IsUnlocked(d, requiredFlag)) return false;

            // Validación previa atómica: si cualquier entrada es desconocida o viola Cero Magia en P00, no toca nada.
            foreach (var g in grants)
            {
                if (string.IsNullOrEmpty(g.itemId) || g.quantity <= 0) return false;
                if (enforceP00ZeroMagic && ItemCatalog.IsForbiddenInP00(g.itemId)) return false;
                if (GearCatalog.Def(g.itemId) == null && ItemCatalog.Def(g.itemId) == null) return false;
            }

            int strength = 1 + (d.progression != null ? d.progression.strengthRank : 0);
            var titles = new List<string>();
            var subtitles = new List<string>();
            string lockBadge = null;
            string tutorialHint = null;
            bool autoEquipped = false;

            foreach (var grant in grants)
            {
                string id = grant.itemId;
                int qty = grant.quantity;
                var gearDef = GearCatalog.Def(id);

                if (gearDef != null && gearDef.kind == GearKind.Weapon)
                {
                    for (int k = 0; k < qty; k++)
                    {
                        string guid = d.gear.AddWeapon(id);
                        int f2 = GearCatalog.F2(gearDef);
                        int f1 = GearCatalog.F1(gearDef);

                        if (autoEquipWhenUnarmed && d.gear.IsRightEmpty && k == 0)
                        {
                            var prop1 = new GearProposal { right = guid, left = d.gear.LeftEntry, twoHand = false };
                            var prop2 = new GearProposal { right = guid, left = d.gear.LeftEntry, twoHand = true };
                            if (GearValidator.Evaluate(prop1, strength, d.gear).IsValid)
                            {
                                d.gear.right[d.gear.rightIndex] = guid;
                                d.gear.twoHand = false;
                                autoEquipped = true;
                            }
                            else if (GearValidator.Evaluate(prop2, strength, d.gear).IsValid)
                            {
                                d.gear.right[d.gear.rightIndex] = guid;
                                d.gear.twoHand = true;
                                autoEquipped = true;
                            }
                        }

                        if (strength < f2)
                        {
                            lockBadge = Loc.F("Requiere Fuerza {0}", f2);
                            subtitles.Add(Loc.T("Puedes conservarla aunque aún no puedas empuñarla."));
                        }
                        else if (strength < f1)
                        {
                            lockBadge = Loc.F("2M disponible · 1M requiere Fuerza {0}", f1);
                        }
                    }

                    titles.Add(Loc.T(gearDef.name) + (qty > 1 ? " ×" + qty : ""));
                    if (id == GearCatalog.StarterSword && autoEquipped)
                        tutorialHint = "Empuñada en mano derecha · R1 ataque ligero · R2 pesado · △ dos manos.";
                    else if (id == GearCatalog.VigilDagger)
                        tutorialHint = "En inventario · A dos manos (△), L2 ejecuta Paso Hendido.";
                }
                else if (gearDef != null && gearDef.kind == GearKind.Shield)
                {
                    if (!d.gear.items.Contains(id))
                    {
                        d.gear.AddItem(id);
                        int free = d.gear.left.IndexOf(GearSave.Unassigned);
                        if (free >= 0) d.gear.left[free] = id;
                    }
                    titles.Add(Loc.T(gearDef.name));
                    tutorialHint = "Cruceta izquierda equipa el escudo · L1 desvía golpes · □ usa el Frasco de vida.";
                }
                else
                {
                    var itemDef = ItemCatalog.Def(id);
                    if (itemDef == null) continue;
                    switch (itemDef.category)
                    {
                        case ItemCategory.Consumable:
                            if (id == ItemCatalog.LifeFlask)
                            {
                                if (d.maxFlasks <= 0)
                                {
                                    d.maxFlasks = itemDef.maxCharges > 0 ? itemDef.maxCharges : 3;
                                    d.flasks = d.maxFlasks;
                                }
                                if (d.ConsumableCount(id) == 0) d.AddConsumable(id, 1);
                                d.AssignFirstFreeConsumableSlot(id);
                                titles.Add(Loc.F("{0} ({1}/{2})", Loc.T(itemDef.name), d.flasks, d.maxFlasks));
                            }
                            else
                            {
                                d.AddConsumable(id, qty);
                                d.AssignFirstFreeConsumableSlot(id);
                                titles.Add(Loc.T(itemDef.name) + (qty > 1 ? " ×" + qty : ""));
                            }
                            break;

                        case ItemCategory.Material:
                            string normMat = Smithing.NormalizeId(id);
                            for (int k = 0; k < qty; k++) d.materials.Add(normMat);
                            titles.Add(Loc.T(itemDef.name) + (qty > 1 ? " ×" + qty : ""));
                            break;

                        case ItemCategory.KeyItem:
                            d.AddKeyItem(id);
                            titles.Add(Loc.T(itemDef.name));
                            break;
                    }
                }
            }

            if (d.collectedPickups == null) d.collectedPickups = new List<string>();
            d.collectedPickups.Add(pickupId);
            if (!d.flags.Contains("PICKUP:" + pickupId)) d.flags.Add("PICKUP:" + pickupId);

            // Mantener compatibilidad de banderas semánticas del layout cuando el pickup reutiliza un ancla histórica.
            if (pickupId == "C_SHIELD" && !d.flags.Contains("C_SHIELD")) d.flags.Add("C_SHIELD");
            if (pickupId == "C02_CONSUMABLE" && !d.flags.Contains("C02_CONSUMABLE")) d.flags.Add("C02_CONSUMABLE");

            d.EnsureConsumableSlots();
            GearService.NotifyChanged();

            result = new PickupResult
            {
                success = true,
                primaryTitle = string.Join(" + ", titles),
                subtitle = subtitles.Count > 0 ? string.Join(" ", subtitles) : (grants.Length > 1 ? Loc.T("Añadidos al inventario") : Loc.T("Nuevo objeto")),
                lockBadge = lockBadge,
                tutorialHint = tutorialHint,
                autoEquippedRight = autoEquipped,
            };
            return true;
        }
    }

    /// <summary>
    /// Objeto físico recogible en el mundo (Anexo P00 §03–§04):
    /// muestra malla 3D real + <see cref="LootGlint"/>, usa <see cref="PickupState"/> con bloqueo anti-reentrada
    /// y al recogerse oculta solo la malla del objeto y su destello (conservando cadáveres o paños de apoyo).
    /// </summary>
    public sealed class WorldPickup : Interactable
    {
        public string pickupId = "LOOT_ITEM";
        public string zoneId = "C00";
        public string basePrompt = "Recoger";
        public string emptyHandPrompt = "";
        public bool autoEquipWhenUnarmed;
        public string requiredFlag = "";
        public bool preUnlockAmbientReflection;
        public bool enforceP00ZeroMagic = true;
        public Vector3 approachPosition;
        public bool hasApproachPosition;

        public PickupGrant[] grants = new PickupGrant[0];

        [Header("Visuales (se ocultan al recoger, sin borrar cadáveres)")]
        public GameObject itemVisualRoot;
        public LootGlint glint;

        bool _busyLock;
        bool _lastUnlocked;
        bool _lastCollected;

        public bool IsBusy => _busyLock;

        public bool IsCollected =>
            GameSession.Instance != null && PickupService.IsCollected(GameSession.Instance.Data, pickupId);

        public bool IsUnlocked =>
            GameSession.Instance == null || PickupService.IsUnlocked(GameSession.Instance.Data, requiredFlag);

        public override string Prompt
        {
            get
            {
                if (autoEquipWhenUnarmed && !string.IsNullOrEmpty(emptyHandPrompt))
                {
                    var g = GearService.Current;
                    if (g != null && g.IsRightEmpty) return emptyHandPrompt;
                }
                return basePrompt;
            }
        }

        public override Vector3 InteractionPoint
        {
            get
            {
                if (!hasApproachPosition) return transform.position;
                var p = PlayerController.Instance;
                if (p == null) return approachPosition;
                Vector3 pp = p.transform.position;
                return (pp - approachPosition).sqrMagnitude <= (pp - transform.position).sqrMagnitude
                    ? approachPosition
                    : transform.position;
            }
        }

        void Start() => RefreshVisualState(force: true);

        void Update() => RefreshVisualState(force: false);

        public void LockInteraction(bool locked) => _busyLock = locked;

        public override bool CanInteract(PlayerController player)
        {
            if (player == null || _busyLock || IsCollected || !IsUnlocked) return false;
            if (MenuState.AnyOpen || CryptAwakening.IsPlaying || SceneTransition.IsBusy) return false;
            if (!(player.Machine.Current is LocomotionState) || !player.Motor.Grounded) return false;

            float r2 = radius * radius;
            Vector3 pPos = player.transform.position;
            if ((pPos - transform.position).sqrMagnitude <= r2) return true;
            if (hasApproachPosition && (pPos - approachPosition).sqrMagnitude <= r2) return true;
            return false;
        }

        public override void Interact(PlayerController player)
        {
            if (!CanInteract(player)) return;
            player.Machine.Change(new PickupState(player, this));
        }

        /// <summary>Llamado por <see cref="PickupState"/> en su punto de compromiso (~0,45 s), o directamente en pruebas.</summary>
        public bool CommitCollect(PlayerController player)
        {
            var s = GameSession.Instance;
            // Si se rechaza, se libera el bloqueo: PickupState ya no lo hará y el objeto quedaría inaccesible.
            if (s == null) { _busyLock = false; return false; }
            if (!PickupService.TryCollect(s.Data, pickupId, grants, autoEquipWhenUnarmed, out var res, requiredFlag, enforceP00ZeroMagic))
            {
                _busyLock = false;
                return false;
            }

            // Si era C_SHIELD, emitir también FlagSet si aún no se había disparado por otra vía.
            s.Save();
            AudioService.Play(Sfx.Pickup, transform.position);
            PlayerHUD.NotifyLootBanner(res.primaryTitle, res.subtitle, res.lockBadge, 2.5f);
            if (!string.IsNullOrEmpty(res.tutorialHint))
                HUDMessages.Show(Loc.T(res.tutorialHint), 3.4f);

            _busyLock = false;
            RefreshVisualState(force: true);
            return true;
        }

        public void RefreshVisualState(bool force)
        {
            bool collected = IsCollected;
            bool unlocked = IsUnlocked;
            if (!force && collected == _lastCollected && unlocked == _lastUnlocked) return;
            _lastCollected = collected;
            _lastUnlocked = unlocked;

            if (collected)
            {
                if (itemVisualRoot != null) itemVisualRoot.SetActive(false);
                if (glint != null) glint.gameObject.SetActive(false);
                return;
            }

            if (!unlocked)
            {
                if (itemVisualRoot != null) itemVisualRoot.SetActive(false);
                if (glint != null)
                {
                    glint.gameObject.SetActive(preUnlockAmbientReflection);
                    glint.ambientOnly = true;
                }
                return;
            }

            if (itemVisualRoot != null) itemVisualRoot.SetActive(true);
            if (glint != null)
            {
                glint.gameObject.SetActive(true);
                glint.ambientOnly = false;
            }
        }
    }
}
