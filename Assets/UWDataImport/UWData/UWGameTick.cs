using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT A FRAME BRINGS TO THE GAME'S RULES (cleanup plan 2, phase E step E4-0, 2026-12-06): the frame's real time and
	/// the two gates the clock asks at its start - the game clock held (a menu, the map, a death) and a conversation open.
	/// The engine fills it once a frame (UWSessionClockFeed) and the session's frame begins with it
	/// (UWGameSession.BeginFrame). Later steps of E4b add the player's actions of the frame.
	/// </summary>
	public readonly struct UWFrameInput
	{
		/// <summary>The real seconds since the last frame began (not the engine's scaled time).</summary>
		public readonly double RealSeconds;

		/// <summary>The game clock is held at the frame's start.</summary>
		public readonly bool IsHeld;

		/// <summary>A conversation is open at the frame's start.</summary>
		public readonly bool IsTalking;

		/// <summary>A mouse button is held at the frame's start (the session's question waits for the buttons that answered
		/// it, UWSessionPrompt; G-f3e-4b).</summary>
		public readonly bool ButtonsHeld;

		public UWFrameInput(double pdRealSeconds, bool pbHeld, bool pbTalking, bool pbButtonsHeld = false)
		{
			RealSeconds = pdRealSeconds;
			IsHeld = pbHeld;
			IsTalking = pbTalking;
			ButtonsHeld = pbButtonsHeld;
		}
	}

	/// <summary>
	/// THE ENGINE'S ANSWERS TO THE GAME TICK (phase E step E4-0, 2026-12-06): what the tick asks at each of its stages, as
	/// the rule loops ask today (decision D28: asked per stage, not one snapshot a frame, so a conversation Interaction
	/// opens in a frame closes the gate for the stages after it in the same frame). The Unity side's is UWEngineTickHost,
	/// put into UWProgramRun.Current.TickHost before the first scene; without one both gates read open. The steps of E4
	/// add the scene's answers they need, each with its first caller.
	///
	/// THE FACTS ARE THE SESSION'S SINCE G-f3a (cleanup plan 2, D145 (a), 2026-12-18): the held clock and the open
	/// conversation (UWClockHolds), the level loaded, its index, the world built and running (UWSessionWorld), the player
	/// there (the session player's vitals), the blink (UWSessionBlack) and the teleports (UWLevelTravel) are read where
	/// they are kept; what stays here is the scene's until G-f3c - the level's world, the late triggers - and the picture's
	/// one fact, whether the view is shown. The flights, their motion and their picture's step time are the session's
	/// motion's since G-f3b (UWSessionWorld.Motion).
	/// </summary>
	public interface IUWTickHost
	{
		/// <summary>The game's view and panel are shown (the Void's effects rest while they are off: noclip, a cutscene, E4-6).</summary>
		bool IsViewShown { get; }

		/// <summary>What the late triggers fire through (E4-8); null before a level is there.</summary>
		IUWLateTriggerHost LateTriggers { get; }
	}

	/// <summary>
	/// WHAT THE LATE TRIGGERS FIRE THROUGH (phase E step E4-8, 2026-12-07): the scene's hosts for the trap rules and the
	/// runes, and the eye of Roaming Sight. Each answers as the motion host's LateUpdate built them before.
	/// </summary>
	public interface IUWLateTriggerHost
	{
		/// <summary>The second game's spell host a rune's touch casts through; null without the second game's vitals (the
		/// queued runes then go unfired, as before).</summary>
		IUWSpellHost RuneSpells { get; }

		/// <summary>A firing of the second game as by the player, its lines to the second game's scroll.</summary>
		IUWTrapHost ByPlayer();

		/// <summary>The host one of the player's own move triggers fires through (the movement's step, E4-10): the first
		/// game's lines to the message scroll of the interaction, the second game's to its scroll; null without a world.</summary>
		IUWTrapHost PlayerMoves();

		/// <summary>A firing of the second game by this creature, its lines to the scroll; null when its picture is no
		/// creature's.</summary>
		IUWTrapHost ByCreature(UWCreatureActor pOActor);

		/// <summary>A move trigger's firing with its mover as the one struck: the creature (pOActor), a thing in flight
		/// (piThing), or neither - each game's own host.</summary>
		IUWTrapHost ByMover(UWCreatureActor pOActor, int piThing);

		/// <summary>The tile of Roaming Sight's eye while it runs (a second place to be near for the timers); Nowhere
		/// otherwise.</summary>
		UWTilePos RoamingEyeTile { get; }
	}

	/// <summary>What the last late-trigger step did (the E4-8 compare and the self-check).</summary>
	public struct UWLateTriggerReport
	{
		/// <summary>The runes on the queue when it ran; Dropped when there was no spell host to fire them.</summary>
		public int Runes;

		public bool RunesDropped;

		/// <summary>The second game's plates were followed.</summary>
		public bool Plates;

		/// <summary>The timers' animation steps due, and whether they ran (not while time is frozen).</summary>
		public int TimerSteps;

		public bool TimersRan;

		/// <summary>The other move triggers on the queue when it ran.</summary>
		public int Triggers;
	}

	/// <summary>
	/// THE LEVEL'S ANIMATIONS WITH FRAMES LEFT (UWAnimationOverlay.Fate; phase E step E4-7c, 2026-12-07 - each picture's
	/// UWAnimationExpiry held its end until then): only a save made while such an effect ran brings one in, a blow's blood
	/// (put_effect, length 2) saved within a moment. Each ends when the session clock's running ticks reach its end (the
	/// frames' time, none while held or in a conversation), in the order they were put in.
	/// </summary>
	public sealed class UWAnimationExpiries
	{
		private struct Entry
		{
			public UWObject Object;

			public long EndAt;

			public bool Goes;
		}

		private readonly List<Entry> mOPending = new List<Entry>();

		/// <summary>The animations the last step ended.</summary>
		public List<UWObject> Ended { get; } = new List<UWObject>();

		/// <summary>Of those, the ones that went and were in the world (IUWWorld.Remove answered true).</summary>
		public HashSet<UWObject> Removed { get; } = new HashSet<UWObject>();

		public int Count => mOPending.Count;

		/// <summary>An animation ends piPitTicks of running time after plNow; pbGoes when it leaves the world then.</summary>
		public void Add(UWObject pOObject, long plNow, int piPitTicks, bool pbGoes)
		{
			if (pOObject != null)
				mOPending.Add(new Entry { Object = pOObject, EndAt = plNow + piPitTicks, Goes = pbGoes });
		}

		/// <summary>Whether the animation is still running.</summary>
		public bool IsPending(UWObject pOObject)
		{
			foreach (Entry lOEntry in mOPending)
			{
				if (lOEntry.Object == pOObject)
					return true;
			}

			return false;
		}

		/// <summary>The ends due at plNow, in the list's order (UWGameSession.StepAnimationExpiry).</summary>
		public void RunDue(long plNow, IUWWorld pIWorld)
		{
			Ended.Clear();
			Removed.Clear();

			for (int liAt = 0; liAt < mOPending.Count; liAt++)
			{
				Entry lOEntry = mOPending[liAt];

				if (plNow < lOEntry.EndAt)
					continue;

				mOPending.RemoveAt(liAt--);
				Ended.Add(lOEntry.Object);

				if (!lOEntry.Goes)
				{
					UWLevel lOLevel = pIWorld != null ? pIWorld.Level : null;

					if (lOLevel != null)
						lOLevel.Animations.Remove(lOEntry.Object);
				}
				else if (pIWorld != null && pIWorld.Remove(lOEntry.Object))
				{
					Removed.Add(lOEntry.Object);
				}
			}
		}
	}

	/// <summary>
	/// THE GAME TICK'S STEPS (cleanup plan 2, phase E step E4): each rule loop's rule part as a step of the session, called
	/// from the loop's old slot until E4-11 lets the session's tick call them in each game's recorded order. A step asks
	/// the tick's host its gates as it runs (D28); without a host every gate is open and a level is loaded.
	/// </summary>
	public sealed partial class UWGameSession
	{
		/// <summary>
		/// THE DOORS' STEP (E4-1, 2026-12-06; the loop was UWLevelLoader.LateUpdate, phase D step W9b): the frame's game
		/// time in fine ticks steps the moving doors on the original's grid (UWDoorActors.Advance); a held clock or an open
		/// conversation gives the frame none (UWSessionClock.FrameFineTicks), and without a level nothing is fed. Returns
		/// the fine ticks fed.
		/// </summary>
		/// <summary>The world the tick's steps ask (UWSessionWorld.LevelWorld: the core world since phase G step G-f3c-1, the
		/// host's UWWorld until then); null without a host or before a level is entered.</summary>
		private IUWWorld fTickWorld(IUWTickHost pIHost)
		{
			return pIHost != null ? World.LevelWorld : null;
		}

		public int StepDoors(IUWTickHost pIHost)
		{
			if (World.CurrentLevel == null)
				return 0;

			int liFine = Clock.FrameFineTicks;

			World.Doors.Advance(liFine);

			return liFine;
		}

		/// <summary>
		/// THE PLAYER'S STEP (E4-2, 2026-12-06; the loops were UWCharacter.Update and UWVitalsUw2.Update, phase E step E3c):
		/// the session's player host runs its frame on the session's clock (UWPlayerHost.RunFrame: the status, the game
		/// clock, the player ticks, the status pass; the noise is StepNoise's since E5e). The scene's gates before it - the first game's character
		/// not yet set up, the second game's record and level not there yet - stay with the loops until the tick (E4-11).
		/// Returns whether a host ran.
		/// </summary>
		/// <summary>
		/// THE FLASKS' STEP (cleanup plan 2 G-f4c-2, 2026-12-20; the first game's UWFlaskView after the player's step and the
		/// second game's screen in its late frame until then, on the engine's scaled frame time): the session's gauge
		/// (UWSessionPlayer.Flasks) moves by the frame's time while the world runs (none while held or talking, the engine's
		/// time scale 0), from the first game's vitals or the second game's record. Its rolls are the game's: a run without
		/// pictures draws them as the game does. Returns whether the gauge stepped.
		/// </summary>
		public bool StepFlasks()
		{
			UWSessionPlayer lOPlayer = PlayerState;
			float lfSeconds = Clock.FrameRuns ? (float)FrameRealSeconds : 0f;

			lOPlayer.FlasksMoved = false;

			if (Game.Game == UWGame.Uw2)
			{
				UWPlayerFile lOFile = lOPlayer.Record.FileUw2;

				if (lOFile == null)
					return false;

				lOPlayer.FlasksMoved = lOPlayer.Flasks.Step(lfSeconds, UWPlayerRecordUw2.Vitality(lOFile), UWPlayerRecordUw2.MaxVitality(lOFile),
					UWPlayerRecordUw2.Mana(lOFile), UWPlayerRecordUw2.MaxMana(lOFile));

				return true;
			}

			UWPlayerVitals lOVitals = lOPlayer.Vitals;

			if (lOVitals == null)
				return false;

			lOPlayer.FlasksMoved = lOPlayer.Flasks.Step(lfSeconds, lOVitals.CurrentHP, lOVitals.MaxHP, lOVitals.CurrentMana, lOVitals.MaxMana);

			return true;
		}

		/// <summary>
		/// THE SECOND GAME'S MINIMUM LIGHT OF THE PLAYER'S TILE (cleanup plan 2 G-f4c-2, 2026-12-20; UWWorldViewUw2's after
		/// the movement until then, from the camera's place): change_GrSq on every new square (uw2 motion/PHYSICS.C:801-808)
		/// sets the level's minimum from DL.DAT and the tile's light bit (UWDarknessUw2.TileMinimum) into the session's
		/// light, which the rules read (UWPlayerLight.RuleLevel: the exploration's band) and the picture follows. Without
		/// DL.DAT the levels have no minimum.
		/// </summary>
		public bool StepLightMinimumUw2()
		{
			UWLevel lOLevel = World.CurrentLevel;
			UWPlayerMotion lOMotion = PlayerState.Motion;

			if (Game.Game != UWGame.Uw2 || lOLevel == null || lOMotion == null || fDarknessUw2() == null)
				return false;

			UWTilePos lOAt = new UWTilePos(lOMotion.TileX, lOMotion.TileY);
			int liTile = lOAt.IsOnMap ? lOAt.Index : -1;

			if (World.LevelIndex == miLightLevel && liTile == miLightTile)
				return true;

			miLightLevel = World.LevelIndex;
			miLightTile = liTile;

			UWTile lOTile = lOAt.IsOnMap ? lOLevel.GetTile(lOAt.X, lOAt.Y) : null;
			bool lbBit = lOTile != null && UWDarknessUw2.TileLightBit(lOTile.RawTileData);

			PlayerState.Light.LevelMinimum = mODarknessUw2.TileMinimum(World.LevelIndex, lbBit);

			return true;
		}

		private int miLightLevel = -1;

		private int miLightTile = -1;

		private UWDarknessUw2 mODarknessUw2;

		private bool mbDarknessRead;

		/// <summary>DL.DAT of the session's data, read once; null without it.</summary>
		private UWDarknessUw2 fDarknessUw2()
		{
			if (mbDarknessRead)
				return mODarknessUw2;

			mbDarknessRead = true;

			string lsData = World.Data != null ? World.Data.DataPath : null;
			string lsFile = lsData != null ? System.IO.Path.Combine(lsData, UWDarknessUw2.FileName) : null;

			if (lsFile != null && System.IO.File.Exists(lsFile))
				mODarknessUw2 = new UWDarknessUw2(System.IO.File.ReadAllBytes(lsFile));
			else
				UWLog.Warning("[Session] No " + UWDarknessUw2.FileName + " - the levels have no minimum light.");

			return mODarknessUw2;
		}

		public bool StepPlayer()
		{
			UWPlayerHost lOHost = PlayerState.Host;

			if (lOHost == null)
				return false;

			lOHost.RunFrame(Clock);

			return true;
		}

		/// <summary>
		/// THE FIRST GAME'S WEAPON HAND, a step of the frame (cleanup plan 2 phase G step G-f3d-2, 2026-12-19; UWCharacter's
		/// weapon stage over UWWeaponView until then): drawing, sheathing and the swing's steps on the session clock's fine
		/// ticks, after the player's step (update_screen's adjust_weapon; D31), the fight mode the session player's drawn
		/// weapon. Not while the scene's seat holds the weapon (a conversation, a modal screen), nor before the hand has its
		/// steps.
		/// </summary>
		public bool StepWeaponSteps()
		{
			IUWAttackScene lIScene = Attack.Scene;

			if (!PlayerState.HasSwing || (lIScene != null && lIScene.HoldsWeapon))
				return false;

			PlayerState.Swing.Tick(Clock.FrameFineTicks, mOWeaponHand ?? (mOWeaponHand = new SessionWeaponHand(PlayerState)));

			return true;
		}

		private SessionWeaponHand mOWeaponHand;

		/// <summary>
		/// THE FIRST GAME'S WEAPON IN HAND FOLLOWS THE EQUIPMENT (cleanup plan 2 G-f4c-2, 2026-12-20; the attack seat's
		/// UpdateWeaponInHand in Interaction's frame until then): every frame with the weapon drawn, because the weapon can
		/// change in the middle of combat mode in the original (first the old one sheathed, then the new one drawn,
		/// UWWeaponSwing.SetWeaponType). A bow or a sling shows nothing (HasRangedWeapon); else the melee table's skill
		/// type picks the animation, an empty hand the fist of the main hand. Cheap: the swing only acts on a change.
		/// </summary>
		public bool StepWeaponInHand()
		{
			DataImport lOData = World.Data;

			if (Game.Game == UWGame.Uw2 || lOData == null || !PlayerState.HasSwing || !Command.IsFight)
				return false;

			UWInventoryModel lOInventory = PlayerState.Inventory;
			UWObject lOWeapon = lOInventory == null ? null : lOInventory.GetEquipped(lOInventory.MainHandSlot);
			int liWeaponId = lOWeapon == null ? UWCombat.FistObjectId : lOWeapon.ID;
			UWWeaponSwing lOSwing = PlayerState.Swing;

			// What was in view a moment ago decides whether the change needs the two motions; with a bow nothing was.
			bool lbNothingWasVisible = lOSwing.HasRangedWeapon;

			lOSwing.HasRangedWeapon = UWPlayerRangedRules.TryGetAmmunitionId(lOData, liWeaponId, out _);

			if (lOSwing.HasRangedWeapon)
				return true;

			WeaponTypes leType = WeaponTypes.RightHandFist;
			bool lbLeftHanded = lOInventory != null && lOInventory.IsLeftHanded;

			if (lOData.ObjectClassProperties.TryGetMeleeWeapon(liWeaponId, out UWObjectClassProperties.MeleeWeapon lOMelee))
				leType = UWCombat.GetWeaponTypeForWeapon(lOMelee, lbLeftHanded);
			else if (lbLeftHanded)
				leType = WeaponTypes.LeftHandFist;

			// An empty hand is the fist, not whatever was held before (per user, 2026-09-20).
			lOSwing.SetWeaponType(leType, lbNothingWasVisible);

			return true;
		}

		/// <summary>The first game's hand asks for the fight mode: the session player's drawn weapon.</summary>
		private sealed class SessionWeaponHand : IUWWeaponHand
		{
			private readonly UWSessionPlayer mOPlayer;

			public SessionWeaponHand(UWSessionPlayer pOPlayer)
			{
				mOPlayer = pOPlayer;
			}

			public bool IsCombatModeActive => mOPlayer.IsWeaponDrawn;
		}

		/// <summary>
		/// THE SECOND GAME'S WEAPON HAND, a step of the frame (G-f3d-2; the screen's late loop until then, adjust_weapon a
		/// step each eighth of a second): the fight command draws it, leaving it sheathes it, the kind in the hand taken
		/// where adjust_weapon asks (UWSessionPlayer.KindInHandUw2); a modal screen of the seat stands the swing. The fight
		/// command is the session's (UWSessionCommand, the drawn weapon); a seat may still put it away (the modern
		/// conversation) - without a seat it is the session's alone (cleanup plan 2 G-f4c-2: the hand stayed put away
		/// without a seat until then, and the run without Unity never drew the weapon).
		/// </summary>
		public bool StepWeaponUw2()
		{
			if (World.Data == null)
				return false;

			IUWAttackScene lIScene = Attack.Scene;
			UWObjectClassProperties lOClasses = World.Data.ObjectClassProperties;
			bool lbFight = Command.IsFight && (lIScene == null || lIScene.FightCommand);

			PlayerState.StepsUw2.Tick(Clock.FrameFineTicks, lbFight, lIScene != null && lIScene.IsModal,
				(out bool pbLefty) => PlayerState.KindInHandUw2(lOClasses, out pbLefty));

			return true;
		}

		/// <summary>
		/// THE SECOND GAME'S PLAYER STEP (cleanup plan 2, phase G step G-f3d-1, 2026-12-19; UWVitalsUw2's part before the rule
		/// until then): with the record and the game's data there, the vitals begin when the record is another or the player
		/// has none yet (UWSessionPlayer.BeginSecondGame from the session's data - the loader's until then), then the player's
		/// step. False while the record or the data is missing.
		/// </summary>
		public bool StepVitalsUw2()
		{
			if (PlayerState.Record.FileUw2 == null || World.Data == null)
				return false;

			if (PlayerState.IsSecondGameStartDue)
				PlayerState.BeginSecondGame(World.Data);

			return StepPlayer();
		}

		/// <summary>
		/// THE PENDING MOVE CARRIED OUT (new_player_pos, the pass's first handler; cleanup plan 2 phase E step E4b-7, both
		/// games' since E8c; the session's step since G-f3d-1, the level loader's part before the rule until then): a
		/// teleport recorded a move (UWLevelTravel.Request), the rest of its frame ran on the old place, and the move is made
		/// at the next frame's start. Only in a frame whose world runs (a conversation, a menu or a prompt keep it waiting;
		/// the night's black holds the clock but carries the move the night asked for, E10f D53) and not while a death runs
		/// (its return moves the player). The carrying out is the scene's travel seat (IUWWorldScene.TravelSeat: the level
		/// loader builds the level); without one the move stays pending. Returns whether a move was started.
		/// </summary>
		public bool StepNewPlayerPos()
		{
			if (!Travel.HasPending)
				return false;

			if ((!Clock.FrameRuns && !UWClockHolds.IsHeldOnlyBy(UWClockHolds.NightHold)) || Flow.IsDying)
				return false;

			// The session's seat, with or without a scene (G-f4c-1); a world to travel from.
			IUWTravelSeat lISeat = World.LevelWorld != null ? World.TravelSeat : null;

			if (lISeat == null)
				return false;

			Travel.RunPending(this, lISeat);

			return true;
		}

		/// <summary>The player's Speed among the active spells halved the world's slot advances in the last walk
		/// (114998-115008); the creatures' and the flights' pictures read it for their step time.</summary>
		public bool PlayerHasSpeed { get; private set; }

		/// <summary>The walk's copy of the creature list: a creature may leave it in its own update.</summary>
		private readonly List<UWCreatureActor> mOCreatureWalk = new List<UWCreatureActor>();

		/// <summary>The creatures and flights the active list's walk stepped this pass (E4b-2).</summary>
		private readonly HashSet<UWCreatureActor> mOWalkedCreatures = new HashSet<UWCreatureActor>();

		private readonly HashSet<UWFlight> mOWalkedFlights = new HashSet<UWFlight>();

		/// <summary>More places than this in one walk is a list that keeps refilling itself: the walk stops (a guard, never
		/// seen; the list has at most 256 entries).</summary>
		private const int MobileWalkLimit = 4 * 256;

		/// <summary>
		/// THE CREATURES' STEP (E4-4, 2026-12-06; the loop was UWCritterDriver.Update): the creatures' clock advances by
		/// the frame's game time (halved under the player's Speed, none under Freeze Time), and the mobiles run the updates
		/// they are due. Nothing walks while a conversation is open. Returns the clock's units.
		///
		/// THE MOBILES' WALK (E4b-2, 2026-12-07, D7 decided anew per user: the active list): ONE walk over the level's active
		/// list (UWLevel.ActiveMobiles) as ProcessMobileObjects_seg007_1798_3868 walks it - creatures and things in flight
		/// mixed in the list's order, the live list: an entry taken out in a step gets the last one in its place, which is
		/// walked next, and an entry added in the walk (a creature a trap made, a missile fired) is walked in the same pass
		/// when due. Until then all creatures went first in the order they came into the world (D7's spawn order), then all
		/// flights. A creature or flight without a place on the list (no free slot) runs after the walk, as before.
		/// </summary>
		public int StepCreatures(IUWTickHost pIHost)
		{
			mbTalkingAtWalk = UWClockHolds.IsTalking;

			if (mbTalkingAtWalk)
				return 0;

			return fWalkCreatures(Clock.FrameTicks, false, pIHost);
		}

		/// <summary>A conversation was open as the frame's creatures' step began: the scheduler's gate takes it from there
		/// (the loop asked once for both, D28 keeps it so), the held clock it asks itself after the walk.</summary>
		private bool mbTalkingAtWalk;

		/// <summary>
		/// THE SCHEDULER'S STEP (E4-5, 2026-12-06; in UWCritterDriver.Update after the walk since cleanup step 3.4): what is
		/// due at the session clock's time runs (UWWorldScheduler.Run, on the ticks the clock's frame began with). The
		/// world runs where no conversation was open as the creatures' step began and the clock is not held now; else
		/// only the conversation waits count the frame. Returns whether the world ran.
		/// </summary>
		public bool StepScheduler(IUWTickHost pIHost)
		{
			bool lbWorldRuns = !mbTalkingAtWalk && !UWClockHolds.IsHeld;

			Schedule.Run(lbWorldRuns);

			return lbWorldRuns;
		}

		/// <summary>
		/// THE VICTORY CHECK IS DUE (the original's change bit 0x400 of the 3D view, handler 10: check_victory; phase E step
		/// E4b-8): set by the last talisman's destruction (mob_to_static's editchng(0x400)), the end trap (EndGameMode,
		/// TRIGGER.C) and the full refresh a world's build is (editchng(0x7FFE): the start of a loaded or new game, a level
		/// change) - so a save with the counter at 0 still swirls into the void right after loading. A new session starts
		/// with it set. Not set (the original's full refresh does it too): the return from a conversation or another screen,
		/// which cannot bring the counter to 0.
		/// </summary>
		public bool VictoryCheckDue { get; private set; } = true;

		/// <summary>The end trap's mode (EndGameMode_dseg_1C8F, the trap's owner + 1): the check plays the victory.</summary>
		public int EndGameMode { get; private set; }

		/// <summary>What the last victory check found, for the scene's part after the stage.</summary>
		public UWVictoryOutcome LastVictory { get; private set; }

		/// <summary>editchng(0x400): the victory check runs at the next frame's start.</summary>
		public void FlagVictoryCheck()
		{
			VictoryCheckDue = true;
		}

		/// <summary>The end trap (TRIGGER.C, trap 0x3F): EndGameMode set and the check flagged; the victory plays there.</summary>
		public void FlagEndGame(int piMode)
		{
			EndGameMode = piMode;
			VictoryCheckDue = true;
		}

		/// <summary>
		/// THE FIRST GAME'S VICTORY CHECK (check_victory, game/SKILLS.C; E4-5, ONLY WHEN FLAGGED and before the doors since
		/// E4b-8, as the original runs it as the 3D view's handler 10 after new_player_pos and before check_physics, and only
		/// for its change bit 0x400; until E4b-8 every running frame after the scheduler). On a running frame with the world
		/// built: the end trap's mode plays the victory (Win, the scene's UWEndSeat.PlayEnd), else the talisman counter at
		/// 0 with no launch under way starts the journey into the void (Launch, UWEndgame.LaunchIntoVoid). The flag waits
		/// for a running frame and is spent by the check. Never in the second game.
		/// </summary>
		public UWVictoryOutcome StepVictory(IUWTickHost pIHost)
		{
			LastVictory = UWVictoryOutcome.None;

			if (!VictoryCheckDue)
				return LastVictory;

			if (!Game.End.ChecksVictory)
			{
				VictoryCheckDue = false;

				return LastVictory;
			}

			if (!Clock.FrameRuns || UWClockHolds.IsHeld || UWClockHolds.IsTalking || !World.HasWorld)
				return LastVictory;

			VictoryCheckDue = false;

			if (Flow.IsEnding)
				return LastVictory;

			if (EndGameMode != 0)
			{
				EndGameMode = 0;
				LastVictory = UWVictoryOutcome.Win;
			}
			else if (UWEndgameRules.AllTalismansGone() && !Endgame.IsLaunching)
				LastVictory = UWVictoryOutcome.Launch;

			return LastVictory;
		}

		/// <summary>
		/// THE VICTORY CHECK AND WHAT IT FOUND (cleanup plan 2, phase G step G-f3d-1, 2026-12-19; the level loader's part after
		/// the rule until then): the end trap's victory is the scene's end (IUWWorldScene.PlayEnd: the cutscene and the
		/// screens); the journey into the void is the session's sequence (Endgame.Launch) on the session's world and
		/// scheduler, the view taken through the scene's camera (IUWWorldScene.EndgameCamera) at its step time - without a
		/// scene the flight runs without a camera and goes to black through the session's black.
		/// </summary>
		public UWVictoryOutcome StepVictoryAndAct(IUWTickHost pIHost)
		{
			UWVictoryOutcome leFound = StepVictory(pIHost);
			IUWWorldScene lIScene = World.Scene;

			if (leFound == UWVictoryOutcome.Win)
			{
				lIScene?.PlayEnd();
			}
			else if (leFound == UWVictoryOutcome.Launch)
			{
				UWEndgameSequence.IHost lICamera = lIScene != null ? lIScene.EndgameCamera() : null;
				float lfStepSeconds = lIScene != null ? lIScene.MoongateStepSeconds : UWMoongateFlight.DefaultStepSeconds;

				Endgame.Launch(World.LevelWorld, lICamera ?? new UWEndgameSequence.NoCamera(this), Schedule, lfStepSeconds);
			}

			return leFound;
		}

		/// <summary>THE EASY MOVE'S STEP (seg034_2F89_334): 64 ticks, four units, halved under Speed. Its gate (the first
		/// game's conversation) stays with the movement's caller until E4-10.</summary>
		public int StepCreaturesFixed(IUWTickHost pIHost)
		{
			return fWalkCreatures(0, true, pIHost);
		}

		private int fWalkCreatures(int piTicks, bool pbFixedStep, IUWTickHost pIHost)
		{
			UWCritterClock lOClock = CritterClock;

			if (lOClock == null)
				return 0;

			PlayerHasSpeed = fPlayerHasSpeed();

			bool lbFrozen = UWSessionPlayer.IsTimeFrozen;
			int liUnits = pbFixedStep ? lOClock.AdvanceFixedStep(PlayerHasSpeed, lbFrozen) : lOClock.Advance(piTicks, PlayerHasSpeed, lbFrozen);

			if (liUnits == 0)
				return 0;

			UWLevelActors lOActors = World.Actors;
			UWMobileWorld lOFlights = World.Motion != null ? World.Motion.Mobile : null;
			IUWWorld lIWalkWorld = fTickWorld(pIHost);
			UWLevel lOLevel = lIWalkWorld != null ? lIWalkWorld.Level : null;
			IReadOnlyList<int> lOActive = lOLevel != null ? lOLevel.ActiveMobiles : null;

			mOWalkedCreatures.Clear();
			mOWalkedFlights.Clear();

			WalkActiveList(lOActive, piIndex => fStepMobile(piIndex, lOActors, lOFlights, lOClock, pIHost));

			mOCreatureWalk.Clear();
			mOCreatureWalk.AddRange(lOActors.Active);

			for (int liAt = 0; liAt < mOCreatureWalk.Count; liAt++)
			{
				UWCreatureActor lOActor = mOCreatureWalk[liAt];

				if (lOActors.IsInWorld(lOActor) && !mOWalkedCreatures.Contains(lOActor))
					lOActor.RunDueUpdates(lOClock);
			}

			if (lOFlights != null)
				lOFlights.RunDue(World.Motion.ObjectMotion, lOClock, World.Motion.FlightStepped, mOWalkedFlights);

			return liUnits;
		}

		/// <summary>
		/// ProcessMobileObjects' walk over the live active list (E4b-2): pfStep for each entry in the list's order; an entry
		/// taken out in a step has the last one in its place (seg027_2861_A83), which is walked next (the original's p--),
		/// and an entry added in a step stands at the end and is walked in the same walk. Returns the steps made.
		/// </summary>
		public static int WalkActiveList(IReadOnlyList<int> pOList, Action<int> pfStep)
		{
			int liVisits = 0;

			if (pOList == null || pfStep == null)
				return 0;

			for (int liAt = 0; liAt < pOList.Count && liVisits < MobileWalkLimit; liVisits++)
			{
				int liIndex = pOList[liAt];

				pfStep(liIndex);

				if (liAt < pOList.Count && pOList[liAt] == liIndex)
					liAt++;
			}

			return liVisits;
		}

		/// <summary>The mobile at a place of the active list runs its due updates, once a walk: the creature of that index in
		/// the world, else the flight holding that slot (E4b-2). The player's own entry runs nothing here.</summary>
		private void fStepMobile(int piIndex, UWLevelActors pOActors, UWMobileWorld pOFlights, UWCritterClock pOClock, IUWTickHost pIHost)
		{
			if (piIndex <= UWLevelActors.PlayerIndex)
				return;

			UWCreatureActor lOActor = pOActors.AtIndex(piIndex);

			if (lOActor != null && pOActors.IsInWorld(lOActor))
			{
				if (mOWalkedCreatures.Add(lOActor))
					lOActor.RunDueUpdates(pOClock);

				return;
			}

			UWFlight lOFlight = pOFlights != null ? pOFlights.FlightInSlot(piIndex) : null;

			if (lOFlight != null && mOWalkedFlights.Add(lOFlight))
				pOFlights.RunDueOne(lOFlight, World.Motion.ObjectMotion, pOClock, World.Motion.FlightStepped);
		}

		/// <summary>The Speed effect among the player's active spells (class 11; UWMiscSpellRules.SpeedEffectMinor).</summary>
		private bool fPlayerHasSpeed()
		{
			UWPlayerVitals lOVitals = PlayerState.Vitals;

			if (lOVitals == null || lOVitals.ActiveSpells == null)
				return false;

			foreach (UWActiveSpellEffect lOSpell in lOVitals.ActiveSpells)
			{
				if (lOSpell.MajorClass == UWMiscSpellRules.MajorClass && lOSpell.MinorClass == UWMiscSpellRules.SpeedEffectMinor)
					return true;
			}

			return false;
		}

		/// <summary>The player's death detected (E4-3): the session player's vitals listened to, a pending death taken.</summary>
		public UWDeathWatch DeathWatch { get; } = new UWDeathWatch();

		/// <summary>
		/// THE DEATH'S DETECTION (E4-3, 2026-12-06; the loops were UWDeath.Update and UWDeathUw2.Update): listens to the
		/// session player's vitals and takes a pending death where the game's gates are open - in both games no death's
		/// flow running (Flow.IsDying); the first game also waits for the world and for its end to end (Flow.IsEnding), the
		/// second for a conversation (as each game's loop waited). Both games wait while a faded move is asked for or fades
		/// (E10f D55): the original's new_player_pos makes it inside one call, fadeout3d, the move, fadein3d, and no death is
		/// asked for in between - ours took the death on the old level while the move waited (E10 candidate 8, the second
		/// game's death in the Void). Returns whether the death is due (DeathWatch.DeathDue raised); the flow is the game's
		/// (E10).
		/// </summary>
		public bool StepDeathDetection(IUWTickHost pIHost)
		{
			DeathWatch.Watch(PlayerState.Vitals);

			bool lbMay = !Flow.IsDying && !Travel.IsFading && !(Travel.HasPending && Travel.Pending.Fade);

			lbMay &= Game.Death.MayTakeDeath(UWClockHolds.IsTalking, Flow.IsEnding, World.HasWorld && PlayerState.Vitals != null);

			return DeathWatch.Take(lbMay);
		}

		/// <summary>
		/// THE DEATH'S STEP (cleanup plan 2, phase G step G-f3d-1, 2026-12-19; UWDeath's and UWDeathUw2's parts after the rule
		/// until then): the detection, and a death due starts the core's flow (UWDeathFlow with the game's rows) with its facts
		/// from the session - the level and its number, the level count and the levels from the session's data, the second
		/// game's record, the vitals - over the scene's death seat (IUWDeathSeat: the music, the jail, the bones, the
		/// cutscene, the move, the menu). A SCENE WITHOUT A SEAT LEAVES THE DEATH WAITING: it is not taken, as nothing could
		/// carry it out. WITHOUT A SCENE the session's own seat takes it (UWSessionDeathSeat, G-f4c-2; the death waited too
		/// until then). Returns whether a death was taken.
		/// </summary>
		public bool StepDeath(IUWTickHost pIHost)
		{
			IUWDeathSeat lISeat = World.Scene != null ? World.Scene.DeathSeat : World.LevelWorld != null ? World.OwnDeathSeat : null;

			DeathWatch.Watch(PlayerState.Vitals);

			if (lISeat == null)
				return false;

			if (!StepDeathDetection(pIHost))
				return false;

			DataImport lOData = World.Data;
			UWDeathFacts lOFacts = new UWDeathFacts
			{
				Level = World.LevelIndex + 1,
				LevelCount = lOData != null && lOData.Levels != null ? lOData.Levels.Count : 0,
				CurrentLevel = World.CurrentLevel,
				LevelAt = piIndex => lOData != null && lOData.Levels != null && piIndex >= 0 && piIndex < lOData.Levels.Count
					? lOData.Levels[piIndex] : null,
				FileUw2 = PlayerState.Record.FileUw2,
				Vitals = PlayerState.Vitals
			};

			lISeat.Dying(this, lOFacts);
			new UWDeathFlow(this, Game.Death, lISeat, lOFacts).Run();

			return true;
		}

		/// <summary>The frame the flights' touch step last ran in.</summary>
		private int miFlightTouchFrame = -1;

		/// <summary>
		/// THE FLIGHTS' TOUCH AT THE LAUNCH (E4-7a, 2026-12-07; each flight's picture asked it in its Update): once a frame,
		/// every shown flight still touching the player since its launch lets go when he is out of its reach
		/// (UWMobileWorld.UpdatePlayerTouches). Any flight's picture may call it; the first in the frame runs it. Returns
		/// whether it ran.
		/// </summary>
		public bool StepFlightTouch(IUWTickHost pIHost)
		{
			if (miFlightTouchFrame == Frame)
				return false;

			miFlightTouchFrame = Frame;

			UWMobileWorld lOFlights = World.Motion != null ? World.Motion.Mobile : null;

			if (lOFlights != null)
				lOFlights.UpdatePlayerTouches();

			return true;
		}

		/// <summary>The frame the glowing rocks' step last ran in.</summary>
		private int miRockFrame = -1;

		/// <summary>The rocks near the player in the last step and in this one.</summary>
		private HashSet<UWObject> mORocksNear = new HashSet<UWObject>();

		private HashSet<UWObject> mORocksNearBefore = new HashSet<UWObject>();

		private readonly List<UWObject> mORockWalk = new List<UWObject>();

		private readonly List<UWTilePos> mORockTiles = new List<UWTilePos>();

		/// <summary>The feet's world point at the last step (the world's units: east, up, north).</summary>
		private float mfRockFeetX;

		private float mfRockFeetY;

		private float mfRockFeetZ;

		private bool mbRockHasFeet;

		/// <summary>The rocks the last step gathered (the E4-7b compare).</summary>
		public List<UWObject> RocksGathered { get; } = new List<UWObject>();

		/// <summary>
		/// THE GLOWING ROCKS GATHERED BY TOUCH (E4-7b, 2026-12-07; each rock's UWTouchGather asked it in its Update): once a
		/// frame, in the first game, every glowing rock lying on the player's tile or a neighbour that the moving player
		/// touches (UWGlowingRockRules.Touches) joins the rock he carries (TryGather) and leaves the world (IUWWorld.Remove).
		/// The player moves when his feet moved since the last step - a rock that was not near him then counts as moved over,
		/// as each rock kept its own last feet before. THE PLACE IS THE MOTION CORE'S (D21): the feet's fine point, not the
		/// body drawn between two steps; the rock's height its stored zpos. Any rock may call it; the first in the frame runs
		/// it. Returns whether it ran.
		/// </summary>
		public bool StepRockGather(IUWTickHost pIHost)
		{
			if (miRockFrame == Frame)
				return false;

			miRockFrame = Frame;
			RocksGathered.Clear();

			if (!Game.Objects.GathersGlowingRocks)
				return true;

			IUWWorld lIWorld = fTickWorld(pIHost);
			UWPlayerMotion lOMotion = PlayerState.Motion;
			UWInventoryModel lOInventory = PlayerState.Inventory;
			UWLevel lOLevel = lIWorld != null ? lIWorld.Level : null;

			if (lOLevel == null || lOLevel.TileData == null || PlayerState.Vitals == null || lOMotion == null || lOInventory == null)
				return true;

			float lfX = (lOMotion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
			float lfY = lOMotion.FineZ * UWWorldScale.UnitsPerOriginalUnit;
			float lfZ = (lOMotion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
			float lfDX = lfX - mfRockFeetX;
			float lfDY = lfY - mfRockFeetY;
			float lfDZ = lfZ - mfRockFeetZ;
			bool lbMoved = !mbRockHasFeet || (lfDX * lfDX) + (lfDY * lfDY) + (lfDZ * lfDZ)
				> UWGlowingRockRules.MoveThreshold * UWGlowingRockRules.MoveThreshold;

			mfRockFeetX = lfX;
			mfRockFeetY = lfY;
			mfRockFeetZ = lfZ;
			mbRockHasFeet = true;

			HashSet<UWObject> lOSwap = mORocksNearBefore;

			mORocksNearBefore = mORocksNear;
			mORocksNear = lOSwap;
			mORocksNear.Clear();
			mORockWalk.Clear();
			mORockTiles.Clear();

			for (int liY = lOMotion.TileY - 1; liY <= lOMotion.TileY + 1; liY++)
			{
				for (int liX = lOMotion.TileX - 1; liX <= lOMotion.TileX + 1; liX++)
				{
					UWTile lOTile = liX >= 0 && liY >= 0 && liX < 64 && liY < 64 ? lOLevel.GetTile(liX, liY) : null;

					if (lOTile == null || lOTile.ObjectsInTile == null)
						continue;

					foreach (UWObject lOObject in lOTile.ObjectsInTile)
					{
						if (lOObject == null || !UWGlowingRockRules.IsGatheredByTouch(lOObject.ID))
							continue;

						mORocksNear.Add(lOObject);
						mORockWalk.Add(lOObject);
						mORockTiles.Add(new UWTilePos(liX, liY));
					}
				}
			}

			UWTileQueries lOTiles = lIWorld.Tiles;
			UWCommonObjectProperties lOCommon = lIWorld.Data != null ? lIWorld.Data.CommonObjectProperties : null;
			int liBodyHeightZ = UWGlowingRockRules.PlayerBodyHeightZ(lOCommon);

			for (int liAt = 0; liAt < mORockWalk.Count; liAt++)
			{
				UWObject lORock = mORockWalk[liAt];

				if (!lbMoved && mORocksNearBefore.Contains(lORock))
					continue;

				if (!UWGlowingRockRules.Touches(lOTiles, lOCommon, lORock, mORockTiles[liAt], lfX, lfZ, lOMotion.FeetZPos, liBodyHeightZ))
					continue;

				if (!UWGlowingRockRules.TryGather(lORock, lOInventory, lOLevel))
					continue;

				lIWorld.Remove(lORock);
				lOInventory.NotifyChanged();
				mORocksNear.Remove(lORock);
				RocksGathered.Add(lORock);
			}

			return true;
		}

		/// <summary>The level's animations with frames left, in the order they were put in (E4-7c).</summary>
		public UWAnimationExpiries Expiries { get; } = new UWAnimationExpiries();

		/// <summary>The frame the animation expiry's step last ran in.</summary>
		private int miExpiryFrame = -1;

		/// <summary>
		/// THE ANIMATIONS' EXPIRY (E4-7c, 2026-12-07; each animated object's UWAnimationExpiry asked it in its Update): once
		/// a frame, every animation on the list whose length the session clock's running ticks have passed ends -
		/// update_animobj's toast_animobj: one that goes leaves the world (IUWWorld.Remove; Expiries.Removed says whether it
		/// was there), one of a class without the remove flag stays on its picture and leaves the level's animation list.
		/// What ended is in Expiries.Ended until the next step, for the pictures. Any expiry may call it; the first in the
		/// frame runs it. Returns whether it ran.
		/// </summary>
		public bool StepAnimationExpiry(IUWTickHost pIHost)
		{
			if (miExpiryFrame == Frame)
				return false;

			miExpiryFrame = Frame;
			Expiries.RunDue(Clock.RunTicks, fTickWorld(pIHost));

			return true;
		}

		/// <summary>What the last late-trigger step did.</summary>
		public UWLateTriggerReport LastLateTriggers { get; private set; }

		/// <summary>
		/// THE LATE TRIGGERS (E4-8, 2026-12-07; the loop was UWMotionHost.LateUpdate): at the frame's end, after every step -
		/// the runes the movers met (UWRuneRulesUw2.Touch through the second game's spell host; without one the queue is
		/// emptied), in the second game the plates of the movers' changes of square (UWTrapRulesUw2.MoverMoved, PlayerSetUp)
		/// and the timers on the game clock (TickTimers: none while time is frozen; the player's floor tile and Roaming
		/// Sight's eye the places to be near), then the move triggers creatures and things met (each game's move trigger
		/// with the mover as the one struck). Nothing without the flights' world or before a level's hosts are there.
		/// </summary>
		public void StepLateTriggers(IUWTickHost pIHost)
		{
			UWLateTriggerReport lOReport = default;
			UWMobileWorld lOMobile = World.Motion != null ? World.Motion.Mobile : null;

			LastLateTriggers = lOReport;

			if (lOMobile == null)
				return;

			IUWLateTriggerHost lITriggers = pIHost != null ? pIHost.LateTriggers : null;
			IUWWorld lIWorld = fTickWorld(pIHost);
			IUWTrapVariant lITraps = Game.Traps;

			// The runes.
			if (lOMobile.PendingRunes > 0 && lITriggers != null)
			{
				IUWSpellHost lISpells = lIWorld != null ? lITriggers.RuneSpells : null;

				lOReport.Runes = lOMobile.PendingRunes;

				if (lISpells == null)
				{
					lOReport.RunesDropped = true;
					lOMobile.FireRunes(null);
				}
				else
				{
					lOMobile.FireRunes((pORune, pOActor, pbCreature) =>
					{
						// The actor's own creature object (G-f3c-2; the late trigger host's CreatureOf until then).
						UWObject lOCreature = pOActor != null && pOActor.HasOwnData ? pOActor.Npc : null;

						if (pbCreature && lOCreature == null)
							return;

						UWRuneRulesUw2.Touch(pORune, lOCreature, lISpells);
					});
				}
			}

			UWLevel lOLevel = lIWorld != null ? lIWorld.Level : null;

			// The plates and timers (the second game's; IUWTrapVariant.StepPlatesAndTimers since twins Z1).
			if (lITriggers != null && lOLevel != null)
				lITraps.StepPlatesAndTimers(lOMobile, lIWorld, lOLevel, lITriggers, Schedule.Now,
					PlayerState.Vitals != null && PlayerState.Vitals.TimeIsFrozen, ref lOReport);

			// The move triggers creatures and things met.
			if (lOMobile.PendingOtherTriggers > 0 && lITriggers != null)
			{
				lOReport.Triggers = lOMobile.PendingOtherTriggers;
				lOMobile.FireOtherTriggers((pOTrigger, pOActor, piThing) =>
					lITraps.FireMoveTrigger(pOTrigger, lITriggers.ByMover(pOActor, piThing)));
			}

			LastLateTriggers = lOReport;
		}

		/// <summary>The player's movement (E4-10): the stepper, the state before the last step, the held fall damage.</summary>
		public UWSessionMovement Movement { get; } = new UWSessionMovement();

		/// <summary>
		/// THE MOVEMENT (E4-10, 2026-12-07; the loop was UWPlayerMovement.Update): the motion's switches, the frame's ticks,
		/// the player's values the motion reads, the command the input builds, the steps and their results
		/// (UWSessionMovement.Step). False when nothing ran (no motion, or the second game's blink). The picture writes the
		/// transform after it, and then StepMovementTriggers fires the move triggers the steps met.
		/// </summary>
		public bool StepMovement(IUWTickHost pIHost, in UWMovementSwitches pOSwitches, IUWMovementInput pIInput)
		{
			return Movement.Step(this, pIHost, pOSwitches, pIInput);
		}

		/// <summary>The player's move triggers the steps met, then the held fall damage (UWSessionMovement.StepTriggers).</summary>
		public void StepMovementTriggers(IUWTickHost pIHost)
		{
			Movement.StepTriggers(this, pIHost);
		}

		/// <summary>One command of the easy movement (UWSessionMovement.EasyMove); true when it moved.</summary>
		public bool EasyMove(IUWTickHost pIHost, int piCommand, bool pbInputBlocked)
		{
			return Movement.EasyMove(this, pIHost, piCommand, pbInputBlocked);
		}

		/// <summary>The ground under the player (E4-9): swimming, lava, the swim counter, the second game's noise, the
		/// automap and the band.</summary>
		public UWSessionTerrain Terrain { get; } = new UWSessionTerrain();

		/// <summary>
		/// THE TERRAIN RULES (E4-9, 2026-12-07; the loop was UWPlayerTerrain.Update): the core's contact decides swimming and
		/// lava, the swim counter follows it into the record, the lava rolls on the world's running time, the second game's
		/// make_noise runs at its twenty calls a second, and the automap and the original's render band read the motion
		/// core's tile, place and heading (D21) - UWSessionTerrain.Step. The view stays the picture's.
		/// </summary>
		public void StepTerrain(IUWTickHost pIHost)
		{
			Terrain.Step(this, pIHost);
		}

		/// <summary>The player's noise for the creatures (make_noise, after parse_effect in move_physics; phase E step E5e):
		/// the session player's host on the clock's running frames (UWPlayerHost.TickNoise).</summary>
		public void StepNoise()
		{
			UWPlayerHost lOHost = PlayerState.Host;

			if (lOHost != null)
				lOHost.TickNoise(Clock);
		}

		/// <summary>An easy-movement step's footstep at once (make_noise with easy, both games since E9d, from the movement).</summary>
		public void EasyStepNoise()
		{
			Terrain.NoiseCall(this, true);
		}

		/// <summary>The vitals' SwimCheckDue on the player tick: the swim check and the drowning (UWSessionTerrain.RunSwimCheck).</summary>
		public void RunSwimCheck(IUWTickHost pIHost)
		{
			Terrain.RunSwimCheck(this, fTickWorld(pIHost));
		}

		/// <summary>duration_check's Killorn countdown on the session's record (the second game, G6; phase E2 step E10d - a
		/// lambda of UWVitalsUw2 read the rule until then): the step the scene shows (the shake, the crash).</summary>
		public UWVoidRulesUw2.CountdownEnum StepKillornCountdown(bool pbTimeStopped)
		{
			return UWVoidRulesUw2.KillornCountdown(PlayerState.Record.FileUw2, pbTimeStopped);
		}

		/// <summary>duration_check's sleepbits on the session's record, one down (the second game, G6; phase E2 step E10d):
		/// true when they reached 0 in the Void - punt_void is due.</summary>
		public bool StepSleepBits()
		{
			UWPlayerFile lOFile = PlayerState.Record.FileUw2;

			return lOFile != null && UWVoidRulesUw2.TickSleep(lOFile);
		}

		/// <summary>The Void's count of its game ticks (fractions carried over).</summary>
		private readonly UWVoidRules mOVoid = new UWVoidRules();

		/// <summary>The world's running time at the last Void step, in PIT ticks (UWWorldScheduler.RunTicks).</summary>
		private long mlVoidLastRunTicks;

		/// <summary>An effect of the Void came (E4-6): the flash, the quake and the compass are the picture's; the drain
		/// follows in the step, through the session player's damage pipeline.</summary>
		public event Action<UWVoidRules.Effect> VoidEffectDue;

		/// <summary>The Void's game ticks the last step ran (0 when it rested).</summary>
		public int VoidTicks { get; private set; }

		/// <summary>
		/// THE ETHEREAL VOID'S EFFECTS (E4-6, 2026-12-06; the loop was UWVoidEffects.Update): the first game's level 9 runs
		/// the Void's game ticks on the world's running time at the rule set's vitals.void.ticksPerSecond; each tick's roll
		/// (UWVoidRules.Tick, on the session player's hit points) raises VoidEffectDue and then takes the drain through the
		/// damage pipeline (UWDamageRequest.VoidDrain). The count starts afresh off level 9 and while the view is off; a
		/// frame without running time leaves it. Returns whether the player is in the Void (the compass stands still there).
		/// </summary>
		public bool StepVoid(IUWTickHost pIHost)
		{
			long llNow = Schedule.RunTicks;

			// A new game or a loaded one starts its clock again: no time has passed.
			int liPitTicks = llNow >= mlVoidLastRunTicks ? (int)Math.Min(int.MaxValue, llNow - mlVoidLastRunTicks) : 0;

			mlVoidLastRunTicks = llNow;
			VoidTicks = 0;

			if (!Game.Player.HasVoidDrain)
				return false;

			bool lbInVoid = World.LevelIndex == Rules.Levels.Void;
			bool lbShown = pIHost == null || pIHost.IsViewShown;

			if (!lbInVoid || liPitTicks <= 0 || !lbShown)
			{
				if (!lbInVoid || !lbShown)
					mOVoid.Reset();

				return lbInVoid;
			}

			VoidTicks = mOVoid.Advance(liPitTicks, Rules.Vitals.Void.TicksPerSecond);

			for (int liTick = 0; liTick < VoidTicks; liTick++)
			{
				UWPlayerVitals lOVitals = PlayerState.Vitals;

				if (!UWVoidRules.Tick(lOVitals != null ? lOVitals.CurrentHP : 0, out UWVoidRules.Effect lOEffect))
					continue;

				VoidEffectDue?.Invoke(lOEffect);

				if (lOVitals != null && lOEffect.Drain > 0)
					UWDamagePipeline.Apply(lOVitals, UWDamageRequest.VoidDrain(lOEffect.Drain));
			}

			return lbInVoid;
		}
	}
}
