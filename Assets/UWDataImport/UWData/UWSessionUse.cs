using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>What a use in the world came to.</summary>
	public enum UWUseOutcome
	{
		/// <summary>Out of the hand's reach (player_3duse's line, or silence for the texture map objects).</summary>
		Refused,

		/// <summary>UseObj ran.</summary>
		Used,

		/// <summary>A carried thing with no handler of its own: only UseObj's tail ran (the callers' leftovers follow -
		/// the modern menu's "You cannot use that.").</summary>
		Plain
	}

	/// <summary>What a use of a carried thing does (UseObj with how 1, cleanup plan 2 G-f3e-3a, D167 (a)).</summary>
	public enum UWCarriedBranch
	{
		/// <summary>No handler of its own: only the tail.</summary>
		Nothing,

		/// <summary>UseCont: the bag opens in the pack's rows.</summary>
		Container,

		/// <summary>UseCont on the rune bag (class 0xF): the runes are shown.</summary>
		RuneBag,

		/// <summary>UseLight: lit into a hand or put out.</summary>
		Light,

		/// <summary>UseWand: its spell, one charge (no tail).</summary>
		Wand,

		/// <summary>UseFood: eaten or drunk.</summary>
		Food,

		/// <summary>UseThing: "Use ... on what?", the thing waits for its target (key, lockpick, pole, anvil, oil, bones ...).</summary>
		UseOn,

		/// <summary>UseUnique's burning incense: its vision, debris after.</summary>
		Incense,

		/// <summary>The first game's exploding book.</summary>
		ExplodingBook,

		/// <summary>UseMagic's bedroll: the night in it.</summary>
		Bedroll,

		/// <summary>The mandolin or the flute played.</summary>
		Instrument,

		/// <summary>The leeches.</summary>
		Leeches,

		/// <summary>The first game's silver seed planted.</summary>
		Seed,

		/// <summary>The fishing pole.</summary>
		FishingPole,

		/// <summary>UseBook's map.</summary>
		Map,

		/// <summary>The second game's bit of a map.</summary>
		MapScrap,

		/// <summary>UseBook: read, an enchanted scroll cast (no tail).</summary>
		Read,

		/// <summary>The second game's pocketwatch.</summary>
		Watch,

		/// <summary>The second game's storage crystal.</summary>
		Crystal,

		/// <summary>The second game's stoppered bottle.</summary>
		Bottle,

		/// <summary>The second game's horn.</summary>
		Horn
	}

	/// <summary>What UseObj's dispatch does with a thing used from the world (how 0).</summary>
	public enum UWUseBranch
	{
		/// <summary>No handler of its own: only the tail (the use trigger and the thing's spell), unless the class has none.</summary>
		Nothing,

		/// <summary>UseRect's minor 0 and the moving door: opened or closed, a locked one says so.</summary>
		Door,

		/// <summary>UseCont: a locked one says so, else it is emptied onto the floor (DumpTheBag).</summary>
		Container,

		/// <summary>UseRect's minor 1 barrel or chest: emptied as a container (the second game counts its owner).</summary>
		BarrelOrChest,

		/// <summary>UseLight with how 0: "Lights may only be used if equipped."</summary>
		LightLine,

		/// <summary>UseUtil's anvil and pole: the use-on mode asks for their target.</summary>
		UseOn,

		/// <summary>UseUnique's burning incense: its vision, and it becomes debris.</summary>
		Incense,

		/// <summary>UseMagic's fountain, or the animation over it: its spell and its line.</summary>
		Fountain,

		/// <summary>The first game's glowing rock joins the carried one.</summary>
		GlowingRock,

		/// <summary>The first game's cauldron: "The cauldron is empty."</summary>
		Cauldron,

		/// <summary>The first game's shrine: the mantra.</summary>
		Shrine,

		/// <summary>A lever, a switch picture or a button moves.</summary>
		WallControl,

		/// <summary>The second game's bed: the night.</summary>
		Bed,

		/// <summary>RectLook with look -1: a bridge, a gravestone or a plaque speaks.</summary>
		RectLook,

		/// <summary>The second game's flam or tym rune.</summary>
		Rune,

		/// <summary>The first game's silver tree, taken back as a seed.</summary>
		SilverTree,

		/// <summary>The second game's stoppered bottle and horn: UseUnique works them from the world as from the pack (the
		/// tool's body, cleanup plan 2 G-f3e-4a).</summary>
		Tool
	}

	/// <summary>
	/// THE SCENE'S SEAT FOR A USE IN THE WORLD (cleanup plan 2 G-f3e-2, D165 (a)): the core decides what a use does, the
	/// seat shows what it opens - the mantra's box, the use-on mode, the night, a picture's look text, the incense's vision -
	/// and reaches what is still the front end's (the door's key and lock, the container's dump, the casting host). Each
	/// game's seat answers every member: a member the other game's dispatch never reaches (the bed, the rune, the silver
	/// tree) does what that game's own path would do.
	/// </summary>
	public interface IUWUseScene
	{
		/// <summary>A line of the game's block 1 (the port's numbering) to the game's scroll.</summary>
		void Say(int piGeneralString);

		/// <summary>A line as it stands.</summary>
		void SayLine(string psLine);

		/// <summary>A sound at the thing.</summary>
		void PlaySoundAt(int piEffect, UWObject pOThing);

		/// <summary>The hosts the use trigger fires through (UWTriggerSystem's); null: no trigger fires.</summary>
		IUWTrapHosts TrapHosts { get; }

		/// <summary>The door: the automatic key, the locked line, the toggle (UWPlayerUse.UseDoor without its tail).</summary>
		void UseDoor(UWObject pODoor);

		/// <summary>A container in the world: locked it says so, else it is emptied onto the floor (UWPlayerUse.UseContainer).</summary>
		void UseContainer(UWObject pOBag);

		/// <summary>The mantra typed at the shrine is chanted (UWShrineRules.Chant with the seat's lines and world; the
		/// question is the session's since G-f3e-4b, UWSessionUse.AskMantra).</summary>
		void Chant(string psMantra);

		/// <summary>player_key_sleep's night: in the bedroll or on the ground (UWSessionUse.Camp found which).</summary>
		void Camp(bool pbBedroll);

		/// <summary>The use-on mode of a thing lying in the world (the anvil, the pole).</summary>
		void BeginUseOn(UWObject pOTool);

		/// <summary>The bed's night.</summary>
		void Sleep();

		/// <summary>The look text of a bridge, a gravestone or a plaque (RectLook with look -1).</summary>
		void RectLook(UWObject pOPicture);

		/// <summary>The burning incense's vision; it becomes debris where it lies.</summary>
		void BurnIncense(UWObject pOIncense);

		/// <summary>The silver tree taken back as a seed; false when it stays.</summary>
		bool TakeSilverTree(UWObject pOTree);

		/// <summary>A flam or tym rune touched.</summary>
		void TouchRune(UWObject pORune);

		/// <summary>A fountain's spell on the player (inanimate_spell).</summary>
		void CastOnPlayer(int piMajor, int piMinor);

		/// <summary>checkSpell with how 0: the thing's own spell, cast as the game casts it.</summary>
		void CheckSpell(UWObject pOThing);

		// ------------------------------------------------- The carried use (G-f3e-3a)

		/// <summary>UseCont from the pack: the bag opens in the pack's rows (the classic panel).</summary>
		void OpenContainer(UWObject pOBag);

		/// <summary>The rune bag: the runes shown (the classic panel turns, the modern rune panel opens).</summary>
		void OpenRuneBag(UWObject pORuneBag);

		/// <summary>UseLight from the pack: lit into a free hand or shoulder, or put out.</summary>
		void ToggleLight(UWObject pOLight);

		/// <summary>UseThing from the pack: the thing waits for its target (the seat knows from where the use came).</summary>
		void BeginUseOnCarried(UWObject pOTool);

		/// <summary>checkSpell with how 1 after a carried use: the thing's own spell, cast as the game casts it; true when it
		/// was cast (a ring's spell on use).</summary>
		bool CheckCarriedSpell(UWObject pOThing);

		/// <summary>The map screen.</summary>
		void OpenMap();

		/// <summary>The first game's read of a book or scroll without a spell (the text, the cutscene, the recipe); false when
		/// it is nothing to read.</summary>
		bool ReadBook(UWObject pOBook);

		/// <summary>The second game's read: the text, the header or the cutscene (UWReadRulesUw2).</summary>
		void ShowReading(UWObject pOBook, UWReadRulesUw2.Reading pORead);

		/// <summary>The first game's host for the carried bodies of UWItemUse (eat, drink, the wand, the light, the bedroll and
		/// the rest); null in the second game.</summary>
		IUWItemUseHost CarriedHost(UWObject pOThing);

		/// <summary>The second game's bedroll night.</summary>
		void SleepInBedroll();

		/// <summary>The second game's tools used from the pack (UseMagic's and UseUnique's leeches, instruments, fishing pole,
		/// bottle and horn; UWToolUseUw2 until G-f3e-3b).</summary>
		void UseTool(UWObject pOTool);

		/// <summary>The second game's faint after a meal or a drink.</summary>
		void PassOut();

		// ------------------------------------------------- Look and talk (G-f3e-4a)

		/// <summary>The look's lines at a thing lying in the world: its description from its picture, a gravestone's or a
		/// window's picture, SpecialLook's line (UWSessionLook.LookAtWorld).</summary>
		void SayLook(UWObject pOThing);

		/// <summary>The look's lines at a carried thing: its description with the Lore roll, a book's text
		/// (UWSessionLook.LookAtCarried).</summary>
		void SayCarriedLook(UWObject pOThing);

		/// <summary>RemoveTrap after the trap search's yes: the game's disarm with the Traps skill, its line, a failure's
		/// trap.</summary>
		void DisarmTrap(UWObject pOThing, int piSkill);

		/// <summary>The conversation with the partner on its slot opens (newscr(4)); false when it cannot.</summary>
		bool OpenConversation(UWNpc pOPartner, int piSlot);

		/// <summary>A thing's spell cast on the player, as a carried thing casts it (the second game's UWPlayerCasting.OnPlayer);
		/// true when it was cast.</summary>
		bool CastFromThing(int piMajor, int piEffect);

		/// <summary>The second game's runes' icons after a cast.</summary>
		void ShowRunes();

		// ------------------------------------------------- Use-on (G-f3e-3b)

		/// <summary>The two-object use ended before its second half acts (unforce_mouse_cursor): the classic pointer lets
		/// go; the modern bag windows let go after the second half, which their caller sees.</summary>
		void UseOnEnded();

		/// <summary>What the first game's item applications ask of the scene (the scroll, the triggers, Garamon's talk);
		/// null in the second game.</summary>
		IUWItemActionHost ActionHost { get; }

		/// <summary>repair_item through the anvil: the question, the cutscene, the attempt (both games' UWPlayerUse.Repair).</summary>
		void Repair(UWObject pOThing);

		/// <summary>UseRockHammerOn's pieces of a broken boulder put down around it, the boulder gone (UWToolUse.PlacePieces);
		/// the lines are the core's (UWUseOn).</summary>
		void BreakRock(UWObject pOBoulder, UWToolRows pORows, System.Collections.Generic.List<UWToolRules.RockPiece> pOPieces);

		/// <summary>do_sfx(4, ...): the view shakes for the rounds (the second game's key gem).</summary>
		void Shake(int piRounds);

		/// <summary>An effect at the player with its volume.</summary>
		void PlaySoundVolume(int piEffect, int piVolume);
	}

	/// <summary>
	/// USEOBJ'S DISPATCH (uw1 obj/USEITEMS.C:79, uw2 obj/OBJUSE.C:48, IDA ObjectUse_seg040 with the door's and container's
	/// UseDoorOrContainer_seg040_352B_2494; cleanup plan 2 G-f3e-2, D164 (a)): one switch over the
	/// thing's major and minor class for both games, the handlers' differences from the game's IUWUseVariant. The tail -
	/// checkTrap with mode 4 and checkSpell - runs after every handler but the wand's, food's and book's (UseObj's trap flag),
	/// and the second game's potions (UseReag). Until this step the first game's UWWorldUseRules.Classify and the second
	/// game's UWWorldUseRulesUw2.Classify each sorted by their own tests.
	/// </summary>
	public static class UWUseDispatch
	{
		/// <summary>The barrel (UseRect's minor 1, class 0xB).</summary>
		public const int BarrelId = 0x15B;

		/// <summary>The chest (class 0xD).</summary>
		public const int ChestId = 0x15D;

		/// <summary>The texture map objects, 0x16E and 0x16F: player_3duse says nothing when they are out of reach.</summary>
		public const int TextureMapObjectId = 0x16E;

		/// <summary>UseRect's minor 2 classes 1 and 2: the lever and the switch picture.</summary>
		private const int FirstLeverClass = 1;
		private const int LastLeverClass = 2;

		/// <summary>UseRect's minor 2 class 7: the bed.</summary>
		private const int BedClass = 7;

		/// <summary>RectLook's classes that speak with look -1: the bridge 4, the gravestone 5, the plaque 6.</summary>
		private const int FirstSpeakingClass = 4;
		private const int LastSpeakingClass = 6;

		/// <summary>The moving door (major 7, class 0xF).</summary>
		private const int MovingDoorClass = 0xF;

		/// <summary>The fountain's animation (major 7, class 9).</summary>
		private const int FountainAnimationClass = 9;

		/// <summary>A barrel or chest not marked as a quantity (UseRect's minor 1, both games).</summary>
		public static bool IsBarrelOrChest(UWObject pOThing)
		{
			return pOThing != null && (pOThing.ID == BarrelId || pOThing.ID == ChestId) && !pOThing.HasQuantity;
		}

		/// <summary>What a use of pOThing from the world does; pbTail whether the use trigger and the spell follow.</summary>
		public static UWUseBranch Classify(UWObject pOThing, IUWUseVariant pIVariant, out bool pbTail)
		{
			pbTail = true;

			if (pOThing == null)
				return UWUseBranch.Nothing;

			int liId = pOThing.ID;
			int liMinor = UWObjectIds.Minor(liId);
			int liInClass = liId & 0xF;

			switch (UWObjectIds.Major(liId))
			{
				// MAJOR_MISC: the container, the light (a wand from class 8, without the tail), food (without the tail).
				case 2:
					if (liMinor == 0)
						return UWUseBranch.Container;

					if (liMinor == 1)
					{
						if (liInClass < 8)
							return UWUseBranch.LightLine;

						pbTail = false;

						return UWUseBranch.Nothing;
					}

					if (liMinor == 3)
						pbTail = false;

					return UWUseBranch.Nothing;

				// MAJOR_STUFF: UseUtil's anvil and pole; the second game's UseReag.
				case 3:
					if (liMinor <= 1)
						return liId == UWObjectMechanics.AnvilObjectId || liId == UWObjectMechanics.PoleObjectId ? UWUseBranch.UseOn : UWUseBranch.Nothing;

					if (liMinor == 2 && pIVariant.SkipsTail(liId))
						pbTail = false;

					return UWUseBranch.Nothing;

				// MAJOR_SPEC: keys do nothing from the world, UseUnique, UseMagic, the book (without the tail).
				case 4:
					switch (liMinor)
					{
						case 1:
							return pIVariant.Unique(liId);

						case 2:
							return pIVariant.Magic(liId);

						case 3:
							pbTail = false;

							return UWUseBranch.Nothing;

						default:
							return UWUseBranch.Nothing;
					}

				// MAJOR_RECT: UseRect.
				case 5:
					switch (liMinor)
					{
						case 0:
							return UWUseBranch.Door;

						case 1:
							return pIVariant.Furniture(pOThing);

						case 2:
							if (liInClass >= FirstLeverClass && liInClass <= LastLeverClass)
								return UWUseBranch.WallControl;

							if (liInClass == BedClass && pIVariant.BedSleeps)
								return UWUseBranch.Bed;

							return liInClass >= FirstSpeakingClass && liInClass <= LastSpeakingClass ? UWUseBranch.RectLook : UWUseBranch.Nothing;

						default:
							return UWUseBranch.WallControl;
					}

				// MAJOR_TRAP: the second game's runes.
				case 6:
					return pIVariant.IsRune(liId) ? UWUseBranch.Rune : UWUseBranch.Nothing;

				// MAJOR_ANIMOBJ: the moving door, the first game's silver tree, the fountain's animation.
				case 7:
					if (liInClass == MovingDoorClass)
						return UWUseBranch.Door;

					if (pIVariant.IsSilverTree(liId))
						return UWUseBranch.SilverTree;

					return liInClass == FountainAnimationClass ? UWUseBranch.Fountain : UWUseBranch.Nothing;

				default:
					return UWUseBranch.Nothing;
			}
		}

		/// <summary>The rune bag's class among the containers (0x8F, both games).</summary>
		private const int RuneBagClass = 0xF;

		/// <summary>UseWand acts on classes 8 to 0xB; the broken wands, 0xC to 0xF, do nothing.</summary>
		private const int FirstBrokenWandClass = 0xC;

		/// <summary>
		/// USEOBJ WITH HOW 1, the carried use (cleanup plan 2 G-f3e-3a, D167 (a); uw1 inv/BAGS.C:104 and obj/USEITEMS.C:79,
		/// uw2 inv/BAGS.C:99 and obj/OBJUSE.C:48): the same switch as the world's over the thing's major and minor class, the
		/// handlers' how 1 branches - the container (the rune bag shows its runes), the light, the wand (without the tail),
		/// food (without the tail), UseKey's two-object use; UseUtil, UseReag, UseUnique, UseMagic and UseBook per game
		/// (IUWUseVariant.Carried). pbTail whether the use trigger and the spell follow. Until this step the first game's
		/// UWCarriedItemUse with UWItemUse's row table and the second game's UWCarriedUseRulesUw2.Classify each sorted by
		/// their own tests.
		/// </summary>
		public static UWCarriedBranch ClassifyCarried(UWObject pOThing, IUWUseVariant pIVariant, out bool pbTail)
		{
			pbTail = true;

			if (pOThing == null)
				return UWCarriedBranch.Nothing;

			int liId = pOThing.ID;
			int liMajor = UWObjectIds.Major(liId);
			int liMinor = UWObjectIds.Minor(liId);
			int liInClass = liId & 0xF;

			if (liMajor == 2)
			{
				switch (liMinor)
				{
					case 0:
						return liInClass == RuneBagClass ? UWCarriedBranch.RuneBag : UWCarriedBranch.Container;

					case 1:
						if (liInClass < 8)
							return UWCarriedBranch.Light;

						pbTail = false;

						return liInClass < FirstBrokenWandClass ? UWCarriedBranch.Wand : UWCarriedBranch.Nothing;

					case 3:
						pbTail = false;

						return UWCarriedBranch.Food;
				}
			}

			// UseKey: a key or the lockpick waits for its lock; the lock itself does nothing.
			if (liMajor == 4 && liMinor == 0)
				return liId == UWObjectMechanics.LockpickObjectId || liId < UWObjectMechanics.LockObjectId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

			// UseBook: no tail after a read or a scroll's cast.
			if (liMajor == 4 && liMinor == 3)
				pbTail = false;

			if (liMajor == 3 || liMajor == 4 || (liMajor == 2 && liMinor == 2))
				return pIVariant.Carried(pOThing, ref pbTail);

			return UWCarriedBranch.Nothing;
		}
	}

	/// <summary>
	/// THE PLAYER'S USE IN THE WORLD (cleanup plan 2 phase G step G-f3e-2, 2026-12-20; D164 to D166 (a)): player_3duse and
	/// UseObj(player, thing, 0) for both games on the session (uw1 and uw2 ui/INTERACT.C, obj/USEITEMS.C, obj/OBJUSE.C).
	/// The reach first (InPickRange and BlockingTerrain from the record: the game's line, silence for the texture map
	/// objects); then the dispatch (UWUseDispatch) and its handler; then the tail - the use trigger (checkTrap mode 4) on the
	/// session's traps and the thing's spell. The picture picks the target and hands it over, the core carries it out at
	/// once (D163 (a)). A creature is the caller's to talk to (G-f3e-4). Until this step the first game's UWWorldUse.UseTarget
	/// and the second game's UWWorldViewUw2.fUseAt carried the sequence in Unity, each its own way.
	/// </summary>
	public sealed class UWSessionUse
	{
		private readonly UWGameSession mOSession;

		public UWSessionUse(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The scene's seat; null without one (the rules run, nothing is shown).</summary>
		public IUWUseScene Scene { get; private set; }

		/// <summary>The front end's seat for what follows (UWUseScene.Use hands it in before each intent).</summary>
		/// <summary>The longest mantra (mantra_advance hands wdialog 0x0A).</summary>
		public const int MantraLength = 10;

		/// <summary>
		/// MANTRA_ADVANCE (uw1 game/SKILLS.C:274; G-f3e-4b, D174): "Chant the mantra: " asked as the session's text question
		/// (UWSessionPrompt.AskText, ten letters), and the answer chanted through the seat that asked. False when no seat is
		/// there or a question stands. The shrine's use and its talk ask here.
		/// </summary>
		public bool AskMantra()
		{
			IUWUseScene lIScene = Scene;

			if (lIScene == null)
				return false;

			return mOSession.Prompt.AskText(UWShrineRules.Prompt, MantraLength, psMantra => lIScene.Chant(psMantra));
		}

		/// <summary>
		/// PLAYER_KEY_SLEEP (both games' ui/INTERACT.C; G-f3e-4b): making camp by key or button - a bedroll carried anywhere
		/// (FindObj) sleeps in it, else on the ground; the night is the seat's (UWSleepRules.Night). Refused while a night is
		/// shown already. False when nothing happened.
		/// </summary>
		public bool Camp()
		{
			IUWUseScene lIScene = Scene;

			if (lIScene == null || UWClockHolds.IsHeldBy(UWClockHolds.NightHold))
				return false;

			UWInventoryModel lOInventory = mOSession.PlayerState != null ? mOSession.PlayerState.Inventory : null;

			lIScene.Camp(lOInventory != null && lOInventory.FindCarried(pOItem => pOItem.ID == UWSleepRules.BedrollObjectId) != null);

			return true;
		}

		public void UseScene(IUWUseScene pIScene)
		{
			Scene = pIScene;
		}

		/// <summary>The seat goes with its scene.</summary>
		public void LeaveScene(IUWUseScene pIScene)
		{
			if (Scene == pIScene)
				Scene = null;
		}

		// ------------------------------------------------- Use-on (G-f3e-3b, D168 and D170 (a))

		/// <summary>UseThing's ObjectActing: the thing waiting for what it is used on; null while none waits. The front end
		/// shows it (the classic pointer, the modern bag windows) and picks the target.</summary>
		public UWObject Waiting { get; private set; }

		/// <summary>
		/// UseThing (obj/OBJUSE.C in both originals): "Use &lt;name&gt; on what?" and the thing waits for its target (input
		/// mode 2). Another thing waiting gives way.
		/// </summary>
		public void BeginUseOn(UWObject pOThing)
		{
			if (pOThing == null)
				return;

			// UseUtil: taking up the pole is UsingPole and a status pass (FixPlayerEquips), where a worn curse strikes
			// (both games, 2026-10-13; the second game's since G-f3e-3b).
			fPoleStatusPass(pOThing);

			Waiting = pOThing;
			fSayLine(UWItemMessages.UseOnWhat(mOSession.World.Data, pOThing.ID));
		}

		/// <summary>
		/// The click in the view (mous_in_3d, GIM_TARGET): a thing picked there gets the second half when in reach
		/// (InPickRange and BlockingTerrain from the record, the pole's reach doubled), else "You cannot reach that." - for
		/// every waiting thing, the anvil and oil too (D170 (a)); nothing picked, nothing said. The mode ends in any case.
		/// </summary>
		public void ApplyOnWorld(UWObject pOTarget)
		{
			UWObject lOThing = Waiting;

			if (lOThing == null)
				return;

			fEndWait();
			fActOnWorld(lOThing, pOTarget);
		}

		/// <summary>The thing's second half on a thing in the world without a wait before (the modern action bar's tool on
		/// the crosshair's target, decided per user 2026-10-03): UseUtil's status pass for the pole, the reach, then the
		/// game's second half; nothing picked, nothing happens.</summary>
		public void UseOnWorld(UWObject pOThing, UWObject pOTarget)
		{
			if (pOThing == null || pOTarget == null)
				return;

			fPoleStatusPass(pOThing);
			fActOnWorld(pOThing, pOTarget);
		}

		private void fActOnWorld(UWObject pOThing, UWObject pOTarget)
		{
			if (pOTarget == null)
				return;

			if (UWPlayerReach.ForUse(mOSession, pOTarget, pOThing.ID == UWObjectMechanics.PoleObjectId) != UWPlayerReach.Result.Reached)
			{
				fSay(mOSession.Game.Objects.CannotReachToTakeString);

				return;
			}

			mOSession.Game.Use.ActOn(mOSession, Scene, pOThing, pOTarget, false);
		}

		/// <summary>
		/// The click in the pack (mous_in_inv, GIM_TARGET): a thing gets the second half, which ends the mode itself - but the
		/// pole's (UsePoleOn clears neither the pointer nor the input mode, in both games, D170 (a)); an empty place (null)
		/// ends it.
		/// </summary>
		public void ApplyOnCarried(UWObject pOTarget)
		{
			UWObject lOThing = Waiting;

			if (lOThing == null)
				return;

			if (pOTarget == null || lOThing.ID != UWObjectMechanics.PoleObjectId)
				fEndWait();

			if (pOTarget != null)
				mOSession.Game.Use.ActOn(mOSession, Scene, lOThing, pOTarget, true);
		}

		/// <summary>The mode ends without a target (the right button, Escape, the scheme left): the thing stays where it is.</summary>
		public void CancelUseOn()
		{
			fEndWait();
		}

		private void fPoleStatusPass(UWObject pOThing)
		{
			if (pOThing.ID == UWObjectMechanics.PoleObjectId)
				mOSession.PlayerState.Host?.RequestStatusPass();
		}

		private void fEndWait()
		{
			if (Waiting == null)
				return;

			Waiting = null;
			Scene?.UseOnEnded();
		}

		/// <summary>
		/// Uses pOThing lying in the world: by the player's hand (the reach measured) or, pbByHand false, by a rule that works
		/// it from afar (the second game's pole on a switch).
		/// </summary>
		public UWUseOutcome Use(UWObject pOThing, bool pbByHand = true)
		{
			if (pOThing == null)
				return UWUseOutcome.Refused;

			IUWUseVariant lIUse = mOSession.Game.Use;

			// player_3duse: InPickRange and BlockingTerrain, else the line - but for the texture map objects.
			if (pbByHand && UWPlayerReach.ForUse(mOSession, pOThing, false) != UWPlayerReach.Result.Reached)
			{
				if ((pOThing.ID & 0x1FE) != UWUseDispatch.TextureMapObjectId)
					fSay(lIUse.UnableToUseString);

				return UWUseOutcome.Refused;
			}

			UWUseBranch leBranch = UWUseDispatch.Classify(pOThing, lIUse, out bool lbTail);
			bool lbTriggered = false;

			switch (leBranch)
			{
				case UWUseBranch.Door:
					Scene?.UseDoor(pOThing);
					break;

				case UWUseBranch.Container:
					Scene?.UseContainer(pOThing);
					break;

				// The second game's owner counts it once more (player_did_bad after DumpTheBag's own; a locked one too).
				case UWUseBranch.BarrelOrChest:
					Scene?.UseContainer(pOThing);

					if (lIUse.BarrelOwnerCounts && fCanHaveOwner(pOThing) && mOSession.World.LevelWorld != null)
						UWTheftRules.PlayerDidBad(mOSession.World.LevelWorld, pOThing.Owner, fSayLine);

					break;

				case UWUseBranch.LightLine:
					fSay(lIUse.LightsOnlyEquippedString);
					break;

				case UWUseBranch.UseOn:
					Scene?.BeginUseOn(pOThing);
					break;

				case UWUseBranch.Incense:
					Scene?.BurnIncense(pOThing);
					break;

				case UWUseBranch.Fountain:
					fUseFountain(pOThing, lIUse);
					break;

				case UWUseBranch.GlowingRock:
					fGatherGlowingRock(pOThing);
					break;

				case UWUseBranch.Cauldron:
					fSay(UWObjectMechanics.CauldronMessageIndex);
					break;

				case UWUseBranch.Shrine:
					AskMantra();
					break;

				case UWUseBranch.WallControl:
					lbTriggered = Scene != null && lIUse.MoveWallControl(pOThing, Scene);
					break;

				case UWUseBranch.Bed:
					Scene?.Sleep();
					break;

				case UWUseBranch.RectLook:
					mOSession.Look.RectLook(pOThing);
					break;

				case UWUseBranch.Tool:
					Scene?.UseTool(pOThing);
					break;

				// The rune is gone when it has worked (UseRune); nothing follows it.
				case UWUseBranch.Rune:
					Scene?.TouchRune(pOThing);

					return UWUseOutcome.Used;

				// using_punt took it: UseObj returns at once, without the tail.
				case UWUseBranch.SilverTree:
					if (Scene != null && Scene.TakeSilverTree(pOThing))
						return UWUseOutcome.Used;

					break;
			}

			if (lbTail)
			{
				IUWTrapHosts lIHosts = Scene != null ? Scene.TrapHosts : null;

				if (!lbTriggered && lIHosts != null)
					mOSession.Game.Traps.SetOff(UWTriggerKind.Use, pOThing, -1, -1, UWTrapRules.Setter.Player, 0, lIHosts);

				Scene?.CheckSpell(pOThing);
			}

			return UWUseOutcome.Used;
		}

		/// <summary>
		/// USES A CARRIED THING (UseObj with how 1; cleanup plan 2 G-f3e-3a, D167 (a)): in a conversation only a container
		/// answers (UseObj's inplist->mode 4; the rune bag neither, per user on the original 2026-09-18); then the dispatch
		/// (UWUseDispatch.ClassifyCarried), the handler - the container, the rune bag, the light, the two-object use through
		/// the seat, the rest the game's bodies (IUWUseVariant.UseCarried) - and the tail. A weapon in the weapon hand is
		/// the caller's to toggle before (inv/BAGS.C's case 8 and 9). Plain when the thing has no handler of its own.
		/// </summary>
		public UWUseOutcome UseCarried(UWObject pOThing)
		{
			if (pOThing == null)
				return UWUseOutcome.Refused;

			IUWUseVariant lIUse = mOSession.Game.Use;
			UWCarriedBranch leBranch = UWUseDispatch.ClassifyCarried(pOThing, lIUse, out bool lbTail);

			if (UWClockHolds.IsTalking && leBranch != UWCarriedBranch.Container)
				return UWUseOutcome.Refused;

			bool lbOwn = true;

			switch (leBranch)
			{
				case UWCarriedBranch.Nothing:
					lbOwn = false;
					break;

				case UWCarriedBranch.Container:
					Scene?.OpenContainer(pOThing);
					break;

				case UWCarriedBranch.RuneBag:
					Scene?.OpenRuneBag(pOThing);
					break;

				case UWCarriedBranch.Light:
					Scene?.ToggleLight(pOThing);
					break;

				case UWCarriedBranch.UseOn:
					Scene?.BeginUseOnCarried(pOThing);
					break;

				default:
					lbOwn = Scene != null && lIUse.UseCarried(mOSession, Scene, pOThing, leBranch);
					break;
			}

			// A spell cast on use (a ring's) counts as the thing's own: the modern menu then says nothing.
			if (lbTail && CarriedTail(pOThing))
				lbOwn = true;

			return lbOwn ? UWUseOutcome.Used : UWUseOutcome.Plain;
		}

		/// <summary>UseObj's tail after a carried use: checkTrap with mode 4 (the player's search skill) on the session's
		/// traps, then checkSpell with how 1 through the seat. The modern bags call it after opening a bag themselves. True
		/// when a spell was cast.</summary>
		public bool CarriedTail(UWObject pOThing)
		{
			if (pOThing == null)
				return false;

			CarriedTrap(pOThing);

			return Scene != null && Scene.CheckCarriedSpell(pOThing);
		}

		/// <summary>checkTrap with mode 4 on a carried thing: its use trigger, with the player's search skill, on the session's
		/// traps through the seat's hosts (none: nothing fires).</summary>
		public void CarriedTrap(UWObject pOThing)
		{
			IUWTrapHosts lIHosts = Scene != null ? Scene.TrapHosts : null;
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;

			if (pOThing != null && lIHosts != null && lOVitals != null)
				mOSession.Game.Traps.SetOff(UWTriggerKind.CarriedUse, pOThing, -1, -1, UWTrapRules.Setter.Player,
					lOVitals.GetSkill(UWPlayerData.Skill.Search), lIHosts);
		}

		/// <summary>UseMagic's fountain: its spell on the player (inanimate_spell), then its line.</summary>
		private void fUseFountain(UWObject pOThing, IUWUseVariant pIUse)
		{
			List<UWObject> lOMaster = mOSession.World.CurrentLevel != null ? mOSession.World.CurrentLevel.Masterlist : null;
			int liLine = pIUse.FountainLine(pOThing, lOMaster, out bool lbCast, out int liMajor, out int liMinor);

			if (liLine < 0)
				return;

			if (lbCast)
				Scene?.CastOnPlayer(liMajor, liMinor);

			fSay(liLine);
		}

		/// <summary>The first game's glowing rock joins the carried one (UseMagic with how 0, the touch's branch) and leaves
		/// its tile; nothing when none is carried.</summary>
		private void fGatherGlowingRock(UWObject pORock)
		{
			UWInventoryModel lOInventory = mOSession.PlayerState.Inventory;
			UWSessionWorld lOWorld = mOSession.World;

			if (lOInventory == null || lOWorld.CurrentLevel == null || !UWGlowingRockRules.TryGather(pORock, lOInventory, lOWorld.CurrentLevel))
				return;

			lOWorld.OwnWorld.Remove(pORock);
			lOInventory.NotifyChanged();
		}

		private bool fCanHaveOwner(UWObject pOThing)
		{
			UWCommonObjectProperties lOProps = mOSession.Data != null ? mOSession.Data.CommonObjectProperties : null;

			return lOProps != null && lOProps.TryGet(pOThing.ID, out UWCommonObjectProperties.Entry lOEntry) && lOEntry.CanHaveOwner;
		}

		private void fSay(int piGeneralString)
		{
			Scene?.Say(piGeneralString);
		}

		private void fSayLine(string psLine)
		{
			Scene?.SayLine(psLine);
		}
	}
}
