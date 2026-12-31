using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The motion core's small map (IUWMotionWorld) and the step targets of the motion stepper.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A 32 x 32 map: solid border, open floor of height 2 inside, and whatever a
        /// check paints onto it. Bodies per tile, a host that only remembers.</summary>
        private sealed class FakeMotionWorld : IUWMotionWorld, IUWMobileObjectHost
        {
            private readonly CheckContext _context;

            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties) => new UWCharacterMotor(this, properties);

            public const int Size = 32;

            public readonly int[,] Type = new int[Size, Size];

            public readonly int[,] Floor = new int[Size, Size];

            public readonly int[,] Terrain = new int[Size, Size];

            private readonly Dictionary<int, List<UWMotionBody>> _bodies = new Dictionary<int, List<UWMotionBody>>();

            public UWOriginalRandom Rng = new UWOriginalRandom(1234);

            public int Level = 1;

            public int Phase;

            public readonly List<string> Log = new List<string>();

            public int Splashes;

            public int Removed;

            public int Rested;

            public int RestTileX;

            public int RestTileY;

            public int RestXPos;

            public int RestYPos;

            public int RestZPos;

            public int RestOctant;

            public int RestQuality;

            public int LandingSounds;

            public int Pushes;

            public FakeMotionWorld(CheckContext context)
            {
                _context = context;

                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        bool border = x == 0 || y == 0 || x == Size - 1 || y == Size - 1;

                        Type[x, y] = border ? 0 : 1;
                        Floor[x, y] = 2;
                    }
                }
            }

            public void Paint(int x0, int y0, int x1, int y1, int type, int floor, int terrain)
            {
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        Type[x, y] = type;
                        Floor[x, y] = floor;
                        Terrain[x, y] = terrain;
                    }
                }
            }

            public void AddBody(int tileX, int tileY, UWMotionBody body)
            {
                int key = (tileY * Size) + tileX;

                if (!_bodies.ContainsKey(key))
                    _bodies[key] = new List<UWMotionBody>();

                _bodies[key].Add(body);
            }

            public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
            {
                type = 0;
                floorNibble = 0;
                terrain = 0;

                if (tileX < 0 || tileY < 0 || tileX >= Size || tileY >= Size)
                    return false;

                type = Type[tileX, tileY];
                floorNibble = Floor[tileX, tileY];
                terrain = Terrain[tileX, tileY];

                return true;
            }

            public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into)
            {
                List<UWMotionBody> list;

                if (tileX >= 0 && tileY >= 0 && tileX < Size && tileY < Size
                    && _bodies.TryGetValue((tileY * Size) + tileX, out list))
                    into.AddRange(list);
            }

            public int Random()
            {
                return Rng.Next();
            }

            /// <summary>The session the check made current, as the game's motion host answers.</summary>
            public UWGameSession Session => _context.Session;

            public void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY)
            {
                Log.Add("use " + otherIndex + " on " + moverIndex);
            }

            public int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY)
            {
                Log.Add("trigger " + otherIndex);

                return 2;
            }

            public bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY)
            {
                Log.Add("missile " + moverIndex + " hits " + otherIndex);

                return false;
            }

            public void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY)
            {
                Pushes++;
                Log.Add("push " + otherIndex + " heading " + heading + " vz " + vz);
            }

            public void PlaySoundAt(int sound, int x8, int y8, int volume)
            {
                if (sound == 0x0F)
                    LandingSounds++;

                Log.Add("sound " + sound);
            }

            public int DungeonLevel => Level;

            public int ClockPhase => Phase;

            public void MoveToTile(UWMobileRecord record, int oldTileX, int oldTileY, int newTileX, int newTileY)
            {
            }

            public bool DamageSelf(UWMobileRecord record, int damage, int type)
            {
                Log.Add("damage " + damage + " type " + type);

                return false;
            }

            public void PlaySoundAtObject(int sound, UWMobileRecord record, int volume)
            {
                Log.Add("sound at object " + sound);
            }

            public void ShowEffectAtObject(int effectObjectId, UWMobileRecord record, int frames)
            {
                Log.Add("effect " + effectObjectId + " frames " + frames);
            }

            public bool TryGetSourceSpot(int index, out int x8, out int y8, out int z)
            {
                x8 = 0;
                y8 = 0;
                z = 0;

                return false;
            }

            public void Splash(UWMobileRecord record)
            {
                Splashes++;
            }

            public bool TalismanBurns(UWMobileRecord record, int tileX, int tileY)
            {
                return false;
            }

            public void OnDemoted(UWMobileRecord record)
            {
            }

            public int Detonate(UWMobileRecord record, int tileX, int tileY, int owner)
            {
                Log.Add("detonate at " + tileX + "/" + tileY);

                return 0;
            }

            public void Remove(UWMobileRecord record)
            {
                Removed++;
            }

            public void PlaceAtRest(UWMobileRecord record, int octant, int quality)
            {
                Rested++;
                RestTileX = record.TileX;
                RestTileY = record.TileY;
                RestXPos = record.XPos;
                RestYPos = record.YPos;
                RestZPos = record.ZPos;
                RestOctant = octant;
                RestQuality = quality;
            }
        }

        /// <summary>Records what the stepper asks of the host.</summary>
        private sealed class RecordingStepTarget : IUWMotionStepTarget
        {
            public readonly List<string> Calls = new List<string>();

            public readonly List<int> Dts = new List<int>();

            public readonly List<UWPlayerMotion.Command> Commands = new List<UWPlayerMotion.Command>();

            public void BeforeStep()
            {
                Calls.Add("before");
            }

            public void RunFrame(int dt, UWPlayerMotion.Command command)
            {
                Calls.Add("frame");
                Dts.Add(dt);
                Commands.Add(command);
            }

            public int TotalDt
            {
                get
                {
                    int sum = 0;

                    foreach (int dt in Dts)
                        sum += dt;

                    return sum;
                }
            }

            public int Count(UWPlayerMotion.Command command)
            {
                int count = 0;

                foreach (UWPlayerMotion.Command recorded in Commands)
                    if (recorded == command)
                        count++;

                return count;
            }
        }

        /// <summary>The real motion behind the stepper, as UWPlayerMovement runs it.</summary>
        private sealed class MotionStepTarget : IUWMotionStepTarget
        {
            private readonly UWPlayerMotion _motion;

            public int Ran;

            public MotionStepTarget(UWPlayerMotion motion)
            {
                _motion = motion;
            }

            public void BeforeStep()
            {
            }

            public void RunFrame(int dt, UWPlayerMotion.Command command)
            {
                UWPlayerMotion.Command held = _motion.MotionCommand;

                _motion.MotionCommand = command;

                if (_motion.Frame(dt))
                    Ran++;

                _motion.MotionCommand = held;
            }
        }
    }
}
