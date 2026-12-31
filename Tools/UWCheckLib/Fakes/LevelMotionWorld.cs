using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The motion world of a REAL level (the motor's test bench): the tiles,
    /// the objects lying in them and the creatures standing in them, as the game's motion host
    /// (UWSessionMotion) hands them to the core - the type, the floor nibble and the floor's terrain
    /// class of a tile; the lying things by their master-list index; a creature by its own record's
    /// place. Nothing moves but the mover under test: the creatures stand, a pushed object stays,
    /// a move trigger is only written down (Triggers), so a run can be compared with another.
    ///
    /// THE OBJECT MOTION'S HOST TOO: a flight on the real level asks
    /// it what the game's UWSessionMotion answers - here every call is only written down in Log (a hit, a push, a
    /// sound, the damage, the splash, the detonation, the removal, the rest) and changes nothing, so the golden
    /// flight trace pins the core's motion alone.
    /// </summary>
    public sealed class LevelMotionWorld : IUWMotionWorld, IUWMobileObjectHost
    {
            public IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties) => new UWCharacterMotor(this, properties);

        private readonly CheckContext _context;

        private readonly UWLevel _level;

        private readonly UWTerrain _terrain;

        private readonly Dictionary<UWObject, int> _index = new Dictionary<UWObject, int>();

        private UWOriginalRandom _random;

        /// <summary>The move triggers met since the last Reset, by master-list index, in order.</summary>
        public readonly List<int> Triggers = new List<int>();

        /// <summary>Called on every report of a move trigger (not only the first), by master-list index - a check that
        /// plays the trap's effect and the host's pacer.</summary>
        public System.Action<int> OnTrigger;

        public LevelMotionWorld(CheckContext context, UWLevel level, UWTerrain terrain, int seed)
        {
            _context = context;
            _level = level;
            _terrain = terrain;
            _random = new UWOriginalRandom(seed);

            List<UWObject> master = level != null ? level.Masterlist : null;

            if (master == null)
                return;

            for (int at = 0; at < master.Count; at++)
            {
                if (master[at] != null && !_index.ContainsKey(master[at]))
                    _index[master[at]] = at;
            }
        }

        public UWLevel Level => _level;

        /// <summary>A master-list index whose body the tiles no longer report - a lying thing knocked loose, which the
        /// game takes out of its tile first (UWSessionMotion.PushObject); -1 for none.</summary>
        public int HiddenIndex = -1;

        /// <summary>The master-list index of a lying object, -1 when it has none.</summary>
        public int IndexOf(UWObject obj)
        {
            int index;

            return obj != null && _index.TryGetValue(obj, out index) ? index : -1;
        }

        /// <summary>A new run: the trigger list emptied, the generator seeded anew.</summary>
        public void Reset(int seed)
        {
            Triggers.Clear();
            _random = new UWOriginalRandom(seed);
        }

        public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
        {
            type = 0;
            floorNibble = 0;
            terrain = 0;

            UWTile tile = _level != null ? _level.GetTile(tileX, tileY) : null;

            if (tile == null)
                return false;

            type = (int)tile.TileType & 0xF;
            floorNibble = (tile.FloorHeight >> 4) & 0xF;

            // As the game's host (UWSessionMotion.TryGetTile): the second game's floor class itself, ice as 3.
            if (_terrain != null && _terrain.Uw2 != null)
                terrain = _terrain.Uw2.Class(tile.TextureFloor);
            else if (_terrain != null)
                terrain = ((int)_terrain.GetFloorTerrain(tile.TextureFloor) & 0xFF) >> 4;

            return true;
        }

        public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into)
        {
            UWTile tile = _level != null ? _level.GetTile(tileX, tileY) : null;

            if (tile == null || tile.ObjectsInTile == null)
                return;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj == null)
                    continue;

                int index;

                if (!_index.TryGetValue(obj, out index))
                    index = 0;

                if (HiddenIndex >= 0 && index == HiddenIndex)
                    continue;

                bool creature = obj is UWNpc;

                into.Add(new UWMotionBody
                {
                    Index = index,
                    ItemId = obj.ID,
                    XPos = obj.XPos,
                    YPos = obj.YPos,
                    ZPos = obj.ZPos,
                    IsMobile = creature,
                    IsCreature = creature,
                    Direction = obj.Heading & 7
                });
            }
        }

        public int Random()
        {
            return _random.Next();
        }

        public UWGameSession Session => _context.Session;

        public void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY)
        {
        }

        public int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY)
        {
            List<UWObject> master = _level != null ? _level.Masterlist : null;
            UWObject trigger = master != null && otherIndex > 0 && otherIndex < master.Count ? master[otherIndex] : null;

            if (trigger != null && trigger.ID == UWObjectMechanics.MoveTriggerId && !Triggers.Contains(otherIndex))
                Triggers.Add(otherIndex);

            if (trigger != null && trigger.ID == UWObjectMechanics.MoveTriggerId && OnTrigger != null)
                OnTrigger(otherIndex);

            return 2;
        }

        public bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY)
        {
            Log.Add("hit " + moverIndex + " on " + otherIndex);

            return false;
        }

        public void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY)
        {
            Log.Add("push " + otherIndex + " heading " + heading + " speed " + speed + " vz " + vz);
        }

        public void PlaySoundAt(int sound, int x8, int y8, int volume)
        {
            Log.Add("sound " + sound + " at " + x8 + "/" + y8 + " volume " + volume);
        }

        // ------------------------------------------------- IUWMobileObjectHost (written down only)

        /// <summary>What the motion asked of the host since the last ClearLog, in order.</summary>
        public readonly List<string> Log = new List<string>();

        /// <summary>The flight came to rest (PlaceAtRest) or left the world (Remove) since the last ClearLog.</summary>
        public bool Rested;

        public bool Removed;

        /// <summary>The dungeon level the host reports (1-based).</summary>
        public int Dungeon = 1;

        /// <summary>The clock phase the host reports; a check keeps it at its clock's.</summary>
        public int Phase;

        public void ClearLog()
        {
            Log.Clear();
            Rested = false;
            Removed = false;
        }

        public int DungeonLevel => Dungeon;

        public int ClockPhase => Phase;

        public void MoveToTile(UWMobileRecord record, int oldTileX, int oldTileY, int newTileX, int newTileY)
        {
            Log.Add("tile " + newTileX + "/" + newTileY);
        }

        public bool DamageSelf(UWMobileRecord record, int damage, int type)
        {
            Log.Add("damage " + damage + " type " + type);

            return false;
        }

        public void PlaySoundAtObject(int sound, UWMobileRecord record, int volume)
        {
            Log.Add("sound " + sound + " volume " + volume);
        }

        public void Splash(UWMobileRecord record)
        {
            Log.Add("splash");
        }

        public bool TalismanBurns(UWMobileRecord record, int tileX, int tileY)
        {
            return false;
        }

        public void OnDemoted(UWMobileRecord record)
        {
            Log.Add("demoted");
        }

        public int Detonate(UWMobileRecord record, int tileX, int tileY, int owner)
        {
            Log.Add("detonate at " + tileX + "/" + tileY + " owner " + owner);

            return 0;
        }

        public void Remove(UWMobileRecord record)
        {
            Removed = true;
            Log.Add("removed");
        }

        public void PlaceAtRest(UWMobileRecord record, int octant, int quality)
        {
            Rested = true;
            Log.Add("rest " + record.TileX + "/" + record.TileY + " eighth " + record.XPos + "/" + record.YPos + " z" + record.ZPos
                + " octant " + octant + " quality " + quality);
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
    }
}
