namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT A THING USED FROM THE SECOND GAME'S PACK DOES (cleanup plan 2 phase E2, E7a, 2026-12-10): the tests of
	/// UWGameScreenUw2.fUseCarried's chain (DoSpecialActions' default, UseObj's dispatch over OpenTheBag, UseCont, UseMap,
	/// UseFood, UseBedroll, UseLight, UseKey, UseWand, UseMagic, UseBook, UseWatch and UseCrystal, uw2 obj/OBJUSE.C and
	/// USEITEMS.C), moved over as they were and in their order; what each answer does is the caller's. The first game's
	/// counterpart is UWItemUse.UseTable. Pinned in the self-check UseClasses.
	/// </summary>
	public static class UWCarriedUseRulesUw2
	{
		/// <summary>The thing's own effect when used from the pack.</summary>
		public enum Effect
		{
			/// <summary>None of its own: UseObj's checkTrap with mode 4 and checkSpell, nothing said.</summary>
			Other,

			/// <summary>OpenTheBag: the rune bag turns the panel to the runes.</summary>
			RuneBag,

			/// <summary>UseCont: the container opens in the pack's rows, then its traps and spell.</summary>
			Container,

			/// <summary>UseMap: the map unrolls.</summary>
			Map,

			/// <summary>The bit of a map.</summary>
			BitOfMap,

			/// <summary>UseFood: eaten.</summary>
			Food,

			/// <summary>UseBedroll: the player sleeps in it (without a sleep host as Other).</summary>
			Bedroll,

			/// <summary>UseLight: lit into a hand or put out.</summary>
			Light,

			/// <summary>UseKey: a key or a lockpick asks what it is used on.</summary>
			KeyOrLockpick,

			/// <summary>UseWand: its spell with the wait between casts, one charge.</summary>
			Wand,

			/// <summary>UseMagic and UseUtil: leeches, the instruments, the fishing pole, oil, the rock hammer, the bottle, the
			/// horn, the key gems, the bones, the anvil and the pole; then the traps.</summary>
			Tool,

			/// <summary>UseWand on a broken wand: nothing, its traps included.</summary>
			BrokenWand,

			/// <summary>UseBook: read, an enchanted scroll cast.</summary>
			Readable,

			/// <summary>UseWatch: the time, then as Other.</summary>
			Watch,

			/// <summary>UseCrystal: its signature, then as Other.</summary>
			Crystal
		}

		/// <summary>The first key (0x100); the lock (ITEM_LOCK) ends the range.</summary>
		private const int FirstKeysId = 0x100;

		/// <summary>pOItem's effect when used from the pack.</summary>
		public static Effect Classify(UWObject pOItem)
		{
			if (pOItem == null)
				return Effect.Other;

			int liId = pOItem.ID;

			if (liId == UWObjectIds.RuneBag)
				return Effect.RuneBag;

			if (pOItem.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
				return Effect.Container;

			if (liId == UWReadRulesUw2.Map)
				return Effect.Map;

			if (liId == UWReadRulesUw2.BitOfAMap)
				return Effect.BitOfMap;

			if (UWFoodUw2.IsEatenOnUse(liId))
				return Effect.Food;

			if (liId == UWSleepRules.BedrollObjectId)
				return Effect.Bedroll;

			if (UWObjectMechanics.IsAnyLight(liId))
				return Effect.Light;

			if (IsKeyOrLockpick(pOItem))
				return Effect.KeyOrLockpick;

			if (UWCarriedSpellRulesUw2.IsWand(liId))
				return Effect.Wand;

			if (IsTool(liId))
				return Effect.Tool;

			if (UWCarriedSpellRulesUw2.IsBrokenWand(liId))
				return Effect.BrokenWand;

			if (UWReadRulesUw2.IsReadable(liId))
				return Effect.Readable;

			if (liId == UWReadRulesUw2.Pocketwatch)
				return Effect.Watch;

			if (liId == UWReadRulesUw2.StorageCrystal)
				return Effect.Crystal;

			return Effect.Other;
		}

		/// <summary>A key or a lockpick, the things UseKey sends to a lock (0x100 to 0x10E).</summary>
		public static bool IsKeyOrLockpick(UWObject pOItem)
		{
			return pOItem != null && pOItem.ID >= FirstKeysId && pOItem.ID < UWObjectMechanics.LockObjectId;
		}

		/// <summary>The things UseMagic and UseUtil handle from the pack (UWToolUseUw2.Use).</summary>
		public static bool IsTool(int piId)
		{
			return piId == UWToolRulesUw2.Leeches || piId == UWToolRulesUw2.Mandolin || piId == UWToolRulesUw2.Flute
				|| piId == UWToolRulesUw2.FishingPole || piId == UWToolRulesUw2.OilFlask || piId == UWToolRulesUw2.RockHammer
				|| piId == UWToolRulesUw2.StopperedBottle || piId == UWToolRulesUw2.Horn || UWToolRulesUw2.IsKeyGem(piId)
				|| UWToolRulesUw2.IsBones(piId) || piId == UWToolRulesUw2.Anvil || piId == UWToolRulesUw2.Pole;
		}
	}
}
