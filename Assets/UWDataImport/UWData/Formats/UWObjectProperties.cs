#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Properties that apply to whole object ranges. Stored in OBJECTS.DAT, which
    /// contains several tables in a row.
    ///
    /// So far only the light source table and the table of ranged weapons and projectiles
    /// are evaluated; the remaining tables are
    /// noted with their offsets so they can be added later.
    /// </summary>
    public class UWObjectProperties
    {
        /// <summary>First object id that has an entry in the light table.</summary>
        public const int LightSourceFirstId = 0x0090;

        /// <summary>Number of entries in the light table.</summary>
        public const int LightSourceCount = 16;

        /// <summary>Highest brightness value according to the format description.</summary>
        public const int MaxBrightness = 4;

        private const int MeleeWeaponsOffset = 0x0002;
        private const int RangedWeaponsOffset = 0x0082;
        private const int ArmourOffset = 0x00B2;
        private const int CrittersOffset = 0x0132;
        private const int ContainersOffset = 0x0D32;
        private const int LightSourcesOffset = 0x0D62;
        public const int AnimationOffset = 0x0DA2;

        private readonly byte[] _brightness = new byte[LightSourceCount];
        private readonly byte[] _duration = new byte[LightSourceCount];

        public UWObjectProperties(string dataPath)
        {
            string file = Path.Combine(dataPath, "OBJECTS.DAT");

            if (!File.Exists(file))
                return;

            byte[] data = File.ReadAllBytes(file);

            LoadLightSources(data);
            LoadRangedObjects(data);
        }

        /// <summary>Number of entries in the table of ranged weapons and projectiles: the
        /// lower four bits of the object number select the entry.</summary>
        public const int RangedObjectCount = 16;

        private readonly byte[] _rangedDamage = new byte[RangedObjectCount];

        private readonly byte[] _rangedSpeed = new byte[RangedObjectCount];

        private readonly byte[] _rangedType = new byte[RangedObjectCount];

        /// <summary>
        /// Ranged weapons and projectiles: three bytes each, damage, speed, weapon type.
        ///
        /// The entry depends only on the lower four bits of the object number - arrow, bolt,
        /// fireball and lightning all lie in the same block of sixteen starting at 0x10.
        /// </summary>
        private void LoadRangedObjects(byte[] data)
        {
            for (int entry = 0; entry < RangedObjectCount; entry++)
            {
                int offset = RangedWeaponsOffset + (entry * 3);

                if (offset + 2 >= data.Length)
                    break;

                _rangedDamage[entry] = data[offset];
                _rangedSpeed[entry] = data[offset + 1];
                _rangedType[entry] = data[offset + 2];
            }
        }

        /// <summary>Base damage of a projectile. For a spell projectile this is the whole
        /// damage; only for physical projectiles does the original factor in the Missile
        /// skill (weapon type 0xC0).</summary>
        public int GetRangedDamage(int objectId)
        {
            return _rangedDamage[objectId & 0xF];
        }

        /// <summary>
        /// How fast a projectile flies.
        ///
        /// The reference reads this byte as AMMUNITION TYPE - which ammunition a ranged weapon
        /// fires. That does not add up: sling, bow and crossbow all carry the same 15
        /// there, and 15 plus 16 would be the jeweled bow.
        ///
        /// Read as SPEED everything falls into place: crossbow bolt 26, arrow 22, sling stone
        /// 15, thrown rock 10 - exactly the order one expects. And for the
        /// spell projectiles fireball 24, lightning 20, Magic Missile 15; in the original the lightning is
        /// faster than the Magic Missile and cannot be caught up with, whereas the Missile is slower than
        /// walking. The reference indeed uses the value where the trajectory
        /// is concerned (GetPitchToGTarg).
        /// </summary>
        public int GetRangedSpeed(int objectId)
        {
            return _rangedSpeed[objectId & 0xF];
        }

        /// <summary>Weapon type. 0xC0 are the physical projectiles.</summary>
        public int GetRangedType(int objectId)
        {
            return _rangedType[objectId & 0xF];
        }

        private void LoadLightSources(byte[] data)
        {
            for (int i = 0; i < LightSourceCount; i++)
            {
                int offset = LightSourcesOffset + (i * 2);

                if (offset + 1 >= data.Length)
                    break;

                // The format description lists brightness first, then duration. The data
                // says the opposite: read that way a candle (12) would be brighter than a torch
                // (3), and the taper would have duration 3 instead of the documented 0 for
                // "never goes out" - of all things the example from the description itself.
                // The other way round gives a consistent picture: lantern 4 (the maximum),
                // torch 2, candle 1, taper 3 and burning indefinitely.
                _duration[i] = data[offset];
                _brightness[i] = data[offset + 1];
            }
        }

        /// <summary>
        /// Brightness of a light source, 0 to 4. 0 means the object emits no light.
        /// For objects outside the light table 0 is returned.
        /// </summary>
        public int GetLightBrightness(int objectId)
        {
            int index = objectId - LightSourceFirstId;

            if (index < 0 || index >= LightSourceCount)
                return 0;

            return _brightness[index];
        }

        /// <summary>
        /// Burn duration of a light source. 0 means it never goes out.
        /// </summary>
        public int GetLightDuration(int objectId)
        {
            int index = objectId - LightSourceFirstId;

            if (index < 0 || index >= LightSourceCount)
                return 0;

            return _duration[index];
        }

        public bool IsLightSource(int objectId)
        {
            return GetLightBrightness(objectId) > 0;
        }
    }
}
