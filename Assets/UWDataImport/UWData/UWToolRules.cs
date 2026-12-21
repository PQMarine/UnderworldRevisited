using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// A GAME'S LINES AND WAYS FOR THE OIL FLASK AND THE ROCK HAMMER (twins Z4, 2026-12-16): string block 1 in our numbering,
	/// and the three things the two originals do differently (uw1 and uw2 obj/USEITEMS.C, UseOilOn and UseRockHammerOn).
	/// </summary>
	public sealed class UWToolRows
	{
		/// <summary>The first game's (its strings 0xB1-0xB9, 0x87, 0x84): the torch made of wood keeps the wood's
		/// quality, a stack is oiled whole, the pieces of a boulder are copies of its record and the boulder goes last.</summary>
		public static readonly UWToolRows Uw1 = new UWToolRows(UWStringIds.CannotUseOilMessage, 0xB2 + 1, 0xB5 + 1, -1, false,
			0x87 + 1, UWStringIds.NoEffectMessage, true);

		/// <summary>The second game's (its strings 0xC0-0xC8, 0x95, 0x92): the torch made of wood gets quality 0x28, one is
		/// taken off a stack onto the pointer before it changes, the pieces are new things and the boulder goes first.</summary>
		public static readonly UWToolRows Uw2 = new UWToolRows(0xC0 + 1, 0xC1 + 1, 0xC4 + 1, 0x28, true, 0x95 + 1, 0x92 + 1, false);

		public UWToolRows(int piCannotOil, int piLitLantern, int piWoodTorch, int piWoodTorchQuality, bool pbSplitsStack,
			int piRockBreaks, int piNoEffect, bool pbPiecesCopyBoulder)
		{
			CannotOilLine = piCannotOil;
			LitLanternLine = piLitLantern;
			WoodTorchLine = piWoodTorch;
			WoodTorchQuality = piWoodTorchQuality;
			SplitsStackForOil = pbSplitsStack;
			RockBreaksLine = piRockBreaks;
			NoEffectLine = piNoEffect;
			PiecesCopyBoulder = pbPiecesCopyBoulder;
		}

		/// <summary>"You cannot use oil on that."</summary>
		public int CannotOilLine { get; }

		/// <summary>The lantern's first line (lit); refuelled one after, full two after, the torch's four after each.</summary>
		public int LitLanternLine { get; }

		/// <summary>"Dousing a cloth with oil and applying it to the wood, you make a torch."</summary>
		public int WoodTorchLine { get; }

		/// <summary>The quality of a torch made of wood, -1 to keep the wood's.</summary>
		public int WoodTorchQuality { get; }

		/// <summary>One is taken off a stack onto the pointer before it is oiled (InvRemoveOneObject).</summary>
		public bool SplitsStackForOil { get; }

		/// <summary>"The rock breaks into smaller pieces."</summary>
		public int RockBreaksLine { get; }

		/// <summary>"It seems to have no effect."</summary>
		public int NoEffectLine { get; }

		/// <summary>The pieces copy the boulder's record and the boulder goes after them (the first game); else the pieces
		/// are new things and the boulder goes first.</summary>
		public bool PiecesCopyBoulder { get; }
	}

	/// <summary>
	/// THE OIL FLASK AND THE ROCK HAMMER, ONE RULE FOR BOTH GAMES (twins Z4, 2026-12-16; until then UWItemApplications'
	/// ApplyOil and BreakRock and UWToolRulesUw2's Oil and BreakRock). Both originals' UseOilOn and UseRockHammerOn are the
	/// same routine; what differs is UWToolRows'.
	///
	///   - THE OIL FLASK on a carried thing: a piece of wood (0xCC, 0xCD) becomes a torch; an unlit lantern or torch takes
	///     0x20 more quality up to 0x3F, or says it is full and keeps the flask; a lit lantern or torch says so and keeps
	///     it; anything else "You cannot use oil on that." The torch's lines are four after the lantern's. The flask is
	///     used up when it changed something. (Ours sent a lit candle or taper to the lit torch's line until twins Z4; both
	///     originals name only the lit lantern and the lit torch.)
	///   - THE ROCK HAMMER on a boulder in the world: rand(0..1) + (0x155 - id) + 1 pieces, each one or two sizes smaller,
	///     one below the small boulder a pile of 3 to 8 sling stones, put down 6 eighths around the boulder's spot; anything
	///     else "It seems to have no effect." The two coin rolls are rand() * 2 / 0x8000, as both originals draw them
	///     (ours took rand() % 2 until twins Z4: the same draw read another way).
	/// </summary>
	public static class UWToolRules
	{
		/// <summary>The torch's lines are four after the lantern's.</summary>
		public const int TorchLines = 4;

		/// <summary>put_at's range for the pieces, in eighths of a tile.</summary>
		public const int PieceScatter = 6;

		/// <summary>A pile of sling stones holds 3 + rand() % 6.</summary>
		public const int SlingStoneMinimum = 3;

		public const int SlingStoneSpread = 6;

		public struct OilResult
		{
			/// <summary>The line (our numbering).</summary>
			public int Message;

			/// <summary>The thing changes (one is taken off a stack first where the game does that).</summary>
			public bool Changes;

			/// <summary>The id it gets (its own when only the quality changes).</summary>
			public int NewId;

			/// <summary>The quality it gets, -1 to keep its own.</summary>
			public int NewQuality;

			/// <summary>The flask is used up.</summary>
			public bool FlaskUsed;
		}

		/// <summary>UseOilOn on a carried thing of this id and quality.</summary>
		public static OilResult Oil(int piId, int piQuality, UWToolRows pORows)
		{
			int liLantern = UWObjectMechanics.LanternObjectId;
			int liTorch = UWObjectMechanics.TorchObjectId;
			int liLit = UWObjectMechanics.LitLightOffset;
			int liOff = piId == liLantern || piId == liLantern + liLit ? 0 : TorchLines;

			if (piId >= UWObjectMechanics.FirstWoodObjectId && piId <= UWObjectMechanics.LastWoodObjectId)
				return new OilResult { Message = pORows.WoodTorchLine, Changes = true, NewId = liTorch, NewQuality = pORows.WoodTorchQuality, FlaskUsed = true };

			if (piId == liLantern || piId == liTorch)
			{
				if (piQuality >= UWObjectMechanics.FullLightQuality)
					return new OilResult { Message = pORows.LitLanternLine + liOff + 2, NewQuality = -1 };

				int liFilled = piQuality + UWRules.Current.Lights.OilFlaskFill;

				return new OilResult
				{
					Message = pORows.LitLanternLine + liOff + 1,
					Changes = true,
					NewId = piId,
					NewQuality = Math.Min(liFilled, UWObjectMechanics.FullLightQuality),
					FlaskUsed = true
				};
			}

			if (piId == liLantern + liLit || piId == liTorch + liLit)
				return new OilResult { Message = pORows.LitLanternLine + liOff, NewQuality = -1 };

			return new OilResult { Message = pORows.CannotOilLine, NewQuality = -1 };
		}

		/// <summary>
		/// The oil flask on a carried thing, carried out: one off a stack onto the free pointer first where the game does
		/// that, the line, the flask used up (pfUseUp), the thing changed and the pack told. pfSay takes a line of string
		/// block 1 (our numbering).
		/// </summary>
		public static void ApplyOil(UWObject pOFlask, UWObject pOTarget, UWToolRows pORows, UWTextures pOTextures,
			UWInventoryModel pOInventory, Action<UWObject> pfUseUp, Action<int> pfSay)
		{
			if (pOTarget == null || pOInventory == null)
				return;

			OilResult lOResult = Oil(pOTarget.ID, pOTarget.Quality, pORows);
			UWObject lOChanged = pOTarget;

			if (lOResult.Changes && pORows.SplitsStackForOil && UWStackRules.IsStack(pOTarget) && pOInventory.CursorItem == null)
			{
				lOChanged = pOTarget.CloneWithQuantity(1);
				UWStackRules.TryTakeOne(pOTarget);
				pOInventory.PickUpToCursor(lOChanged);
			}

			pfSay(lOResult.Message);

			if (lOResult.FlaskUsed)
				pfUseUp(pOFlask);

			if (!lOResult.Changes)
				return;

			if (lOResult.NewId != lOChanged.ID)
				UWObjectMechanics.SetObjectId(lOChanged, lOResult.NewId, pOTextures);

			if (lOResult.NewQuality >= 0)
				lOChanged.Quality = (ushort)lOResult.NewQuality;

			pOInventory.NotifyChanged();
		}

		/// <summary>One piece of a broken boulder: its id, and the count of a sling stone pile (0 for none).</summary>
		public struct RockPiece
		{
			public int ObjectId;

			public int Quantity;
		}

		/// <summary>UseRockHammerOn on a thing of this id in the world: the pieces, none for no boulder (then pbBroken false).
		/// The small boulder may break into nothing.</summary>
		public static List<RockPiece> BreakRock(int piId, out bool pbBroken)
		{
			List<RockPiece> lOPieces = new List<RockPiece>();

			pbBroken = UWObjectIds.IsBoulder(piId);

			if (!pbBroken)
				return lOPieces;

			for (int liCount = fCoin() + (UWObjectIds.MediumBoulder - piId) + 1; liCount > 0; liCount--)
			{
				int liPiece = piId + fCoin() + 1;

				lOPieces.Add(liPiece > UWObjectIds.SmallBoulder
					? new RockPiece { ObjectId = UWObjectMechanics.SlingStoneObjectId, Quantity = SlingStoneMinimum + UWRandom.Next(SlingStoneSpread) }
					: new RockPiece { ObjectId = liPiece });
			}

			return lOPieces;
		}

		/// <summary>rand() * 2 / 0x8000: 0 or 1 by the draw's high bit.</summary>
		private static int fCoin()
		{
			return (int)((long)UWRandom.Next(UWOriginalRandom.Range) * 2 / UWOriginalRandom.Range);
		}
	}
}
