using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Spells read out of the disassembly: Detect Monsters, the poison, Summon Monster's choice
    /// and the damage a blast does to objects.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The picture each rune spell shows itself by (UWRunicMagic.TryGetPicture), by its number: "o" a missile of
        /// OBJECTS.GR, else SPELLS.GR.</summary>
        private static string SpellPictures(IUWGameProfile game)
        {
            UWRunicMagic magic = new UWGameSession(game).RunicMagic;
            List<string> shown = new List<string>();

            foreach (UWRunicMagic.Spell spell in magic.AllSpells)
                if (magic.TryGetPicture(spell.RuneSequence, out UWTexture.TextureTypes type, out int index))
                    shown.Add(spell.Index + ":" + (type == UWTexture.TextureTypes.OBJECTS ? "o" : string.Empty) + index);

            return string.Join(" ", shown);
        }

        private static void CheckDetectMonsters()
        {
            Check.Group("Detect Monsters");

            Check.Str("spell pictures: the first game's", SpellPictures(UWGameProfiles.Uw1),
                "0:17 1:15 2:o23 4:6 5:0 6:5 7:1 12:13 13:7 14:19 15:o21 17:16 18:3 20:2 22:10 24:o20 27:9 34:20 35:14 36:4 39:8 42:18 44:12 46:11");
            Check.Str("spell pictures: the second game's", SpellPictures(UWGameProfiles.Uw2),
                "1:6 2:o23 3:21 5:23 6:5 9:15 10:o27 13:1 14:0 19:o21 20:25 22:19 23:3 26:16 28:11 29:22 31:10 32:2 33:o20 39:20 42:26 45:9 57:4 58:17 59:24 61:18");

            // DetectMonster_seg038_134E: range 10 (strictly below), skill 0x2D, difficulty 0xF
            // minus the stealth nibble, and the second message above min(most, 3).
            ExpectInt("detect: range is ten", UWMiscSpellRules.DetectRange, 10);
            ExpectInt("track: range is eight (ovr143_0 hands 8 to the same search)", UWMiscSpellRules.TrackRange, 8);
            ExpectInt("detect: stealth 5 gives difficulty 10", UWMiscSpellRules.GetDetectDifficulty(5), 10);
            ExpectInt("detect: no second message for 3 and 3", UWMiscSpellRules.GetSecondDirection(new[] { 3, 0, 3, 0, 0, 0, 0, 0 }, 0, 0), -1);
            ExpectInt("detect: a second message for 4 and 4", UWMiscSpellRules.GetSecondDirection(new[] { 4, 0, 0, 4, 0, 0, 0, 0 }, 0, 0), 3);
            ExpectInt("detect: a second from the random start on", UWMiscSpellRules.GetSecondDirection(new[] { 6, 5, 0, 0, 0, 7, 0, 0 }, 5, 3), 0);
            ExpectInt("detect: never the first direction again", UWMiscSpellRules.GetSecondDirection(new[] { 9, 0, 0, 0, 0, 0, 0, 0 }, 0, 0), -1);
            ExpectInt("detect: one east and three north is north-east, as in the original", UWShrineRules.GetCardinalDirection(0, 0, 1, 3), 1);
            ExpectInt("detect: one step east counts as north-east (integer halves)", UWShrineRules.GetCardinalDirection(0, 0, 1, 0), 1);
        }

        private void CheckPoisonSpell()
        {
            Check.Group("Poison spell");

            // Poison_seg038_3307_834: 5 dice of 4, type 0x13, no lasting poison.
            // The distance cull: frozen only when far from the player AND from the view.
            ExpectBool("cull: far from both freezes", UWCritterRules.IsFarFromBoth(11, 0, 0, 11, Session.Rules.Critter.Sense.FarTilesSquared), true);
            ExpectBool("cull: near the camera trap's view stays awake", UWCritterRules.IsFarFromBoth(20, 20, 3, 0, Session.Rules.Critter.Sense.FarTilesSquared), false);
            ExpectBool("cull: near the player stays awake", UWCritterRules.IsFarFromBoth(6, 8, 30, 30, Session.Rules.Critter.Sense.FarTilesSquared), false);

            ExpectInt("poison: damage type is poison and magic", UWTargetSpellRules.PoisonDamageType, 0x13);

            // The bounds straight from the lowest and the highest roll of every die. Waiting for 5 and 20 to show up
            // by rolling would fail now and then: each needs all five dice at one end (1 in 1024).
            Session.Random.Use(new FixedRandomSource(false));
            int min = Session.TargetSpellRules.RollPoisonDamage();
            Session.Random.Use(new FixedRandomSource(true));
            int max = Session.TargetSpellRules.RollPoisonDamage();
            Session.Random.Use(null);

            ExpectInt("poison: at least 5", min, 5);
            ExpectInt("poison: at most 20", max, 20);
            ExpectInt("poison: a poison-proof creature without magic resistance takes nothing",
                Session.DamageTypes.Scale(UWDamageTypes.Poison, 12, UWTargetSpellRules.PoisonDamageType), 0);
            ExpectInt("poison: an ordinary creature takes it all",
                Session.DamageTypes.Scale(0, 12, UWTargetSpellRules.PoisonDamageType), 12);
        }

        /// <summary>
        /// SUMMON MONSTER'S CHOICE (Class8Spells_seg038_E45): id = 0x40 + level +
        /// RNG % level - the upper half -, never a passive kind, a swimmer, an empty row or 0x7B/0x7C.
        /// </summary>
        private void CheckSummonRoll(DataImport data)
        {
            Check.Group("Summon Monster");

            if (data.GameData.ObjectClassProperties == null)
            {
                Fail("summon", "no creature table");
                return;
            }

            bool inRange = true;
            bool fits = true;

            for (int at = 0; at < 400; at++)
            {
                int id = Session.SummonSpellRules.RollMonster(12, data.GameData.ObjectClassProperties);

                if (id < 0)
                    continue;

                inRange &= id >= 0x40 + 12 && id < 0x40 + 24;

                UWObjectClassProperties.Critter kind;

                fits &= data.GameData.ObjectClassProperties.TryGetCritter(id, out kind)
                    && kind.Vitality != 0 && (kind.Passiveness & 0x42) == 0 && id != 0x7B && id != 0x7C;
            }

            ExpectBool("summon: casting 12 draws from 0x4C to 0x57", inRange, true);
            ExpectBool("summon: never a passive kind, a swimmer or an empty row", fits, true);
            ExpectBool("summon: casting 12 finds something", Session.SummonSpellRules.RollMonster(12, data.GameData.ObjectClassProperties) >= 0, true);

            // A creature made at runtime takes a slot from the level's free list at once, below
            // 256 (UWLevel.TryPlaceInFreeMobileSlot). The creature stays in the level; the runner
            // reloads the world after this group (MutatesData), so the object-limit count that
            // runs later sees fresh levels.
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 8 ? data.Session.World.Levels[8] : null;
            UWNpc newNpc = new UWNpc(70);
            int slot;
            bool placed = level != null && level.TryPlaceInFreeMobileSlot(newNpc, out slot) && slot >= 2 && slot < 256
                && level.Masterlist[slot] == newNpc;

            ExpectBool("summon: a new creature gets a mobile slot from the free list", placed, true);

            // ...and it is on the list of active critters in the saved block, else the original
            // never moves it (a summoned goblin would stand frozen there).
            string arkPath = data.GameData.DataPath != null ? Path.Combine(data.GameData.DataPath, "LEV.ARK") : null;

            if (!placed || arkPath == null || !File.Exists(arkPath))
            {
                Fail("summon: a creature made in play is on the active list after saving", "no slot or no LEV.ARK");
                return;
            }

            byte[] ark = File.ReadAllBytes(arkPath);
            uint offset = BitConverter.ToUInt32(ark, 2 + (8 * 4));
            byte[] original = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(ark, (int)offset, original, 0, original.Length);

            UWTile tile = level.GetTile(32, 32);

            if (tile.ObjectsInTile == null)
                tile.ObjectsInTile = new List<UWObject>();

            tile.ObjectsInTile.Add(newNpc);

            byte[] built = Session.LevelWriter.BuildBlock(level, original);
            int placedSlot = level.Masterlist.IndexOf(newNpc);

            ExpectBool("summon: a creature made in play is on the active list after saving",
                UWLevArkCodec.ReadActiveMobiles(built, 0).Contains(placedSlot), true);
        }

        /// <summary>
        /// DAMAGE TO OBJECTS (DamageObjectAndDoors, DamageObject_Debris, DetonateProjectile):
        /// the blast dice of fireball and lightning bolt, the wear by quality
        /// class and bit 13, and the remains - fire takes a pile of debris away, smoke one time
        /// in four.
        /// </summary>
        private void CheckObjectDamage(string dataPath)
        {
            Check.Group("Damage to objects");

            ExpectBool("blast: the fireball explodes",
                UWObjectDamageRules.TryGetBlast(0x14, out int count, out int range, out int type), true);
            ExpectInt("blast: fireball 10 dice", count, 10);
            ExpectInt("blast: ... of 6", range, 6);
            ExpectInt("blast: ... fire 0x0B", type, 0x0B);
            UWObjectDamageRules.TryGetBlast(0x15, out count, out range, out type);
            ExpectInt("blast: lightning bolt 6 dice", count, 6);
            ExpectInt("blast: ... of 5", range, 5);
            ExpectInt("blast: ... magic 3", type, 3);
            ExpectBool("blast: the magic missile does not explode",
                UWObjectDamageRules.TryGetBlast(0x17, out _, out _, out _), false);

            ExpectBool("wear: class 0 loses it all", Session.ObjectDamageRules.Wear(40, 35, 0, false, out int quality), false);
            ExpectInt("wear: 40 - 35", quality, 5);
            Session.ObjectDamageRules.Wear(40, 35, 2, false, out quality);
            ExpectInt("wear: class 2 a quarter (35 >> 2 = 8)", quality, 32);
            ExpectBool("wear: class 3 immune", Session.ObjectDamageRules.Wear(40, 60, 3, false, out quality), false);
            ExpectInt("wear: class 3 unchanged", quality, 40);
            ExpectBool("wear: bit 13 protects", Session.ObjectDamageRules.Wear(1, 60, 0, true, out quality), false);
            ExpectBool("wear: at 0 destroyed", Session.ObjectDamageRules.Wear(20, 20, 0, false, out quality), true);
            ExpectInt("wear: never below 0", quality, 0);
            ExpectBool("wear: class 1 halves 1 to nothing", Session.ObjectDamageRules.Wear(1, 1, 1, false, out _), false);

            // A thing with a body keeps its wear in the quality (damage_object).
            UWObject barrel = new UWObject(0x15D) { Quality = 40 };

            UWObjectDamageRules.KeepWear(barrel, 33, 40);
            ExpectInt("keep wear: the hit points into the quality", barrel.Quality, 33);
            UWObjectDamageRules.KeepWear(barrel, 0, 40);
            ExpectInt("keep wear: broken is 0", barrel.Quality, 0);

            UWObject whole = new UWObject(0x15D);

            UWObjectDamageRules.KeepWear(whole, 1, 1);
            ExpectInt("keep wear: quality 0 unworn stays 0 (its 1 hit point untouched)", whole.Quality, 0);
            UWObjectDamageRules.KeepWear(null, 5, 10);

            Session.Random.Use(new FixedRandomSource(false));
            ExpectBool("remains: fire and a zero roll raise smoke",
                Session.ObjectDamageRules.DecideRemains(0x05, UWDamageTypes.Fire) == UWObjectDamageRules.Remains.DebrisWithSmoke, true);
            ExpectBool("remains: fire takes a pile of debris away",
                Session.ObjectDamageRules.DecideRemains(0xD6, UWDamageTypes.Fire) == UWObjectDamageRules.Remains.Gone, true);
            ExpectBool("remains: lightning leaves plain debris",
                Session.ObjectDamageRules.DecideRemains(0x05, UWDamageTypes.Magic) == UWObjectDamageRules.Remains.Debris, true);
            ExpectInt("remains: lowest roll 0xD5", Session.ObjectDamageRules.RollDebrisObjectId(), 0xD5);
            ExpectInt("smoke: at least 6 units, 1.5 s (in tenths)",
                (int)Math.Round(Session.ObjectDamageRules.RollSmokeSeconds() * 10f), 15);
            Session.Random.Use(new FixedRandomSource(true));
            ExpectBool("remains: fire and 0x7FFF (& 3 = 3) no smoke",
                Session.ObjectDamageRules.DecideRemains(0x05, UWDamageTypes.Fire) == UWObjectDamageRules.Remains.Debris, true);
            ExpectInt("remains: highest roll 0xD6", Session.ObjectDamageRules.RollDebrisObjectId(), 0xD6);
            ExpectInt("smoke: at most 60 units, 15 s (in tenths)",
                (int)Math.Round(Session.ObjectDamageRules.RollSmokeSeconds() * 10f), 150);
            Session.Random.Use(null);

            ExpectBool("remains: a bag spills", UWObjectDamageRules.SpillsWhenDestroyed(0x80), true);
            ExpectBool("remains: a sword does not", UWObjectDamageRules.SpillsWhenDestroyed(0x05), false);

            UWHealth door = new UWHealth(Session);
            door.Initialise(40, 0, 0, 0, 0, -1, 0);
            door.IsProtected = true;
            ExpectBool("door: word 0 bit 13 takes no blow", door.CanTakeDamage, false);
            door.IsProtected = false;
            ExpectBool("door: without the bit a class 0 door takes one", door.CanTakeDamage, true);

            ExpectInt("hallucination: the normal 64 mask reads row 5, column 7 as texel 5*64+7",
                UWHallucinationState.ScrambledTexel((5 * 64) + 13, 7, UWHallucinationState.NormalMask64, 64), (5 * 64) + 7);
            ExpectInt("hallucination: the normal 32 mask drops the row's fraction",
                UWHallucinationState.ScrambledTexel((3 * 32) + 31, 4, UWHallucinationState.NormalMask32, 32), (3 * 32) + 4);
            ExpectInt("hallucination: a random mask lets the fraction into the column",
                UWHallucinationState.ScrambledTexel((3 * 32) + 5, 4, 0x3FF, 32), (3 * 32) + 9);
            UWHallucinationState hallucination = new UWHallucinationState();
            ExpectInt("hallucination: masks are the normal ones while off", hallucination.ScrambleMasks[4], 0xFC0);
            byte[] lightTable = UWHallucinationState.BuildLightTableEffect();
            int other = UWHallucinationState.OtherPart * 16 * 256;
            int floor = UWHallucinationState.FloorPart * 16 * 256;
            int wall = UWHallucinationState.WallPart * 16 * 256;

            // Counts the non-black entries of one part over a range of levels.
            Func<int, int, int, int> fLit = (part, first, last) =>
            {
                int lit = 0;

                for (int level = first; level <= last; level++)
                    for (int index = 0; index < 256; index++)
                        lit += lightTable[part + (level * 256) + index] != 0 ? 1 : 0;

                return lit;
            };

            ExpectBool("hallucination: a sparse green scatter on the floor right in front", fLit(floor, 3, 3) > 10 && fLit(floor, 3, 3) < 40, true);
            ExpectInt("hallucination: walls black right in front", fLit(wall, 0, 3), 0);
            ExpectInt("hallucination: 4 to 8 all black", fLit(other, 4, 8) + fLit(floor, 4, 8) + fLit(wall, 4, 8), 0);
            ExpectInt("hallucination: 9 to 11 floors black", fLit(floor, 9, 11), 0);
            ExpectInt("hallucination: 9 to 11 walls grey", fLit(wall, 10, 10), 128);
            ExpectInt("hallucination: 12 and 13 walls black", fLit(wall, 12, 13), 0);
            ExpectInt("hallucination: 12 and 13 floors grey", fLit(floor, 12, 12), 128);
            ExpectBool("hallucination: 14 a sparse purple scatter on walls", fLit(wall, 14, 14) > 25 && fLit(wall, 14, 14) < 60, true);
            ExpectInt("hallucination: 14 floors and the rest black, 15 all black",
                fLit(floor, 14, 15) + fLit(other, 9, 15) + fLit(wall, 15, 15), 0);

            string exePath = DataPath.FindExe(dataPath);

            if (exePath != null)
            {
                // The grey band is the file's row 2 of segment 51 (GOG UW.EXE), entries 0 and 1 aside.
                byte[] exe = File.ReadAllBytes(exePath);
                int differ = 0;

                for (int index = 2; index < 256; index++)
                {
                    int file = exe.Length > 0x4A430 + 0x300 ? exe[0x4A430 + 0x200 + index] : -1;
                    int ours = lightTable[floor + (12 * 256) + index];

                    differ += (file == 255 ? 255 : 0) != ours ? 1 : 0;
                }

                ExpectInt("hallucination: the grey on floors is the file's row 2", differ, 0);
            }
        }
    }
}
