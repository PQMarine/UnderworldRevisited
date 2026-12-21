using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE GROUND UNDER THE PLAYER WHERE THE GAMES PART (cleanup plan 2 phase E2 step E9c, 2026-12-12): what
	/// UWSessionTerrain asked of the game with a branch of its own until then - where the swim counter starts, whether
	/// entering the water puts the weapon away, the load the swim check weighs, what a lava hit does besides its damage,
	/// make_noise's footstep speed, strokes and ice sounds (E9d) and whether the automap takes the level at all. The lava's damage and
	/// the drowning go through IUWWorld.Damage in both games (D49), the dragon skin boots are IUWMotionVariant.LavaSpares.
	/// </summary>
	public interface IUWTerrainVariant
	{
		/// <summary>Whether the record's swim counter is taken as it stands when the record is new to the session (UW1: only
		/// from a loaded save, a new character starts at 0; UW2: always).</summary>
		bool SwimCountFromRecord(UWPlayerStore pORecord);

		/// <summary>The load the swim check weighs against the Swimming skill, -1 when there is nothing to weigh (UW1: the
		/// carried weight * 32 / the carrying capacity, both in tenth-stones as the display computes them; UW2: the
		/// record's running weight * 32 / max_weight, as the original reads it, -1 without the record).</summary>
		int SwimLoad(UWSessionPlayer pOPlayer, IUWWorld pIWorld);

		/// <summary>What a lava hit does besides its damage; true when the scroll has a line for it (UW1: nothing; UW2: the
		/// djinn's oily mud bakes on at its step 3, xclock 3 to 4, UWPlayerRecordUw2.MudBakesString).</summary>
		bool AfterLavaHit(UWPlayerStore pORecord);

		/// <summary>make_noise's footstep needs a speed above this (UWPlayerNoiseRules; UW1: 0, the original's PN.speed != 0,
		/// uw1 motion/PLAYMOVE.C:467; UW2: 0x2F, uw2 motion/PLAYMOVE.C:476).</summary>
		int FootstepSpeed { get; }

		/// <summary>Whether make_noise strokes while swimming (UW1: no, its water's sound is the rushing loop; UW2: every
		/// 15th call, 0x1A).</summary>
		bool SwimStrokes { get; }

		/// <summary>Whether ice has footsteps of its own (UW1: no, plain floor 1 and 2 only; UW2: step_sfx's 0x2F, 0x30
		/// and 0x1D).</summary>
		bool IceFootsteps { get; }

		/// <summary>Whether the automap and the band's exploration run on this 0-based level (UW1: not in the Void, which
		/// keeps its map empty and counts no exploration, see UWExplorationRules; UW2: everywhere).</summary>
		bool MapsLevel(UWRules pORules, int piLevelIndex);

		/// <summary>Whether the view bobs in the water by the second game's rule (UWPlayerTerrain.fUpdateViewBobUw2); the first game
		/// sets the view's water line over the feet instead; per-game ifs I2, 2026-12-17.</summary>
		bool BobsViewInWater { get; }
	}

	/// <summary>The first game's ground.</summary>
	public sealed class UWTerrainVariantUw1 : IUWTerrainVariant
	{
		public bool SwimCountFromRecord(UWPlayerStore pORecord)
		{
			UWPlayerData lOCharacter = pORecord.CharacterUw1;

			return lOCharacter != null && lOCharacter.IsLoaded;
		}

		public int SwimLoad(UWSessionPlayer pOPlayer, IUWWorld pIWorld)
		{
			DataImport lOData = pIWorld != null ? pIWorld.Data : null;
			UWPlayerData lOCharacter = lOData != null ? pOPlayer.Record.CharacterUw1 : null;

			if (lOCharacter == null || lOCharacter.MaxWeight == 0)
				return 0;

			int liCarried = pOPlayer.Inventory != null ? pOPlayer.Inventory.GetCarriedTenthStones(lOData.CommonObjectProperties) : 0;

			return (Math.Max(0, liCarried) << 5) / lOCharacter.MaxWeight;
		}

		public bool AfterLavaHit(UWPlayerStore pORecord) => false;

		public int FootstepSpeed => 0;

		public bool SwimStrokes => false;

		public bool IceFootsteps => false;

		public bool MapsLevel(UWRules pORules, int piLevelIndex) => piLevelIndex != pORules.Levels.Void;

		public bool BobsViewInWater => false;
	}

	/// <summary>The second game's ground.</summary>
	public sealed class UWTerrainVariantUw2 : IUWTerrainVariant
	{
		public bool SwimCountFromRecord(UWPlayerStore pORecord) => true;

		public int SwimLoad(UWSessionPlayer pOPlayer, IUWWorld pIWorld)
		{
			UWPlayerFile lOFile = pOPlayer.Record.FileUw2;

			if (lOFile == null)
				return -1;

			int liMax = UWPlayerRecord.MaxWeight(lOFile);

			return liMax > 0 ? (UWPlayerRecordUw2.Weight(lOFile) << 5) / liMax : 0;
		}

		public bool AfterLavaHit(UWPlayerStore pORecord)
		{
			UWPlayerFile lOFile = pORecord.FileUw2;

			if (lOFile == null || UWPlayerRecordUw2.XClock(lOFile, UWPlayerRecordUw2.DjinnClock) != UWPlayerRecordUw2.DjinnMudOnStage)
				return false;

			UWPlayerRecordUw2.SetXClock(lOFile, UWPlayerRecordUw2.DjinnClock, UWPlayerRecordUw2.DjinnMudBakedStage);

			return true;
		}

		public int FootstepSpeed => 0x2F;

		public bool SwimStrokes => true;

		public bool IceFootsteps => true;

		public bool MapsLevel(UWRules pORules, int piLevelIndex) => true;

		public bool BobsViewInWater => true;
	}
}
