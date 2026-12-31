#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the spell rules (UWSpellCasting, UWMiscSpellRules, UWAreaSpellRules,
    /// UWSummonSpellRules, UWItemSpellRules) need from ONE CAST: who casts, the caster's numbers,
    /// the pending projectile and target cursors, the active spells and the spell icons - and the
    /// world as this cast sees it. The player's is UWPlayerCaster, one for the session; a creature's is
    /// UWCreatureSpellHost, built per cast by UWCritter.
    ///
    /// THE WORLD: the level, the player's tile and view, the messages, sounds, shake and effect
    /// pictures, the travel, the objects a spell makes, the creatures Detect Monsters finds and the
    /// targets of an area spell are IUWWorld's; World is the world with this cast's presentation (its
    /// lines go to the scroll the cast was given, silent without one). The caster is a value
    /// (UWCastContext), and the rule walks the squares' object lists for the area targets itself
    /// (UWAreaWalk).
    ///
    /// The target spells go onto a CLICKED creature or item through UWSessionCasting.CastOnTarget.
    /// </summary>
    public interface IUWSpellHost
    {
        /// <summary>The world with this cast's presentation; never null while a level is loaded
        /// (a cast without a level has none).</summary>
        IUWWorld World { get; }

        /// <summary>Who casts: the player, or the creature whose spell this is.</summary>
        UWCastContext Cast { get; }

        /// <summary>The data the caster was handed (kept as given, not the world's).</summary>
        DataImport? Data { get; }

        /// <summary>The void, or a tile with the no-magic bit under the caster
        /// (UWEndgameRules.IsMagicBlocked) - do_spell's one refusal, which UWSpellCasting.ApplyEffect
        /// asks for every caster.</summary>
        bool IsMagicBlocked { get; }

        // ------------------------------------------------- The caster

        /// <summary>The player casts and has a body: the effects that are his only (do_spell's
        /// who == ThePlayer) take place. False for a creature's cast.</summary>
        bool HasPlayer { get; }

        int PlayerLevel { get; }

        /// <summary>Mana in whole points, ROUNDED DOWN (the cost check) - the conversation's
        /// PlayerMana rounds to the nearest; two conventions on purpose.</summary>
        int PlayerMana { get; }

        int PlayerCastingSkill { get; }

        void SpendMana(int amount);

        /// <summary>The player can act: the second game's paralysis stops a cast (RUNES.C:174).</summary>
        bool CanAct { get; }

        /// <summary>The game's running time in PIT ticks, 256 a second (UWWorldScheduler.Now), for
        /// the pause between two casts: the original's game clock, which stands while the game
        /// holds (a conversation, a menu).</summary>
        long GameTicks { get; }

        void RestoreManaFromSpell(int minorClass);

        void Heal(int amount);

        void HealFully();

        /// <summary>False when all three effect slots are taken.</summary>
        bool TryAddActiveSpell(int majorClass, int minorClass, int stability);

        /// <summary>The small hop of Levitate and Fly (phys_bounce_up): on the ground the player
        /// gets a little upward speed.</summary>
        void BouncePlayerUp();

        /// <summary>Roaming Sight cast with no free slot: the view detaches all the same, with no
        /// active spell to end it (see UWRoamingSight).</summary>
        void BeginRoamingSightWithoutSpell();

        void CurePoison();

        /// <summary>The hallucination counter of the player to its maximum - see
        /// UWItemSpellRules.</summary>
        void StartHallucination();

        // ------------------------------------------------- Sounds and icons

        void PlaySpellSound();

        void PlaySpellFailureSound();

        /// <summary>The three spell icons in the HUD show the active effects anew.</summary>
        void RefreshSpellIcons();

        // ------------------------------------------------- Pending spells

        /// <summary>A projectile waits for the click that gives its direction. manaCost is paid only
        /// when it is released (0 for a wand or a trap). A creature's is released at once
        /// (do_spell: release_missile for any caster but the player).</summary>
        void BeginProjectileSpell(int projectileId, int damage, int speed, int manaCost);

        /// <summary>A spell of class 7 or 11 waits for the click that names its target.</summary>
        void BeginTargetSpell(int majorClass, int minorClass, int manaCost = 0);

        /// <summary>Sends the pending projectile off at once.</summary>
        void FirePendingSpell();

        // ------------------------------------------------- What goes through this cast's channel

        /// <summary>Armageddon: inventory, runes, rune shelf and the whole level are cleared,
        /// the character's status refreshed.</summary>
        void Armageddon();

        /// <summary>One action of the bullfrog puzzle, as its a_do traps fire it (mode 4 is the
        /// reset) - see UWItemSpellRules. The firing's messages go to this cast's channel.</summary>
        void FireBullfrog(int mode);

        /// <summary>Fires the look trigger of an object, as Reveal does it - with this cast's
        /// channel.</summary>
        bool FireLookTrigger(UWObject obj, int searchSkill);
    }

    /// <summary>
    /// WHO CASTS: the player, or a creature whose spell runs through the same code with it as the
    /// caster (UW.EXE does so). The blasts of the cast are charged to the caster: a creature's damage
    /// goes to that creature, so the victim's damage reaction turns on the caster and no kin alarm is
    /// raised as if the player had struck; the gargoyle eyes stay for the player's own hits. A value
    /// the cast carries.
    ///
    /// WHERE THE CREATURE STANDS AND LOOKS: its record's spot and 256-step heading, from which the
    /// rules measure the cast - gronk_area moves from the caster's square along its heading,
    /// creat_spell from its fine position (SPELLS.C) - and at which do_spell tests for magic.
    /// </summary>
    public readonly struct UWCastContext
    {
        /// <summary>Whether a creature casts.</summary>
        public readonly bool ByCreature;

        /// <summary>The casting creature's index in the level's mobile list; 0 for the player.</summary>
        public readonly int CreatureIndex;

        /// <summary>The casting creature's spot from its record (tile, eighths, zpos); Nowhere for
        /// the player, whose spot is his avatar's.</summary>
        public readonly UWSpot CasterSpot;

        /// <summary>The casting creature's heading, 0 to 255 (0 north, clockwise:
        /// UWNpc.FullFacing); 0 for the player, whose view is his avatar's.</summary>
        public readonly int CasterHeading;

        private UWCastContext(bool byCreature, int creatureIndex, UWSpot spot, int heading)
        {
            ByCreature = byCreature;
            CreatureIndex = creatureIndex;
            CasterSpot = spot;
            CasterHeading = heading;
        }

        /// <summary>The player casts (runes, a wand, a trap's spell for him).</summary>
        public static UWCastContext ThePlayer => new UWCastContext(false, 0, UWSpot.Nowhere, 0);

        /// <summary>A creature casts, standing on spot and looking along heading.</summary>
        public static UWCastContext Creature(int creatureIndex, UWSpot spot, int heading)
        {
            return new UWCastContext(true, creatureIndex, spot, heading & 0xFF);
        }

        /// <summary>Whom the cast's blasts are charged to: the creature's index, else the player's
        /// (UWCritterBrain.PlayerIndex).</summary>
        public int AttackerIndex => ByCreature ? CreatureIndex : UWCritterBrain.PlayerIndex;
    }
}
