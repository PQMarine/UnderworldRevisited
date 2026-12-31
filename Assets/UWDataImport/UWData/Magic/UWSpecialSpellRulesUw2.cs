#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CLASS 13 (special_spells, Underworld Exhumed uw2 combat/SPELLS.C:944; UW2 plan phase 4,
    /// list item 3). Only Map Area has runes; the rest come from things or creatures.
    ///
    ///   0        cut a line of power: a Guardian marker within two squares
    ///   2        Mind Blast, a creature's (not built: the creatures' own spells)
    ///   3, 4     the view swings, and unless the player resists, he hallucinates (level 2)
    ///   5        hallucination level 3
    ///   7        Map Area: a circle round the player onto the automap
    ///   8, 9     the acid and snowball missiles, a creature's as well (the yeti's snowball, spell 73)
    ///   12-15    mana of strength 3, 7, 11, 15 (class 10)
    /// </summary>
    public sealed class UWSpecialSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SpecialSpellRulesUw2).</summary>
        public UWSpecialSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int MajorClass = 13;

        public const int LinesOfPowerSpell = 0;

        public const int MindBlastSpell = 2;

        public const int MapAreaSpell = 7;

        public const int AcidSpell = 8;

        public const int SnowballSpell = 9;

        public const int FirstManaSpell = 12;

        public const int LastManaSpell = 15;

        // game_sprint numbers of block 1, one more in ours.
        public const int VisionDistortsString = 0xF3 + 1;

        public const int SuddenAwarenessString = 0x113 + 1;

        /// <summary>The view's swing either way, in the original's pitch steps (SPELLS.C:979).</summary>
        public const int SwingSteps = 3;

        /// <summary>The intelligence check against this keeps the mind clear (SPELLS.C:980).</summary>
        public const int ResistTarget = 20;

        /// <summary>The flash of a mind that kept clear (fill_FB(0x5F)).</summary>
        public const int ClearMindFlashColour = 0x5F;

        public const float ClearMindFlashSeconds = 0.1f;

        /// <summary>The item of a line of power: an invisible Guardian signet ring with id bit 13 (SPELLS2.C:820).</summary>
        public const int GuardianSignetRing = 0x35;

        /// <summary>The squares round the player the search walks (gronk_area(ThePlayer, 1, ..., 0x80, 0, 2)).</summary>
        public const int MarkerRadius = 2;

        /// <summary>The sounds of a cut line (play_effect_here 0x12 and 0x2A, SPELLS2.C:809).</summary>
        public const int CutSoundA = 0x12;

        public const int CutSoundB = 0x2A;

        /// <summary>What the two sounds add to their own volume (SPELLS2.C:809-810).</summary>
        public const int CutVolumeA = 0x28;

        public const int CutVolumeB = 0x14;

        /// <summary>The sparkle on a marker cut for the first time: put_effect(obj, 7, 4, 0, 7, x, y), the spells'
        /// sparkle (UWAreaSpellRules.SpellEffectObjectId) at seven eighths of the ring's height (SPELLS2.C:832).</summary>
        public const int CutSparkleEighths = UWAreaSpellRules.SpellEffectEighths;

        /// <summary>... and the tremor after it: do_sfx(4, 0xF), set_effect(0x40, 0xF &lt;&lt; 1) (SPELLS2.C:842).</summary>
        public const int CutShake = 0xF << 1;

        public static bool IsBuilt(int minor)
        {
            return minor != MindBlastSpell;
        }

        /// <summary>special_spells. False for a minor that does nothing.</summary>
        public bool Cast(int minor, IUWSpellHost host)
        {
            IUWSpellHostUw2? player = host.HasPlayer ? host as IUWSpellHostUw2 : null;

            if (minor >= FirstManaSpell && minor <= LastManaSpell)
            {
                // do_spell(10, (sub - 11) * 4 - 1): 3, 7, 11, 15; restore_mana works for the player only.
                if (host.HasPlayer)
                    host.RestoreManaFromSpell(((minor - 11) * 4) - 1);

                return true;
            }

            // do_spell(5, 4) and do_spell(5, 6): the acid and the snowball as missile spells, the mana already paid -
            // class 13 is no missile class for player_cast. FOR EVERY CASTER: special_spells passes who on to
            // do_spell (SPELLS.C:1006-1010), and the yeti casts spell 73 (class 13, minor 9) from both its slots, so a
            // creature's acid or snowball must work too and the player test comes after.
            if (minor == AcidSpell)
                return _session.SpellCasting.ApplyEffect(new UWRunicMagic.Spell(-1, UWSpellCasting.ProjectileMajorClass, AcidMissile, 0), false, host);

            if (minor == SnowballSpell)
                return _session.SpellCasting.ApplyEffect(new UWRunicMagic.Spell(-1, UWSpellCasting.ProjectileMajorClass, SnowballMissile, 0), false, host);

            if (player == null)
                return false;

            switch (minor)
            {
                case LinesOfPowerSpell:
                    return CutLineOfPower(host, player);

                case 3:
                case 4:
                    player.SwingView(_session.Random.Next(2) == 0 ? -SwingSteps : SwingSteps);

                    if (player.Vitals.Needs.Hallucination > 0
                        || UWSkillCheck.IsSuccess(_session.SkillCheck.Check(player.Vitals.Skills.Intelligence, ResistTarget)))
                    {
                        host.World.Presentation.FlashWindow(ClearMindFlashColour, ClearMindFlashSeconds);

                        return true;
                    }

                    Hallucinate(host, player, 2);

                    return true;

                case 5:
                    Hallucinate(host, player, 3);

                    return true;

                case MapAreaSpell:
                    return MapArea(host, player);

                default:
                    return false;
            }
        }

        /// <summary>Class 5's minors special_spells passes on: the acid and the snowball.</summary>
        public const int AcidMissile = 4;

        public const int SnowballMissile = 6;

        private void Hallucinate(IUWSpellHost host, IUWSpellHostUw2 player, int level)
        {
            host.World.Presentation.AddGeneralMessage(VisionDistortsString);
            player.Vitals.Needs.SetHallucination(level);
        }

        // ------------------------------------------------- Map Area

        /// <summary>Map Area's radius (SPELLS.C:994): Casting, plus Casting - 13 more above 15, / 5 + 2.</summary>
        public static int MapAreaRadius(int casting)
        {
            int r = casting;

            r += r > 15 ? r - 13 : 0;

            return (r / 5) + 2;
        }

        /// <summary>Map Area: not in the Void; else the circle round the player's square onto the map, "You gain
        /// a sudden awareness of your surroundings."</summary>
        private bool MapArea(IUWSpellHost host, IUWSpellHostUw2 player)
        {
            UWLevel? level = host.World.Level;

            if (level == null || UWExtraSpellRulesUw2.WorldOf(level.LevelNumber) == UWExtraSpellRulesUw2.VoidWorld)
            {
                host.World.Presentation.AddGeneralMessage(UWExtraSpellRulesUw2.NoEffectString);

                return true;
            }

            UWTerrainUw2? terrain = host.Data != null ? host.Data.GameData.Terrain.Uw2 : null;
            UWTilePos at = _session.SpellCasting.CasterTile(host);

            MapCircle(level, terrain, at.X, at.Y, MapAreaRadius(player.Vitals.Skills.GetSkill(UWSkill.Casting)));
            host.World.Presentation.AddGeneralMessage(SuddenAwarenessString);

            return true;
        }

        /// <summary>
        /// automap_area with clip_circle (uw2 ui/AUTOMAP.C:130, combat/SPELLS.C:935), step for step: x and y from
        /// the centre less r to the centre plus r; a square outside the circle ((x - cx)^2 + (y - cy)^2 &gt; r^2) is
        /// passed over; then an x below 1 becomes 1, an x of 0x3F or more ends the row, and so does a y below 1 or
        /// of 0x3F or more. The byte written is the tile's type and its floor's terrain, no door, bridge or stair
        /// (the original's object loop assigns nothing).
        /// </summary>
        public static void MapCircle(UWLevel level, UWTerrainUw2? terrain, int centreX, int centreY, int radius)
        {
            if (level.AutomapTiles == null)
                return;

            for (int y = centreY - radius; y <= centreY + radius; y++)
            {
                for (int x = centreX - radius; x <= centreX + radius; x++)
                {
                    int dx = x - centreX;
                    int dy = y - centreY;

                    if ((dx * dx) + (dy * dy) > radius * radius)
                        continue;

                    if (x < 1)
                        x = 1;

                    if (x >= 0x3F || y < 1 || y >= 0x3F)
                        break;

                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null)
                        continue;

                    int terrainClass = terrain != null ? terrain.Class(tile.TextureFloor) : 0;

                    level.AutomapTiles[new UWTilePos(x, y).Index] = UWAutomapCode.Compose((int)tile.TileType, 0, terrainClass, UWGame.Uw2);
                }
            }
        }

        // ------------------------------------------------- Lines of power

        /// <summary>
        /// thump_your_magic_twanger_froggie and check_Guardian_magic_marker (SPELLS2.C:804, :820): the first
        /// Guardian marker within two squares is taken away; if this world's line was not cut yet its bit goes into
        /// quest byte 128, all eight set quest 14, the ice caverns (world 3) quest 52, and the line's sounds play.
        /// A marker of a line already cut goes as well, without the sounds: "The spell has no noticeable effect."
        /// A first cut sparkles on the marker before it goes and shakes the view (put_effect(obj, 7, 4, 0, 7, x, y),
        /// do_sfx(4, 0xF)).
        /// </summary>
        private bool CutLineOfPower(IUWSpellHost host, IUWSpellHostUw2 player)
        {
            UWLevel? level = host.World.Level;
            bool cut = false;

            if (level != null)
            {
                int world = UWExtraSpellRulesUw2.WorldOf(level.LevelNumber);
                int bit = world >= 1 ? 1 << (world - 1) : 0;

                _session.AreaWalk.Square(level, _session.SpellCasting.CasterTile(host), MarkerRadius, 1, host.Cast.AttackerIndex,
                    UWAreaWalk.Objects, (tile, target) =>
                    {
                        if (target == null || target.ID != GuardianSignetRing || !target.DoorDirection || !target.IsHidden)
                            return false;

                        target.DoorDirection = false;

                        int lines = player.Record?.GetQuest(UWPlayerRecordUw2.LinesOfPowerQuest) ?? 0;
                        bool already = (lines & bit) != 0;

                        if (!already)
                            host.World.Objects.ShowEffectAt(target, UWAreaSpellRules.SpellEffectObjectId,
                                UWAreaSpellRules.EffectSeconds, CutSparkleEighths);

                        host.World.Objects.Remove(target);

                        if (already)
                            return true;

                        lines |= bit;
                        player.Record?.SetQuest(UWPlayerRecordUw2.LinesOfPowerQuest, lines);

                        if (lines == 0xFF)
                            player.Record?.SetQuest(UWPlayerRecordUw2.AllLinesCutQuest, 1);

                        if (world == 3)
                            player.Record?.SetQuest(UWPlayerRecordUw2.IceLineCutQuest, 1);

                        cut = true;

                        if (host.World.Presentation != null)
                            host.World.Presentation.ShakeScreen(CutShake);

                        return true;
                    });
            }

            if (cut)
            {
                // play_effect_here(0x12, 0x40, 0x28) and (0x2A, 0x40, 0x14): louder than their entries (sound audit).
                host.World.Presentation.PlaySoundAtPlayer(CutSoundA, CutVolumeA);
                host.World.Presentation.PlaySoundAtPlayer(CutSoundB, CutVolumeB);
            }
            else
                host.World.Presentation.AddGeneralMessage(UWExtraSpellRulesUw2.NoEffectString);

            return true;
        }
    }
}
