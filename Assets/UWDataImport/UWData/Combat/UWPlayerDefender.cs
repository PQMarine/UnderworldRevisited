#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER AS THE DEFENDER of a blow or a missile, ONCE FOR BOTH GAMES: what UWAttackResolution asks of the
    /// struck body, answered from the session's player - his
    /// defence, his enchantment protection and armour of a part, whether the piece on a part is metal (do_miss), and
    /// the wear of that piece on a critical hit (frp_check).
    ///
    /// It reads the vitals, the worn status and the inventory model that the session's player holds. What differs
    /// between the games is who wears the piece down, a hook of the game around it.
    ///
    /// THE STATUS IS READ AS IT STANDS: whoever hands this to a blow refreshes it first (UWSessionMotion.TryGetPlayerDefender).
    /// </summary>
    public sealed class UWPlayerDefender : IUWAttackDefender
    {
        private readonly UWSessionPlayer _player;

        /// <summary>The piece of the struck part wears down (UWSessionAttack.WearOnCriticalHit). Null: nothing wears.</summary>
        public Action<int>? WearOnCriticalHit;

        public UWPlayerDefender(UWSessionPlayer player)
        {
            _player = player;
        }

        public UWDefenderKind DefenderKind => UWDefenderKind.Player;

        /// <summary>THE CHECK VALUE IS THE PLAYER'S ROW BYTE 0x12, not his Defence skill: the original puts the
        /// skill plus half the skill of the weapon in hand there (PlayerStatusUpdate_ovr133_784, labels 86A-938,
        /// see UWPlayerCritterRow). 0 without vitals.</summary>
        public int Defence
        {
            get
            {
                UWPlayerVitals? vitals = _player.Vitals;
                UWArmourProtection.Status? status = _player.Status;

                return vitals != null && status != null
                    ? UWPlayerCritterRow.GetDefence(vitals.Skills.Defence, vitals.Skills.GetSkill(status.WeaponSkill))
                    : 0;
            }
        }

        /// <summary>How much protection an enchantment gives at this part - it lowers the hit chance, not the
        /// damage (UWArmourProtection).</summary>
        public int ProtectionAt(int part)
        {
            UWArmourProtection.Status? status = _player.Status;

            return status != null && part >= 0 && part < status.Protection.Length ? status.Protection[part] : 0;
        }

        /// <summary>His armour of the part - the damage pipeline subtracts it (UWDamageRequest).</summary>
        public int ArmourAt(int part)
        {
            UWArmourProtection.Status? status = _player.Status;

            return status != null && part >= 0 && part < status.Armour.Length ? status.Armour[part] : 0;
        }

        /// <summary>Whether the player's piece on this part is metal for do_miss: the slot of the part ((part + 1)
        /// &amp; 3 of helm, chest, gloves, leggings), not empty, not leather.</summary>
        public bool IsArmourMetalAt(int part)
        {
            UWInventoryModel? inventory = _player.Inventory;

            if (inventory == null)
                return false;

            UWArmorItemMap.BodySlot slot;

            switch (part)
            {
                case UWArmourProtection.PartBody: slot = UWArmorItemMap.BodySlot.Chest; break;
                case UWArmourProtection.PartHands: slot = UWArmorItemMap.BodySlot.Gloves; break;
                case UWArmourProtection.PartLegs: slot = UWArmorItemMap.BodySlot.Legs; break;
                default: slot = UWArmorItemMap.BodySlot.Helmet; break;
            }

            UWObject? piece = inventory.GetEquipped(slot);

            return piece != null && !UWCritterCombat.IsLeatherArmour(piece.ID);
        }

        /// <summary>The piece in the slot of UWCritterCombat.GetCriticalEquipmentSlot wears by 2d4 (UWEquipmentWear).</summary>
        public void OnCriticalHit(int part)
        {
            WearOnCriticalHit?.Invoke(part);
        }
    }
}
