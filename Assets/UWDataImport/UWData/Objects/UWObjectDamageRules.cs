#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// What damage does to an OBJECT that is not a creature.
    ///
    /// THE BLAST: DetonateProjectile_seg044_95A turns a stopped fireball (0x14) into the
    /// explosion 0x1C2 and a lightning bolt (0x15) into 0x1C5 (tables AB0/AB4) and then strikes
    /// every object in the list of the missile's tile, each with a roll of its own from the
    /// tables 9D3/9D5/9D7: 10d6 of type 0x0B for the fireball (the same as Flame Wind), 6d5 of
    /// type 3 for the lightning bolt (the same as Sheet Lightning). Nothing is spared - the
    /// creature the missile has just hit is in that list too, and so is the player, whom the
    /// game keeps in the list of his tile while playing. A creature and the player take it
    /// without armour, only the resistances count.
    ///
    /// THE WEAR: DamageObjectAndDoors_seg023_3E7 leaves an object alone when word 0 bit 13 is
    /// set (almost every trigger and trap carries it, see UWObject.DoorDirection) or its
    /// quality class (COMOBJ byte 6 bits 2-3) is 3; otherwise it halves the damage once per
    /// class and takes it off the quality. At 0 the object is destroyed.
    ///
    /// THE REMAINS: DamageObject_Debris_seg023_D6 (remove_object of DAMAGE.C) has four
    /// branches. A DOOR swings open and loses its locks and
    /// stays. A CHEST OR BARREL loses its lock, is used (UseCont, so its contents spill, see
    /// UWSpillRules) and becomes a pile of debris. A BAG (class 8) is asked the culling test
    /// with the range 10 (Obj_Elem_Fate, UWObjectLimitRules.CullingTest): spared, it is LEFT AS
    /// IT IS, worn to quality 0; otherwise it spills (DumpTheBag) and becomes debris. EVERYTHING
    /// ELSE loses its chain and becomes debris, 0xD5 or 0xD6 - and only here, with FIRE (type
    /// bit 8), a pile of debris that is struck again vanishes and any other object puts up the
    /// smoke (put_effect 8, 6d10) one time in four first. The object BECOMES the debris: the
    /// id changes, the quality stays at the 0 the wear left (DebrisQuality).
    /// </summary>
    public sealed class UWObjectDamageRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ObjectDamageRules).</summary>
        public UWObjectDamageRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The fireball and the lightning bolt, the two missiles that explode.</summary>
        public const int FireballObjectId = 0x14;

        public const int LightningBoltObjectId = 0x15;

        /// <summary>The second game's other fireball (item 0x1D; the first game has no object there): mts_doanim
        /// treats it as the first (uw2 EFFECT.C, from[] = 0x14, the lightning bolt, 0x1D).</summary>
        public const int SecondFireballObjectId = 0x1D;

        public const int FireBlastDiceCount = 10;

        public const int FireBlastDiceRange = 6;

        public const int LightningBlastDiceCount = 6;

        public const int LightningBlastDiceRange = 5;

        /// <summary>"a_pile of debris", the first of the two remains objects.</summary>
        public const int FirstDebrisObjectId = UWObjectIds.FirstDebris;

        public const int DebrisVariants = 2;

        /// <summary>"some_smoke", animation object 0x1C0 + 8.</summary>
        public const int SmokeObjectId = 0x1C8;

        /// <summary>The smoke's duration as the game hands it over, DiceRoll(6, 10).</summary>
        public const int SmokeDiceCount = 6;

        public const int SmokeDiceRange = 10;

        /// <summary>
        /// The animation table counts the duration down by what the frame loop hands it
        /// (the countdown seg044_6F9, fed by the frame loop): the PIT timer shifted right by 6, one unit per 64
        /// PIT ticks - four a second at the game's 256 (UWPlayerTick.PitTicksPerSecond), the same
        /// four a second as for the animated objects. The smoke thus stays 1.5 to
        /// 15 seconds, 8 on average.
        /// </summary>
        public const float AnimationTicksPerSecond = UWPlayerTick.PitTicksPerSecond / (float)AnimationPitTicks;

        /// <summary>One step of the animated objects in PIT ticks: update_animobj runs once per 0x40 units of time
        /// (check_physics).</summary>
        public const int AnimationPitTicks = 0x40;

        /// <summary>The quality class that takes no damage at all.</summary>
        public const int ImmuneQualityClass = 3;

        /// <summary>Containers are major class 0x08 of the object ids (0x80-0x8F).</summary>
        private const int ContainerIdClass = 0x08;

        /// <summary>The dice of the blast a missile sets off when it stops, or false for every
        /// missile that does not explode.</summary>
        public static bool TryGetBlast(int missileObjectId, out int diceCount, out int diceRange,
            out int damageType)
        {
            switch (missileObjectId)
            {
                case FireballObjectId:
                case SecondFireballObjectId:
                    diceCount = FireBlastDiceCount;
                    diceRange = FireBlastDiceRange;
                    damageType = UWDamageTypes.Fire;
                    return true;

                case LightningBoltObjectId:
                    diceCount = LightningBlastDiceCount;
                    diceRange = LightningBlastDiceRange;
                    damageType = UWDamageTypes.Magic;
                    return true;

                default:
                    diceCount = 0;
                    diceRange = 0;
                    damageType = UWDamageTypes.None;
                    return false;
            }
        }

        /// <summary>
        /// DAMAGE_OBJECT'S FIRST TEST (UnderworldExhumed combat/DAMAGE.C): an object whose word 0
        /// bit 13 is set (isProtected, UWObject.DoorDirection) or whose quality class is 3 takes
        /// nothing, whatever the blow. This is the one home of that condition: blasts reach the wall
        /// squares, where the traps and triggers lie, and every one of them carries the bit. Wear,
        /// UWHealth.IsIndestructible and the spawner's door and container health ask here.
        /// </summary>
        public bool IsProtected(UWObject item)
        {
            return item.DoorDirection && !(_session.Game.Facts.Combat.DoorsTakeDamage && UWObjectIds.IsDoor(item.ID));
        }

        public bool ShrugsOff(bool isProtected, int qualityClass)
        {
            return _session.Game.Combat.ShrugsOff(isProtected, qualityClass);
        }

        /// <summary>
        /// Wears an object down. The damage has already been scaled by the resistances; it is
        /// halved once per quality class and taken off the quality, which never drops below 0.
        /// Returns true when the object is destroyed by it.
        /// </summary>
        public bool Wear(int quality, int damage, int qualityClass, bool isProtected,
            out int newQuality)
        {
            newQuality = quality;

            if (ShrugsOff(isProtected, qualityClass))
                return false;

            int scaledDamage = damage >> qualityClass;

            if (scaledDamage <= 0)
                return false;

            newQuality = quality - scaledDamage;

            if (newQuality > 0)
                return false;

            newQuality = 0;

            return true;
        }

        /// <summary>
        /// THE CONDITION OF A THING WITH A BODY IS ITS QUALITY: damage_object (UnderworldExhumed combat/DAMAGE.C)
        /// takes every blow off the quality of a non-mobile object at once, a barrel's, a chest's or a bench's as a door's.
        /// The worn hit points are written back on every blow that lands, so a barrel or chest that was hit but not broken
        /// stays worn after a reload or a level change (the spawner makes the hit points from the quality). A thing of
        /// quality 0 starts with 1 hit point and keeps its 0 while nothing wears it.
        /// </summary>
        public static void KeepWear(UWObject data, int currentHealth, int initialHealth)
        {
            if (data != null && (data.Quality > 0 || currentHealth != initialHealth))
                data.Quality = (ushort)System.Math.Clamp(currentHealth, 0, UWObjectIds.MaxQuality);
        }

        public static bool IsDebris(int objectId)
        {
            return objectId >= FirstDebrisObjectId && objectId < FirstDebrisObjectId + DebrisVariants;
        }

        /// <summary>A bag, a box, a pouch: its contents land on the tile before it becomes
        /// debris.</summary>
        public static bool SpillsWhenDestroyed(int objectId)
        {
            return (objectId >> 4) == ContainerIdClass;
        }

        /// <summary>
        /// A chest (0x15D) or barrel (0x15B): remove_object loses one lock and USES it (UseCont),
        /// so its contents spill. The nightstand (0x15E), though it holds things too, falls into
        /// the last branch with everything else: its chain is freed and the contents are gone
        /// (UnderworldExhumed combat/DAMAGE.C).
        /// </summary>
        public static bool IsUsedWhenDestroyed(int objectId)
        {
            return objectId == UWObjectMechanics.ChestObjectId || objectId == UWObjectMechanics.BarrelObjectId;
        }

        public enum Remains
        {
            /// <summary>The object becomes a pile of debris.</summary>
            Debris,

            /// <summary>Smoke rises, then the object becomes a pile of debris.</summary>
            DebrisWithSmoke,

            /// <summary>A pile of debris that fire struck again: gone.</summary>
            Gone
        }

        /// <summary>What is left of a destroyed object. Rolls the smoke (RNG &amp; 3 == 0) only
        /// for fire.</summary>
        public Remains DecideRemains(int objectId, int damageType)
        {
            if ((damageType & UWDamageTypes.PlainFire) == 0)
                return Remains.Debris;

            if (IsDebris(objectId))
                return Remains.Gone;

            return (_session.Random.Next(0x8000) & 3) == 0 ? Remains.DebrisWithSmoke : Remains.Debris;
        }

        /// <summary>The debris a destroyed object becomes - the game's (IUWCombatVariant.RollDebris;
        /// the first game's 0xD5 or 0xD6).</summary>
        public int RollDebrisObjectId()
        {
            return _session.Game.Combat.RollDebris(_session);
        }

        /// <summary>The quality of a fresh pile of debris: the destroyed object keeps its
        /// quality when its id changes (remove_object's SET_ITEM), and damage_object has just
        /// worn that to 0. One value for the blast and the smashed container.</summary>
        public const int DebrisQuality = 0;

        /// <summary>
        /// THE SPELL A DESTROYED POTION OR SCROLL CARRIES INTO ITS DEBRIS (a known exploit of both
        /// games: throw an identified potion at a wall until it
        /// breaks and use the pile for ever). remove_object turns the thing itself into the pile
        /// (SET_ITEM: the id changes, every other field stays) and frees its chain only when it has no
        /// quantity bit (UnderworldExhumed uw1 combat/DAMAGE.C:143-153, uw2 :167-180). A potion or an
        /// enchanted scroll carries its spell in itself - the quantity bit, the enchanted bit, 512 plus
        /// the spell in the quantity field (UWObjectMechanics.FindSpellObject, case 3) - so the pile
        /// keeps it. UseObj ends every use in checkSpell, which casts it, and useNSpellCharges spends a
        /// charge only from a chained spell object (uw1 obj/USEITEMS.C:172-175, :1050-1075, :1287-1304):
        /// the pile casts the spell for ever, once per wand pause. A wand keeps its spell in its chain,
        /// which is freed - no wand pile casts.
        ///
        /// A DEVIATION, set by the Game option "Remove exploits of the original" (off by default, so the
        /// game plays as the original): the pile drops a spell it carries in itself and is a plain pile,
        /// its quantity the fresh pile's (DropCarriedSpell). Off (deviations.debrisLosesSpell false, the
        /// default, so the rule set's default is the option's): as the original.
        /// </summary>
        public const bool DebrisLosesSpellApplied = false;

        /// <summary>Whether the deviation of DebrisLosesSpellApplied holds now; without a rule set
        /// the original's branch.</summary>
        public bool DebrisLosesSpell => _session.Rules != null && _session.Rules.Deviations.DebrisLosesSpell;

        /// <summary>
        /// A FRESH PILE in place of a destroyed thing (UWThingDestruction: ours removes the thing and puts down
        /// a new pile): what SET_ITEM would have kept of the thing's quantity word and flags. Only for
        /// a thing with the quantity bit - without it remove_object frees the chain the word points
        /// at, and the pile's own fields stand. Then DropCarriedSpell. Without this a potion a
        /// fireball destroyed would lose its spell, which the original's does not.
        /// </summary>
        public void CarryIntoPile(UWObject from, UWObject pile, UWCommonObjectProperties? common)
        {
            if (pile == null)
                return;

            if (from.HasQuantity)
            {
                pile.HasQuantity = true;
                pile.Quantity = from.Quantity;
                pile.Flags = from.Flags;
            }

            DropCarriedSpell(pile, common);
        }

        /// <summary>Under the deviation (DebrisLosesSpellApplied): a pile that carries a spell in
        /// itself - the quantity bit and the enchanted bit - loses it and takes the fresh pile's
        /// quantity. Anything else stays.</summary>
        public void DropCarriedSpell(UWObject pile, UWCommonObjectProperties? common)
        {
            if (!DebrisLosesSpell || !pile.HasQuantity || !pile.IsEnchanted)
                return;

            int count = common != null ? common.NewQuantity(pile.ID) : 0;

            pile.IsEnchanted = false;
            pile.HasQuantity = count > 0;
            pile.Quantity = (ushort)count;
        }

        /// <summary>The range remove_object hands the culling test for a destroyed bag -
        /// Obj_Elem_Fate(10, obj), the liquids' ten.</summary>
        public const int BagCullingRangeArgument = UWLiquidCulling.RangeBase;

        /// <summary>
        /// Whether a destroyed bag, box or pouch is LEFT AS IT IS: remove_object asks the
        /// culling test (UWObjectLimitRules.CullingTest, range 10 plus 0 to 2) and leaves the
        /// bag alone, worn to quality 0 and with its contents, when the test spares it - a bag
        /// with word 0 bit 13, or valuable enough itself, or holding something that is. Only a
        /// bag the test condemns spills and becomes debris.
        /// </summary>
        public bool DestroyedBagIsSpared(UWObject bag, UWCommonObjectProperties? properties,
            System.Collections.Generic.List<UWObject?>? master)
        {
            return !UWObjectLimitRules.CullingTest(bag, BagCullingRangeArgument, properties, master,
                RandomDraw);
        }

        private int RandomDraw()
        {
            return _session.Random.Next(UWOriginalRandom.Range);
        }

        /// <summary>How long the smoke stays, in seconds - see AnimationTicksPerSecond.</summary>
        public float RollSmokeSeconds()
        {
            return _session.Random.RollDice(SmokeDiceCount, SmokeDiceRange) / AnimationTicksPerSecond;
        }
    }
}
