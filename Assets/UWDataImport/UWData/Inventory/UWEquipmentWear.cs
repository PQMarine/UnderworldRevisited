#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Equipment that takes damage in a fight.
    ///
    /// CalculateAttackResults_seg022_230E_6B9 hands a piece of equipment to ovr120_C0F on three
    /// branches, each time with bash damage (type 4) and debris for a destroyed piece:
    ///
    ///   CRITICAL FAILURE of the PLAYER against a creature whose table byte 0x0A bit 0 is clear:
    ///     the weapon hand (slot 8 minus the handedness bit) takes 2d3.
    ///   The PLAYER strikes a DOOR (0x140-0x14F): when RNG * 12 / 0x8000 is below twice the
    ///     door's id and 7, the weapon hand takes 2d4.
    ///   A CRITICAL HIT on the PLAYER: the body part hit picks the slot (see
    ///     UWCritterCombat.GetCriticalEquipmentSlot: the head the helmet, body and hands the
    ///     shield hand, the legs the leggings and one time in five the boots); that slot takes
    ///     2d4, through the ARMOUR test of ovr120_C0F (mode 1), not the weapon test.
    ///
    /// ovr120_C0F: an empty slot, or in the weapon hand no weapon (ids 0x00-0x0F), or in the
    /// shield hand no shield, takes nothing. Otherwise the item takes the damage as any object
    /// does (see DamageObject_seg023_35A and UWObjectDamageRules): its resistances, then the
    /// wear (halved once per quality class, taken off the quality). At 0 the item is gone, a pile of debris lies at the player's feet and the
    /// message reads "Your dagger was destroyed."; a lower quality reads "... was damaged."; no
    /// change, no message. The words come from UW.EXE, not from STRINGS.PAK; a name ending in
    /// "s" takes "were".
    /// </summary>
    public sealed class UWEquipmentWear
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.EquipmentWear).</summary>
        public UWEquipmentWear(UWGameSession session)
        {
            _session = session;
        }

        public const int CriticalFailureDiceCount = 2;

        public const int CriticalFailureDiceRange = 3;

        public const int DoorDiceCount = 2;

        public const int DoorDiceRange = 4;

        public const int CriticalHitDiceCount = 2;

        public const int CriticalHitDiceRange = 4;

        /// <summary>The creature table byte whose bit 0 spares the weapon on a critical failure.</summary>
        private const int SparesWeaponRowByte = 0x0A;

        public enum Outcome
        {
            None,
            Damaged,
            Destroyed
        }

        /// <summary>Whether a critical failure of the player against this creature wears the
        /// weapon.</summary>
        public static bool WearsWeaponOnCriticalFailure(UWObjectClassProperties.Critter row)
        {
            return (row.RowByte(SparesWeaponRowByte) & 1) == 0;
        }

        /// <summary>Whether a blow of the player against this object wears the weapon - only
        /// a door, and only on the roll; roll is the game's RNG, 0 to 0x7FFF.</summary>
        public static bool WearsWeaponOnDoor(int objectId, int roll)
        {
            if (!UWObjectIds.IsDoor(objectId))
                return false;

            return (roll * 12) / 0x8000 < (objectId & 7) * 2;
        }

        /// <summary>The same with the roll drawn - for a door only: frp_check (UnderworldExhumed
        /// combat/COMBAT.C:291-292) tests the door's class before it calls rand(), so only a blow on a door
        /// draws the roll.</summary>
        public bool WearsWeaponOnDoor(int objectId)
        {
            return UWObjectIds.IsDoor(objectId) && WearsWeaponOnDoor(objectId, _session.Random.Next(0, 0x8000));
        }

        /// <summary>Whether the item in the weapon hand can wear: a melee weapon.</summary>
        public static bool IsWearableWeapon(UWObject? item)
        {
            return item != null && UWObjectIds.IsMeleeWeapon(item.ID);
        }

        /// <summary>Whether the item a critical hit finds in the slot can wear: in a hand what
        /// ObjWorn counts as worn there - a shield, or one of the boots and helmets 0x2B-0x2F
        /// (UWPlayerCritterRow.IsWornInShieldHand) - in the helmet,
        /// leggings and boots slots what is there.</summary>
        public static bool IsWearableArmour(UWObject? item, UWArmorItemMap.BodySlot slot)
        {
            if (item == null)
                return false;

            if (slot == UWArmorItemMap.BodySlot.LeftHandSlot || slot == UWArmorItemMap.BodySlot.RightHandSlot)
                return UWPlayerCritterRow.IsWornInShieldHand(item.ID);

            return true;
        }

        /// <summary>
        /// Wears the item by the damage and writes its new quality. The caller removes a
        /// destroyed item and puts the debris down (UWObjectDamageRules.RollDebrisObjectId).
        /// </summary>
        public Outcome Wear(UWObject? item, int damage, out string message)
        {
            message = string.Empty;

            if (item == null || _session.Data == null
                || !_session.Data.CommonObjectProperties.TryGet(item.ID, out UWCommonObjectProperties.Entry entry))
                return Outcome.None;

            int before = item.Quality;
            int scaledDamage = _session.DamageTypes.Scale(entry.Resistances, damage, UWDamageTypes.Physical);

            bool destroyed = _session.ObjectDamageRules.Wear(before, scaledDamage, entry.QualityClass,
                item.DoorDirection, out int quality);

            item.Quality = (ushort)quality;

            if (!destroyed && quality == before)
                return Outcome.None;

            message = Message(item.ID, destroyed);

            return destroyed ? Outcome.Destroyed : Outcome.Damaged;
        }

        /// <summary>"Your dagger was damaged.", "Your leggings were destroyed." - a name ending in
        /// "s" takes "were" (the frames msg.wear.* with the
        /// player's thing as the grammar names it: IUWGrammar.YourName and TakesPluralVerb).</summary>
        public string Message(int objectId, bool destroyed)
        {
            string? raw = _session.Texts.RawObjectName(objectId, null);
            bool plural = raw != null && _session.Texts.Grammar.TakesPluralVerb(raw);

            return _session.Texts.Sentence(destroyed ? (plural ? "msg.wear.destroyed_plural" : "msg.wear.destroyed")
                    : (plural ? "msg.wear.damaged_plural" : "msg.wear.damaged"),
                _session.Texts.YourObject(objectId, UWGrammarCase.Nominative));
        }
    }
}
