#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE GROUND DOES TO THE PLAYER: the swim counter with its drowning, and the lava's rolls.
    /// Engine-free. The drowning runs ON the player tick, where the original has it, and
    /// the lava counts the game's PIT ticks (UWWorldScheduler.RunTicks), so no rule hangs on the frame
    /// rate or the motion mode (Docs/DEVIATIONS.md, Rules).
    ///
    /// ONE SWIM COUNTER: the motion core keeps no copy; the view, the missiles and the save game read this one.
    ///
    /// THE SWIM COUNTER of the original, PLAYER.DAT 0xB9 (the view really
    /// sinks in the original).
    ///
    /// UW.EXE:
    ///   - Entering water sets it to 0x60 (SetPlayerDataOxB9, whose state part is the motion
    ///     core's, UWPlayerMotion), leaving it to 0.
    ///   - The camera sits 0xA4 above the body minus the counter (seg034_2F89_971), so it is
    ///     the counter that lowers the view in the water at all. One unit is an eighth of a zpos
    ///     step, a quarter of our world unit.
    ///   - In the periodic player update (seg028_2985_24C), while the counter is above 0x50,
    ///     SwimSkillCheck_seg028_4AE runs: swimming skill against (carried weight * 32) / carrying
    ///     capacity. On a failure it rises by (3 - result) four-sided dice - three on a failure,
    ///     four on a critical one - but only while it is still below 0x8C.
    ///   - Above 0x78 a second check follows; everything but a critical success costs
    ///     (2 - result) + 2 sided dice twice in hit points with a flash in palette colour 0xC6 (blue in game).
    /// So the view sinks with every failed check, and a heavily loaded, unpractised swimmer
    /// drowns sooner.
    /// </summary>
    public sealed class UWPlayerTerrainRules
    {
        private readonly UWGameSession _session;

        /// <summary>The terrain's rules over one session's dice and rule set.</summary>
        public UWPlayerTerrainRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The swim counter PD[0xB9] on entering water (SetPlayerDataOxB9; water_set,
        /// UnderworldExhumed motion/PHYSICS.C).</summary>
        public const int SwimCounterOnEntering = 0x60;

        /// <summary>While the counter is above this, the periodic player update
        /// (seg028_2985_24C) runs the swim checks, and one hangs deeper in the water than the
        /// feet position says (UWReachRules).</summary>
        public const int SwimCounterCheckThreshold = 0x50;

        /// <summary>A failed check raises the counter only while it is below this.</summary>
        public const int SwimCounterRiseLimit = 0x8C;

        /// <summary>Above this the second check may drown.</summary>
        public const int SwimCounterDrownThreshold = 0x78;

        /// <summary>The lava rolls at most this far behind: after a pause on the lava the backlog
        /// is dropped (a quarter second, as UWPlayerTerrain had it on Time.time).</summary>
        public const int LavaBacklogTicks = UWPlayerTick.PitTicksPerSecond / 4;

        /// <summary>THE LAVA'S NUMBERS (see TickLava), the defaults of the rule set's vitals.lava.*:
        /// a roll every 1/32 s, 8 PIT ticks - UW.EXE rolls once per game frame
        /// (see TickLava), and 1/32 s is the game loop rate the Void's effects assume too; one in five hits; a hit does one
        /// point of fire.</summary>
        public const int LavaRollTicks = UWPlayerTick.PitTicksPerSecond / 32;

        public const int LavaHitOneIn = 5;

        public const int LavaHitDamage = 1;

        /// <summary>PLAYER.DAT 0xB9 - the view's dip, the missiles' launch height, the save game.</summary>
        public int SwimCounter { get; private set; }

        private bool _wasSwimming;

        /// <summary>The game time so far, in PIT ticks, as handed to TickLava.</summary>
        private long _lavaNow;

        /// <summary>When the next lava roll is due; meaningful while _lavaRunning.</summary>
        private long _nextLavaRoll;

        private bool _lavaRunning;

        /// <summary>Takes the counter from a loaded save game, so a character saved while swimming
        /// keeps its sunken view and does not start over at 0x60.</summary>
        public void LoadSwimCounter(int counter)
        {
            SwimCounter = counter & 0xFF;
            _wasSwimming = SwimCounter > 0;
        }

        /// <summary>Whether the player swims now (the core's contact is water, no Water Walk):
        /// entering sets the counter to 0x60, leaving to 0 - the original's water_set and
        /// parse_player_terr; the water's edge (state 0x20) swims not, as the original keeps its
        /// counter at 0 there.</summary>
        public void UpdateSwimming(bool swimming)
        {
            if (swimming == _wasSwimming)
                return;

            SwimCounter = swimming ? SwimCounterOnEntering : 0;
            _wasSwimming = swimming;
        }

        /// <summary>
        /// The swim check on the player tick (PLAYTIME.C duration_check: "if swim_count > 0x50
        /// sink_sink_sink", after the regeneration and before the minute block): skill is the
        /// Swimming skill, load the carried weight * 32 / the capacity. Returns the drowning
        /// damage, 0 for none - the caller lands it as UWDamageRequest.Drowning with its flash.
        /// The draws as the original's: the check, the counter's dice on a failure, the second
        /// check above 0x78, the damage's dice.
        /// </summary>
        public int SwimCheck(int skill, int load)
        {
            if (SwimCounter <= SwimCounterCheckThreshold)
                return 0;

            // The rise limit and the drowning threshold are the rule set's (vitals.swim.*, cleanup
            // phase 10); the consts above are their defaults.
            UWRulesVitals.SwimRules rules = _session.Rules.Vitals.Swim;
            UWSkillCheck.ResultEnum result = _session.SkillCheck.Check(skill, load);

            if (!UWSkillCheck.IsSuccess(result) && SwimCounter < rules.RiseBelow)
                SwimCounter = (SwimCounter + _session.Random.RollDice(3 - (int)result, 4)) & 0xFF;

            if (SwimCounter <= rules.DrownAbove)
                return 0;

            int severity = 2 - (int)_session.SkillCheck.Check(skill, load);

            if (severity == 0)
                return 0;

            return _session.Random.RollDice(2, severity + 2);
        }

        /// <summary>
        /// THE LAVA, pitTicks of game time later: how many of its rolls hit. In the original a roll
        /// is made per game frame (PLAYMOVE.C parse_effect: rand() % 5 == 0, unless the dragon skin
        /// boots are worn) - faster on a faster machine. Ours rolls at a fixed rate, every
        /// intervalTicks (vitals.lava.rollTicks, LavaRollTicks: 1/32 s = 8 ticks, about what the original
        /// reaches in DOSBox: 69 of 78 hit points in 10 s in both), with
        /// the chance chance (one in five). The first roll comes on the step onto the lava, a
        /// backlog of more than a quarter second is dropped, and off the lava (or in the boots)
        /// nothing is due. Each hit is one UWDamageRequest.Lava of the caller's.
        /// </summary>
        public int TickLava(int pitTicks, bool onLava, bool dragonSkinBoots, int intervalTicks, double chance)
        {
            _lavaNow += System.Math.Max(0, pitTicks);

            // THE DRAGON SKIN BOOTS KEEP OUT THE LAVA - and only the lava. The reference checks
            // their flag right before the lava damage (motion_player) and nowhere else;
            // a fireball still hits. Consistent with that, the boots themselves carry the
            // fire resistance in comobj.dat.
            if (!onLava || _session.Game.Motion.LavaSpares(dragonSkinBoots))
            {
                _lavaRunning = false;

                return 0;
            }

            if (!_lavaRunning || _nextLavaRoll < _lavaNow - LavaBacklogTicks)
                _nextLavaRoll = _lavaNow;

            _lavaRunning = true;

            int interval = System.Math.Max(1, intervalTicks);
            int threshold = RollThreshold(chance);
            int hits = 0;

            while (_lavaNow >= _nextLavaRoll)
            {
                _nextLavaRoll += interval;

                // In the original a roll is made per game frame and only in one of five a single
                // point is subtracted. So lava hurts, but does not kill at the first step.
                if (_session.Random.Next(UWOriginalRandom.Range) < threshold)
                    hits++;
            }

            return hits;
        }

        /// <summary>
        /// THE LAVA'S ROLL IN WHOLE NUMBERS: a roll of 0 to 0x7FFF hits below this. The roll is
        /// rand() / 0x8000 &lt; chance as a double; dividing by a power of two is exact, so that holds for
        /// exactly the rolls below the chance times 0x8000 rounded up - the same rolls hit, with the same single draw
        /// (UWSessionRandom.Next of the full range is the roll itself). The self-check proves it for every roll
        /// (TerrainRuleChecks, the lava's threshold).
        /// </summary>
        public static int RollThreshold(double chance)
        {
            if (!(chance > 0.0))
                return 0;

            if (chance >= 1.0)
                return UWOriginalRandom.Range;

            return (int)System.Math.Ceiling(chance * UWOriginalRandom.Range);
        }

        /// <summary>An interval in seconds as PIT ticks (at least one).</summary>
        public static int SecondsToTicks(float seconds)
        {
            return System.Math.Max(1, UWRounding.HalfToEven(seconds * UWPlayerTick.PitTicksPerSecond));
        }
    }
}
