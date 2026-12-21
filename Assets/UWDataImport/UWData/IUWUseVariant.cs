using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHERE THE TWO GAMES' USE IN THE WORLD PARTS (cleanup plan 2 G-f3e-2, 2026-12-20; D164 (a)): UseObj's dispatch is the
	/// same in both games (uw1 obj/USEITEMS.C:79, uw2 obj/OBJUSE.C:48, UWUseDispatch); its handlers' bodies differ - which
	/// thing of a class does what (UseMagic, UseUnique, UseRect's furniture and pictures), the lines, and how a wall control
	/// moves. Until this step each game's world use had its own copy in Unity (UWWorldUse, UWWorldViewUw2.fUseAt).
	/// </summary>
	public interface IUWUseVariant
	{
		/// <summary>player_3duse's "You are unable to use that from here." (block 1, the port's numbering).</summary>
		int UnableToUseString { get; }

		/// <summary>UseLight with how 0: "Lights may only be used if equipped."</summary>
		int LightsOnlyEquippedString { get; }

		/// <summary>UseMagic with how 0 (major 4, minor 2): what the thing does from the world.</summary>
		UWUseBranch Magic(int piObjectId);

		/// <summary>UseUnique with how 0 (major 4, minor 1).</summary>
		UWUseBranch Unique(int piObjectId);

		/// <summary>UseRect's minor 1, the furniture.</summary>
		UWUseBranch Furniture(UWObject pOThing);

		/// <summary>RectLook's "You see a bridge." (UW1 0xAB, UW2 0xBA; ours one higher).</summary>
		int BridgeString { get; }

		/// <summary>The slot of the level's texture list a bridge's flags name for its look (look_nothing(2, flags + 0x2F) in
		/// UW1: the floor textures from 48; flags + 0x3F in UW2: past TxmTerr's 64 entries into TxmID, the wall textures
		/// from 0).</summary>
		int BridgeTextureSlot(int piFlags);

		/// <summary>UseRect's minor 2 class 7: the second game's bed sleeps; the first game's is a picture like the others.</summary>
		bool BedSleeps { get; }

		/// <summary>The second game's UseRect counts a barrel or chest against its owner once more (player_did_bad).</summary>
		bool BarrelOwnerCounts { get; }

		/// <summary>Major 6 (MAJOR_TRAP): the second game's flam and tym runes (UseRune); the first game has none.</summary>
		bool IsRune(int piObjectId);

		/// <summary>Major 7 class 0xA: the first game's silver tree, taken back as a seed (using_punt, no tail after).</summary>
		bool IsSilverTree(int piObjectId);

		/// <summary>The second game's UseReag (major 3, minor 2): a potion used from the world does nothing and ends UseObj
		/// without its tail.</summary>
		bool SkipsTail(int piObjectId);

		/// <summary>The fountain a use of pOThing reaches (itself, or under the animation standing over it) and its line:
		/// the game's lines and whether it casts its spell; -1 when pOThing reaches no fountain.</summary>
		int FountainLine(UWObject pOThing, List<UWObject> pOMasterlist, out bool pbCast, out int piMajor, out int piMinor);

		/// <summary>A lever, a switch picture or a button moves (UseRect's minor 2 classes 1 and 2, minor 3). True when its
		/// use trigger has fired with it (the second game's UWUseRulesUw2.UseWallControl); false leaves it to the tail.</summary>
		bool MoveWallControl(UWObject pOThing, IUWUseScene pIScene);

		/// <summary>UseObj with how 1 for majors 3 and 4 and the minor 2 of major 2 (UWUseDispatch.ClassifyCarried): UseUtil,
		/// UseReag, UseUnique, UseMagic, UseBook, the second game's watch and crystal. pbTail cleared where the handler
		/// ends UseObj without it.</summary>
		UWCarriedBranch Carried(UWObject pOThing, ref bool pbTail);

		/// <summary>The game's body of a carried branch the session leaves to the game (food, the wand, the book, the map, the
		/// bedroll, the tools ...). False when nothing of its own happened.</summary>
		bool UseCarried(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWCarriedBranch peBranch);

		/// <summary>ObjectActor(target, 1, other): the waiting thing's second half on its target, in the world (in reach) or
		/// carried (G-f3e-3b; UWUseOn).</summary>
		void ActOn(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWObject pOTarget, bool pbCarried);
	}

	/// <summary>The first game's use in the world.</summary>
	public sealed class UWUseVariantUw1 : IUWUseVariant
	{
		/// <summary>String block 1: "Lights may only be used if equipped." (UseLight's 0x7B for a use from the world; per user on
		/// the original, 2026-09-19).</summary>
		public const int LightsOnlyEquipped = 0x7B + 1;

		/// <summary>player_3duse's 0xB9.</summary>
		public int UnableToUseString => UWReachRules.UnableToUseMessage;

		public int LightsOnlyEquippedString => LightsOnlyEquipped;

		/// <summary>The fountain casts, the glowing rock joins the carried one, the cauldron is empty (uw1 USEITEMS.C:860).</summary>
		public UWUseBranch Magic(int piObjectId)
		{
			switch (piObjectId)
			{
				case UWObjectMechanics.FountainObjectId:
					return UWUseBranch.Fountain;

				case UWGlowingRockRules.GlowingRockId:
					return UWUseBranch.GlowingRock;

				case UWObjectMechanics.CauldronObjectId:
					return UWUseBranch.Cauldron;

				default:
					return UWUseBranch.Nothing;
			}
		}

		/// <summary>Burning incense plays its vision and becomes debris (uw1 USEITEMS.C:470); the orb rock from the world
		/// strikes nothing, the exploding book and the stew wait for the pack.</summary>
		public UWUseBranch Unique(int piObjectId)
		{
			return piObjectId == UWItemUse.BurningIncenseObjectId ? UWUseBranch.Incense : UWUseBranch.Nothing;
		}

		public int BridgeString => 0xAB + 1;

		/// <summary>floor_IDs[flags - 2]: the level's floor textures from slot 48.</summary>
		public int BridgeTextureSlot(int piFlags)
		{
			return FirstFloorSlot + piFlags - UWSessionLook.FirstTexturedBridgeFlags;
		}

		/// <summary>The first of the level's ten floor textures in its texture list (UWLevel.TextureInfos).</summary>
		private const int FirstFloorSlot = 48;

		/// <summary>The shrine takes the mantra; a barrel or chest not marked as a quantity is a container (uw1
		/// USEITEMS.C:987).</summary>
		public UWUseBranch Furniture(UWObject pOThing)
		{
			if (pOThing.ID == UWShrineRules.ShrineObjectId)
				return UWUseBranch.Shrine;

			return UWUseDispatch.IsBarrelOrChest(pOThing) ? UWUseBranch.BarrelOrChest : UWUseBranch.Nothing;
		}

		public bool BedSleeps => false;

		public bool BarrelOwnerCounts => false;

		public bool IsRune(int piObjectId)
		{
			return false;
		}

		public bool IsSilverTree(int piObjectId)
		{
			return piObjectId == UWSilverTreeRules.TreeObjectId;
		}

		public bool SkipsTail(int piObjectId)
		{
			return false;
		}

		/// <summary>THE FOUNTAIN, Fountain_seg040_352B_1816 (read 2026-10-08; per user on the original: not every fountain
		/// heals - "The water refreshes you." and nothing else - and the one on level 1 not fully; until then every fountain
		/// healed fully): the fountain, or the one its water (0x1C9) links to by contents or next (seg040_352B_2A0); its
		/// enchantment (UWObjectMechanics.TryGetEnchantmentClass) is cast on the user as a spell trap casts, the healing
		/// class's minor class deciding how much, and only the healing class (the original's spell 4) says "The waters of
		/// the fountain renew your strength." (UWWorldUse.fUseFountain until G-f3e-2).</summary>
		public int FountainLine(UWObject pOThing, List<UWObject> pOMasterlist, out bool pbCast, out int piMajor, out int piMinor)
		{
			pbCast = false;
			piMajor = -1;
			piMinor = -1;

			UWObject lOFountain = pOThing != null && pOThing.ID == UWObjectMechanics.FountainWaterObjectId
				? fLinkedFountain(pOThing, pOMasterlist) : pOThing;

			if (pOThing == null || (pOThing.ID != UWObjectMechanics.FountainObjectId && pOThing.ID != UWObjectMechanics.FountainWaterObjectId))
				return -1;

			if (lOFountain != null && UWObjectMechanics.TryGetEnchantmentClass(lOFountain, pOMasterlist, out int liMajor, out int liMinor)
				&& liMajor >= 0)
			{
				pbCast = true;
				piMajor = liMajor;
				piMinor = liMinor;

				return liMajor == UWObjectMechanics.FountainHealMajorClass
					? UWObjectMechanics.FountainMessageIndex : UWObjectMechanics.FountainRefreshMessageIndex;
			}

			return UWObjectMechanics.FountainRefreshMessageIndex;
		}

		/// <summary>The fountain the water above it links to - its contents link, else the next one (seg040_352B_2A0).</summary>
		private static UWObject fLinkedFountain(UWObject pOWater, List<UWObject> pOMaster)
		{
			if (pOMaster == null)
				return null;

			int liContents = pOWater.HasQuantity ? 0 : pOWater.Quantity;

			foreach (int liAt in new[] { liContents, (int)pOWater.Link })
			{
				if (liAt > 0 && liAt < pOMaster.Count && pOMaster[liAt] != null && pOMaster[liAt].ID == UWObjectMechanics.FountainObjectId)
					return pOMaster[liAt];
			}

			return null;
		}

		/// <summary>The first game's button clicks (UWTrapRules.ClicksWhenUsed); its state moves with the use trigger in the
		/// tail (UWTrapRules' switch chain), as UWTriggerSystem.TryFireSwitch did.</summary>
		public bool MoveWallControl(UWObject pOThing, IUWUseScene pIScene)
		{
			if (UWTrapRules.ClicksWhenUsed(pOThing.ID))
				pIScene.PlaySoundAt(UWSoundEffectId.Lockpick, pOThing);

			return false;
		}

		// ------------------------------------------------- The carried use (G-f3e-3a)

		/// <summary>The skull to the pile of bones (0xC2-0xC6): UseUtil's bones wait for a target.</summary>
		private const int FirstBonesId = 0xC2;
		private const int LastBonesId = 0xC6;

		/// <summary>UseUtil's food: the dead rotworm and the two plants.</summary>
		private const int DeadRotwormId = 0xD9;
		private const int PlantCeId = 0xCE;
		private const int PlantCfId = 0xCF;

		/// <summary>UseMagic's mandolin, flute, rock hammer and oil flask.</summary>
		private const int MandolinId = 0x123;
		private const int FluteId = 0x124;
		private const int RockHammerId = 0x128;
		private const int OilFlaskId = 0x12D;

		/// <summary>uw1 obj/USEITEMS.C: UseUtil (bones, anvil, pole, the rotworm and plants eaten), the Key of Infinity (major 3
		/// minor 2), UseUnique (incense, the orb rock, Bronus' book, the stew), UseMagic (bedroll, instruments, leeches, the
		/// spike, the silver seed, the rock hammer, the fishing pole, the oil), UseBook (the map, else read).</summary>
		public UWCarriedBranch Carried(UWObject pOThing, ref bool pbTail)
		{
			int liId = pOThing.ID;

			switch (UWObjectIds.Major(liId) * 4 + UWObjectIds.Minor(liId))
			{
				// MAJOR_STUFF minor 0 and 1: UseUtil.
				case 12:
				case 13:
					if ((liId >= FirstBonesId && liId <= LastBonesId) || liId == UWObjectMechanics.AnvilObjectId || liId == UWObjectMechanics.PoleObjectId)
						return UWCarriedBranch.UseOn;

					return liId == DeadRotwormId || liId == PlantCeId || liId == PlantCfId ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

				case 14:
					return liId == UWObjectMechanics.KeyOfInfinityObjectId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

				// MAJOR_SPEC minor 1: UseUnique.
				case 17:
					if (liId == UWItemUse.BurningIncenseObjectId)
						return UWCarriedBranch.Incense;

					if (liId == UWObjectMechanics.OrbRockObjectId)
						return UWCarriedBranch.UseOn;

					if (liId == UWExplodingBook.BookObjectId)
						return UWCarriedBranch.ExplodingBook;

					return liId == UWObjectIds.RotwormStew ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

				// MAJOR_SPEC minor 2: UseMagic with how 1.
				case 18:
					switch (liId)
					{
						case UWItemUse.BedrollObjectId:
							return UWCarriedBranch.Bedroll;
						case MandolinId:
						case FluteId:
							return UWCarriedBranch.Instrument;
						case UWItemUse.LeechObjectId:
							return UWCarriedBranch.Leeches;
						case UWObjectMechanics.SpikeObjectId:
						case RockHammerId:
						case OilFlaskId:
							return UWCarriedBranch.UseOn;
						case UWItemUse.SilverSeedObjectId:
							return UWCarriedBranch.Seed;
						case UWItemUse.FishingPoleObjectId:
							return UWCarriedBranch.FishingPole;
						default:
							return UWCarriedBranch.Nothing;
					}

				// MAJOR_SPEC minor 3: UseBook.
				case 19:
					return liId == UWObjectMechanics.MapObjectId ? UWCarriedBranch.Map : UWCarriedBranch.Read;

				default:
					return UWCarriedBranch.Nothing;
			}
		}

		/// <summary>The first game's bodies are UWItemUse's (its row table through the seat's host): eat and drink, the wand's
		/// charge, the incense, Bronus' book, the bedroll, the instruments, the leeches, the seed, the fishing pole and an
		/// enchanted scroll; the map and a read through the seat.</summary>
		public bool UseCarried(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWCarriedBranch peBranch)
		{
			if (peBranch == UWCarriedBranch.Map)
			{
				pIScene.OpenMap();

				return true;
			}

			if (peBranch == UWCarriedBranch.Read && !UWItemUse.IsSpellScroll(pOThing))
				return pIScene.ReadBook(pOThing);

			IUWItemUseHost lIHost = pIScene.CarriedHost(pOThing);

			return lIHost != null && UWItemUse.TryUseImmediately(pOThing, pOSession.World.Data, pOSession.PlayerState.Vitals,
				pOSession.PlayerState.Inventory, lIHost);
		}

		/// <summary>The first game's second halves (UWUseOn.ActOnUw1).</summary>
		public void ActOn(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWObject pOTarget, bool pbCarried)
		{
			UWUseOn.ActOnUw1(pOSession, pIScene, pOThing, pOTarget, pbCarried);
		}
	}

	/// <summary>The second game's use in the world.</summary>
	public sealed class UWUseVariantUw2 : IUWUseVariant
	{
		/// <summary>player_3duse's 0xC8.</summary>
		public const int UnableToUseFromHere = 0xC8 + 1;

		/// <summary>UseLight's 0x89.</summary>
		public const int LightsEquipped = 0x89 + 1;

		public int UnableToUseString => UnableToUseFromHere;

		public int LightsOnlyEquippedString => LightsEquipped;

		/// <summary>The fountain alone (uw2 USEITEMS.C:984).</summary>
		public UWUseBranch Magic(int piObjectId)
		{
			return piObjectId == UWToolRulesUw2.Fountain ? UWUseBranch.Fountain : UWUseBranch.Nothing;
		}

		/// <summary>UseUnique does not ask how for the stoppered bottle and the horn (uw2 obj/USEITEMS.C:673): from the world
		/// as from the pack (cleanup plan 2 G-f3e-4a, a finding of G-f3e-2; nothing until then). The key gems ask for their
		/// target only from the pack, the plant is eaten only from it.</summary>
		public UWUseBranch Unique(int piObjectId)
		{
			return piObjectId == UWToolRulesUw2.StopperedBottle || piObjectId == UWToolRulesUw2.Horn ? UWUseBranch.Tool : UWUseBranch.Nothing;
		}

		public int BridgeString => 0xBA + 1;

		/// <summary>TxmID[flags - 2]: TABLE_NEXT past TxmTerr's 64 entries reads the wall textures (uw2 ui/INTERACT.C).</summary>
		public int BridgeTextureSlot(int piFlags)
		{
			return piFlags - UWSessionLook.FirstTexturedBridgeFlags;
		}

		/// <summary>A barrel or chest not marked as a quantity is a container (uw2 USEITEMS.C:916).</summary>
		public UWUseBranch Furniture(UWObject pOThing)
		{
			return UWUseDispatch.IsBarrelOrChest(pOThing) ? UWUseBranch.BarrelOrChest : UWUseBranch.Nothing;
		}

		public bool BedSleeps => true;

		public bool BarrelOwnerCounts => true;

		public bool IsRune(int piObjectId)
		{
			return UWRuneRulesUw2.IsRune(piObjectId);
		}

		public bool IsSilverTree(int piObjectId)
		{
			return false;
		}

		/// <summary>UseReag: the potions 0xE1 to 0xE7 return 0 (uw2 OBJUSE.C:257).</summary>
		public bool SkipsTail(int piObjectId)
		{
			return piObjectId >= 0xE1 && piObjectId <= 0xE7;
		}

		/// <summary>UseMagic's fountain (UWToolRulesUw2.FountainLine: dry at quality 0, the strength line for spell 4, else
		/// the refreshing water), the thing itself or the one next in the chain of the animation over it.</summary>
		public int FountainLine(UWObject pOThing, List<UWObject> pOMasterlist, out bool pbCast, out int piMajor, out int piMinor)
		{
			pbCast = false;
			piMajor = -1;
			piMinor = -1;

			UWObject lOFountain = fFountainOf(pOThing, pOMasterlist);

			if (lOFountain == null)
				return -1;

			return UWToolRulesUw2.FountainLine(lOFountain, pOMasterlist, out pbCast, out piMajor, out piMinor);
		}

		/// <summary>The fountain a use reaches: the fountain itself, or the one next in the chain of the animation standing
		/// over it (UseObj's MAJOR_ANIMOBJ class 9); null for anything else.</summary>
		private static UWObject fFountainOf(UWObject pOThing, List<UWObject> pOMasterlist)
		{
			if (pOThing == null)
				return null;

			if (pOThing.ID == UWToolRulesUw2.Fountain)
				return pOThing;

			if (!UWToolRulesUw2.IsFountainAnimation(pOThing.ID) || pOThing.Link == 0 || pOMasterlist == null)
				return null;

			UWObject lONext = pOThing.Link < pOMasterlist.Count ? pOMasterlist[pOThing.Link] : null;

			return lONext != null && lONext.ID == UWToolRulesUw2.Fountain ? lONext : null;
		}

		/// <summary>flip_switch or the lever's step, then its use trigger (UWUseRulesUw2.UseWallControl).</summary>
		public bool MoveWallControl(UWObject pOThing, IUWUseScene pIScene)
		{
			IUWTrapHosts lIHosts = pIScene.TrapHosts;

			return lIHosts != null && UWUseRulesUw2.UseWallControl(pOThing, lIHosts.IntoScroll(UWTrapRules.Setter.Player));
		}

		// ------------------------------------------------- The carried use (G-f3e-3a)

		private const int FirstBonesId = 0xC2;
		private const int LastBonesId = 0xC6;
		private const int PlantCeId = 0xCE;
		private const int PlantCfId = 0xCF;

		/// <summary>UseReag's potions (0xE1-0xE7): eaten from the pack, without the tail.</summary>
		private const int FirstPotionId = 0xE1;
		private const int LastPotionId = 0xE7;

		/// <summary>UseUnique's plant, eaten.</summary>
		private const int PlantUniqueId = 0x114;

		/// <summary>FIRST_BLACKROCK_GEM: from it on UseUnique's key gems wait for a target.</summary>
		private const int FirstBlackrockGemId = 0x118;

		/// <summary>UseBook does nothing for classes above 0xA.</summary>
		private const int LastBookClass = 0xA;

		/// <summary>The pocketwatch's class among major 2 minor 2.</summary>
		private const int WatchClass = 0xF;

		/// <summary>uw2 obj/USEITEMS.C and OBJUSE.C: UseUtil (bones, anvil, pole, the plants eaten), UseReag (the potions eaten
		/// without the tail), UseUnique (the bottle, the horn, the plant, the key gems), UseMagic (bedroll, instruments,
		/// leeches, the rock hammer, the fishing pole, the oil), UseBook (the map, the bit of a map, else read; nothing above
		/// class 0xA), the watch and the crystal.</summary>
		public UWCarriedBranch Carried(UWObject pOThing, ref bool pbTail)
		{
			int liId = pOThing.ID;

			switch (UWObjectIds.Major(liId) * 4 + UWObjectIds.Minor(liId))
			{
				case 10:
					if ((liId & 0xF) == WatchClass)
						return UWCarriedBranch.Watch;

					return liId == UWReadRulesUw2.StorageCrystal ? UWCarriedBranch.Crystal : UWCarriedBranch.Nothing;

				case 12:
				case 13:
					if ((liId >= FirstBonesId && liId <= LastBonesId) || liId == UWToolRulesUw2.Anvil || liId == UWToolRulesUw2.Pole)
						return UWCarriedBranch.UseOn;

					return liId == PlantCeId || liId == PlantCfId ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

				case 14:
					if (liId < FirstPotionId || liId > LastPotionId)
						return UWCarriedBranch.Nothing;

					pbTail = false;

					return UWCarriedBranch.Food;

				case 17:
					if (liId == UWToolRulesUw2.StopperedBottle)
						return UWCarriedBranch.Bottle;

					if (liId == UWToolRulesUw2.Horn)
						return UWCarriedBranch.Horn;

					if (liId == PlantUniqueId)
						return UWCarriedBranch.Food;

					return liId >= FirstBlackrockGemId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

				case 18:
					switch (liId)
					{
						case UWSleepRules.BedrollObjectId:
							return UWCarriedBranch.Bedroll;
						case UWToolRulesUw2.Mandolin:
						case UWToolRulesUw2.Flute:
							return UWCarriedBranch.Instrument;
						case UWToolRulesUw2.Leeches:
							return UWCarriedBranch.Leeches;
						case UWToolRulesUw2.RockHammer:
						case UWToolRulesUw2.OilFlask:
							return UWCarriedBranch.UseOn;
						case UWToolRulesUw2.FishingPole:
							return UWCarriedBranch.FishingPole;
						default:
							return UWCarriedBranch.Nothing;
					}

				case 19:
					if ((liId & 0xF) > LastBookClass)
						return UWCarriedBranch.Nothing;

					if (liId == UWReadRulesUw2.Map)
						return UWCarriedBranch.Map;

					return liId == UWReadRulesUw2.BitOfAMap ? UWCarriedBranch.MapScrap : UWCarriedBranch.Read;

				default:
					return UWCarriedBranch.Nothing;
			}
		}

		/// <summary>The second game's bodies (UWCarriedUseUw2); the bedroll and the tools through the seat.</summary>
		public bool UseCarried(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWCarriedBranch peBranch)
		{
			switch (peBranch)
			{
				case UWCarriedBranch.Food:
					UWCarriedUseUw2.EatCarried(pOSession, pIScene, pOThing);
					return true;

				case UWCarriedBranch.Wand:
					UWCarriedUseUw2.UseWand(pOSession, pIScene, pOThing);
					return true;

				case UWCarriedBranch.Read:
					UWCarriedUseUw2.Read(pOSession, pIScene, pOThing);
					return true;

				case UWCarriedBranch.Map:
					UWCarriedUseUw2.OpenMap(pIScene);
					return true;

				case UWCarriedBranch.MapScrap:
					UWCarriedUseUw2.UseMapScrap(pOSession, pIScene, pOThing);
					return true;

				case UWCarriedBranch.Watch:
					UWCarriedUseUw2.UseWatch(pOSession, pIScene);
					return true;

				case UWCarriedBranch.Crystal:
					UWCarriedUseUw2.UseCrystal(pOSession, pIScene, pOThing);
					return true;

				case UWCarriedBranch.Bedroll:
					pIScene.SleepInBedroll();
					return true;

				case UWCarriedBranch.Leeches:
				case UWCarriedBranch.Instrument:
				case UWCarriedBranch.FishingPole:
				case UWCarriedBranch.Bottle:
				case UWCarriedBranch.Horn:
					pIScene.UseTool(pOThing);
					return true;

				default:
					return false;
			}
		}

		/// <summary>The second game's second halves (UWUseOn.ActOnUw2).</summary>
		public void ActOn(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWObject pOTarget, bool pbCarried)
		{
			UWUseOn.ActOnUw2(pOSession, pIScene, pOThing, pOTarget, pbCarried);
		}
	}
}
