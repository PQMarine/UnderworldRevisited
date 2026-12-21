namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S MAGIC STEPS (phase 0 step 2, 2026-10-28): what UWSpellCasting.CastRunes did
	/// at these steps until then, moved here unchanged (player_cast and release_missile of UW.EXE).
	/// </summary>
	public sealed class UWMagicVariantUw1 : IUWMagicVariant
	{
		public System.Collections.Generic.IReadOnlyList<UWRunicMagic.Spell> Spells => UWRunicMagic.FirstGameSpells;

		public bool TryUnpackSpell(int piSpell, out UWRunicMagic.Spell pOSpell)
		{
			pOSpell = default;

			return false;
		}

		public int SpellsPerCircle => 6;

		public int FailStringBase => 211;

		public int HealedString => -1;

		public bool IsBuilt(UWRunicMagic.Spell pOSpell)
		{
			return true;
		}

		public void PlayCastSound(IUWSpellHost pIHost, UWRunicMagic.Spell pOSpell)
		{
			pIHost.PlaySpellSound();
		}

		/// <summary>The first game lets a paralysed player cast.</summary>
		public bool MayCast(IUWSpellHost pIHost)
		{
			return true;
		}

		/// <summary>The first game knows no circle limit by place; level 9's no-magic is the world's.</summary>
		public bool MayCastHere(IUWSpellHost pIHost, int piCircle)
		{
			return true;
		}

		/// <summary>A projectile pays when it is released (release_missile keeps the cost and
		/// subtracts it only once the missile found room; the rule's home is UWSpellCasting).</summary>
		public bool PaysOnRelease(UWRunicMagic.Spell pOSpell)
		{
			return pOSpell.MajorClass == UWSpellCasting.ProjectileMajorClass;
		}

		public int GetProjectileId(int piEffectMinor)
		{
			return UWRunicMagic.GetProjectileId(piEffectMinor);
		}

		public bool TargetsByClick => false;

		/// <summary>Too soon: the sound alone.</summary>
		public void TooSoon(IUWSpellHost pIHost)
		{
			pIHost.World.Presentation.PlaySoundAtPlayer(UWSpellCasting.TooSoonSound);
		}

		/// <summary>Every class is the shared rule's.</summary>
		public bool TryApplyOwn(UWRunicMagic.Spell pOSpell, int piMinor, IUWSpellHost pIHost, out bool pbTook)
		{
			pbTook = false;

			return false;
		}

		/// <summary>One of the three boulders from 0x154 (MajorSpellClassB case 9, QuakeSpell).</summary>
		public int TremorThing(UWLevel pOLevel, UWTile pOTile)
		{
			return UWObjectIds.LargeBoulderB + UWRandom.Next(UWMiscSpellRules.BoulderKinds);
		}

		/// <summary>The story's moonstone level (UWGameFlags.MoonstoneLevel, kept by UWMoonstoneRules).</summary>
		public int GateTravelLevel(IUWSpellHost pIHost)
		{
			return UWGameFlags.MoonstoneLevel;
		}

		/// <summary>The reference's 0x111, ours 274.</summary>
		public int NoMoonstoneString => 274;

		public void GateTravelTo(IUWSpellHost pIHost, int piLevel, UWObject pOStone)
		{
			// Recorded, made at the next frame's start (SPELLS.C case 10: do_teleport and editchng(0x7FFE); new_player_pos with
			// do_mstone moves): the rest of the frame runs on the old place, as after a teleport trap (E4b-7).
			pIHost.World.Travel(new UWTravelTarget { Level = piLevel, TileX = pOStone.TileX, TileY = pOStone.TileY, Fade = true, NoRoomTest = true });
		}

		/// <summary>A level to be on; the rune bag of the player data cleared.</summary>
		public bool BeforeArmageddon(IUWSpellHost pIHost)
		{
			if (UWSpellCasting.LevelOf(pIHost) == null)
				return false;

			if (pIHost.Data != null && pIHost.Data.Session.PlayerState.Record.CharacterUw1 != null)
				pIHost.Data.Session.PlayerState.Record.CharacterUw1.ClearRunes();

			return true;
		}

		/// <summary>MajorSpellClassB clears the silver tree nibble along with the objects; the record's bit (player.h
		/// armageddon) is set, as the second game's - the level loader kept a flag of its own until cleanup plan 2 G-f4a, which
		/// a load forgot. In UWLevelLoader.ApplyArmageddon behind a game test until per-game ifs I2, 2026-12-17.</summary>
		public void AfterArmageddon(IUWSpellHost pIHost)
		{
			UWSilverTreeRules.TreeLevel = 0;

			if (pIHost != null && pIHost.Data != null)
				UWPlayerRecord.SetArmageddon(pIHost.Data.Session.PlayerState.Record.FileUw1);
		}

		public bool CastSpellsLearned => true;
	}
}
