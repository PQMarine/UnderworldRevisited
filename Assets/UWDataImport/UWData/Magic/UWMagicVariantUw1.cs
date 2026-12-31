#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S MAGIC STEPS: the spell casting's steps that differ by game (player_cast and
    /// release_missile of UW.EXE).
    /// </summary>
    public sealed class UWMagicVariantUw1 : IUWMagicVariant
    {
        public bool TryUnpackSpell(int packedSpell, out UWRunicMagic.Spell spell)
        {
            spell = default;

            return false;
        }

        public bool IsBuilt(UWRunicMagic.Spell spell)
        {
            return true;
        }

        public void PlayCastSound(IUWSpellHost host, UWRunicMagic.Spell spell)
        {
            host.PlaySpellSound();
        }

        /// <summary>The first game lets a paralysed player cast.</summary>
        public bool MayCast(IUWSpellHost host)
        {
            return true;
        }

        /// <summary>The first game knows no circle limit by place; level 9's no-magic is the world's.</summary>
        public bool MayCastHere(IUWSpellHost host, int circle)
        {
            return true;
        }

        /// <summary>A projectile pays when it is released (release_missile keeps the cost and
        /// subtracts it only once the missile found room; the rule's home is UWSpellCasting).</summary>
        public bool PaysOnRelease(UWRunicMagic.Spell spell)
        {
            return spell.MajorClass == UWSpellCasting.ProjectileMajorClass;
        }

        public int GetProjectileId(int effectMinor)
        {
            return UWRunicMagic.GetProjectileId(effectMinor);
        }

        public int SpellPicture(int majorClass, int effectMinor)
        {
            int icon = UWRunicMagic.GetIconIndex(majorClass, effectMinor);

            return icon < UWRunicMagic.NoIcon ? icon : -1;
        }

        /// <summary>Too soon: the sound alone.</summary>
        public void TooSoon(IUWSpellHost host)
        {
            host.World.Presentation.PlaySoundAtPlayer(UWSpellCasting.TooSoonSound);
        }

        /// <summary>Every class is the shared rule's.</summary>
        public bool TryApplyOwn(UWRunicMagic.Spell spell, int minor, IUWSpellHost host, out bool took)
        {
            took = false;

            return false;
        }

        /// <summary>
        /// Class 11 (UWMiscSpellRules.CastOnThing) on a thing in the world or carried; class 7 (UWTargetSpellRules) on a
        /// creature in the world, "The spell has no discernable effect." when it missed
        /// (UWStringIds.SpellNoEffectMessage). A carried thing takes class 11 alone: any other waiting spell
        /// is used up on it without a word.
        /// </summary>
        public void CastOnTarget(UWGameSession session, int minor, int major, int heldMana, IUWSpellHost? host, UWObject? target,
            bool carried)
        {
            if (major == UWMiscSpellRules.MajorClass)
                session.MiscSpellRules.CastOnThing(minor, target, carried);
            else if (!carried && CastOnCreature(minor, host, target) == UWTargetSpellRules.Result.Missed)
                session.Presentation.AddGeneralMessage(UWStringIds.SpellNoEffectMessage);
        }

        /// <summary>Class 7 on the clicked thing: a creature by its index through the world (UWTargetSpellRules.Cast);
        /// anything else is missed.</summary>
        private UWTargetSpellRules.Result CastOnCreature(int minor, IUWSpellHost? host, UWObject? creature)
        {
            IUWWorld? world = host?.World;

            if (creature == null || world == null || UWObjectIds.Major(creature.ID) != UWObjectIds.CreatureMajorClass)
                return UWTargetSpellRules.Result.Missed;

            return world.Creatures.CastTargetSpell(world.Creatures.IndexOf(creature), minor);
        }

        /// <summary>One of the three boulders from 0x154 (MajorSpellClassB case 9, QuakeSpell).</summary>
        public int TremorThing(IUWSpellHost host, UWLevel level, UWTile tile)
        {
            return UWObjectIds.LargeBoulderB + host.World.Session.Random.Next(UWMiscSpellRules.BoulderKinds);
        }

        /// <summary>The story's moonstone level (UWStoryFlags.MoonstoneLevel, kept by UWMoonstoneRules).</summary>
        public int GateTravelLevel(IUWSpellHost host)
        {
            return host.World.Session.Story.MoonstoneLevel;
        }

        /// <summary>The reference's 0x111, ours 274.</summary>

        public void GateTravelTo(IUWSpellHost host, int level, UWObject stone)
        {
            // Recorded, made at the next frame's start (SPELLS.C case 10: do_teleport and editchng(0x7FFE); new_player_pos with
            // do_mstone moves): the rest of the frame runs on the old place, as after a teleport trap.
            host.World.Travel(new UWTravelTarget { Level = level, TileX = stone.TileX, TileY = stone.TileY, Fade = true, NoRoomTest = true });
        }

        /// <summary>A level to be on; the record's rune bag and shelf cleared (clear_runes).</summary>
        public bool BeforeArmageddon(IUWSpellHost host)
        {
            if (host.World?.Level == null)
                return false;

            UWPlayerFile? player = host.Data?.Session.PlayerState.Record.FileUw1;

            player?.ClearRuneBag();
            player?.WriteShelf(null);

            return true;
        }

        /// <summary>MajorSpellClassB clears the silver tree nibble along with the objects; the record's bit (player.h
        /// armageddon) is set, as the second game's.</summary>
        public void AfterArmageddon(IUWSpellHost host)
        {
            host.World.Session.Story.SilverTreeLevel = 0;

            if (host.Data != null)
                host.Data.Session.PlayerState.Record.FileUw1?.SetArmageddon();
        }

        /// <summary>This game's UWMagicFacts.</summary>
        public static readonly UWMagicFacts Facts = new UWMagicFacts(
            spells: UWRunicMagic.FirstGameSpells,
            spellsPerCircle: 6,
            failStringBase: 211,
            healedString: -1,
            targetsByClick: false,
            noMoonstoneString: 274,
            castSpellsLearned: true,
            voidRefusesMagic: true,
            noRoomToReleaseString: 256);
    }
}
