#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>What player_is_dead does with this death (IUWDeathVariant.Decide).</summary>
    public enum UWDeathOutcome
    {
        /// <summary>The first game's last talisman is gone: no death, the hit points set (UWDeathRules.SparedVitality).</summary>
        Spared,

        /// <summary>The second game's castle people killed the player on level 1: put_player_in_jail.</summary>
        Jail,

        /// <summary>The second game's player dies in the Ethereal Void: punt_void wakes them, the death comes again.</summary>
        Void,

        /// <summary>The death, then npp_func's return: the first game's silver tree, the second game's gem.</summary>
        Return,

        /// <summary>The death, then real_death(1): the final cutscene and the main menu.</summary>
        Final
    }

    /// <summary>The death's world as the seat finds it when the death is due (IUWDeathSeat), what the game's rules read.</summary>
    public sealed class UWDeathSituation
    {
        /// <summary>The level the player died on, 1-based.</summary>
        public int Level;

        /// <summary>The levels the game has.</summary>
        public int LevelCount;

        /// <summary>The level the player died on.</summary>
        public UWLevel? CurrentLevel;

        /// <summary>A level by its 0-based index, null where there is none (the first game's tree search).</summary>
        public Func<int, UWLevel?>? LevelAt;

        /// <summary>The second game's player record (last_hit, the Void, the pits); null in the first game.</summary>
        public UWPlayerRecordUw2? FileUw2;

        /// <summary>The session player's vitals.</summary>
        public UWPlayerVitals? Vitals;

        /// <summary>The second game's waking stain's place in its square, set by the return's place (do_gem's xoff and yoff,
        /// 1 to 5; the original sets the fine x from yoff and the fine y from xoff, uw2 SKILLS.C:705-706). E10f D59.</summary>
        public int StainFineX;

        public int StainFineY;
    }

    /// <summary>
    /// THE STEPS OF player_is_dead WHERE THE GAMES PART (uw1 game/SKILLS.C:820, uw2 :802): the gates, the loss, the
    /// bones, npp_func's place and the black and cutscene around the return. The shape is UWDeathFlow's.
    /// </summary>
    public interface IUWDeathVariant
    {
        /// <summary>Whether the tick may take a due death now: UW1 not while the end plays and only with the world and the
        /// character up; UW2 not while talking.</summary>
        bool MayTakeDeath(bool talking, bool ending, bool worldAndCharacter);

        /// <summary>The gates in the original's order: the first game spares the player whose last talisman is gone, the
        /// second jails a player the castle's people killed on level 1 and wakes one who dies in the Void; then the return
        /// or the end.</summary>
        UWDeathOutcome Decide(UWGameSession session, UWDeathSituation facts);

        /// <summary>What the death takes before its loss besides the experience (the second game's pits: the fighters stand
        /// down, the list, the record and Jospur's debt go).</summary>
        void OnDying(UWGameSession session, UWDeathSituation facts);

        /// <summary>The experience the death takes (the first game an eighth, the second a ninth).</summary>
        int ExperienceLoss(int experience);

        /// <summary>npp_func's place: the first game's silver tree on its level, the second game's square near the gem (its
        /// roll here). False where there is none (the tree is gone from its level): the end.</summary>
        bool ReturnPlace(UWGameSession session, UWDeathSituation facts, out UWTravelTarget place);

        /// <summary>A creature struck the player: the second game's player object keeps who did (UWPlayerRecordUw2.PlayerLastHit,
        /// the jail); the first game keeps nothing.</summary>
        void PlayerStruckBy(UWGameSession session, int attacker);
    }

    /// <summary>
    /// The death facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWDeathVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWDeathFacts
    {
        public UWDeathFacts(bool leavesBones, int returnCutscene, bool returnFades, int finalCutscene, bool returnMarksStain,
            int deathTheme, int returnTheme)
        {
            DeathTheme = deathTheme;
            ReturnTheme = returnTheme;
            LeavesBones = leavesBones;
            ReturnCutscene = returnCutscene;
            ReturnFades = returnFades;
            FinalCutscene = finalCutscene;
            ReturnMarksStain = returnMarksStain;
        }

        /// <summary>Bones where the player died (the first game).</summary>
        public bool LeavesBones { get; }

        /// <summary>The cutscene at the return's arrival, under the held clock (the first game's 0x102 at the tree), -1 for none.</summary>
        public int ReturnCutscene { get; }

        /// <summary>The return goes through the view's black (both originals' fadeout3d(5)).</summary>
        public bool ReturnFades { get; }

        /// <summary>real_death(1)'s cutscene.</summary>
        public int FinalCutscene { get; }

        /// <summary>The return puts do_gem's stain under the player and turns the automap on (the second game); the first game refills the flasks.</summary>
        public bool ReturnMarksStain { get; }

        /// <summary>The music as the player dies.</summary>
        public int DeathTheme { get; }

        /// <summary>The music after the return (the second game's jail asks for it too, set_new_music(10)).</summary>
        public int ReturnTheme { get; }
    }

    /// <summary>
    /// What player_is_dead asks of the game around it: the music, the fight and the pointer, the bones put down, the clock
    /// held, a cutscene waited for, the view's black, the move and what follows it, the main menu - and the second game's jail
    /// and Void wake. The session answers it for both games (UWSessionDeathSeat); a check writes the calls down.
    /// </summary>
    public interface IUWDeathSeat
    {
        /// <summary>The session's death step took a death and starts the flow with these facts: the seat keeps them (the
        /// second game's stain).</summary>
        void Dying(UWDeathSituation facts);

        void PutInJail(UWDeathSituation facts);

        void WakeFromVoid();

        /// <summary>The death's theme at once.</summary>
        void DeathMusic();

        /// <summary>clear_fight_state.</summary>
        void EndFight();

        /// <summary>The thing on the cursor goes down.</summary>
        void DropCursorThing();

        /// <summary>The bones put down where the player died.</summary>
        void LeaveBones(int objectId);

        /// <summary>The world stands (UWClockHolds.DeathHold).</summary>
        void HoldClock();

        void ReleaseClock();

        /// <summary>The cutscene played and waited for, then then (at once when nothing can play it).</summary>
        void PlayCutscene(int cutscene, Action then);

        /// <summary>The view's black: atBlack at its full black (UWSessionBlack.Blink). False when no black can be shown.</summary>
        bool Black(Action atBlack);

        /// <summary>new_player_pos at once to the return's place.</summary>
        void Travel(UWTravelTarget place);

        /// <summary>What follows the return's numbers (the first game's flasks and theme 4; the second game's stain, automap,
        /// theme 10 and the line).</summary>
        void AfterReturn(UWTravelTarget place);

        /// <summary>The game is over: the main menu with a session of its own. False without a front end.</summary>
        bool LeaveToMenu();
    }

    /// <summary>
    /// THE DEATH ONCE: player_is_dead for both games, one shape - the gates,
    /// then the death marked in the session (UWSessionFlow), the game's loss before it, the death's theme, the experience,
    /// the fight ended, the cursor's thing down, the bones; then the return (the view's black, npp_func's place, the move,
    /// do_resurrect's or do_gem's numbers, the scene's rest, the return's cutscene under the held clock - the original's
    /// order) or the end (the final cutscene under the held clock, the menu; also when the place is gone).
    ///
    /// NOT ON THE SCHEDULER: the death's waits (the cutscene, the black) run while the game's clock stands, and the world
    /// scheduler stands with it; each wait is the seat's and calls the flow on.
    /// </summary>
    public sealed class UWDeathFlow
    {
        private readonly UWGameSession _session;

        private readonly IUWDeathVariant _variant;

        private readonly UWDeathFacts _gameFacts;

        private readonly IUWDeathSeat _seat;

        private readonly UWDeathSituation _facts;

        private UWPlayerVitals Vitals => _facts.Vitals ?? throw new InvalidOperationException("Only a player with vitals dies.");

        public UWDeathFlow(UWGameSession session, IUWGameProfile game, IUWDeathSeat seat, UWDeathSituation facts)
        {
            _session = session;
            _variant = game.Death;
            _gameFacts = game.Facts.Death;
            _seat = seat;
            _facts = facts;
        }

        /// <summary>What the gates found (Run).</summary>
        public UWDeathOutcome Outcome { get; private set; }

        /// <summary>The death due: player_is_dead from its gates.</summary>
        public void Run()
        {
            Outcome = _variant.Decide(_session, _facts);

            switch (Outcome)
            {
                case UWDeathOutcome.Spared:
                    Vitals.ApplyConversationValues(Vitals.Needs.Hunger, UWDeathRules.SparedVitality, Vitals.CurrentMana, Vitals.Poison);

                    return;

                case UWDeathOutcome.Jail:
                    _seat.PutInJail(_facts);

                    return;

                case UWDeathOutcome.Void:
                    // The hit points stay as they are, so the death comes again where the player lies, as player_is_dead is
                    // asked again on the next frame in the original (G6, the Void).
                    _seat.WakeFromVoid();
                    _session.DeathWatch.Rearm();

                    return;
            }

            _session.Flow.BeginDeath();
            _variant.OnDying(_session, _facts);
            _seat.DeathMusic();
            Vitals.Skills.ChangeExperience(-_variant.ExperienceLoss(Vitals.Skills.Experience), _facts.Level);
            _seat.EndFight();
            _seat.DropCursorThing();

            if (_gameFacts.LeavesBones)
                _seat.LeaveBones(_session.EndgameRules.RollBonesObjectId());

            if (Outcome == UWDeathOutcome.Final)
            {
                _seat.HoldClock();
                _seat.PlayCutscene(_gameFacts.FinalCutscene, Leave);

                return;
            }

            // The world stands from here to the return's end: both originals fadeout3d(5) after the experience and before the
            // move (uw1 SKILLS.C:834, uw2 :846), and the return's cutscene plays at the arrival (uw1 :861-873 moves to
            // the tree with new_player_pos, do_resurrect's numbers and theme, then runcutscene(0x102)). The clock is held for
            // both games, and the first game has its black too.
            _seat.HoldClock();

            ToReturn();
        }

        private void ToReturn()
        {
            if (!_gameFacts.ReturnFades || !_seat.Black(Return))
                Return();
        }

        /// <summary>npp_func: the place, the move, the numbers (do_resurrect, do_gem: the maximum less 2 and a roll, the mana
        /// less an eighth and 2, no poison, no spells), the scene's rest.</summary>
        private void Return()
        {
            // No place to return to (the tree gone from its level): real_death(1), the final cutscene and the menu.
            if (!_variant.ReturnPlace(_session, _facts, out UWTravelTarget place))
            {
                _seat.PlayCutscene(_gameFacts.FinalCutscene, Leave);

                return;
            }

            UWPlayerVitals vitals = Vitals;

            _seat.Travel(place);
            vitals.ApplyConversationValues(vitals.Needs.Hunger, _session.DeathRules.ResurrectionHitPoints(vitals.MaxHP),
                UWDeathRules.ResurrectionMana(vitals.MaxMana), 0);
            vitals.Spells.EndAllSpells();
            _seat.AfterReturn(place);

            if (_gameFacts.ReturnCutscene >= 0)
                _seat.PlayCutscene(_gameFacts.ReturnCutscene, EndReturn);
            else
                EndReturn();
        }

        /// <summary>The return is over: the clock let go, the session no longer dying.</summary>
        private void EndReturn()
        {
            _seat.ReleaseClock();
            _session.Flow.EndDeath();
        }

        /// <summary>real_death: the menu; without one the world goes on running.</summary>
        private void Leave()
        {
            if (_seat.LeaveToMenu())
                return;

            _seat.ReleaseClock();
            _session.Flow.EndDeath();
        }
    }

    /// <summary>The first game's player_is_dead (uw1 game/SKILLS.C:820-879; UWDeathRules).</summary>
    public sealed class UWDeathVariantUw1 : IUWDeathVariant
    {
        public bool MayTakeDeath(bool talking, bool ending, bool worldAndCharacter) => !ending && worldAndCharacter;

        /// <summary>The skulls and the tree (the return's cutscene).</summary>
        public const int DeathCutscene = 0x102;

        /// <summary>real_death(1)'s skulls.</summary>
        public const int FinalDeathCutscene = 0x103;

        /// <summary>The music after the resurrection (UW.EXE ChangeThemeMusic(4)).</summary>
        public const int ResurrectionTheme = 4;

        public UWDeathOutcome Decide(UWGameSession session, UWDeathSituation facts)
        {
            switch (session.DeathRules.Decide(session.Quests.Get(UWPlayerRecordUw1.TalismanQuestFlag), session.Story.SilverTreeLevel,
                facts.Level - 1, facts.LevelCount))
            {
                case UWDeathRules.Outcome.Spared:
                    return UWDeathOutcome.Spared;

                case UWDeathRules.Outcome.Resurrect:
                    return UWDeathOutcome.Return;

                default:
                    return UWDeathOutcome.Final;
            }
        }

        /// <summary>The first game has no pits.</summary>
        public void OnDying(UWGameSession session, UWDeathSituation facts)
        {
        }

        public int ExperienceLoss(int experience) => UWDeathRules.ExperienceLoss(experience);

        /// <summary>do_resurrect's place: the silver tree on its level (do_teleport with the coordinates 0x3F, no room test;
        /// SKILLS.C:863-867), the first one in the level's squares.</summary>
        public bool ReturnPlace(UWGameSession session, UWDeathSituation facts, out UWTravelTarget place)
        {
            int levelIndex = session.Story.SilverTreeLevel - 1;
            UWLevel? level = facts.LevelAt != null && levelIndex >= 0 && levelIndex < facts.LevelCount ? facts.LevelAt(levelIndex) : null;

            place = default;

            if (level == null)
                return false;

            for (int at = 0; at < level.TileData.Length; at++)
            {
                UWTile tile = level.TileData[at];

                if (tile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj == null || obj.ID != UWSilverTreeRules.TreeObjectId)
                        continue;

                    place = UWTravelTarget.NowTo(levelIndex + 1, at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                    return true;
                }
            }

            return false;
        }

        public void PlayerStruckBy(UWGameSession session, int attacker)
        {
        }

        /// <summary>This game's UWDeathFacts.</summary>
        public static readonly UWDeathFacts Facts = new UWDeathFacts(
            leavesBones: true,
            returnCutscene: DeathCutscene,
            returnFades: true,
            finalCutscene: FinalDeathCutscene,
            returnMarksStain: false,
            deathTheme: UWMusicSelector.DeathTheme,
            returnTheme: ResurrectionTheme);
    }

    /// <summary>The second game's player_is_dead (uw2 game/SKILLS.C:802; UWDeathRulesUw2).</summary>
    public sealed class UWDeathVariantUw2 : IUWDeathVariant
    {
        public bool MayTakeDeath(bool talking, bool ending, bool worldAndCharacter) => !talking;

        /// <summary>Jail first (level 1, the player object's last_hit a castle person not a loner), then the Void, then the
        /// gem or the end.</summary>
        public UWDeathOutcome Decide(UWGameSession session, UWDeathSituation facts)
        {
            UWLevel? level = facts.CurrentLevel;
            int killerIndex = facts.FileUw2?.PlayerLastHit ?? 0;
            UWNpc? killer = level != null && killerIndex > 0 && killerIndex < level.Masterlist.Count ? level.Masterlist[killerIndex] as UWNpc : null;

            if (session.DeathRulesUw2.Decide(facts.Level, killer) == UWDeathRulesUw2.OutcomeEnum.Jail)
                return UWDeathOutcome.Jail;

            if (facts.FileUw2?.IsInVoid == true)
                return UWDeathOutcome.Void;

            return UWDeathRulesUw2.Decide(facts.Level) == UWDeathRulesUw2.OutcomeEnum.Gem ? UWDeathOutcome.Return : UWDeathOutcome.Final;
        }

        /// <summary>The pits lost: the fighters stand down, then the list, the record and Jospur's debt go.</summary>
        public void OnDying(UWGameSession session, UWDeathSituation facts)
        {
            session.DeathRulesUw2.PitFightersStandDown(facts.CurrentLevel, facts.FileUw2);
            facts.FileUw2?.ClearPits();
        }

        public int ExperienceLoss(int experience) => UWDeathRulesUw2.ExperienceLoss(experience);

        /// <summary>player_is_dead's fadeout3d(5): the way to the gem goes through the black (a moment of black, then the
        /// gem).</summary>

        /// <summary>real_death(1)'s skulls (CS403; the presentation's UWCutsceneRunnerUw2.FinalDeathCutscene, outside the rule
        /// set's assembly).</summary>

        /// <summary>do_gem's rand() % 5 + 1 for the stain's place in its square.</summary>
        public const int StainOffsetRoll = 5;

        /// <summary>do_gem's place: move_along from the gem's place by a random heading (UWAreaSpellRules.MoveAlong), do_teleport
        /// with the coordinates 0x3F (SKILLS.C:853-857).</summary>
        public bool ReturnPlace(UWGameSession session, UWDeathSituation facts, out UWTravelTarget place)
        {
            // do_gem's rolls in its order (uw2 SKILLS.C:680-682): xoff and yoff, then
            // move_along's.
            int xOff = session.Random.Next(UWOriginalRandom.Range) % StainOffsetRoll + 1;
            int yOff = session.Random.Next(UWOriginalRandom.Range) % StainOffsetRoll + 1;
            UWTilePos gemTile = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY),
                session.Random.Next(UWOriginalRandom.Range), UWDeathRulesUw2.GemDistance);

            facts.StainFineX = yOff;
            facts.StainFineY = xOff;

            place = UWTravelTarget.NowTo(UWDeathRulesUw2.GemLevel, gemTile.X, gemTile.Y);

            return true;
        }

        public void PlayerStruckBy(UWGameSession session, int attacker)
        {
            session.PlayerState.Record.FileUw2?.SetPlayerLastHit(attacker);
        }

        /// <summary>This game's UWDeathFacts.</summary>
        public static readonly UWDeathFacts Facts = new UWDeathFacts(
            leavesBones: false,
            returnCutscene: -1,
            returnFades: true,
            finalCutscene: 0x103,
            returnMarksStain: true,
            deathTheme: UWMusicSelectorUw2.DeathTheme,
            returnTheme: UWMusicSelectorUw2.FollowTheme);
    }
}
