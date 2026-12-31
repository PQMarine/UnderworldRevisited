#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S AUTOMAP THAT CAN BE OFF, AND ITS MAP SCRAPS, as Underworld
    /// Exhumed has them. player->automap says whether the player knows where they are: while it is off the
    /// tiles drawn are not written down (3d/GRIDDB.C grdb_elem), the map opens on the level of player->map_scrap
    /// and shows no arrow (ui/AUTOMAP.C). A teleport trap can stop it (event/TRIGGER.C), the Ethereal Void
    /// stops it while the player is there (game/GAMEWRAP.C do_level_hacks), and stepping onto a tile the map
    /// knows starts it again (motion/PHYSICS.C player_newsq).
    ///
    /// A bit of a map (obj/USEITEMS.C UseBook) carries the sections it shows in its link, 0x200 plus a mask; once
    /// copied the link is 0x200, and using it again opens the map on the level it covers. Its map and notes lie
    /// in the pages from level 0x47 + quality, which have no map block: 74 and 79 in the shipped file.
    ///
    /// The state is in the player's record, so it is saved with it. Without a record (the session before its first
    /// save) there is no such state, and whoever asks takes the automap as on.
    ///
    /// The other two that set the flag are in their rules: the Locate spell (combat/SPELLS2.C, UWExtraSpellRulesUw2)
    /// and waking from the Void (game/SKILLS.C, UWSessionDeathSeat); the crystal ball draws on the remote camera (hack 2) and
    /// leaves the player's automap alone.
    /// </summary>
    public sealed class UWAutomapStateUw2
    {
        private readonly UWPlayerRecordUw2 _record;

        internal UWAutomapStateUw2(UWPlayerRecordUw2 record)
        {
            _record = record;
        }

        /// <summary>The Ethereal Void's world (Underworld Exhumed game/GAMEWRAP.C do_level_hacks).</summary>
        public const int VoidWorld = 8;

        /// <summary>map_section: a point this close to the map's middle (squared) is section 0.</summary>
        public const int MiddleSectionSquared = 0x51;

        /// <summary>The tile a section's distance counts from.</summary>
        public const int MapMiddle = 0x20;

        /// <summary>The sum of a scrap's new tiles is divided by this for the experience.</summary>
        public const int ExperienceDivisor = 20;

        /// <summary>The note's place on the screen less this, by three, is the tile (update_map_scraps).</summary>
        public const int NoteTileLeft = 10;

        public const int NoteTileBottom = 7;

        public const int PixelsATile = 3;

        /// <summary>A byte's low nibble: 1 to 9 a tile known, 0xA and up one seen but not known.</summary>
        private const int TypeMask = 0xF;

        /// <summary>The tile types are stored in rows of 64, x and y running from 1 to 0x3F.</summary>
        private const int LastTile = 0x3F;

        private const int RowShift = 6;

        public bool IsOn => (_record.Record[UWPlayerRecordUw2.AutomapByteOffset] & UWPlayerRecordUw2.AutomapBit) != 0;

        /// <summary>do_gem's player->automap = 1.</summary>
        public void TurnOn()
        {
            SetOn(true);
        }

        private void SetOn(bool on)
        {
            byte[] record = _record.Record;

            record[UWPlayerRecordUw2.AutomapByteOffset] = (byte)(on
                ? record[UWPlayerRecordUw2.AutomapByteOffset] | UWPlayerRecordUw2.AutomapBit
                : record[UWPlayerRecordUw2.AutomapByteOffset] & ~UWPlayerRecordUw2.AutomapBit);
        }

        /// <summary>AutoMap: the level the map opens on, and the scrap's switch taken back. Without the automap
        /// the level of map_scrap; a high bit there (a bit of a map used) overrides both.</summary>
        public int OpeningLevel(int playerLevel)
        {
            int scrap = _record.Record[UWPlayerRecordUw2.MapScrapOffset];
            int level = IsOn ? playerLevel : scrap;

            if ((scrap & 0x80) != 0)
            {
                level = ~scrap & 0xFF;
                _record.Record[UWPlayerRecordUw2.MapScrapOffset] = (byte)level;
            }

            return level;
        }

        /// <summary>ExitAutoMap: the level shown is remembered.</summary>
        public void LeaveMap(int level)
        {
            _record.Record[UWPlayerRecordUw2.MapScrapOffset] = (byte)level;
        }

        /// <summary>UseBook: the next map opens on this level.</summary>
        public void OpenOnScrap(int level)
        {
            _record.Record[UWPlayerRecordUw2.MapScrapOffset] = (byte)~level;
        }

        /// <summary>UseTrap's TRAP_TELEPORT with the setup's bit 2: the map keeps the level left.</summary>
        public void StopByTrap(int playerLevel)
        {
            if (IsOn)
                _record.Record[UWPlayerRecordUw2.MapScrapOffset] = (byte)playerLevel;

            SetOn(false);
        }

        /// <summary>do_level_hacks: the Void takes the automap away on arrival and gives it back on leaving.</summary>
        public void ChangeLevel(int fromLevel, int toLevel)
        {
            if ((fromLevel - 1) / UWScheduleRulesUw2.LevelsPerWorld == VoidWorld)
                SetOn(UWBinary.ReadU16(_record.Record, UWPlayerRecordUw2.SavedAutomapOffset) != 0);

            if ((toLevel - 1) / UWScheduleRulesUw2.LevelsPerWorld == VoidWorld)
            {
                UWBinary.Write16(_record.Record, UWPlayerRecordUw2.SavedAutomapOffset, IsOn ? 1 : 0);
                SetOn(false);
            }
        }

        /// <summary>player_newsq: a tile the map knows puts the automap on again.</summary>
        public void EnterTile(byte automapByte)
        {
            int type = automapByte & TypeMask;

            if (!IsOn && type != 0 && type < UWLevel.FirstUndiscoveredType)
                SetOn(true);
        }

        /// <summary>map_section: which of the map's sections a point relative to its middle lies in, 0 the middle,
        /// 1 to 7 round it. The sections are not all the same size, as in the original.</summary>
        public static int Section(int x, int y)
        {
            int sum = 0;

            if ((x * x) + (y * y) <= MiddleSectionSquared)
                return 0;

            if (y < 0)
            {
                y = -y;
                x = -x;
                sum = 0x1C;
            }

            if (x < 0)
            {
                int turned = y;

                y = -x;
                x = turned;
                sum += 0xE;
            }

            if (y < x)
                sum += y * 7 / x;
            else
                sum += 0xE - (x * 7 / y);

            sum = (sum / 8) + 1;

            return sum > 7 ? 7 : sum;
        }

        /// <summary>update_map_scraps' first loop: the scrap's map with every tile outside the sections made
        /// unseen. It ORs the unseen code into the byte, so a known tile does not always come out as its own
        /// code, as in the original.</summary>
        public static byte[] ScrapShown(byte[] scrapMap, int sections)
        {
            byte[] shown = (byte[])scrapMap.Clone();

            for (int y = LastTile; y >= 1; y--)
            {
                for (int x = 1; x <= LastTile; x++)
                {
                    if (((sections >> Section(x - MapMiddle, y - MapMiddle)) & 1) != 0)
                        continue;

                    int at = (y << RowShift) + x;
                    int code = shown[at] & TypeMask;

                    if (code >= 6 && code <= 9)
                        code = 0xB;
                    else if (code <= 5)
                        code += 0xA;

                    shown[at] |= (byte)code;
                }
            }

            return shown;
        }

        /// <summary>update_map_scraps: what the scrap shows, into the level's map and notes. A tile takes the
        /// scrap's byte where the level's map has nothing, or where it has only seen one the scrap knows; a note
        /// comes along when its tile lies in the sections and the page has room. The answer is the experience,
        /// a level's worth per tile, a twentieth in all, for player_get_exp.</summary>
        public static int CopyScrap(byte[] scrapMap, IList<UWLevel.MapNote>? scrapNotes, int sections, int level,
            byte[] levelMap, IList<UWLevel.MapNote>? levelNotes)
        {
            byte[] shown = ScrapShown(scrapMap, sections);
            int experience = 0;

            for (int y = LastTile; y >= 1; y--)
            {
                for (int x = 1; x < LastTile; x++)
                {
                    int at = (y << RowShift) + x;
                    int scrap = shown[at] & TypeMask;
                    int own = levelMap[at] & TypeMask;

                    if (own != 0 && (scrap >= UWLevel.FirstUndiscoveredType || own < UWLevel.FirstUndiscoveredType))
                        continue;

                    experience += (level / UWScheduleRulesUw2.LevelsPerWorld) + 1;
                    levelMap[at] = shown[at];
                }
            }

            if (scrapNotes == null || levelNotes == null)
                return experience / ExperienceDivisor;

            foreach (UWLevel.MapNote note in scrapNotes)
            {
                int tileX = (note.X - NoteTileLeft) / PixelsATile;
                int tileY = (note.Y - NoteTileBottom) / PixelsATile;
                int section = Section(tileX - MapMiddle, tileY - MapMiddle);

                if (((sections >> section) & 1) != 0 && UWMapNoteRules.CanAddNote(levelNotes.Count))
                    levelNotes.Add(note);
            }

            return experience / ExperienceDivisor;
        }
    }
}
