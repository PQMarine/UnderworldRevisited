#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Sleeping (player_sleep, UnderworldExhumed SKILLS.C). Engine-free.
    ///
    /// THREE WAYS, as the original's "how": camping without a bedroll (F10 with none carried),
    /// in the bedroll (using it, or F10 with one carried), or passing out drunk. Only the bedroll
    /// gives the COMFORT that a full belly needs to make a night restful (comfort = hunger above
    /// 0x40 AND the bedroll).
    ///
    /// THE SEQUENCE, step by step as in the reference:
    ///
    ///   1. Is the player dry and on solid ground at all? Otherwise just a message.
    ///   2. Is anyone hostile nearby who has noticed the player? Then no sleep either.
    ///   3. "You make camp." and "You go to sleep."
    ///   4. Two to six hours pass. Active spells end.
    ///   5. Poison takes its toll all at once: (poison + 1) * poison / 2 damage, then it is gone.
    ///   6. Do enemies come upon the sleeper? Then sleep is interrupted - less recovery,
    ///      more hunger.
    ///   7. Otherwise time passes for the level's creatures (UWLevelExit.PassTime) and the
    ///      respawner runs; then more hours, seven to ten in total; longer when vitality is low.
    ///      Then recovery, and hunger strikes.
    ///   8. A dream of Garamon if one is due, otherwise 1.5 seconds of black (see Dream);
    ///      whoever passed out neither dreams nor waits.
    ///
    /// RECOVERY (see UWPlayerVitals.RegenerateOnSleep): regen = 2 + fatigue / 2, at most 5;
    /// the hit points get the share regen + regen * comfort - 1, the mana six and then the share
    /// regen + (regen + 1) * comfort - 1 - a night always heals, a comfortable one twice as much.
    /// A starving sleeper gets nothing and two points of damage.
    ///
    /// THE DOORS: every open door of the level shuts with a chance of three in ten (DoClosingDoors),
    /// as if someone closed it in the night, and up to twenty far objects are tidied away
    /// (Obj_GarbageCollect). The monster respawner runs, and the carried lights burn down while
    /// asleep (BurnCarriedLights).
    ///
    /// THE WORLD INSTEAD OF A HOST: the night asks IUWWorld for everything around the sleeper -
    /// the player's motion state, tile and inventory, the creatures near him, the doors, the
    /// level's own time - and shows itself through the world's presentation.
    /// </summary>
    public sealed class UWSleepRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SleepRules).</summary>
        public UWSleepRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The last night's comfort (sleepfactor): 1 well fed in a bed or bedroll. The second game's dream reads
        /// it after the night (UWStoryRulesUw2.PickDream).</summary>
        public int LastComfort
        {
            get => _session.Quirks.LastComfort;
            private set => _session.Quirks.LastComfort = value;
        }

        /// <summary>The bedroll (UWObjectIds.Bedroll).</summary>
        public const int BedrollObjectId = UWObjectIds.Bedroll;

        /// <summary>Player ticks a sleeping hour counts for the lights (0xB4).</summary>
        public const int SleepTicksPerHour = 180;

        // Messages from string block 1, in OUR numbering - i.e. one above each of the reference's
        // numbers (see UWStatusReport).
        private const int EnemiesNearbyMessage = 0x0F;
        internal const int MakeCampMessage = 0x10;

        /// <summary>The chance in ten that an open door shuts in the night (DoClosingDoors).</summary>
        internal const int DoorClosesInTen = 3;

        /// <summary>DoClosingDoors runs the moving doors this many steps of the door clock at once.</summary>
        public const int NightDoorFrames = 8;

        /// <summary>The night's Obj_GarbageCollect(1, 0x14): range 1, twenty objects at most.</summary>
        public const int NightCullRange = 1;

        public const int NightCullLimit = 0x14;

        /// <summary>What water and lava do to whoever passes out there: everything
        /// (drop_drunk_player hands damage_item 0xFF).</summary>
        private const int DrownDamage = 0xFF;
        private const int GoToSleepMessage = 0x11;
        private const int StarvingMessage = 0x12;

        /// <summary>A night on an empty stomach costs two untyped points (damage_item(..., 2, 0)).</summary>
        internal const int StarvingDamage = 2;
        private const int RestedMessage = 0x14;

        private const int CannotSleepHereMessage = 0x15;
        private const int InterruptedMessage = 0x16;

        /// <summary>Above this hunger value the player counts as fed enough for a comfortable night.</summary>
        internal const int WellFedHunger = 0x40;

        /// <summary>The dreams of Garamon exist as cutscenes 24 to 31 - octal in
        /// the file names, i.e. CS030 to CS037. The roll in Dream can also pick stages 8 and 9
        /// (cutscenes 32 and 33, CS040 and CS041), for which there is no file.</summary>
        internal const int FirstDreamCutscene = 0x18;

        /// <summary>The dreams that have a cutscene file, stages 0 to 7.</summary>
        internal const int ShownDreamCount = 8;

        /// <summary>The stage that Tyball's death makes due (UWSpecialDeaths).</summary>
        private const int TyballDream = 2;

        /// <summary>The stage that a Talisman thrown into the volcano too early makes due (UWEndgameRules).</summary>
        private const int VolcanoDream = 3;

        /// <summary>This quest flag records which dreams have already played - one bit per
        /// dream.</summary>
        private const int DreamQuestFlag = UWPlayerRecordUw1.DreamQuestFlag;

        /// <summary>The first of the rolled dreams.</summary>
        private const int FirstRandomDream = 4;

        /// <summary>This many are eligible - four to nine.</summary>
        private const int RandomDreamCount = 6;

        /// <summary>fadeout3d and fadein3d: twelve steps of the palette, their length by eye. The view's black takes it
        /// (UWSessionBlack.FadeSeconds); the first game's passing out is two of them long
        /// (UWPlayerVariantUw1.PassOutBlackSeconds).</summary>
        public const float FadeSeconds = 0.3f;

        /// <summary>How long the view window stays black when there is no dream: dream
        /// (UnderworldExhumed SKILLS.C) waits 0x180 ticks of the 1/256-second game clock, a second
        /// and a half.</summary>
        public const float SleepFlashSeconds = 0x180 / 256f;

        /// <summary>
        /// Goes to sleep. Returns false if it is not possible at all - then a message
        /// is already in the message scroll.
        /// </summary>
        /// <param name="dungeonLevel">The dungeon level, 1-based - the second dream only comes
        /// from the second level on.</param>
        /// <param name="bedroll">In the bedroll - the only way to a comfortable night.</param>
        /// <param name="world">The world around the sleeper; its presentation is the night's (the
        /// scroll the sleep was asked from, see UWScopedWorld).</param>
        /// <param name="bed">In a bed, the second game's, with bedroll for the comfort.</param>
        /// <param name="skipsRestedLine">The night's last line is left out (Night: the dream plant's night).</param>
        /// <param name="afterFirstHours">What the game does right after the first hours (Night: the second game's
        /// Killorn crash, uw2 SKILLS.C:466-471), before the lights burn; null for nothing.</param>
        public bool Sleep(UWPlayerVitals vitals, int dungeonLevel, IUWWorld world,
            bool passedOut = false, bool bedroll = false, bool bed = false, bool skipsRestedLine = false,
            Action? afterFirstHours = null)
        {
            IUWPresentation shown = world.Presentation;

            // The night's numbers are the rule set's (sleep.*); the consts of this
            // class are their defaults. The set is the world's session's.
            UWRules ruleSet = world.Session.Rules;
            UWRulesSleep rules = ruleSet.Sleep;
            IUWPlayerVariant game = world.Session.Game.Player;
            UWPlayerFacts facts = world.Session.Game.Facts.Player;

            // WHOEVER PASSES OUT IS NOT ASKED. The original's Sleep takes a method, and a
            // negative one - the alcohol - jumps past every refusal (Sleep_ovr143_D1F, label
            // D30: "jump when method < 0"). Only a chosen sleep is refused on water, lava, off the
            // ground, on level 9 or with enemies about - and only then are "You make camp." and
            // "You go to sleep." said; whoever drinks himself down sleeps where he stands, and
            // then the ground has its say. The Void is refused like water or lava (label D44).
            if (!passedOut)
            {
                if (!CanSleepHere(world.Player) || !world.Player.IsOnGround
                    || !game.MaySleepAt(ruleSet, dungeonLevel))
                {
                    shown.AddGeneralMessage(CannotSleepHereMessage);

                    return false;
                }

                if (IsHostileNear(world) || game.IsHeldAwake(_session.PlayerState))
                {
                    shown.AddGeneralMessage(EnemiesNearbyMessage);

                    return false;
                }

                shown.AddGeneralMessage(game.CampLine(bed ? 2 : bedroll ? 1 : 0));
            }

            // The music after the refusals: player_sleep sets it only once the night is sure.
            // "Maps & Legends" for sleeping (reference: sleep.cs, uw1 branch) - the first game's; the second game's night has
            // its walking themes (Night).
            if (!world.Session.Game.Facts.Player.WakingWalkingThemes)
                shown.ChangeMusicTheme(UWMusicSelector.MapsAndLegendsTheme);

            if (!passedOut)
                shown.AddGeneralMessage(GoToSleepMessage);

            CloseDoorsAtNight(world, rules.DoorClosesInTen);

            // FAR JUNK GOES IN THE NIGHT: player_sleep (UnderworldExhumed SKILLS.C) runs
            // Obj_GarbageCollect(1, 0x14) right after the doors - up to twenty objects on tiles
            // more than nine from the player that are not tenacious against 1 + 0..2 go, each with
            // that chance in ten.
            world.Objects.CollectGarbage(NightCullRange, NightCullLimit);

            int hours = rules.Hours.FirstBase + _session.Random.Next(rules.Hours.FirstRoll);

            // THE PROOF BEFORE THE NIGHT, for the poison below: player_sleep clears the active
            // spells, but the player's resist byte keeps them until its FixPlayerEquips at the end
            // (UnderworldExhumed SKILLS.C, PLAYDATA.C), while ours recomputes the proof at once.
            int proofBeforeNight = world.Player.DamageTypeProof;

            vitals.Spells.EndAllSpells();
            vitals.AdvanceClockHours(hours);

            // Sleep ends the hallucination as well: the original clears PLAYER.DAT 0x61 bits 2-3
            // together with the active spells, right after the clock.
            vitals.Needs.EndHallucination();

            // The second game's Killorn crash comes right after pass_time; its 0xFF ends the night below, with no
            // ambush, rest or dream.
            afterFirstHours?.Invoke();

            // THE LIGHTS BURN while asleep, right after each advance of the clock: 180 player
            // ticks an hour, counter zero, so 1 + hours * 180 / rate points (UpdateInventoryLightSources
            // is called twice from the sleep routine).
            BurnCarriedLights(world.Player.Inventory, hours * ruleSet.Lights.SleepTicksPerHour);

            // Poison takes the whole series at once: at strength three that is 3+2+1. POISON
            // RESISTANCE WARDS IT OFF, as on the awake tick: damage_item(..., DMG_POISON) runs
            // check_res (SKILLS.C player_sleep, DAMAGE.C); UWDamageRequest.SleepPoison.
            if (vitals.Poison > 0)
            {
                _session.DamagePipeline.Apply(vitals,
                    UWDamageRequest.SleepPoison((vitals.Poison + 1) * vitals.Poison / 2, proofBeforeNight));
                vitals.CurePoison();
            }

            // The ground under whoever passed out, after the poison (drop_drunk_player).
            if (passedOut)
            {
                ApplyDamagingSurface(world);

                if (game.PassingOutKills(_session.PlayerState))
                    world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.SleepSurface(DrownDamage)));
            }

            if (vitals.CurrentHP <= 0)
                return true;

            if (TryAmbush(world))
            {
                Interrupt(vitals, shown, rules);

                return true;
            }

            // THE NIGHT PASSES FOR THE CREATURES TOO: player_sleep (UnderworldExhumed SKILLS.C) runs
            // update_all_critters_whilst_player_snoozes right before DoWanderingMonsters(0) on every
            // undisturbed night - the same pass as leaving the level (UWLevelExit). So wounded monsters
            // heal, chasers go back to their posts and allies stay allies over any number of nights.
            world.Creatures.LetTimePass();
            // Asleep, the distance test is off: every respawn trap fires (Sleep_ovr143_D1F
            // calls TriggerCreateObjectTrap_ovr153_1517 with 0).
            world.Creatures.Respawn(true);

            // Seven to ten hours in total. Whoever is wounded sleeps longer.
            int rest = rules.Hours.TotalBase + _session.Random.Next(rules.Hours.TotalRoll) - hours;

            if (vitals.CurrentHP < rules.Hours.WoundedBelow)
                rest += rules.Hours.WoundedExtraBase + _session.Random.Next(rules.Hours.WoundedExtraRoll);

            if (rest > 0)
                vitals.AdvanceClockHours(rest);

            // The second burn comes whatever the rest is - at zero or below still the one point
            // the counter zero brings.
            BurnCarriedLights(world.Player.Inventory, rest * ruleSet.Lights.SleepTicksPerHour);

            // The comfort applies to both: recovery AND the probability that a later dream is
            // rolled. Whoever passed out has none and does not dream.
            int comfort = !passedOut && bedroll && vitals.Needs.Hunger > rules.Recovery.WellFedHunger ? 1 : 0;

            LastComfort = comfort;

            Recover(vitals, shown, comfort, rules, skipsRestedLine);

            // WHOEVER PASSED OUT DOES NOT WAIT: player_sleep calls dream only for a chosen sleep,
            // and dream's moment of black is its own wait - passing out only fades out and in
            // (fadeout3d, fadein3d), with no hold.
            if (passedOut)
                return true;

            if (facts.HasGaramonDreams)
                Dream(dungeonLevel, comfort, shown);
            else
                shown.ShowNightBlack(SleepFlashSeconds);

            return true;
        }

        /// <summary>The sleep trap's how (its owner, the second game's hack 44: player_sleep(owner)) as the night takes it:
        /// 1 a bedroll, 2 a bed, anything else camping on the ground.</summary>
        public static void TrapSleep(int how, out bool bedroll, out bool bed)
        {
            bedroll = how == 1 || how == 2;
            bed = how == 2;
        }

        /// <summary>
        /// THE NIGHT FOR BOTH GAMES: player_sleep around Sleep with the
        /// games' rows (IUWPlayerVariant). In order: the Void wakes instead of a night (SleepWakesFromVoid, punt_void; uw2 SKILLS.C:436); Sleep,
        /// its last line left out on the dream plant's night (uw2 SKILLS.C:340-346, 374, 380, 541), the keep's crash inside
        /// it right after the first hours (KeepCrashesInSleep); the walking themes on waking (WakingWalkingThemes,
        /// :452, :487, :555 - ours sleeps in one step, both at once); the record, the day clock and the schedules
        /// (NightSetsDayClock, pass_time, WORLDEV.C:163); passing out's black (PassOutBlackSeconds); then the dream: the Void
        /// (go_void) or a dream of the castle (PickDream, cutscene DreamCutscene). The first game's dreams of Garamon stay
        /// inside Sleep (HasGaramonDreams). False when there was no night.
        /// </summary>
        public bool Night(UWPlayerVitals vitals, int dungeonLevel, IUWWorld? night, IUWSleepSeat seat,
            bool passedOut, bool bedroll, bool bed)
        {
            if (night == null)
                return false;

            UWGameSession session = night.Session;
            IUWPlayerVariant game = session.Game.Player;
            UWPlayerFacts facts = session.Game.Facts.Player;
            UWPlayerRecordUw2? file = session.PlayerState.Record.FileUw2;

            // player_sleep: asleep in the Void, sleeping there wakes (punt_void) and there is no night (G6, the Void).
            if (!passedOut && game.SleepWakesFromVoid(file, dungeonLevel))
            {
                seat.WakeFromVoid();

                return false;
            }

            // The dream plant's night ends in the Void with "Your dreams are vivid..." alone: dream() goes to go_void before
            // its "You feel rested." Every other night has the line, passing out too.
            bool skipsRestedLine = !passedOut && game.DreamIsVoid(file);

            // A night while Killorn Keep falls crashes it right after the first hours (uw2 SKILLS.C:466-471): Killorn_just_crashed(0) and 0xFF to the player, whose death ends the night there.
            Action? keepCrash = null;

            if (file != null && game.KeepCrashesInSleep(file))
            {
                keepCrash = () =>
                {
                    file.MarkKeepCrashed();
                    seat.RunSchedules();
                    seat.Log("[Session] Asleep while Killorn Keep falls: it crashes.");
                    night.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(UWVoidRulesUw2.CrashDamage, UWDamageTypes.None)));
                };
            }

            session.Quirks.LastAmbushReport = null;

            bool slept = Sleep(vitals, dungeonLevel, night, passedOut, bedroll, bed, skipsRestedLine, keepCrash);

            // One line a night: who could have come and what stopped each (TryAmbush).
            if (session.Quirks.LastAmbushReport != null)
                seat.Log("The night's ambush: " + session.Quirks.LastAmbushReport);

            if ((slept || passedOut) && facts.WakingWalkingThemes)
                seat.WakingMusic();

            // pass_time: the day clock from the clock, and the schedules catch up.
            if (facts.NightSetsDayClock && file != null)
            {
                file.SetDayClockFromClock();
                seat.RunSchedules();
            }

            // Passing out waits for no dream, only its black.
            if (slept && passedOut && vitals.CurrentHP > 0)
                night.Presentation.ShowNightBlack(facts.PassOutBlackSeconds);

            if (slept && !passedOut && file != null && vitals.CurrentHP > 0)
            {
                if (game.DreamIsVoid(file))
                    GoVoid(night, seat, file, dungeonLevel);
                else
                    CastleDream(game, seat, file);
            }

            return slept;
        }

        /// <summary>go_void: "Your dreams are vivid...", quest 48, the place stored, sleepbits drawn anew, level 69 - do_teleport
        /// only, the move waits for the next pass and fades. With the exploit removed the pointer's thing stays behind
        /// first (UWVoidRulesUw2.StowCursorThing).</summary>
        private void GoVoid(IUWWorld night, IUWSleepSeat seat, UWPlayerRecordUw2 file, int dungeonLevel)
        {
            UWSpot spot = night.Player.FeetSpot;

            if (!spot.IsOnMap)
                return;

            night.Presentation.AddGeneralMessage(UWVoidRulesUw2.VividDreamString + 1);
            file.Void.GoVoid(dungeonLevel, spot.Tile.X, spot.Tile.Y, UWHeadings.DegreesToHeadingByte(night.Player.ViewYawDegrees),
                _session.Random.Next(UWOriginalRandom.Range), _session.Random.Next(UWOriginalRandom.Range), _session.Random.Next(UWOriginalRandom.Range),
                _session.Random.Next(UWOriginalRandom.Range), out int x, out int y);
            seat.Log("[Session] The dream plant's night: into the Ethereal Void at " + x + "/" + y + ".");

            // Ours beside the record: the sleeper's feet, for the bridge's fix on waking (UWVoidRulesUw2.WakesAtSleepHeightApplied).
            night.Session.SleeperFeetZPos = spot.ZPos;

            // The exploit of the thing held into the Void (UWVoidRulesUw2.DreamStowsCursorThingApplied), removed by its option.
            if (_session.Rules.Deviations.DreamStowsCursorThing && file.Void.StowCursorThing(night.Objects, night.Session.PlayerState.Inventory,
                dungeonLevel))
                seat.Log("[Session] The thing on the pointer stays behind with the sleeper.");

            night.Travel(UWTravelTarget.Faded(UWVoidRulesUw2.VoidLevel, x, y));
        }

        /// <summary>The second game's dream, when one comes: a castle dream by the castle clock or now and then one of the
        /// others (UWStoryRulesUw2), its cutscene in the night's stead, its bit flipped.</summary>
        private void CastleDream(IUWPlayerVariant game, IUWSleepSeat seat, UWPlayerRecordUw2 file)
        {
            int dream = game.PickDream(file, LastComfort, _session.Random.Next);

            if (dream < 0 || !seat.CanShowDreams)
                return;

            int cutscene = game.DreamCutscene(dream);

            seat.Log("[Session] The night's dream " + dream + " (cutscene " + cutscene + ").");
            game.DreamShown(file, dream);
            seat.ShowDream(cutscene);
        }

        /// <summary>
        /// Dreams, if a dream is due.
        ///
        /// THE ORDER IS KEPT IN QUEST FLAG 37, one bit per dream (reference:
        /// sleep.DreamsUW1). If none is set yet, the first dream comes. After that it depends
        /// on how far the player has got: the second only from the second level on.
        ///
        /// ONLY WHEN NONE IS PENDING ANY MORE is a roll made - one in four, one in eight
        /// when sleeping well fed - and then one of four to nine is taken, provided it has not played yet.
        ///
        /// HERE WE DEVIATE FROM THE REFERENCE, based on measurement in the ORIGINAL. In the reference the
        /// stage variable starts at -1, only the branch "first dream pending" sets it to zero,
        /// and the roll depends on "== 0" - so it would apply precisely when the first
        /// dream is due. In the original, from
        /// a save with no bits set, hunger set to 50 and thus in the
        /// one-in-four case, more than twenty sleeps gave always the same dream. If the roll
        /// were effective there, that would be 0.75 to the power of 20, i.e. three per mille. So in the original
        /// that spot holds the marker for "no dream", not the one for "first dream"; the
        /// reference's transcription chose -1 for it and thereby blurred the difference.
        ///
        /// The rolled bit is toggled via XOR, as in the reference.
        ///
        /// ONCE GARAMON IS BURIED THERE ARE NO DREAMS AT ALL (GaramonDream_ovr143_B73, label C14:
        /// PLAYER.DAT 0x62 bit 3 skips the cutscene and the bit, whatever stage was picked).
        /// </summary>
        private void Dream(int dungeonLevel, int food, IUWPresentation shown)
        {
            int flags = _session.Quests.Get(DreamQuestFlag);
            int stage = GetDreamStage(flags, dungeonLevel);

            // If none of the four story dreams is pending any more, a later one can be rolled
            // - one in four, one in eight when sleeping well fed. If the choice falls on one
            // that has already played, there is none at all.
            if (stage < 0 && _session.Random.Next(4 + (food << 2)) == 0)
            {
                stage = FirstRandomDream + _session.Random.Next(RandomDreamCount);

                if ((flags & (1 << stage)) != 0)
                    stage = -1;
            }

            if (stage < 0 || _session.Story.GaramonBuried || !shown.PlayCutscene(FirstDreamCutscene + stage))
            {
                shown.ShowNightBlack(SleepFlashSeconds);

                return;
            }

            _session.Quests.Set(DreamQuestFlag, flags ^ (1 << stage));
        }

        /// <summary>Whether quest flag 37 tells that the dream of this stage was dreamt: its bit is set by it, but for the two
        /// the story makes due, whose bit is set while they wait and cleared by the dream. Tyball's has then been dreamt once he
        /// is dead; of the volcano's the flag keeps nothing.</summary>
        internal static bool WasDreamt(int flags, int stage, bool isTyballDead)
        {
            bool isSet = (flags & (1 << stage)) != 0;

            return stage == TyballDream ? isTyballDead && !isSet : stage != VolcanoDream && isSet;
        }

        /// <summary>Which dream is due, or -1 for none - see Dream.</summary>
        private static int GetDreamStage(int flags, int dungeonLevel)
        {
            if ((flags & 1) == 0)
                return 0;

            if (dungeonLevel > 1 && (flags & 2) == 0)
                return 1;

            if ((flags & 4) != 0)
                return 2;

            if ((flags & 8) != 0)
                return 3;

            return -1;
        }

        /// <summary>Recovery and hunger after a full night's sleep.</summary>
        private void Recover(UWPlayerVitals vitals, IUWPresentation shown, int comfort, UWRulesSleep rules,
            bool skipsRestedLine)
        {
            int regen = System.Math.Min(rules.Recovery.Most, rules.Recovery.Base + (vitals.Needs.Fatigue / 2));

            vitals.Needs.ClearFatigue();

            if (vitals.Needs.Hunger == 0)
            {
                shown.AddGeneralMessage(StarvingMessage);
                _session.DamagePipeline.Apply(vitals, UWDamageRequest.Starvation(rules.StarvingDamage));
            }
            else
            {
                vitals.RegenerateOnSleep(regen + (regen * comfort) - 1,
                    regen + ((regen + 1) * comfort) - 1);
            }

            // A night costs 24 plus RNG & 0x1F of hunger and takes 32 off the intoxication
            // (Sleep_ovr143_D1F, labels 1016 and 102F).
            vitals.Needs.ChangeHunger(-rules.Hunger.NightBase - _session.Random.Next(rules.Hunger.NightRoll));
            vitals.Needs.ReduceIntoxication(rules.Relief.Intoxication);

            if (!skipsRestedLine)
                shown.AddGeneralMessage(RestedMessage - comfort);
        }

        // ------------------------------------------------- Who keeps the player awake

        /// <summary>The square around the player searched before sleeping, in tiles.</summary>
        public const int HostileCheckTileRadius = 2;

        /// <summary>The square around the sleeper searched for an ambush, in tiles.</summary>
        public const int AmbushTileRadius = 8;

        /// <summary>The goals that keep the player from sleeping - see BlocksSleep.</summary>
        private const int GoalAttack = UWNpc.GoalAttack;

        private const int GoalFour = 4;

        private const int GoalStandAndFight = 9;

        /// <summary>The attitude an ambusher must have: hostile.</summary>
        private const int HostileAttitude = 0;

        /// <summary>An ambush needs a path of at least this many steps.</summary>
        public const int AmbushMinSteps = 2;

        /// <summary>The hours of a night (Sleep): two plus 0 to 4 before the ambush test, seven
        /// plus 0 to 3 in all, and one plus 0 to 1 more below ten hit points.</summary>
        public const int FirstHoursBase = 2;

        public const int FirstHoursRoll = 5;

        public const int TotalHoursBase = 7;

        public const int TotalHoursRoll = 4;

        public const int WoundedBelowHitPoints = 10;

        public const int WoundedExtraHoursBase = 1;

        public const int WoundedExtraHoursRoll = 2;

        /// <summary>The recovery (Recover): regen = 2 + fatigue / 2, at most 5.</summary>
        public const int RecoveryBase = 2;

        public const int RecoveryMost = 5;

        /// <summary>The hunger a night costs: 24 plus RNG &amp; 0x1F (Recover); an interrupted one
        /// 12 plus 0 to 15 (Interrupt).</summary>
        public const int NightHungerBase = 24;

        public const int NightHungerRoll = 0x20;

        public const int InterruptedHungerBase = 12;

        public const int InterruptedHungerRoll = 16;

        /// <summary>
        /// WHO KEEPS THE PLAYER FROM LYING DOWN (hostile_creatures_near with its callback
        /// check_for_hostile_creature, UnderworldExhumed CRITTIME.C): over every creature in the
        /// area two around the player's tile (InArea) a creature that attacks (goal 5), guards (4)
        /// or is cornered (9) AND knows where its target is (byte 0x19 bit 0) answers "There are
        /// hostile creatures near!". NOTHING ELSE: not the attitude, not the line of sight - a wall
        /// between them does not help. A friendly guard, or one that never saw the player, does
        /// not keep him awake.
        /// </summary>
        public static bool BlocksSleep(int goal, bool targetConfirmed)
        {
            return targetConfirmed
                && (goal == GoalAttack || goal == GoalFour || goal == GoalStandAndFight);
        }

        /// <summary>
        /// THE AREA OF gronk_area (UnderworldExhumed SPELLS.C): process_area gets the corner at the
        /// tile minus the radius and a width of radius * 2 + 1, and its loops run from the corner
        /// to corner + width INCLUSIVE - so the area reaches one tile further on the +x and +y side:
        /// -2..+3 for the sleep refusal, -8..+9 for the ambush.
        /// </summary>
        public static bool InArea(int dx, int dy, int radius)
        {
            return AreaAround(new UWTilePos(0, 0), radius).Contains(new UWTilePos(dx, dy));
        }

        /// <summary>The same area as a creature search's (IUWWorldCreatures.Find): around the sleeper's tile, by the RECORD's
        /// tile, where the original keeps it.</summary>
        public static UWTileArea AreaAround(UWTilePos centre, int radius)
        {
            return UWTileArea.Around(centre, radius, radius + 1, UWCreatureTile.Record);
        }

        /// <summary>
        /// THE CREATURES AROUND THE SLEEPER: the living ones on the tiles of the area of this radius
        /// around the player's tile (AreaAround), by the tile in their record, where the original
        /// keeps it too - ordered as RunCodeOnObjectsInArea_seg038_3307_9C7 walks them: column by
        /// column (x outer, y inner). Found by the world's creature search. Clears into and returns
        /// how many.
        /// </summary>
        public int CollectCreaturesAround(IUWWorld world, int tileRadius, List<UWCreatureRef> into)
        {
            world.Creatures.Find(AreaAround(world.Player.FloorSpot.Tile, tileRadius), UWCreatureFilter.Living,
                into);

            // Two on one tile by their index in the mobile list: List.Sort is not
            // stable, so the tie-break keeps the order independent of the runtime's.
            into.Sort((left, right) => left.Npc.RecordTileX != right.Npc.RecordTileX
                ? left.Npc.RecordTileX.CompareTo(right.Npc.RecordTileX)
                : left.Npc.RecordTileY != right.Npc.RecordTileY
                    ? left.Npc.RecordTileY.CompareTo(right.Npc.RecordTileY)
                    : left.Index.CompareTo(right.Index));

            return into.Count;
        }

        public bool IsHostileNear(IUWWorld world)
        {
            List<UWCreatureRef> creatures = new List<UWCreatureRef>();
            int count = CollectCreaturesAround(world, world.Session.Rules.Sleep.HostileCheckTileRadius, creatures);

            for (int at = 0; at < count; at++)
            {
                UWNpc npc = creatures[at].Npc;

                if (npc != null && BlocksSleep(npc.Goal, npc.TargetConfirmed))
                    return true;
            }

            return false;
        }

        /// <summary>Whether the sleeper lies within an ambusher's reach: the squared tile
        /// distance at most three times the square of its travel range.</summary>
        public static bool WithinAmbushReach(int dx, int dy, int travelRange)
        {
            return (dx * dx) + (dy * dy) <= 3 * travelRange * travelRange;
        }

        /// <summary>
        /// THE AMBUSH IN THE NIGHT (UpdateNearByNPCMovements_ovr104_B80 with its callback
        /// ovr104_71C): after the first hours of sleep the original runs over the
        /// creatures on the tiles eight around the sleeper and takes the FIRST that passes, in the
        /// order of the tiles (column by column):
        ///   - its attitude is hostile (0);
        ///   - a coin comes up (one in two);
        ///   - the sleeper lies within its reach (WithinAmbushReach, critter table 0x1C upper
        ///     nibble);
        ///   - its path search (flood_path with range 0, no danger allowed - the brain's search)
        ///     finds the way to the sleeper's tile and
        ///     height, AT LEAST TWO STEPS long - one standing next to him already is not moved.
        /// It then walks that way at once. It is set down on the tile TWO STEPS before him (the path buffer's entry count - 2), on the
        /// fixed spot of that tile's type (TryGetAmbushSpot) if it fits there - otherwise the
        /// next one is tried -, confirms its target and heads for him. The sleep is interrupted.
        /// THE HEIGHT AND THE FIT (wander_that_monster, UnderworldExhumed CRITTIME.C:348-358): the
        /// creature is set down at THE PATH SEARCH's height of that square (STILES[tx][ty].height &lt;&lt; 3 - on a
        /// bridge the bridge's, not the floor's below) if can_place lets it stand there, with its own index, its
        /// kind's flier bit and range 8 (AmbushPlaceRange); the ground under the square is not asked, so a
        /// land creature may come over a bridge (UWCreatureMovement.PlaceAtSpot). The open half of a diagonal
        /// (UWTileQueries.IsSubTileInOpenHalf) is still asked first; can_place's terrain test refuses the closed half too.
        /// </summary>
        public bool TryAmbush(IUWWorld world)
        {
            List<UWCreatureRef> creatures = new List<UWCreatureRef>();
            UWRulesSleep rules = world.Session.Rules.Sleep;
            int count = CollectCreaturesAround(world, rules.Ambush.TileRadius, creatures);
            UWTilePos player = world.Player.FloorSpot.Tile;
            List<UWTilePos> path = new List<UWTilePos>();
            List<int> heights = new List<int>();

            // WHY IT CAME OR DID NOT, for the log: every hostile creature around with what stopped it, the others counted.
            // No rule reads it.
            System.Text.StringBuilder report = new System.Text.StringBuilder();
            int notHostile = 0;

            report.Append("sleeper on ").Append(player.X).Append('/').Append(player.Y).Append(" height ").Append(SleeperHeight(world.Player))
                .Append(", ").Append(count).Append(" creatures around");

            try
            {
            for (int at = 0; at < count; at++)
            {
                UWCreatureRef creature = creatures[at];
                UWNpc npc = creature.Npc;

                if (npc == null || npc.Attitude != HostileAttitude)
                {
                    notHostile++;

                    continue;
                }

                report.Append("; #").Append(creature.Index).Append(" 0x").Append(creature.ObjectId.ToString("X")).Append(" on ")
                    .Append(npc.RecordTileX).Append('/').Append(npc.RecordTileY).Append(" height ").Append(npc.FloorLevel).Append(": ");

                if (_session.Random.Next(2) == 0)
                {
                    report.Append("the coin");

                    continue;
                }

                int range = world.Creatures.TravelRangeOf(creature);

                if (!WithinAmbushReach(npc.RecordTileX - player.X, npc.RecordTileY - player.Y, range))
                {
                    report.Append("out of reach (range ").Append(range).Append(')');

                    continue;
                }

                if (!world.Creatures.TryGetPath(creature, player, SleeperHeight(world.Player), path, heights))
                {
                    report.Append("no path (range ").Append(range).Append(')');

                    continue;
                }

                if (path.Count - 1 < rules.Ambush.MinSteps)
                {
                    report.Append("a path of ").Append(path.Count - 1).Append(" steps only");

                    continue;
                }

                // A RUNE OF WARDING ON THE WAY DOES NOTHING: wander_that_monster (UnderworldExhumed
                // CRITTIME.C) runs UseTrap on every ward trap under a trigger along the path, but
                // directly, outside SetOffTrap, so nobody is the one who set it off and the ward's
                // first test (TRIGGER.C, TRAP_WARD) fails - no damage, no message, the rune stays
                // armed.

                UWTilePos landing = path[path.Count - 3];
                UWTile.TileTypeEnum type = TileTypeAt(world.Tiles, landing);
                int zPos = (path.Count - 3 < heights.Count ? heights[path.Count - 3] : 0) << 3;

                if (!TryGetAmbushSpot(type, out int subX, out int subY)
                    || !UWTileQueries.IsSubTileInOpenHalf(type, subX, subY)
                    || !world.Creatures.Place(creature, landing, subX, subY, zPos, AmbushPlaceRange))
                {
                    report.Append("a path of ").Append(path.Count - 1).Append(" steps, no room on ").Append(landing.X).Append('/').Append(landing.Y)
                        .Append(" at height ").Append(zPos);

                    continue;
                }

                npc.TargetConfirmed = true;
                npc.SetDestination(player.X, player.Y, SleeperHeight(world.Player));

                report.Append("CAME over ").Append(path.Count - 1).Append(" steps to ").Append(landing.X).Append('/').Append(landing.Y)
                    .Append(" at height ").Append(zPos);

                return true;
            }

            return false;
            }
            finally
            {
                report.Append("; ").Append(notHostile).Append(" not hostile");

                world.Session.Quirks.LastAmbushReport = report.ToString();
            }
        }

        /// <summary>can_place's range for the ambusher's landing (wander_that_monster's last argument): how far it
        /// may hang above what it would rest on.</summary>
        public const int AmbushPlaceRange = 8;

        /// <summary>The player's zpos (0 to 127) shifted by three, as the record keeps a height - the
        /// FEET's height (the avatar's FeetSpot), not the floor's under the eye.</summary>
        private int SleeperHeight(IUWPlayerAvatar player)
        {
            return player.FeetSpot.FloorLevel;
        }

        /// <summary>The type of a tile of the current level; solid outside the map.</summary>
        private UWTile.TileTypeEnum TileTypeAt(UWTileQueries tiles, UWTilePos tile)
        {
            UWTile? mapTile = tiles != null ? tiles.GetTile(tile.X, tile.Y) : null;

            return mapTile != null ? mapTile.TileType : UWTile.TileTypeEnum.solid;
        }

        // ------------------------------------------------- The ground, the doors, the lights

        /// <summary>
        /// Water and lava forbid a chosen sleep: the original refuses in motion states swimming
        /// and lava (player_sleep's motion_state &amp; 0x1B) - the same states that kill whoever
        /// passes out (IsSwimming, IsOnLava), so the shore refuses and water walking does not.
        /// Floating is IsOnGround's: the original refuses a chosen sleep in motion states 0x1B and
        /// while the vertical acceleration is not zero.
        /// </summary>
        private bool CanSleepHere(IUWPlayerAvatar player)
        {
            return !player.IsSwimming && !player.IsOnLava;
        }

        /// <summary>
        /// The night's closing doors (DoClosingDoors(0), UnderworldExhumed TRIGGER.C): every open door
        /// of the level, wherever it is, that is not moving, on a tile without the tile's door bit,
        /// closes with a chance of chanceInTen in ten (UWSessionRandom.Next(10) per door) - the rule is
        /// UWLevelDoor.ClosesAtNight. Swinging doors and portcullises alike: DoClosingDoors walks
        /// every door object of the open range, the raised grate 0x14E included
        /// (UnderworldExhumed event/TRIGGER.C). It works over the world's doors.
        /// </summary>
        public void CloseDoorsAtNight(IUWWorld world, int chanceInTen)
        {
            UWLevel? level = world.Level;

            world.Doors.Quiet = world.Session != null && world.Session.Game.Facts.Traps.NightDoorsQuiet;

            // Walked over a copy: a door closing from here raises its state into the data, and
            // the registry must not change under the loop.
            foreach (UWLevelDoor door in new List<UWLevelDoor>(world.Doors.All))
            {
                if (door == null || door.Data == null)
                    continue;

                UWTile? tileData = level != null ? level.GetTile(door.Data.TileX, door.Data.TileY) : null;
                bool tileHasDoorBit = tileData != null && tileData.HasDoor;

                // The roll is drawn for a candidate only, as the original's && does.
                if (!door.IsNightCandidate(tileHasDoorBit))
                    continue;

                if (!door.ClosesAtNight(_session.Random.Next(10), chanceInTen))
                    continue;

                door.Close();
            }

            // The moving doors run to the end (DoClosingDoors with is_player clear: update_animobj(1) eight times) - a door
            // just closed is shut by the morning (W9b, the doors on the original's clock). The second game does it all
            // without a sound (quick_time, uw2 event/TRIGGER.C:1054-1077).
            world.Doors.RunFrames(NightDoorFrames);
            world.Doors.Quiet = false;
        }

        /// <summary>The carried lights burn for this many player ticks at once, with counter 0
        /// (UWInventoryModel.BurnTick).</summary>
        private void BurnCarriedLights(UWInventoryModel? inventory, int ticks)
        {
            if (inventory != null)
                inventory.BurnTick(ticks, 0);
        }

        /// <summary>
        /// WHERE IN THE TILE THE AMBUSHER IS SET DOWN (ovr104_BB): a fixed spot per tile type, in
        /// eighths - 4/4 on an open tile and on the slopes, a corner of the open half on three of
        /// the diagonals (south-east 6/1, south-west 1/1, north-east 6/6), nothing on a solid
        /// tile. NORTH-WEST HAS 6/1 in the original's table, the same as south-east, which lies in
        /// the CLOSED half - so its fit test refuses it and a creature is never set down on a
        /// north-west diagonal. Kept as the original has it.
        /// </summary>
        public static bool TryGetAmbushSpot(UWTile.TileTypeEnum type, out int subX, out int subY)
        {
            switch (type)
            {
                case UWTile.TileTypeEnum.solid:
                    subX = 0;
                    subY = 0;

                    return false;

                case UWTile.TileTypeEnum.diagonal_se:
                case UWTile.TileTypeEnum.diagonal_nw:
                    subX = 6;
                    subY = 1;

                    return true;

                case UWTile.TileTypeEnum.diagonal_sw:
                    subX = 1;
                    subY = 1;

                    return true;

                case UWTile.TileTypeEnum.diagonal_ne:
                    subX = 6;
                    subY = 6;

                    return true;

                default:
                    subX = 4;
                    subY = 4;

                    return true;
            }
        }

        /// <summary>What an interrupted sleep takes off the fatigue (Sleep_ovr143_D1F after the
        /// ambush: 0x20 off PLAYER.DAT 0x3A, down to 0).</summary>
        internal const int InterruptedFatigueRelief = 0x20;

        /// <summary>An interrupted sleep brings little: a bit of fatigue gone, but
        /// a lot of hunger.</summary>
        private void Interrupt(UWPlayerVitals vitals, IUWPresentation shown, UWRulesSleep rules)
        {
            vitals.Needs.ReduceFatigue(rules.Relief.InterruptedFatigue);
            shown.AddGeneralMessage(InterruptedMessage);
            vitals.Needs.ChangeHunger(-rules.Hunger.InterruptedBase - _session.Random.Next(rules.Hunger.InterruptedRoll));

            // Half a night's intoxication (label EB3).
            vitals.Needs.ReduceIntoxication(rules.Relief.InterruptedIntoxication);
        }
        /// <summary>
        /// What the ground does to whoever passes out on it (drop_drunk_player, UnderworldExhumed
        /// SKILLS.C): when the motion state swims or is lava, damage_item hands the player 255 -
        /// in water, AT THE WATER'S EDGE (the shore gives the swimming state too) and on lava
        /// alike. The routine's 12 to 62 for a fall tests a floating state without a levitate,
        /// fly or slow-fall bit, which the FixPlayerEquips just before makes impossible (its
        /// fizix_update sets the state anew from those bits): it never deals anything.
        /// </summary>
        private void ApplyDamagingSurface(IUWWorld world)
        {
            // Drowning or lava in sleep, untyped - so neither Flameproof nor the dragon skin boots
            // help (drop_drunk_player hands damage_item type 0) -
            // through the world, as a request.
            if (world.Player.IsSwimming || world.Player.IsOnLava)
                world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.SleepSurface(DrownDamage)));
        }

        /// <summary>
        /// The poison takes effect: damage equal to the current value, and the value drops by one.

    }

    /// <summary>
    /// What the night asks of the game around it (UWSleepRules.Night): punt_void (the second game's), the log, the second
    /// game's schedules, its walking themes, a dream's cutscene in the night's stead. The session answers it
    /// (UWSessionSleepSeat); a check writes the calls down.
    /// </summary>
    public interface IUWSleepSeat
    {
        void WakeFromVoid();

        void Log(string line);

        /// <summary>The second game's schedules catch up with the clock.</summary>
        void RunSchedules();

        /// <summary>The world's first walking theme as the night begins and a walking theme by chance on waking.</summary>
        void WakingMusic();

        /// <summary>A dream's cutscene can play.</summary>
        bool CanShowDreams { get; }

        /// <summary>The dream's cutscene in the night's stead: the night's black ends, the cutscene plays.</summary>
        void ShowDream(int cutscene);
    }
}
