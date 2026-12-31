#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF MAGIC WHERE THE GAMES PART: the rule keeps its one flow (UWSpellCasting.CastRunes, player_cast)
    /// and asks the game's variant at these steps, after Underworld Exhumed's list of differences
    /// ("Casting from runes"). The numbers that differ - the check's bonus and
    /// factor, the pause's base - are rule set entries (UWRulesMagic), not variant methods.
    /// </summary>
    public interface IUWMagicVariant
    {
        /// <summary>A spell number that is no place in Spells but a packed class and minor (cast, SPELLS.C:59-72; the second
        /// game: bits 6-7 set, class 12 + (number >> 6), minor number &amp; 0x3F - classes 13 and 14 from one byte; the first
        /// game has none, a number past its table does nothing). False when the number is a place in the table.</summary>
        bool TryUnpackSpell(int packedSpell, out UWRunicMagic.Spell spell);

        /// <summary>Whether the spell's class runs in this game yet (UW2 plan phase 4, list item 3).</summary>
        bool IsBuilt(UWRunicMagic.Spell spell);

        /// <summary>The sound of a cast that took (UW1: 0x10; UW2: by the class, RUNES.C:255).</summary>
        void PlayCastSound(IUWSpellHost host, UWRunicMagic.Spell spell);

        /// <summary>Whether the player may begin a rune cast at all (UW2: not while paralysed, RUNES.C:174).</summary>
        bool MayCast(IUWSpellHost host);

        /// <summary>Whether a spell of this circle may be cast where the player is (UW2: above circle
        /// 3 not in Britannia, RUNES.C:232); the place where no magic works at all is the world's
        /// (IUWSpellHost.IsMagicBlocked).</summary>
        bool MayCastHere(IUWSpellHost host, int circle);

        /// <summary>Whether a spell's mana is paid when it is released rather than at the cast (UW1:
        /// a projectile, release_missile; UW2: a projectile or a spell aimed at one target, RUNES.C:249).</summary>
        bool PaysOnRelease(UWRunicMagic.Spell spell);

        /// <summary>The object a class 5 spell launches, by its effect minor, or -1 (UW1: four, release_missile's
        /// 7, 5, 4, 6 plus 0x10; UW2: six, the same and the homing dart and the snowball, SPELLS.C:248).</summary>
        int GetProjectileId(int effectMinor);

        /// <summary>The picture of SPELLS.GR a lasting spell shows by its class and effect minor (parse_aspells), -1 for
        /// none.</summary>
        int SpellPicture(int majorClass, int effectMinor);

        /// <summary>A cast tried before the pause since the last one is over (UW1: a sound; UW2: a
        /// sound and string 0xB, RUNES.C:183).</summary>
        void TooSoon(IUWSpellHost host);

        /// <summary>The game's own rule for a spell's class, asked by UWSpellCasting.ApplyEffect before the shared
        /// ones (UW1: none; UW2: classes 11 and 13, whose minors are its own, and Iron Flesh's glaze before the
        /// lasting spell). True when the game handled the class; took then says whether the spell took. minor
        /// is the effect minor (the low six bits).</summary>
        bool TryApplyOwn(UWRunicMagic.Spell spell, int minor, IUWSpellHost host, out bool took);

        /// <summary>The waiting target spell on the thing the player clicked, in the world or carried (UW1: class 11 on a thing
        /// and class 7 on a creature, its mana paid at the cast; UW2: target_spells and obj_spells, the held mana paid when the
        /// handler took). target is null for a picture without a thing (a door's frame).</summary>
        void CastOnTarget(UWGameSession session, int minor, int major, int heldMana, IUWSpellHost? host, UWObject? target, bool carried);

        // ------------------------------------------------- Class 11's shared spells (UWMiscSpellRules): the two games' rule
        // asks these

        /// <summary>Tremor: the thing a struck square drops, rolled as the game rolls it (UW1: one of the three boulders; UW2
        /// the same, in the Void a thing by the floor's texture slot, VoidThing); -1 for none - the square still counts.</summary>
        int TremorThing(IUWSpellHost host, UWLevel level, UWTile tile);

        /// <summary>Gate Travel: the level of the moonstone the spell goes to, 1-based, 0 for none (UW1: the story's
        /// MoonstoneLevel; UW2: the record's first place).</summary>
        int GateTravelLevel(IUWSpellHost host);

        /// <summary>Gate Travel's move onto the stone's square of that level (UW1: recorded without the room test; UW2: the player moved).</summary>
        void GateTravelTo(IUWSpellHost host, int level, UWObject stone);

        /// <summary>Armageddon's own step before the world's (UW1: a level to be on, the runes of the record); false:
        /// nothing happens.</summary>
        bool BeforeArmageddon(IUWSpellHost host);

        /// <summary>Armageddon's own step after the world's (UW2: the rune bag and the record's bit).</summary>
        void AfterArmageddon(IUWSpellHost host);    }

    /// <summary>
    /// The magic facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWMagicVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWMagicFacts
    {
        public UWMagicFacts(System.Collections.Generic.IReadOnlyList<UWRunicMagic.Spell> spells, int spellsPerCircle, int failStringBase, int healedString, bool targetsByClick, int noMoonstoneString, bool castSpellsLearned, bool voidRefusesMagic, int noRoomToReleaseString)
        {
            Spells = spells;
            SpellsPerCircle = spellsPerCircle;
            FailStringBase = failStringBase;
            HealedString = healedString;
            TargetsByClick = targetsByClick;
            NoMoonstoneString = noMoonstoneString;
            CastSpellsLearned = castSpellsLearned;
            VoidRefusesMagic = voidRefusesMagic;
            NoRoomToReleaseString = noRoomToReleaseString;
        }

        /// <summary>The game's spell table (spells[]): the first game's 53, the second's 69.</summary>
        public System.Collections.Generic.IReadOnlyList<UWRunicMagic.Spell> Spells { get; }

        /// <summary>The spells of a circle (UW1: 6, RUNES.C:242; UW2: 8, RUNES.C:227).</summary>
        public int SpellsPerCircle { get; }

        /// <summary>fail_spell's first string in our block 1: not experienced, no mana, the incantation failed,
        /// not successful, and the backfire's after them.</summary>
        public int FailStringBase { get; }

        /// <summary>"You are healed." in our block 1, -1 for none (UW1).</summary>
        public int HealedString { get; }

        /// <summary>Whether the player's class 7 spell waits for a clicked target (UW2: nail_1area's target mode; UW1: ours
        /// casts it in an area ahead, UWAreaSpellRules.CastTargetSpellInArea).</summary>
        public bool TargetsByClick { get; }

        /// <summary>"The moonstone is not available." in our block 1.</summary>
        public int NoMoonstoneString { get; }

        /// <summary>Whether a spell that took is one the character knows from then on (UWKnowledge, GitHub issue 19; the
        /// first game's help only).</summary>
        public bool CastSpellsLearned { get; }

        /// <summary>Whether no cast, the player's or a creature's, works in the Void level (UW1: PlayerLevel 9, SPELLS.C; UW2: the tile's bit
        /// alone, SPELLS.C:89).</summary>
        public bool VoidRefusesMagic { get; }

        /// <summary>"There is not enough room to release that spell." in our block 1 (release_missile).</summary>
        public int NoRoomToReleaseString { get; }
    }
}
