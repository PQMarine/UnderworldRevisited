namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF MAGIC WHERE THE GAMES PART (Docs/UW2-PLAN.md section 4.3, phase 0 step 2,
	/// 2026-10-28): the rule keeps its one flow (UWSpellCasting.CastRunes, player_cast) and asks the
	/// game's variant at these steps, from Underworld Exhumed's list of differences (docs/
	/// UW1-UW2-DIFFERENCES.md, "Casting from runes"). The numbers that differ - the check's bonus and
	/// factor, the pause's base - are rule set entries (UWRulesMagic), not variant methods.
	/// </summary>
	public interface IUWMagicVariant
	{
		/// <summary>The game's spell table (spells[]): the first game's 53, the second's 69.</summary>
		System.Collections.Generic.IReadOnlyList<UWRunicMagic.Spell> Spells { get; }

		/// <summary>A spell number that is no place in Spells but a packed class and minor (cast, SPELLS.C:59-72; the second
		/// game: bits 6-7 set, class 12 + (number >> 6), minor number &amp; 0x3F - classes 13 and 14 from one byte; the first
		/// game has none, a number past its table does nothing). False when the number is a place in the table.</summary>
		bool TryUnpackSpell(int piSpell, out UWRunicMagic.Spell pOSpell);

		/// <summary>The spells of a circle (UW1: 6, RUNES.C:242; UW2: 8, RUNES.C:227).</summary>
		int SpellsPerCircle { get; }

		/// <summary>fail_spell's first string in our block 1: not experienced, no mana, the incantation failed,
		/// not successful, and the backfire's after them.</summary>
		int FailStringBase { get; }

		/// <summary>"You are healed." in our block 1, -1 for none (UW1).</summary>
		int HealedString { get; }

		/// <summary>Whether the spell's class runs in this game yet (UW2 plan phase 4, list item 3).</summary>
		bool IsBuilt(UWRunicMagic.Spell pOSpell);

		/// <summary>The sound of a cast that took (UW1: 0x10; UW2: by the class, RUNES.C:255).</summary>
		void PlayCastSound(IUWSpellHost pIHost, UWRunicMagic.Spell pOSpell);

		/// <summary>Whether the player may begin a rune cast at all (UW2: not while paralysed, RUNES.C:174).</summary>
		bool MayCast(IUWSpellHost pIHost);

		/// <summary>Whether a spell of this circle may be cast where the player is (UW2: above circle
		/// 3 not in Britannia, RUNES.C:232); the place where no magic works at all is the world's
		/// (IUWSpellHost.IsMagicBlocked).</summary>
		bool MayCastHere(IUWSpellHost pIHost, int piCircle);

		/// <summary>Whether a spell's mana is paid when it is released rather than at the cast (UW1:
		/// a projectile, release_missile; UW2: a projectile or a spell aimed at one target, RUNES.C:249).</summary>
		bool PaysOnRelease(UWRunicMagic.Spell pOSpell);

		/// <summary>The object a class 5 spell launches, by its effect minor, or -1 (UW1: four, release_missile's
		/// 7, 5, 4, 6 plus 0x10; UW2: six, the same and the homing dart and the snowball, SPELLS.C:248).</summary>
		int GetProjectileId(int piEffectMinor);

		/// <summary>Whether the player's class 7 spell waits for a clicked target (UW2: nail_1area's target mode; UW1: ours
		/// casts it in an area ahead, UWAreaSpellRules.CastTargetSpellInArea, since 2026-09-23).</summary>
		bool TargetsByClick { get; }

		/// <summary>A cast tried before the pause since the last one is over (UW1: a sound; UW2: a
		/// sound and string 0xB, RUNES.C:183).</summary>
		void TooSoon(IUWSpellHost pIHost);

		/// <summary>The game's own rule for a spell's class, asked by UWSpellCasting.ApplyEffect before the shared
		/// ones (UW1: none; UW2: classes 11 and 13, whose minors are its own, and Iron Flesh's glaze before the
		/// lasting spell). True when the game handled the class; pbTook then says whether the spell took. piMinor
		/// is the effect minor (the low six bits).</summary>
		bool TryApplyOwn(UWRunicMagic.Spell pOSpell, int piMinor, IUWSpellHost pIHost, out bool pbTook);

		// ------------------------------------------------- Class 11's shared spells (UWMiscSpellRules; cleanup plan 2 phase B
		// step 11, cluster 2, 2026-11-29: the two games' line copies became one rule asking these)

		/// <summary>Tremor: the thing a struck square drops, rolled as the game rolls it (UW1: one of the three boulders; UW2
		/// the same, in the Void a thing by the floor's texture slot, VoidThing); -1 for none - the square still counts.</summary>
		int TremorThing(UWLevel pOLevel, UWTile pOTile);

		/// <summary>Gate Travel: the level of the moonstone the spell goes to, 1-based, 0 for none (UW1: the story's
		/// MoonstoneLevel; UW2: the record's first place).</summary>
		int GateTravelLevel(IUWSpellHost pIHost);

		/// <summary>"The moonstone is not available." in our block 1.</summary>
		int NoMoonstoneString { get; }

		/// <summary>Gate Travel's move onto the stone's square of that level (UW1: recorded without the room test; UW2: the player moved).</summary>
		void GateTravelTo(IUWSpellHost pIHost, int piLevel, UWObject pOStone);

		/// <summary>Armageddon's own step before the world's (UW1: a level to be on, the runes of the player data); false:
		/// nothing happens.</summary>
		bool BeforeArmageddon(IUWSpellHost pIHost);

		/// <summary>Armageddon's own step after the world's (UW2: the rune bag and the record's bit).</summary>
		void AfterArmageddon(IUWSpellHost pIHost);

		/// <summary>Whether a spell that took is one the character knows from then on (UWKnowledge, GitHub issue 19; the
		/// first game's help only; per-game ifs I1, 2026-12-16).</summary>
		bool CastSpellsLearned { get; }
	}
}
