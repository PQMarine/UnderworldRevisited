namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S CARRIED BODIES (cleanup plan 2 G-f3e-3a, D167 (a)): what UseObj's handlers do with how 1 when the
	/// session's dispatch (UWSessionUse.UseCarried) reaches them - UseFood, UseWand, UseBook (the map, the bit of a map, the
	/// read and the enchanted scroll), UseWatch and UseCrystal (uw2 obj/USEITEMS.C, obj/OBJUSE.C). Moved from
	/// UWGameScreenUw2 (fEat, fEatCarried, fUseWand, fReadCarried, fUseMapScrap and the watch's and crystal's lines); the
	/// seat shows what they open and speaks their lines.
	/// </summary>
	public static class UWCarriedUseUw2
	{
		/// <summary>
		/// The clock nextSpellTime is measured on: the session's cast clock (UWThingSpellWait.Clock, cleanup plan 2 K11), the
		/// original's game_clock at 256 units a second, standing while the game is paused.
		/// </summary>
		public static int CastClock => (int)UWThingSpellWait.Clock;

		/// <summary>
		/// The meal (UseFood), into the record at once - the record is what comes back before the next tick; once eaten, the
		/// dream plant outside the Void dreams the Void next night (uw2 obj/USEITEMS.C:294; G6), then the spell in the meal or
		/// the potion with no wait before or after (nextSpellTime = 0), then its traps (G4, 2026-11-16). The use from the
		/// pack and the drop on the head both come here.
		/// </summary>
		public static UWEating.OutcomeEnum Eat(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOFood)
		{
			UWPlayerPolicyUw2 lOPlayer = UWPlayerPolicyUw2.Current;

			if (lOPlayer == null || lOPlayer.Vitals == null || pIScene == null)
				return UWEating.OutcomeEnum.NotFood;

			UWEating.OutcomeEnum leOutcome = UWFoodUw2.Eat(pOFood, pOSession.World.Data, lOPlayer.Vitals, pIScene.SayLine, pIScene.PassOut,
				piSound => pIScene.PlaySoundAt(piSound, null));

			lOPlayer.WriteToRecord();

			if (leOutcome != UWEating.OutcomeEnum.Eaten)
				return leOutcome;

			if (pOFood.ID == UWVoidRulesUw2.DreamPlantId)
				UWVoidRulesUw2.EatDreamPlant(UWPlayerStore.CurrentFileUw2, UWRandom.Next(UWOriginalRandom.Range));

			UWCarriedSpellRulesUw2.ClearWait();
			AfterCast(pOSession, pIScene, UWCarriedSpellRulesUw2.CheckSpell(pOFood, null, CastClock, pIScene.CastFromThing));
			UWCarriedSpellRulesUw2.ClearWait();
			pOSession.Use.CarriedTrap(pOFood);

			return leOutcome;
		}

		/// <summary>UseFood from the pack: a single piece turns into what is left of it where it lies; one off a stack leaves
		/// that on the pointer.</summary>
		public static void EatCarried(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOFood)
		{
			UWInventoryModel lOInventory = pOSession.PlayerState.Inventory;
			int liLeft = UWFoodUw2.LeftoverOf(pOFood.ID);

			if (Eat(pOSession, pIScene, pOFood) != UWEating.OutcomeEnum.Eaten || lOInventory == null)
				return;

			if (liLeft > 0 && !UWStackRules.IsStack(pOFood))
			{
				pOFood.ID = (ushort)liLeft;
				fRedraw(pOSession, pOFood);
				lOInventory.NotifyChanged();

				return;
			}

			if (UWStackRules.TryTakeOne(pOFood))
				lOInventory.NotifyChanged();
			else
				lOInventory.RemoveItem(pOFood);

			if (liLeft > 0 && lOInventory.CursorItem == null)
			{
				UWObject lOLeft = UWObjectFactory.Create(liLeft, pOSession.World.Data);

				fRedraw(pOSession, lOLeft);
				lOInventory.PickUpToCursor(lOLeft);
			}
		}

		/// <summary>UseWand from the pack (G4, 2026-11-16): its traps (checkTrap with mode 4), the spell with the wait between
		/// casts, one charge, and the crack when the spell object is gone.</summary>
		public static void UseWand(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOWand)
		{
			UWPlayerPolicyUw2 lOPlayer = UWPlayerPolicyUw2.Current;

			if (lOPlayer == null || lOPlayer.Vitals == null)
				return;

			pOSession.Use.CarriedTrap(pOWand);

			UWCarriedSpellRulesUw2.CastEnum leCast = UWCarriedSpellRulesUw2.UseWand(pOWand, null, CastClock, pIScene.CastFromThing,
				out bool lbCracked);

			AfterCast(pOSession, pIScene, leCast);

			if (!lbCracked)
				return;

			pIScene.Say(UWCarriedSpellRulesUw2.WandCracksString);
			fRedraw(pOSession, pOWand);

			if (pOSession.PlayerState.Inventory != null)
				pOSession.PlayerState.Inventory.NotifyChanged();
		}

		/// <summary>UseBook from the pack (UWReadRulesUw2.Use): the text or the cutscene; an enchanted scroll fires its traps,
		/// casts its spell and is used up once cast (using_punt).</summary>
		public static void Read(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOBook)
		{
			UWReadRulesUw2.Reading lORead = UWReadRulesUw2.Use(pOBook, true);

			if (lORead.Kind != UWReadRulesUw2.ReadEnum.Spell)
			{
				pIScene.ShowReading(pOBook, lORead);

				return;
			}

			pOSession.Use.CarriedTrap(pOBook);

			UWCarriedSpellRulesUw2.CastEnum leCast = UWCarriedSpellRulesUw2.CheckSpell(pOBook, null, CastClock, pIScene.CastFromThing);

			AfterCast(pOSession, pIScene, leCast);

			if (leCast == UWCarriedSpellRulesUw2.CastEnum.Cast)
				UseUp(pOBook, pOSession.PlayerState.Inventory);
		}

		/// <summary>UseBook's map: "You unroll your map." and the map screen.</summary>
		public static void OpenMap(IUWUseScene pIScene)
		{
			pIScene.Say(UWReadRulesUw2.UnrollString + 1);
			pIScene.OpenMap();
		}

		/// <summary>UseBook's bit of a map, which needs the map itself: the sections it still holds go to the map, after that
		/// it opens the map on the level it covers (UWAutomapStateUw2).</summary>
		public static void UseMapScrap(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOScrap)
		{
			UWInventoryModel lOInventory = pOSession.PlayerState.Inventory;

			if (lOInventory == null || lOInventory.FindCarried(lOItem => lOItem.ID == UWReadRulesUw2.Map) == null)
			{
				pIScene.Say(UWReadRulesUw2.NoMapString + 1);

				return;
			}

			int liSections = pOScrap.Quantity & UWReadRulesUw2.ScrapSectionsMask;

			if (liSections == 0)
			{
				UWAutomapStateUw2.OpenOnScrap(pOSession.PlayerState.Record.FileUw2, pOScrap.Owner);
				pIScene.OpenMap();

				return;
			}

			UWSessionWorld lOWorld = pOSession.World;
			int liScrapIndex = pOScrap.Quality + UWReadRulesUw2.ScrapFirstLevel - 1;
			int liLevelIndex = pOScrap.Owner - 1;
			UWLevel lOLevel = liLevelIndex >= 0 && liLevelIndex < lOWorld.Levels.Count ? lOWorld.Levels[liLevelIndex] : null;
			byte[] lyScrapMap = lOWorld.Ark.ReadBlock(UWLevArkFile.Uw2.AutomapBlock(liScrapIndex));

			pOScrap.Quantity = UWReadRulesUw2.ScrapCopiedLink;
			pIScene.Say(UWReadRulesUw2.ScrapCopiedString + 1);

			// A level never entered has no automap block yet (DATA\LEV.ARK holds none): the scrap makes its map, as
			// SaveAutoMapLevel's put_arc makes the block in the original.
			if (lOLevel != null)
				lOLevel.EnsureAutomap();

			if (lOLevel == null || lOLevel.AutomapTiles == null || lyScrapMap.Length != lOLevel.AutomapTiles.Length)
			{
				UWLog.Warning("[Map] A bit of a map for level " + pOScrap.Owner + " with page " + (liScrapIndex + 1) + ", which holds no map.");

				return;
			}

			int liExperience = UWAutomapStateUw2.CopyScrap(lyScrapMap, lOWorld.GetMapNotes(liScrapIndex), liSections, pOScrap.Owner,
				lOLevel.AutomapTiles, lOWorld.GetMapNotes(liLevelIndex));

			if (pOSession.PlayerState.Vitals != null)
				pOSession.PlayerState.Vitals.ChangeExperience(liExperience, liLevelIndex + 1);
		}

		/// <summary>UseWatch: the time of day.</summary>
		public static void UseWatch(UWGameSession pOSession, IUWUseScene pIScene)
		{
			DataImport lOData = pOSession.World.Data;

			pIScene.SayLine(UWText.Block(lOData, 1, UWReadRulesUw2.WatchString + 1, string.Empty)
				+ UWReadRulesUw2.WatchTime(UWPlayerRecordUw2.GameClock(UWPlayerStore.CurrentFileUw2))
				+ UWText.Block(lOData, 1, UWReadRulesUw2.FullStopString + 1, string.Empty));
		}

		/// <summary>UseCrystal: its signature.</summary>
		public static void UseCrystal(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOCrystal)
		{
			pIScene.SayLine(UWText.Block(pOSession.World.Data, 1, UWReadRulesUw2.CrystalString + 1, string.Empty)
				+ UWReadRulesUw2.CrystalSignature(pOCrystal.Quality));
		}

		/// <summary>After a cast from a carried thing: the refusal's line and sound, or the record and the runes' icons.</summary>
		public static void AfterCast(UWGameSession pOSession, IUWUseScene pIScene, UWCarriedSpellRulesUw2.CastEnum peCast)
		{
			if (peCast == UWCarriedSpellRulesUw2.CastEnum.NotReady)
			{
				pIScene.PlaySoundAt(UWCarriedSpellRulesUw2.NotReadySound, null);
				pIScene.Say(UWCarriedSpellRulesUw2.NotReadyString);

				return;
			}

			if (peCast != UWCarriedSpellRulesUw2.CastEnum.Cast || UWPlayerPolicyUw2.Current == null)
				return;

			UWPlayerPolicyUw2.Current.WriteToRecord();
			pIScene.ShowRunes();
		}

		/// <summary>using_punt from the pack: one off a stack, else the thing itself.</summary>
		public static void UseUp(UWObject pOItem, UWInventoryModel pOInventory)
		{
			if (pOInventory == null)
				return;

			if (!UWStackRules.TryTakeOne(pOItem))
				pOInventory.RemoveItem(pOItem);

			pOInventory.NotifyChanged();
		}

		private static void fRedraw(UWGameSession pOSession, UWObject pOThing)
		{
			if (pOSession.World.Data != null)
				UWObjectAppearance.Apply(pOThing, pOSession.World.Data.Textures, null);
		}
	}
}
