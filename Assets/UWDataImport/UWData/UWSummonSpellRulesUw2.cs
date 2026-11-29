using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S CLASS 8 (UW2 plan G1 part E): Create Food with its own line, Summon Demon, the runes of flame and
	/// stasis, the magic satellite. Until cleanup plan 2 phase B step 8 (2026-11-28) the second-game part of
	/// UWSummonSpellRules, whose placement helpers both games share (now internal there).
	/// </summary>
	public static class UWSummonSpellRulesUw2
	{
		/// <summary>The second game's "There is no room to create that." (block 1, 0x125 + 1).</summary>
		public const int NoRoomMessage = 0x125 + 1;

		private const int SummonDemonSpell = 5;

		private const int FlameRuneSpell = 2;

		private const int StasisRuneSpell = 3;

		private const int MagicSatelliteSpell = 6;

		/// <summary>The highest zpos (seven bits).</summary>
		private const int MaxZPos = 0x7F;

		/// <summary>creat_spell's demons[] (uw2 SPELLS2.C:46): an imp twice, a hordling, a despoiler, a destroyer.</summary>
		private static readonly int[] miDemons = { 0x4B, 0x4B, 0x5E, 0x64, 0x68 };

		/// <summary>Summon Demon's roll on top of Casting: rand() % 0x1E.</summary>
		public const int DemonRollRange = 0x1E;

		/// <summary>Summon Demon's step: (Casting + roll) / 12 picks the demon.</summary>
		private const int DemonStep = 12;

		/// <summary>
		/// THE SECOND GAME'S CLASS 8 (creat_spell, uw2 SPELLS2.C:471; UW2 plan G1 part E1, 2026-11-12): 1 Create Food,
		/// 5 Summon Demon so far - the runes of flame and stasis (2, 3) come with part E2, the magic satellite (6) with E3.
		/// Everything stands nine eighths ahead with the swerve of +-13 (the first game's summoning took twelve); with no
		/// room the player reads 0x125. do_spell's case 8 takes whatever happens, so the mana is paid. A creature's
		/// Summon Monster is the first game's.
		/// </summary>
		public static void Cast(int piMinorClass, IUWSpellHost pIHost)
		{
			if (pIHost == null || UWSpellCasting.LevelOf(pIHost) == null)
				return;

			if (pIHost.Cast.ByCreature)
			{
				// creat_spell's dist is nine for every summoning in the second game, a creature's too (uw2 combat/SPELLS2.C:487;
				// duplication audit K12, 2026-11-26 - it took the first game's twelve).
				if (piMinorClass == UWSummonSpellRules.SummonMonsterSpell)
					UWSummonSpellRules.SummonForCreature(pIHost, UWSummonSpellRules.PlacementDistance);

				return;
			}

			if (!pIHost.HasPlayer)
				return;

			switch (piMinorClass)
			{
				case UWSummonSpellRules.CreateFoodSpell:
					UWSummonSpellRules.CreateFood(pIHost, NoRoomMessage);

					break;

				case SummonDemonSpell:
					fSummonDemon(pIHost);

					break;

				case FlameRuneSpell:
					fPlaceRune(UWRuneRulesUw2.FlameRuneId, pIHost);

					break;

				case StasisRuneSpell:
					fPlaceRune(UWRuneRulesUw2.StasisRuneId, pIHost);

					break;

				case MagicSatelliteSpell:
					fLaunchSatellite(pIHost);

					break;
			}
		}

		/// <summary>
		/// Magic Satellite (creat_spell's case 6, part E3): the satellite nine eighths ahead along the swerved heading,
		/// where can_place takes it at the floor, then 0x12 above the floor, a quarter turn to one side of that heading at
		/// a speed of 15 to 29, the player as its source (UWSatelliteRulesUw2); else 0x125.
		/// </summary>
		private static void fLaunchSatellite(IUWSpellHost pIHost)
		{
			pIHost.World.Player.GetEyePosition(out float lfEyeX, out float lfEyeZ);

			float lfYaw = pIHost.World.Player.ViewYawDegrees + (UWRandom.Next(-UWSummonSpellRules.HeadingSpread, UWSummonSpellRules.HeadingSpread + 1) * 360f / 256f);

			if (!UWSummonSpellRules.SpotAlong(UWSummonSpellRules.PlacementDistance, lfEyeX, lfEyeZ, lfYaw, pIHost, out UWTilePos lOTile, out float lfAtX, out float lfAtZ))
			{
				pIHost.World.Presentation.AddGeneralMessage(NoRoomMessage);

				return;
			}

			UWTile lOFloor = UWSpellCasting.LevelOf(pIHost).GetTile(lOTile.X, lOTile.Y);
			int liFloorZ = lOFloor != null ? (lOFloor.FloorHeight >> 4) << 3 : 0;
			int liX8 = UWTileQueries.WorldToEighths(lfAtX);
			int liY8 = UWTileQueries.WorldToEighths(lfAtZ);

			if (!pIHost.World.CanPlace(UWSatelliteRulesUw2.ItemId, liX8, liY8, liFloorZ, true, UWSummonSpellRules.CreateRange))
			{
				pIHost.World.Presentation.AddGeneralMessage(NoRoomMessage);

				return;
			}

			int liHeading = UWSatelliteRulesUw2.StartHeading(UWHeadings.DegreesToHeadingByte(lfYaw), UWRandom.Next(UWOriginalRandom.Range));
			int liSpeed = UWSatelliteRulesUw2.SpeedBase + (UWRandom.Next(UWOriginalRandom.Range) % UWSatelliteRulesUw2.SpeedRange);

			pIHost.World.LaunchSatellite(liX8, liY8, UWSatelliteRulesUw2.StartZ(liFloorZ), liHeading, liSpeed, PlayerSource);
		}

		/// <summary>The player's mobile index, the satellite's source when he casts it (last_hit = Obj_MemTPtr(caster)).</summary>
		private const int PlayerSource = 1;

		/// <summary>
		/// Rune of Flame and Rune of Stasis (creat_spell's cases 2 and 3, part E2): the rune nine eighths ahead with the
		/// swerve, at the caster's height + 12 (not on the floor), where can_place takes it, quality 0x3F; else 0x125. What
		/// it does when a body runs into it is UWRuneRulesUw2's.
		/// </summary>
		private static void fPlaceRune(int piRuneId, IUWSpellHost pIHost)
		{
			pIHost.World.Player.GetEyePosition(out float lfEyeX, out float lfEyeZ);

			if (!UWSummonSpellRules.FindSpotFrom(UWSummonSpellRules.PlacementDistance, lfEyeX, lfEyeZ, pIHost.World.Player.ViewYawDegrees, pIHost,
				out UWTilePos lOTile, out float lfAtX, out float lfAtZ))
			{
				pIHost.World.Presentation.AddGeneralMessage(NoRoomMessage);

				return;
			}

			int liX8 = UWTileQueries.WorldToEighths(lfAtX);
			int liY8 = UWTileQueries.WorldToEighths(lfAtZ);
			int liZ = Math.Min(MaxZPos, pIHost.World.Player.FeetSpot.ZPos + UWRuneRulesUw2.PlacedAbove);

			if (!pIHost.World.CanPlace(piRuneId, liX8, liY8, liZ, true, UWSummonSpellRules.CreateRange))
			{
				pIHost.World.Presentation.AddGeneralMessage(NoRoomMessage);

				return;
			}

			UWObject lORune = UWObjectFactory.Create(piRuneId, pIHost.Data, UWObjectFactory.Unset, UWSummonSpellRules.ConjuredFoodQuality);

			if (lORune == null)
				return;

			lORune.XPos = (ushort)(liX8 & 7);
			lORune.YPos = (ushort)(liY8 & 7);
			lORune.ZPos = liZ;
			pIHost.World.Spawn(lORune, lOTile);
		}

		/// <summary>Which of the second game's class 8 minors run: Create Food and Summon Demon (part E1), the two runes
		/// (E2), the magic satellite (E3) - all but Summon Monster, which only a creature casts there.</summary>
		public static bool IsBuilt(int piMinorClass)
		{
			return piMinorClass == UWSummonSpellRules.CreateFoodSpell || piMinorClass == SummonDemonSpell || piMinorClass == FlameRuneSpell
				|| piMinorClass == StasisRuneSpell || piMinorClass == MagicSatelliteSpell;
		}

		/// <summary>demons[(Casting + roll) / 12], roll 0 to 0x1D: Casting 0 gives an imp up to 23, Casting 30 a hordling
		/// at the least (the last index for anything past the table).</summary>
		public static int DemonOf(int piCasting, int piRoll)
		{
			int liAt = Math.Max(0, (piCasting + piRoll) / DemonStep);

			return miDemons[Math.Min(liAt, miDemons.Length - 1)];
		}

		/// <summary>
		/// Summon Demon: the demon of the caster's Casting where it fits, set up as any new creature and then, as
		/// creat_spell does for every summoning but the player's Summon Monster, HOSTILE - attitude 0, its target
		/// confirmed (byte 0x19 bit 0) and the player's tile as its destination. The player conjures his own enemy.
		/// </summary>
		private static void fSummonDemon(IUWSpellHost pIHost)
		{
			pIHost.World.Player.GetEyePosition(out float lfEyeX, out float lfEyeZ);

			int liId = DemonOf(pIHost.PlayerCastingSkill, UWRandom.Next(DemonRollRange));

			if (pIHost.Data == null || pIHost.Data.ObjectClassProperties == null
				|| !UWSummonSpellRules.FindSpotFrom(UWSummonSpellRules.PlacementDistance, lfEyeX, lfEyeZ, pIHost.World.Player.ViewYawDegrees, pIHost,
					out UWTilePos lOTile, out float lfAtX, out float lfAtZ)
				|| !UWSummonSpellRules.CanPlaceOnFloor(lOTile, lfAtX, lfAtZ, liId, pIHost))
			{
				pIHost.World.Presentation.AddGeneralMessage(NoRoomMessage);

				return;
			}

			UWCritterRecord lORecord = UWSummonSpellRules.CreateNewCreature(liId, lOTile, lfAtX, lfAtZ, pIHost, out UWNpc lONpc);

			if (lORecord == null)
				return;

			UWSpot lOPlayer = pIHost.World.Player.FloorSpot;
			UWTilePos lOPlayerTile = lOPlayer.IsOnMap ? lOPlayer.Tile : lOTile;

			lORecord.Attitude = UWNpc.AttitudeHostile;
			lORecord.TargetConfirmed = true;
			lORecord.DestinationX = lOPlayerTile.X;
			lORecord.DestinationY = lOPlayerTile.Y;

			pIHost.World.DropObjectAt(lONpc, lfAtX, lfAtZ);
		}
	}
}
