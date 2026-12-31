using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Hosts of the player's vitals: a plain one that keeps what it is told, one that counts the
    /// calls, and the worn equipment of the regeneration checks.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The player's surroundings for a tick, without any engine. Only the
        /// regeneration bits are interesting here; everything else is quiet.</summary>
        private sealed class FakeVitalsHost : IUWVitalsHost
        {
            public int Regeneration;

            public int FiveMinuteBlocks;

            /// <summary>Counts the five-minute blocks (an event of the vitals) and hands the vitals back.</summary>
            public UWPlayerVitals Watch(UWPlayerVitals vitals)
            {
                vitals.FiveMinuteBlockDue += () => FiveMinuteBlocks++;

                return vitals;
            }

            public int DungeonLevelIndex { get; set; }

            public int PlayerTileX { get; set; }

            public int WornRegeneration => Regeneration;

            public bool IsMoving => false;

            public float MovementFraction => 0f;

            public bool IsInMotionState => false;

            /// <summary>The armour per body part a check sets (the damage pipeline).</summary>
            public int[] Armour = new int[4];

            public int GetArmourAt(int part) => part >= 0 && part < Armour.Length ? Armour[part] : 0;

            public int DamageTypeProof { get; set; }
        }

        /// <summary>The worn equipment for the status pass, without any engine: a real inventory
        /// model, filled slot by slot.</summary>
        private sealed class FakeEquipment
        {
            public FakeEquipment(CheckContext context)
            {
                Model = new UWInventoryModel(() => null, () => null, context.Session);
            }

            public readonly UWInventoryModel Model;

            public bool IsLeftHanded
            {
                get { return Model.IsLeftHanded; }
                set { Model.IsLeftHanded = value; }
            }

            public UWObject GetEquipped(UWArmorItemMap.BodySlot slot)
            {
                return Model.GetEquipped(slot);
            }

            public void Put(UWArmorItemMap.BodySlot slot, int id, int quality)
            {
                Model.EquipSlots[(int)slot] = new UWObject((ushort)id) { Quality = (ushort)quality };
            }

            /// <summary>An enchantment on the piece already in the slot: major and minor class
            /// sit in the quantity field, see UWArmourProtection.TryGetWearableEnchantment.
            /// </summary>
            public void Enchant(UWArmorItemMap.BodySlot slot, int major, int minor)
            {
                UWObject item = GetEquipped(slot);

                item.IsEnchanted = true;
                item.Quantity = (ushort)((major << 4) | minor);
            }

            public void Enchant(UWArmorItemMap.BodySlot slot, int id, int major, int minor)
            {
                Put(slot, id, UWPlayerCritterRow.MaxQuality);
                Enchant(slot, major, minor);
            }
        }

        /// <summary>FakeVitalsHost with a count of the Lore resets.</summary>
        private sealed class CountingVitalsHost : IUWVitalsHost
        {
            public int Resets;

            public int StatusPasses;

            public int Shakes;

            public int LastShakeLevel = -1;

            /// <summary>Counts what the vitals tell (their events) and hands them back.</summary>
            public UWPlayerVitals Watch(UWPlayerVitals vitals)
            {
                vitals.CombatShakeDue += level => { Shakes++; LastShakeLevel = level; };
                vitals.StatusPassDue += () => StatusPasses++;
                vitals.Skills.IdentificationReset += () => Resets++;

                return vitals;
            }

            public int DungeonLevelIndex => 0;

            public int PlayerTileX => -1;

            public int WornRegeneration => 0;

            public bool IsMoving => false;

            public float MovementFraction => 0f;

            public bool IsInMotionState { get; set; }

            /// <summary>The armour per body part a check sets (the damage pipeline).</summary>
            public int[] Armour = new int[4];

            public int GetArmourAt(int part) => part >= 0 && part < Armour.Length ? Armour[part] : 0;

            public int DamageTypeProof { get; set; }
        }
    }
}
