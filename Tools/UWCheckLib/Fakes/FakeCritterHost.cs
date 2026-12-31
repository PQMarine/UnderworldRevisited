using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature brain's world for the brain checks: one creature on a flat floor, the player
    /// where the check puts him, scripted rolls, every event as a line.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// A world for one creature: a flat 16 x 16 floor, a scripted RNG (a queue of values,
        /// then a default), the player as object 1 wherever the check puts him, the outcome of
        /// the last step as the check sets it, and every event the brain raises as a line.
        /// The path search steps one tile towards the destination, x first.
        /// The level's services too (ICritterServices): the clock, the
        /// alarm, the path slots and the scripted rolls as an IUWRandom (ScriptedRolls); MakeBrain
        /// hands them, the own height and the velocities to a brain and listens to its goal changes.
        /// </summary>
        private sealed class FakeCritterHost : ICritterHost, ICritterServices
        {
            public long ClockValue;

            private readonly ScriptedRolls _rolls = new ScriptedRolls();

            public Queue<int> Rolls => _rolls.Queue;

            /// <summary>What Random answers when the queue is empty, taken modulo n.</summary>
            public int DefaultRoll
            {
                get { return _rolls.Default; }
                set { _rolls.Default = value; }
            }

            public readonly UWCritterAlarm AlarmValue = new UWCritterAlarm();

            public readonly Dictionary<int, CritterTarget> Objects = new Dictionary<int, CritterTarget>();

            public StepResult Step;

            public bool LineOfSight = true;

            public bool StraightClear = true;

            public bool PathAvailable = true;

            public readonly List<string> Events = new List<string>();

            private readonly int[] _floors = new int[16 * 16];

            public long Clock => ClockValue;

            public IUWRandom Random => _rolls;

            public UWCritterAlarm Alarm => AlarmValue;

            public int FloorLevelAt(int tileX, int tileY)
            {
                return tileX < 0 || tileY < 0 || tileX >= 16 || tileY >= 16 ? 0 : _floors[(tileY * 16) + tileX];
            }

            public bool IsMagicBlockedAt(int tileX, int tileY) => false;

            public int DungeonLevel { get; set; } = 1;

            public bool TybalOrbStands => false;

            /// <summary>The own object height a brain of this fake gets (MakeBrain).</summary>
            public int OwnObjectHeight => 16;

            /// <summary>The ammunition velocities a brain of this fake gets: 20 each.</summary>
            public int[] MissileVelocities
            {
                get
                {
                    int[] velocities = new int[UWObjectProperties.RangedObjectCount];

                    for (int at = 0; at < velocities.Length; at++)
                        velocities[at] = 20;

                    return velocities;
                }
            }

            public UWTilePos ViewTile { get; set; } = new UWTilePos(-100, -100);

            public CritterTarget GetObject(int index)
            {
                CritterTarget target;

                return Objects.TryGetValue(index, out target) ? target : default;
            }

            public bool HasLineOfSight(int x0, int y0, int z0, int x1, int y1, int z1) => LineOfSight;

            public bool IsStraightLineClear(int toTileX, int toTileY) => StraightClear;

            /// <summary>A square the found path passes between start and destination; -1 for a
            /// path straight from the start to the destination.</summary>
            public int NextPathTileX = -1;

            public int NextPathTileY = -1;

            /// <summary>The jump flags the found path's squares get (start first); none by default.</summary>
            public bool[] PathJumps;

            /// <summary>How often the path search ran.</summary>
            public int PathSearches;

            public UWCritterPathSlots Slots = new UWCritterPathSlots();

            public UWCritterPathSlots PathSlots => Slots;

            /// <summary>The fake level's rule set: the original's (a check may put another).</summary>
            public UWRules Rules { get; set; } = UWRules.CreateOriginal();

            public IUWGameProfile Game { get; set; } = UWGameProfiles.Uw1;

            public bool TryFindPath(int fromX, int fromY, int fromHeight, int toTileX, int toTileY, int toHeight,
                int rangeBudget, List<UWTilePos> squares, List<bool> jumps)
            {
                squares.Clear();
                jumps.Clear();
                PathSearches++;

                if (!PathAvailable)
                    return false;

                squares.Add(new UWTilePos(fromX, fromY));

                if (NextPathTileX >= 0)
                    squares.Add(new UWTilePos(NextPathTileX, NextPathTileY));

                squares.Add(new UWTilePos(toTileX, toTileY));

                for (int at = 0; at < squares.Count; at++)
                    jumps.Add(PathJumps != null && at < PathJumps.Length && PathJumps[at]);

                return true;
            }

            /// <summary>The floor level of one tile of the 16 x 16 floor.</summary>
            public void SetFloor(int tileX, int tileY, int level)
            {
                _floors[(tileY * 16) + tileX] = level;
            }

            public StepResult RunMotion()
            {
                return Step;
            }

            public bool Teleport(int tileX, int tileY)
            {
                Events.Add("teleport " + tileX + "/" + tileY);

                return true;
            }

            public bool UseDoor(int doorIndex)
            {
                Events.Add("use door " + doorIndex);

                return false;
            }

            public void PickDoor(int doorIndex, int skill) => Events.Add("pick door " + doorIndex);

            public void BashDoor(int doorIndex, int damage) => Events.Add("bash door " + doorIndex + " " + damage);

            public void OnSwingStarted(int attack) => Events.Add("swing " + attack);

            public void OnBlow(int targetIndex, int attack, int charge, int swingType, int flank)
                => Events.Add("blow " + targetIndex + " " + attack + " charge " + charge + " flank " + flank);

            public void OnMissileLaunched(int ammoIndex, int pitch) => Events.Add("missile " + ammoIndex);

            public void OnSpellCast(int spellIndex, int pitch) => Events.Add("spell " + spellIndex);

            public void OnTalk() => Events.Add("talk");

            public void PlaySound(int sound) => Events.Add("sound " + sound);

            public void PlayMusic(int theme, bool swing) => Events.Add("music " + theme);

            public void OnDrowned() => Events.Add("drowned");

            public void OnDeathStarted(bool byPlayer) => Events.Add("death");

            /// <summary>Whether a named creature refuses its death (UWSpecialDeaths: the golem).</summary>
            public bool Vetoes;

            public bool VetoDeath() => Vetoes;

            public void OnDeathFinished() => Events.Add("removed");

            public void OnGoalChanged(int oldGoal, int newGoal, int gTarg) => Events.Add("goal " + oldGoal + ">" + newGoal);

            /// <summary>The player at a position in eighths, on the floor, looking this way.</summary>
            public void PlacePlayer(int x, int y, int facing = 0, int loudness = 8, int visibility = 8, bool weaponDrawn = false)
            {
                Objects[1] = new CritterTarget
                {
                    Exists = true,
                    Index = 1,
                    IsPlayer = true,
                    IsCreature = true,
                    ItemId = 0x7F,
                    X = x,
                    Y = y,
                    ZPos = 0,
                    TileX = x >> 3,
                    TileY = y >> 3,
                    ObjectHeight = 16,
                    FacingEighth = facing,
                    Loudness = loudness,
                    Visibility = visibility,
                    HitPoints = 30,
                    Goal = 0,
                    Kind = 0,
                    WeaponDrawn = weaponDrawn
                };
            }

            public bool HasEvent(string prefix)
            {
                foreach (string recorded in Events)
                {
                    if (recorded.StartsWith(prefix, StringComparison.Ordinal))
                        return true;
                }

                return false;
            }

            public int CountEvents(string prefix)
            {
                int count = 0;

                foreach (string recorded in Events)
                {
                    if (recorded.StartsWith(prefix, StringComparison.Ordinal))
                        count++;
                }

                return count;
            }
        }

        /// <summary>The scripted RNG of FakeCritterHost: a queue of values, then a default, each
        /// taken modulo n.</summary>
        private sealed class ScriptedRolls : IUWRandom
        {
            public readonly Queue<int> Queue = new Queue<int>();

            public int Default;

            public int Next(int maxExclusive)
            {
                int value = Queue.Count > 0 ? Queue.Dequeue() : Default;

                return maxExclusive <= 0 ? 0 : value % maxExclusive;
            }

            public int Next(int min, int maxExclusive)
            {
                return min + Next(maxExclusive - min);
            }
        }
    }
}
