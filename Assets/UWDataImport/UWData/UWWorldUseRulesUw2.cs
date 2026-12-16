using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT A THING USED IN THE SECOND GAME'S WORLD DOES (cleanup plan 2 phase E2, E7a, 2026-12-10): the first game's
	/// UWWorldUseRules.Classify for the second game - the tests of UWWorldViewUw2.fUseAt's chain (UseObj's dispatch over
	/// UseRect, UseRune, UseUtil, UseCont, UseMagic, UseBook and UseLight, uw2 obj/OBJUSE.C and USEITEMS.C), moved over
	/// as they were and in their order. The door (the view's own target) and the empty click stay with the caller; what
	/// each answer does is the caller's (UWWorldViewUw2). Pinned in the self-check UseClasses.
	/// </summary>
	public static class UWWorldUseRulesUw2
	{
		/// <summary>The thing's own effect when used from the world.</summary>
		public enum Effect
		{
			/// <summary>None of its own: UseObj's checkTrap with mode 4 and checkSpell, nothing said.</summary>
			Other,

			/// <summary>UseRect: the bed puts the player to sleep (without a sleep host as Other).</summary>
			Bed,

			/// <summary>UseRect's switches, the lever and the switch picture (UWUseRulesUw2.UseWallControl).</summary>
			WallControl,

			/// <summary>UseRect's minor 1: a barrel or a chest not marked as a quantity, emptied as a container, its owner
			/// counting it.</summary>
			BarrelOrChest,

			/// <summary>UseRune: the flam rune burns, the tym rune holds the player.</summary>
			Rune,

			/// <summary>UseUtil in the world: the anvil and the pole ask for their target.</summary>
			Tool,

			/// <summary>UseCont in the world: locked it says so, else it is emptied onto the floor (DumpTheBag).</summary>
			Container,

			/// <summary>UseMagic's fountain, the thing itself or the animation standing over it (FountainOf).</summary>
			Fountain,

			/// <summary>UseBook in the world: nothing, its traps included.</summary>
			Book,

			/// <summary>UseRect's minor 2 that speaks: RectLook with look -1 for a bridge, a gravestone or a plaque.</summary>
			SpeakingPicture,

			/// <summary>UseRect's minor 2 that stays silent (a wall panel, any other picture), then as Other.</summary>
			SilentPicture,

			/// <summary>UseLight in the world: "Lights may only be used if equipped.", then as Other.</summary>
			Light
		}

		/// <summary>The bed (UseRect, minor 2 index 7).</summary>
		public const int BedObjectId = 0x167;

		/// <summary>UseRect's minor 1 containers: the barrel (index 0xB) and the chest (0xD).</summary>
		public const int BarrelId = 0x15B;

		public const int ChestId = 0x15D;

		/// <summary>UseRect's minor 2, the wall pictures (0x160-0x16F).</summary>
		public const int WallPictureClass = 0x160;

		/// <summary>RectLook's classes that speak when used (look -1): the bridge 4, the gravestone 5, the plaque 6.</summary>
		public const int RectLookFirstSpeaking = 4;

		public const int RectLookLastSpeaking = 6;

		private const int ClassMask = 0x1F0;

		private const int InClassMask = 0xF;

		/// <summary>pOThing's effect when used in the world; pOMasterlist (the level's) finds the fountain under its
		/// animation.</summary>
		public static Effect Classify(UWObject pOThing, List<UWObject> pOMasterlist)
		{
			if (pOThing == null)
				return Effect.Other;

			int liId = pOThing.ID;

			if (liId == BedObjectId)
				return Effect.Bed;

			if (UWUseRulesUw2.IsWallControl(pOThing))
				return Effect.WallControl;

			if ((liId == BarrelId || liId == ChestId) && !pOThing.HasQuantity)
				return Effect.BarrelOrChest;

			if (UWRuneRulesUw2.IsRune(liId))
				return Effect.Rune;

			if (liId == UWToolRulesUw2.Anvil || liId == UWToolRulesUw2.Pole)
				return Effect.Tool;

			if (pOThing.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
				return Effect.Container;

			if (FountainOf(pOThing, pOMasterlist) != null)
				return Effect.Fountain;

			if ((liId & ClassMask) == UWReadRulesUw2.FirstReadable)
				return Effect.Book;

			if ((liId & ClassMask) == WallPictureClass)
			{
				int liInClass = liId & InClassMask;

				return liInClass >= RectLookFirstSpeaking && liInClass <= RectLookLastSpeaking ? Effect.SpeakingPicture : Effect.SilentPicture;
			}

			if (UWObjectMechanics.IsAnyLight(liId))
				return Effect.Light;

			return Effect.Other;
		}

		/// <summary>The fountain a use reaches: the fountain itself, or the one next in the chain of the animation standing
		/// over it (UseObj's MAJOR_ANIMOBJ class 9); null for anything else.</summary>
		public static UWObject FountainOf(UWObject pOThing, List<UWObject> pOMasterlist)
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
	}
}
