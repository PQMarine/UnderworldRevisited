#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>What the trace's script asks of the run that plays it: the pictures' part and the run's own lines.
    /// The Unity trace (UWSessionTraceRun) answers it; the run without Unity answers it with nothing to show.</summary>
    public interface IUWTraceScene
    {
        /// <summary>An easy step moved the player: the body shown at once (the movement's transform).</summary>
        void PlayerPlaced();

        /// <summary>A window holds the world's input (the easy step's gate).</summary>
        bool WorldInputBlocked { get; }

        /// <summary>The save's sound and music switches.</summary>
        bool SoundEnabled { get; }

        bool MusicEnabled { get; }

        /// <summary>The save is written: the run's own files beside it (the help's notes).</summary>
        void SavedTo(string folder);

        /// <summary>The second's state line is written: the run adds its own lines after it (the sounds, the lines said).</summary>
        void SecondEnded(int second);
    }

    /// <summary>
    /// THE TRACE'S SCRIPT ON THE CORE: the scripted minute and a
    /// half of the session trace (UWSessionTraceRun), played frame by frame over the
    /// session alone - the input, the actions at their frames and the lines, the state line of every second read from the
    /// core. The Unity trace plays it in the running game; the run without Unity plays the same script, so the two
    /// cannot drift apart.
    ///
    /// THE MINUTE: ten seconds standing while the creatures act, fifteen walking and turning with a jump, five of easy steps
    /// and turns, a level change down and ten seconds there, the way back, a save into the scratch slot at 50 s, the weapon
    /// drawn at 51 s, the attack button held two seconds from 52 s through UWRunScript.Attack, the weapon put away at 57 s.
    /// After it: Speed at 58 s, the nearest creature killed at 59 s, a night on the ground at 60 s, four
    /// seconds in the nearest water from 65 s, the first game's silver tree at 74 s, a trap's deadly damage at 75 s; a
    /// sequence (UWSessionSequence) is ended after a second of playing.
    ///
    /// THE STATE LINE (every second): the clocks, the generator's rolls, the level, the player's place, heading and vitals,
    /// the record's hash, the weapon hand and the attack while they matter, every creature's record; and a hash of all of it.
    /// The level, the attack and the hand come from the core (World.LevelIndex, the session player's attack, swing and steps).
    ///
    /// THE ACTIONS on the core: the travel through the session's travel seat, the weapon through the session's
    /// command, the night through UWSessionSleep, the tree through UWSilverTreeRules on the session's level, the creature
    /// chosen by the record's place (the drawn body's place would not do: the swimmer's drawn offset is not the record's), the
    /// water by the session's tile questions, the save through UWSessionSave.
    /// </summary>
    public sealed class UWTraceScript
    {
        public const int FramesPerSecond = 60;

        public const int Seconds = 90;

        public const int Seed = 0x5EED;

        /// <summary>The real time of every frame of the run.</summary>
        public const float FrameSeconds = 1f / FramesPerSecond;

        /// <summary>E10-0: the night, the tree and the death, after the first minute.</summary>
        private const int SleepFrame = 3600;

        private const int TreeFrame = 4440;

        private const int DeathFrame = 4500;

        /// <summary>Step H0: Speed into the active spells, a creature killed, four seconds in the water and back.</summary>
        private const int SpellFrame = 3480;

        private const int KillFrame = 3540;

        private const int WaterFrame = 3900;

        private const int WaterBackFrame = 4140;

        /// <summary>The Speed spell's stability: a few player ticks.</summary>
        private const int SpellStability = 2;

        /// <summary>A sequence (a dream's, the death's) is ended after this many frames of playing.</summary>
        private const int SequenceFrames = 60;

        private readonly UWGameSession _session;

        private readonly bool _isUw2;

        private readonly string _scratch;

        private readonly IUWTraceScene _scene;

        private readonly TraceInput _input = new TraceInput();

        private int _startLevel;

        private int _startX;

        private int _startY;

        private int _next;

        private UWPlayerVitals? _watchedVitals;

        private int _beforeWaterX = -1;

        private int _beforeWaterY = -1;

        private int _sequenceFrames;

        /// <summary>The blows that reached their hit frame (a pending blow taken), and the run's fine tick of the last.</summary>
        private int _strikes;

        private long _lastStrike = -1;

        private bool _blowWasPending;

        /// <param name="scratch">The run's scratch folder: the save goes to its SAVE2.</param>
        public UWTraceScript(UWGameSession session, bool isUw2, string scratch, IUWTraceScene scene)
        {
            _session = session;
            _isUw2 = isUw2;
            _scratch = scratch;
            _scene = scene;
        }

        /// <summary>The trace's lines, in order (the run adds its own through SecondEnded).</summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>Every second's whole state, the hash's text (the .detail file).</summary>
        public List<string> Detail { get; } = new List<string>();

        /// <summary>The script's movement input: walk at a run, turn, one jump.</summary>
        public IUWMovementInput Input => _input;

        /// <summary>The frames the script plays.</summary>
        public int Frames => Seconds * FramesPerSecond;

        /// <summary>The world stands: the start's place and the level to travel to; the start's text for the first line.</summary>
        public string Begin()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            int levels = _isUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;

            _startLevel = _session.World.LevelIndex;
            _startX = motion != null ? motion.TileX : 32;
            _startY = motion != null ? motion.TileY : 32;
            _next = _startLevel + 1 < levels && (_isUw2 || _startLevel + 1 < 8) ? _startLevel + 1 : _startLevel - 1;

            return "start level " + (_startLevel + 1) + " tile " + _startX + "/" + _startY + "; seed " + Seed.ToString("X") + ", "
                + FramesPerSecond + " frames a second, Original motion of 16 ticks";
        }

        /// <summary>What the script does before frame frame (counted from the trace's start).</summary>
        public void BeforeFrame(int frame)
        {
            WatchVitals();
            Script(frame);
            EndLongSequence();
        }

        /// <summary>After frame frame: the attack watched, and at a second's end its state line.</summary>
        public void AfterFrame(int frame)
        {
            WatchAttack();

            if ((frame + 1) % FramesPerSecond != 0)
                return;

            int second = (frame + 1) / FramesPerSecond;

            Lines.Add(Second(second));
            _scene.SecondEnded(second);
        }

        /// <summary>The run is over: the scripted attack and the vitals' watch let go.</summary>
        public void End()
        {
            _session.Program.Script.Attack = null;

            if (_watchedVitals != null)
            {
                _watchedVitals.Skills.KillRewarded -= OnKillRewarded;
                _watchedVitals.Spells.ActiveSpellsChanged -= OnActiveSpellsChanged;
                _watchedVitals.FiveMinuteBlockDue -= OnFiveMinuteBlock;
                _watchedVitals = null;
            }
        }

        private void Script(int frame)
        {
            _input.Walk = false;
            _input.Turn = 0;

            if (frame >= 600 && frame < 1500)
            {
                int inSegment = (frame - 600) % 150;

                _input.Walk = inSegment < 120;
                _input.Turn = inSegment >= 120 ? UWPlayerMotion.TurnInputStep : 0;

                if (frame == 900)
                    _input.Jump = true;
            }
            else if (frame >= 1500 && frame < 1800 && (frame - 1500) % 30 == 0)
            {
                int command = ((frame - 1500) / 30) % 3 == 2 ? UWEasyMovement.CommandTurnRight : UWEasyMovement.CommandStepForward;

                if (_session.EasyMove(command, _scene.WorldInputBlocked))
                    _scene.PlayerPlaced();
            }
            else if (frame == 1800)
            {
                UWTilePos there = OpenTileNearMiddle(_next);

                Lines.Add("travel to level " + (_next + 1) + " tile " + there.X + "/" + there.Y);
                Travel(_next, there.X, there.Y);
            }
            else if (frame == 2400)
            {
                Lines.Add("travel back to level " + (_startLevel + 1) + " tile " + _startX + "/" + _startY);
                Travel(_startLevel, _startX, _startY);
            }
            else if (frame == 3000)
            {
                Lines.Add(Save());
            }
            else if (frame == 3060 || frame == 3420)
            {
                // A BLOW INTO THE AIR: the weapon drawn at 3060 (51 s), put away at 3420 (57 s).
                if (frame == 3420)
                    _session.Program.Script.Attack = null;

                Lines.Add(frame == 3060 ? "draw the weapon" : "put the weapon away");
                ToggleWeapon();
            }
            else if (frame == SleepFrame)
                Lines.Add(Sleep());
            else if (frame == TreeFrame && !_isUw2)
                Lines.Add("plant a silver tree: " + (_session.Story.SilverTreeLevel != 0 ? "one stands on level " + _session.Story.SilverTreeLevel
                    : PlantTree() + " level " + _session.Story.SilverTreeLevel));
            else if (frame == SpellFrame)
                Lines.Add(Spell());
            else if (frame == KillFrame)
                Lines.Add(Kill());
            else if (frame == WaterFrame)
                Lines.Add(IntoWater());
            else if (frame == WaterBackFrame)
                Lines.Add(OutOfWater());
            else if (frame == DeathFrame)
            {
                Lines.Add("a trap's damage of 0x7FFF to the player");

                if (_session.World.LevelWorld != null)
                    _session.World.LevelWorld.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));
            }
            else if (frame >= 3120 && frame < 3420)
            {
                // Pressed at 3120 (52 s), held two seconds through the wind-up and the hold, let go at 3240, then up.
                _session.Program.Script.Attack = new UWAttackFrameInput
                {
                    WentDown = frame == 3120,
                    Held = frame < 3240,
                    WentUp = frame == 3240,
                    AimsAtWorld = frame == 3120,
                    PointerAimsAtWorld = true,
                    PointerInWorld = true,
                    Kind = AttackTypes.Slash,
                    Column = UWAttackFrameInput.NoColumn
                };
            }
        }

        /// <summary>A night on the ground through the session (UWSessionSleep).</summary>
        private string Sleep()
        {
            if (_session.World.LevelWorld == null)
                return "sleep: no world";

            bool slept = _session.Sleep.Night(false, false, false);

            if (_isUw2)
                return "sleep on the ground: " + (_session.Black.IsNight ? "the night" : "refused");

            return "sleep on the ground: " + (slept ? "slept" : "refused");
        }

        /// <summary>The session's vitals' kill, spell and five-minute events as lines: watched anew when the vitals
        /// are another (the second game makes new vitals with a new record).</summary>
        private void WatchVitals()
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (vitals == _watchedVitals)
                return;

            if (_watchedVitals != null)
            {
                _watchedVitals.Skills.KillRewarded -= OnKillRewarded;
                _watchedVitals.Spells.ActiveSpellsChanged -= OnActiveSpellsChanged;
                _watchedVitals.FiveMinuteBlockDue -= OnFiveMinuteBlock;
            }

            _watchedVitals = vitals;

            if (vitals == null)
                return;

            vitals.Skills.KillRewarded += OnKillRewarded;
            vitals.Spells.ActiveSpellsChanged += OnActiveSpellsChanged;
            vitals.FiveMinuteBlockDue += OnFiveMinuteBlock;
        }

        private void OnKillRewarded(bool rewarded)
        {
            Lines.Add("the vitals: a kill" + (rewarded ? ", rewarded" : ""));
        }

        private void OnActiveSpellsChanged(bool hastened, bool roamingSight, bool timeFrozen, bool telekinesis)
        {
            Lines.Add("the vitals: the active spells changed, hastened " + hastened + ", roaming " + roamingSight
                + ", frozen " + timeFrozen + ", telekinesis " + telekinesis);
        }

        private void OnFiveMinuteBlock()
        {
            Lines.Add("the vitals: the five-minute block");
        }

        /// <summary>Speed into the active spells, as a cast puts it there.</summary>
        private string Spell()
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (vitals == null)
                return "a spell: no vitals";

            return "a spell: Speed " + (vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.SpeedEffectMinor,
                SpellStability) ? "begins" : "refused");
        }

        /// <summary>The living creature nearest to the player killed by the player's blow: the distance from the
        /// player's feet to the record's place, in the world's units as the bodies stood.</summary>
        private string Kill()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWCreatureActor? best = null;
            float bestDistance = float.MaxValue;
            float playerX = motion != null ? (motion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
            float playerY = motion != null ? motion.FineZ * UWWorldScale.UnitsPerOriginalUnit : 0f;
            float playerZ = motion != null ? (motion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;

            foreach (UWCreatureActor actor in _session.World.Actors.Active)
            {
                UWNpc? npc = actor != null ? actor.Npc : null;

                if (actor == null || npc == null || actor.IsDead)
                    continue;

                float dx = UWUnits.SubTileToWorldAxis(npc.RecordTileX, npc.FineX) - playerX;
                float dy = UWUnits.ZPosToWorld(npc.ZPos) - playerY;
                float dz = UWUnits.SubTileToWorldAxis(npc.RecordTileY, npc.FineY) - playerZ;
                float distance = (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = actor;
                }
            }

            if (best == null || _session.World.LevelWorld == null)
                return "a kill: no living creature";

            string name = best.Npc != null ? "id 0x" + best.Npc.ID.ToString("X") : "?";

            _session.World.LevelWorld.Blows.Damage(UWDamageTarget.Creature(best.Index, best.Body), UWBlow.PlayerBlow(0x7FFF));

            return "a kill: " + name + (best.IsDead ? " dead" : " alive");
        }

        /// <summary>The player into the nearest open water tile of the level; nothing when the level has none.</summary>
        private string IntoWater()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWLevel? level = _session.World.CurrentLevel;
            UWTileQueries tiles = _session.World.Queries;

            if (level == null || motion == null || tiles == null)
                return "into the water: no level or motion";

            int bestX = -1;
            int bestY = -1;
            int best = int.MaxValue;

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1; y++)
            {
                for (int x = 1; x < UWWorldScale.TilesPerAxis - 1; x++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType != UWTile.TileTypeEnum.open || !tiles.IsWaterTile(tile))
                        continue;

                    int distance = ((x - motion.TileX) * (x - motion.TileX)) + ((y - motion.TileY) * (y - motion.TileY));

                    if (distance < best)
                    {
                        best = distance;
                        bestX = x;
                        bestY = y;
                    }
                }
            }

            if (bestX < 0)
                return "into the water: none on level " + (_session.World.LevelIndex + 1);

            _beforeWaterX = motion.TileX;
            _beforeWaterY = motion.TileY;
            motion.PlaceInTile(bestX, bestY);

            return "into the water at " + bestX + "/" + bestY;
        }

        /// <summary>Back to the tile before the water.</summary>
        private string OutOfWater()
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (_beforeWaterX < 0 || motion == null)
                return "out of the water: was not in it";

            motion.PlaceInTile(_beforeWaterX, _beforeWaterY);

            return "out of the water to " + _beforeWaterX + "/" + _beforeWaterY + (_session.Terrain.IsSwimming ? ", still swimming" : "");
        }

        /// <summary>A sequence that played SequenceFrames frames is ended the regular way, so what waits for it goes on.</summary>
        private void EndLongSequence()
        {
            UWSessionSequence sequence = _session.Sequence;

            if (!sequence.IsPlaying)
            {
                _sequenceFrames = 0;
                return;
            }

            if (++_sequenceFrames < SequenceFrames)
                return;

            _sequenceFrames = 0;
            Lines.Add("a sequence ended");
            sequence.End();
        }

        /// <summary>The weapon hand's toggle as each game's click makes it: the first game's toggle_fightmode; the second game's fight icon chosen (deal_with_icons).</summary>
        private void ToggleWeapon()
        {
            if (_isUw2)
                _session.Command.Choose(UWCommandMode.Fight);
            else
                _session.Command.ToggleFight();
        }

        /// <summary>The attack's state after a frame: a pending blow taken counts a strike at the run's fine tick.</summary>
        private void WatchAttack()
        {
            UWPlayerAttackState state = _session.PlayerState.Attack;
            bool pending = state.BlowPending;

            if (_blowWasPending && !pending)
            {
                _strikes++;
                _lastStrike = _session.Clock.RunFineTicks;
            }

            _blowWasPending = pending;
        }

        /// <summary>The weapon hand as the line shows it: the first game's swing state and picture count, the second game's
        /// weapon state and swing step's flag. Empty while nothing is drawn, nothing attacks and nothing struck yet, so the
        /// lines before the blow keep their hashes.</summary>
        private string AttackPart()
        {
            UWPlayerAttackState state = _session.PlayerState.Attack;
            string hand;
            bool away;

            if (_isUw2)
            {
                UWWeaponStepsUw2 steps = _session.PlayerState.StepsUw2;

                away = steps.IsHidden;
                hand = steps.IsHidden ? "h" : steps.IsReady ? "r" : steps.IsSwinging ? "s" + steps.SwingFlag : "m";
            }
            else
            {
                UWWeaponSwing swing = _session.PlayerState.Swing;

                away = swing.State == UWWeaponSwing.AttackStatusEnum.Seathed;
                hand = (int)swing.State + ":" + swing.FrameVersion;
            }

            if (away && _strikes == 0 && !state.IsAttacking)
                return string.Empty;

            return " A" + hand + "," + state.PlayPow + "," + state.IsAttacking + "," + state.BlowPending
                + "," + _strikes + "," + _lastStrike;
        }

        /// <summary>The open tile nearest the level's middle whose eight neighbours are open too and none of the nine carries water
        /// or lava (a closed place would kill the player on arrival, lava a few seconds later, and a death's flow runs on real
        /// time).</summary>
        private UWTilePos OpenTileNearMiddle(int level)
        {
            List<UWLevel?>? levels = _session.World.Levels;
            UWLevel? levelData = levels != null && level >= 0 && level < levels.Count ? levels[level] : null;
            UWTilePos best = new UWTilePos(32, 32);
            int bestDistance = int.MaxValue;

            if (levelData == null)
                return best;

            UWTileQueries tiles = new UWTileQueries(levelData, _session.World.Data, _session);

            for (int at = 0; at < levelData.TileData.Length; at++)
            {
                int x = at % UWWorldScale.TilesPerAxis;
                int y = at / UWWorldScale.TilesPerAxis;
                bool safe = true;

                for (int dy = -1; dy <= 1 && safe; dy++)
                {
                    for (int dx = -1; dx <= 1 && safe; dx++)
                    {
                        UWTile? tile = tiles.GetTile(x + dx, y + dy);

                        safe = tile != null && tile.TileType == UWTile.TileTypeEnum.open && !tiles.IsDestructiveTile(tile);
                    }
                }

                if (!safe)
                    continue;

                int distance = (x - 32) * (x - 32) + (y - 32) * (y - 32);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new UWTilePos(x, y);
                }
            }

            return best;
        }

        private void Travel(int level, int tileX, int tileY)
        {
            _session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(level + 1, tileX, tileY));
        }

        /// <summary>The first soil that takes the seed on the session's level (the smoke run's PlantTree, on the core): at most
        /// eight tries; the line of each try to the world's presentation. The tile planted at, or empty.</summary>
        private string PlantTree()
        {
            const int MaxTries = 8;

            UWLevel? level = _session.World.CurrentLevel;
            UWWorldPlacement? placement = _session.World.IsLevelBuilt ? _session.World.Placement : null;
            IUWWorld? world = _session.World.LevelWorld;

            if (level == null || placement == null)
                return "";

            int tries = 0;
            string planted = "";

            for (int y = 0; y < 64 && planted.Length == 0 && tries < MaxTries; y++)
            {
                for (int x = 0; x < 64 && planted.Length == 0 && tries < MaxTries; x++)
                {
                    if (!UWSilverTreeRules.CanTakeRoot(level, new UWTilePos(x, y)))
                        continue;

                    tries++;

                    UWSilverTreeRules.PlantOutcome outcome = _session.SilverTreeRules.PlantAt(level, placement,
                        new UWTilePos((x << 3) + 4, (y << 3) + 4), _session.World.LevelIndex + 1);

                    if (world != null && world.Presentation != null)
                        world.Presentation.AddGeneralMessage(UWSilverTreeRules.MessageOf(outcome));

                    if (outcome == UWSilverTreeRules.PlantOutcome.Planted && _session.Story.SilverTreeLevel != 0)
                        planted = " (planted at " + x + "/" + y + ")";
                }
            }

            return planted;
        }

        /// <summary>
        /// The save at 50 s into the scratch slot SAVE2, and the hash of EVERY FILE the save left there, by name (one save path
        /// for both games). The scratch root is made anew for every run, so the slot is empty before.
        /// </summary>
        private string Save()
        {
            string slot = Path.Combine(_scratch, "SAVE2");

            Directory.CreateDirectory(slot);

            string? error = _session.Save.Write(slot, "trace", _scene.SoundEnabled, _scene.MusicEnabled);

            if (error != null)
                return "save FAILED: " + error;

            _scene.SavedTo(slot);

            List<string> files = new List<string>();

            foreach (string file in Directory.GetFiles(slot))
                files.Add(Path.GetFileName(file));

            files.Sort(StringComparer.Ordinal);

            StringBuilder line = new StringBuilder("save");

            foreach (string name in files)
                line.Append(' ').Append(name).Append(' ').Append(FileHash(Path.Combine(slot, name)));

            return line.ToString();
        }

        /// <summary>The first twelve bytes of a file's SHA-1 in hex; "(none)" without the file. A gzip file (the combat log,
        /// COMBAT.GZ) is hashed by its content: the compressor's bytes differ between the engine's runtime and the run
        /// without it for the same text.</summary>
        public static string FileHash(string file)
        {
            if (!File.Exists(file))
                return "(none)";

            byte[] bytes = File.ReadAllBytes(file);

            if (file.EndsWith(".GZ", StringComparison.OrdinalIgnoreCase))
            {
                using (MemoryStream plain = new MemoryStream())
                {
                    using (GZipStream zip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
                        zip.CopyTo(plain);

                    bytes = plain.ToArray();
                }
            }

            using (SHA1 sha = SHA1.Create())
                return Hex(sha.ComputeHash(bytes));
        }

        public static string Hex(byte[] hash)
        {
            StringBuilder text = new StringBuilder();

            for (int at = 0; at < 12; at++)
                text.Append(hash[at].ToString("X2"));

            return text.ToString();
        }

        /// <summary>The second's line: the summary, and the hash of the whole state.</summary>
        private string Second(int second)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;
            StringBuilder all = new StringBuilder();
            int level = _session.World.LevelIndex;

            all.Append(_session.Schedule.Now).Append(' ').Append(_session.Schedule.RunTicks).Append(' ')
                .Append(_session.CritterClock.Clock).Append(' ').Append(_session.Random.Draws).Append(" L").Append(level);

            if (motion != null)
                all.Append(" P").Append(motion.Params.X).Append(',').Append(motion.Params.Y).Append(',').Append(motion.Params.Z)
                    .Append(',').Append(motion.CameraYaw);

            if (vitals != null)
                all.Append(" V").Append(vitals.CurrentHP).Append(',').Append(vitals.CurrentMana).Append(',').Append(vitals.Needs.Hunger)
                    .Append(',').Append(vitals.Poison).Append(" X").Append(vitals.Skills.Experience);

            // The player's record as a whole (both games keep it live): its numbers - experience, skill points, the
            // counters - moved without the second's line showing it once (E4b-6 found 6 experience that way).
            UWPlayerFile? file = _session.PlayerState.Record.File;

            if (file != null)
            {
                using (SHA1 recordSha = SHA1.Create())
                    all.Append(" R").Append(Hex(recordSha.ComputeHash(file.Record)));
            }

            all.Append(AttackPart());

            int creatures = 0;

            foreach (UWCreatureActor actor in _session.World.Actors.Active)
            {
                UWNpc? npc = actor != null ? actor.Npc : null;

                if (npc == null)
                    continue;

                creatures++;
                all.Append(" C").Append(npc.ItemId).Append(',').Append(npc.EighthsX).Append(',').Append(npc.EighthsY).Append(',')
                    .Append(npc.ZPos).Append(',').Append(npc.FineHeading).Append(',').Append(npc.HitPoints).Append(',')
                    .Append(npc.Goal).Append(',').Append(npc.GTarg).Append(',').Append(npc.Attitude);
            }

            string hash;

            Detail.Add(second.ToString("D2") + " " + all);

            using (SHA1 sha = SHA1.Create())
                hash = Hex(sha.ComputeHash(Encoding.ASCII.GetBytes(all.ToString())));

            return string.Format("second {0:D2} level {1} tile {2} hp {3} xp {4} rolls {5} creatures {6} clock {7}{8} = {9}",
                second, level + 1, motion != null ? motion.TileX + "/" + motion.TileY : "-",
                vitals != null ? vitals.CurrentHP.ToString() : "-", vitals != null ? vitals.Skills.Experience.ToString() : "-",
                _session.Random.Draws, creatures, _session.Schedule.Now, _strikes > 0 ? " strikes " + _strikes + " last " + _lastStrike : "",
                hash);
        }

        /// <summary>The script's input: walk at a run, turn, one jump.</summary>
        private sealed class TraceInput : IUWMovementInput
        {
            public bool Walk;

            public int Turn;

            public bool Jump;

            public bool ReadEasyMovement()
            {
                return false;
            }

            public void BuildCommand(UWPlayerMotion motion, bool easyHeld, UWMotionStepper stepper)
            {
                if (Jump)
                {
                    stepper.PressJump(UWPlayerMotion.Command.Jump);
                    Jump = false;
                }

                if (Walk)
                {
                    motion.MotionCommand = UWPlayerMotion.Command.Walk;
                    motion.Walk = UWPlayerMotion.WalkRun;
                }

                motion.TurnInput = Turn;
            }

            public void EndWalk()
            {
            }
        }
    }
}
