namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE ITEMS' RULES WHERE THE GAMES PART (Docs/UW2-PLAN.md section 4.3, phase 0
	/// step 2, 2026-10-28), from Underworld Exhumed's list of differences (docs/UW1-UW2-DIFFERENCES.md,
	/// "Items and objects"). What only the second game has (the key ring, the bed, owned containers
	/// angering their owners, the leftovers of eating, the dream plant, the second moonstone, a
	/// breaking pick) comes with its variant in phase 4; the containers' lists are each game's data.
	/// </summary>
	public interface IUWObjectVariant
	{
		/// <summary>Whether a light of this quality is used up and will not light (UW1: quality 0,
		/// USEITEMS.C:522; UW2: 1 or less, USEITEMS.C:620).</summary>
		bool LightUsedUp(int piQuality);

		/// <summary>The quality the look's condition word goes by (UW2: a light at 1 counts as 0, LOOK.C:84).</summary>
		int LookQuality(int piItemId, int piQuality);

		/// <summary>The last owner race the look names (UW1: 0x1B, LOOK.C:121; UW2: 0x1E, LOOK.C:114).</summary>
		int LastOwnerRace { get; }

		/// <summary>The word before a thing's name in our block 1, -1 for none (UW2's blackrock gems, do_mods).</summary>
		int NameWordString(UWObject pOItem);

		/// <summary>"You see nothing." in our block 1.</summary>
		int NothingToSeeString { get; }

		/// <summary>Whether the game has the eight talismans of the virtues with their own names (UWTalismans; UW1 only,
		/// LookAtTalisman_ovr122_CC3 - the second game's LookAt has no such call, and its ids are other things there).</summary>
		bool HasTalismans { get; }

		/// <summary>Whether the moving player gathers the glowing rocks he touches (UWGameTick.StepRockGather; UW1 only; twins
		/// Z1, 2026-12-16, a game test in the tick until then).</summary>
		bool GathersGlowingRocks { get; }

		/// <summary>The kind CritterLook names for a creature whose own name (block 4) is empty, in our block 1, -1 for none
		/// (UW1: none, LOOK.C; UW2: with goal 11 the string 0x115 plus its animation sequence, LOOK.C CritterLook - the
		/// Void's creatures: "an eyeball", "a bolt of lightning", ...).</summary>
		int NamelessCreatureKindString(UWNpc pONpc);

		/// <summary>The line after a spiked door's look in our block 1 (UW2's is empty, LOOK.C:451).</summary>
		int DoorSpikedString { get; }

		/// <summary>BonesLook's lead for one bone in our block 1, the pile's the next.</summary>
		int BonesLeadString { get; }

		/// <summary>The quality a burnt-out light is left with (UW1: 0, PLAYTIME.C:179; UW2: 1, PLAYTIME.C:205).</summary>
		int BurntOutQuality { get; }

		/// <summary>Whether two things of this kind never join into one stack, whatever their qualities (UW1: none; UW2: the
		/// storage crystal 0xA1, AddTogether in inv/INVPANEL.C:705 - its quality is the crystal's code, which the Bliy
		/// Skup Chamber and the crystal's reading go by, so a merge with the average of two codes broke Talorus's plot).</summary>
		bool NeverStacks(int piItemId);

		/// <summary>"That light is already used up." in our block 1.</summary>
		int LightUsedUpString { get; }

		/// <summary>"Your hands are full." in our block 1.</summary>
		int HandsFullString { get; }

		/// <summary>player_3dget's "That is too far away to take." in our block 1 (game_sprint(inrange + base), out of range;
		/// cleanup plan 2 E7b).</summary>
		int TooFarToTakeString { get; }

		/// <summary>player_3dget's "You cannot reach that." in our block 1 (in range, the terrain between).</summary>
		int CannotReachToTakeString { get; }

		/// <summary>EncumCheck's "That is too heavy for you to pick up." in our block 1.</summary>
		int TooHeavyToPickUpString { get; }

		/// <summary>Rolls which valuable a critter carries, as an offset from the first valuable
		/// (UW1: by the dungeon level, TREASURE.C:107; UW2: by the world, never type 1,
		/// TREASURE.C:103-106).</summary>
		int RollValuableType(int piDungeonLevel);

		/// <summary>The skill check of picking a lock of this height: the skill against three times the height in both
		/// games (UW1 USEITEMS.C:232, UW2 checkLock in OBJUSE.C; the second game's lockpick hands it Picklock plus 1,
		/// USEITEMS.C:535, its caller's business). The heights that refuse every pick are the same in both games.</summary>
		UWSkillCheck.ResultEnum PickRoll(int piPicklock, int piLockHeight);

		/// <summary>A player's pick of a locked lock of this height with this skill (phase B step 8, 2026-11-28; a pbSecondGame
		/// switch of UWLockRules.Unlock until then): Failed or Fumbled, null when it opens. UW1: the plain pick
		/// (UWLockRules.PlainPick); UW2: checkLock, the roll first on every lock.</summary>
		UWLockRules.Outcome? PickLock(int piSkill, int piDifficulty);

		/// <summary>Whether a spill frees the container's locks first (the second game's drop_link_chain; UWSpillRules.Partition;
		/// per-game ifs I1, 2026-12-16, UWSpillRules.LocksFreedOnSpill until then).</summary>
		bool LocksFreedOnSpill { get; }

		/// <summary>Whether DumpTheBag says "You empty the ..." when something came out and the player did the using (uw2
		/// obj/USEITEMS.C:816; the first game says nothing then, uw1 obj/USEITEMS.C:1198; UWSpillRules.AnnouncesEmptied).</summary>
		bool SaysEmptied { get; }

		/// <summary>Whether remove_object's chest or barrel with word 0 bit 13 only breaks, its contents gone with it (uw2
		/// combat/DAMAGE.C:104; the first game has no such test; UWSpillRules.DestroyedChestOnlyBreaks).</summary>
		bool MarkedChestOnlyBreaks { get; }

		/// <summary>Whether a thing marked invisible is built but hidden until a hack shows it (the second game's do_obj, 3d/DRAWOBJ.C:
		/// ID_INVIS - the switches in the walls, the book and the sword a puzzle brings out; UWLevelLoader; per-game ifs I2, 2026-12-17).</summary>
		bool HidesInvisibleThings { get; }
	}
}
