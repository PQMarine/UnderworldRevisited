using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// The game around one firing of the trap rules, recording what the rules asked of it.
        /// The player stands on 0/0 with no inventory unless a check gives him one.
        ///
        /// The world of the firing is a FakeWorld (WorldChecks.cs)
        /// over the real level: the player's numbers are real vitals, the messages, shakes, blows,
        /// spawns and removals its logs. The counters below read those logs.
        /// </summary>
        private sealed class FakeTrapHost : IUWTrapHost
        {
            private readonly CheckContext _context;

            public readonly FakeWorld Fake;

            public FakeTrapHost(CheckContext context, DataImport data, int levelIndex)
            {
                _context = context;
                Fake = new FakeWorld(context)
                {
                    Data = data,
                    Level = data.Session.World.Levels[levelIndex],
                    LevelIndex = levelIndex,
                    LevelCount = data.Session.World.Levels.Count,
                    RemovesFromTiles = true
                };

                Fake.Body.Floor = new UWSpot(new UWTilePos(0, 0), 0, 0, 0);
                Fake.Body.Numbers = TrapPlayer(context, -1);
            }

            /// <summary>A player with this casting skill (-1: the default).</summary>
            private static UWPlayerVitals TrapPlayer(CheckContext context, int castingSkill)
            {
                UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

                start.CastingSkill = castingSkill;

                UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), context.Session);

                vitals.Initialise(null, start);

                return vitals;
            }

            public IUWWorld World => Fake;

            public UWTrapFiring Firing => new UWTrapFiring(HasTriggeringCreature, HasTriggeringThing, SetterSpot,
                HasTriggeringCreature ? SetterIndex : 0);

            /// <summary>The creature's record spot and mobile index when one set it off (the ward's direction and blow, the
            /// damage trap's blow).</summary>
            public UWSpot SetterSpot { get; set; } = UWSpot.Nowhere;

            public int SetterIndex { get; set; } = 2;

            public bool HasTriggeringCreature { get; set; }

            public bool HasTriggeringThing { get; set; }

            public bool AlwaysFireCreateObjectTraps { get; set; }

            // ------------------------------------------------- What the check sets on the player

            public UWTilePos PlayerTile
            {
                get { return Fake.Body.Floor.Tile; }
                set { Fake.Body.Floor = new UWSpot(value, 0, 0, 0); }
            }

            public UWInventoryModel Inventory
            {
                get { return Fake.Body.Carried; }
                set { Fake.Body.Carried = value; }
            }

            public int PlayerCastingSkill
            {
                get { return Fake.Body.Numbers.Skills.GetSkill(UWSkill.Casting); }
                set { Fake.Body.Numbers = TrapPlayer(_context, value); }
            }

            public int PlayerDamageTypeProof
            {
                get { return Fake.Body.Proof; }
                set { Fake.Body.Proof = value; }
            }

            // ------------------------------------------------- What the check reads

            /// <summary>The untyped damage the player took (the trap's UWBlow on ThePlayer); setting
            /// it to 0 forgets the blows so far.</summary>
            public int PlayerDamage
            {
                get
                {
                    int sum = 0;

                    foreach (string line in Fake.BlowLines)
                    {
                        if (line.StartsWith("player takes "))
                            sum += int.Parse(line.Substring("player takes ".Length).Split(' ')[0]);
                    }

                    return sum;
                }
                set
                {
                    if (value == 0)
                        Fake.BlowLines.RemoveAll(line => line.StartsWith("player takes "));
                }
            }

            public int PlayerPoison => Fake.Body.Numbers.Poison;

            public int Curses => Fake.BlowLines.FindAll(line => line.StartsWith("player cursed")).Count;

            public int Shakes => Fake.Shown.Log.FindAll(line => line.StartsWith("shake")).Count;

            public int Bounces => Fake.Body.Bounces;

            /// <summary>The lines for the scroll: a composed one as it is, a line of string block 1
            /// as "#n".</summary>
            public List<string> Messages
            {
                get
                {
                    List<string> lines = new List<string>();

                    foreach (string line in Fake.Shown.Log)
                    {
                        if (line.StartsWith("message "))
                            lines.Add(line.Substring("message ".Length));
                        else if (line.StartsWith("general "))
                            lines.Add("#" + line.Substring("general ".Length));
                    }

                    return lines;
                }
            }

            public List<UWObject> Spawned => Fake.Spawned;

            public List<UWObject> Removed => Fake.Removed;

            // ------------------------------------------------- The firing's own

            public int Toggles;

            public void WallControlMoved(UWObject control) { Toggles++; }

            public int Rebuilds;

            public void RebuildGeometry() { Rebuilds++; }

            public void OnObjectHeightChanged(UWObject obj, int oldZPos) { HeightMoves++; }

            public int HeightMoves;

            public void SpawnPendingObjectsInTile(int tileX, int tileY) { }

            public void StrikeTriggeringThing(int damage) { }

            /// <summary>The blows the world took on a creature (the ward, the damage trap; the core's).</summary>
            public int CreatureBlows => Fake.BlowLines.FindAll(line => line.StartsWith("Creature")).Count;

            public readonly List<UWTrapLaunch> Launches = new List<UWTrapLaunch>();

            public bool LaunchMissile(UWObject from, UWTrapLaunch launch)
            {
                Launches.Add(launch);

                return true;
            }

            public readonly List<int> PlayerSpells = new List<int>();

            public bool CastOnPlayer(int majorClass, int minorClass)
            {
                PlayerSpells.Add((majorClass << 4) | minorClass);

                return true;
            }

            public int Visions;

            public bool ShowVision(UWObject trap, int tileX, int tileY, System.Action ended)
            {
                Visions++;
                ended?.Invoke();

                return true;
            }

            public void SleepByTrap(bool bedroll, bool bed) { }

            public IUWScheduleHost Schedules { get; set; }

            public bool BeginConversation(int slot) => true;

            public UWObject TalkedTo;

            public bool TalkTo(UWObject npcData)
            {
                TalkedTo = npcData;

                return true;
            }

            public void FlagEndGame(int mode) => EndGameMode = mode;

            public int EndGameMode;
        }
    }
}
