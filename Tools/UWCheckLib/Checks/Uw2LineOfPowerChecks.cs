using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>A spell host with the second game's player record, for the spells that read or write it.</summary>
        private sealed class FakeSpellHostUw2 : FakeSpellHost, IUWSpellHostUw2
        {
            public FakeSpellHostUw2(FakeWorld world, UWCastContext cast, UWPlayerRecordUw2 record) : base(world, cast)
            {
                Record = record;
            }

            public UWPlayerRecordUw2 Record { get; }

            public UWPlayerVitals Vitals => null;

            public bool PlayerFitsAt(UWTilePos tile) { return true; }

            public void MovePlayer(int level, UWTilePos tile) { Fake.Log.Add("move " + level + " " + tile.X + "/" + tile.Y); }

            public void SwingView(int steps) { Fake.Log.Add("swing " + steps); }
        }

        /// <summary>
        /// CUTTING A LINE OF POWER (Altara's wand in the ice caverns). check_Guardian_magic_marker (uw2 SPELLS2.C:820) on a
        /// first cut: the spells' sparkle on the marker before it goes (put_effect(obj, 7, 4, 0, 7, x, y)), the quest bits, the
        /// tremor do_sfx(4, 0xF), then the two sounds; a marker of a line already cut goes without any of it, with "The spell
        /// has no noticeable effect."
        /// </summary>
        private void CheckUw2LineOfPower(CheckContext context)
        {
            Check.Group("Cutting a line of power (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("line of power", "no second game here: skipped");

                return;
            }

            UWGameSession before = Session;

            try
            {
                foreach (bool already in new[] { false, true })
                {
                    DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

                    Session = import.Session;

                    // The ice caverns' first level (26, world 3) and its marker: the hidden Guardian signet ring with id bit 13.
                    UWLevel level = import.Session.World.Levels[25];
                    UWTilePos at = new UWTilePos(-1, -1);

                    Session.AreaWalk.Process(level, 1, -1, UWAreaWalk.Objects, 0, 0, 63, 63, (tile, obj) =>
                    {
                        if (obj == null || obj.ID != UWSpecialSpellRulesUw2.GuardianSignetRing || !obj.DoorDirection
                            || !obj.IsHidden)
                            return false;

                        at = new UWTilePos(obj.TileX, obj.TileY);

                        return true;
                    });

                    if (at.X < 0)
                    {
                        Check.Bool("line of power: level 26 holds a marker", false, true);

                        return;
                    }

                    UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

                    if (already)
                        file.SetQuest(UWPlayerRecordUw2.LinesOfPowerQuest, 1 << 2);

                    FakeWorld world = new FakeWorld(_context) { Level = level, RemovesFromTiles = true };

                    world.Body.Floor = new UWSpot(at, 3, 3, 0);

                    FakeSpellHostUw2 host = new FakeSpellHostUw2(world, UWCastContext.ThePlayer, file) { Data = import, PlayerLevel = 26 };
                    bool took = Session.SpecialSpellRulesUw2.Cast(UWSpecialSpellRulesUw2.LinesOfPowerSpell, host);
                    List<string> all = new List<string>(world.Log);

                    all.AddRange(world.Shown.Log);

                    string log = string.Join(", ", all);
                    string effect = "effect " + UWAreaSpellRules.SpellEffectObjectId;
                    int lines = file.GetQuest(UWPlayerRecordUw2.LinesOfPowerQuest);

                    if (!already)
                        Check.Bool("line of power: a first cut sparkles on the marker (" + at.X + "/" + at.Y + "), takes it, shakes the view and sounds (" + log + ")",
                            took && log.Contains(effect) && log.IndexOf(effect) < log.IndexOf("remove " + UWSpecialSpellRulesUw2.GuardianSignetRing)
                            && log.Contains("shake " + UWSpecialSpellRulesUw2.CutShake) && log.Contains("sound " + UWSpecialSpellRulesUw2.CutSoundA)
                            && lines == (1 << 2), true);
                    else
                        Check.Bool("line of power: a line already cut takes the marker without sparkle, shake or sounds (" + log + ")",
                            took && log.Contains("remove " + UWSpecialSpellRulesUw2.GuardianSignetRing) && !log.Contains(effect)
                            && !log.Contains("shake") && !log.Contains("sound ") && log.Contains("general " + UWExtraSpellRulesUw2.NoEffectString), true);
                }

                // EVERY WORLD'S MARKER: the cuts in the ice caverns and on Talorus count as well as the Prison Tower's. Cast from one
                // tile west and two north of it (as at 57/6 beside Talorus' 58/4), the world's bit goes into quest 128.
                List<string> worlds = new List<string>();
                DataImport all2 = new DataImport(data, null, null, UWGameProfiles.Uw2);

                Session = all2.Session;

                for (int levelIndex = 0; levelIndex < all2.Session.World.Levels.Count; levelIndex++)
                {
                    UWLevel level = all2.Session.World.Levels[levelIndex];
                    UWTilePos at = new UWTilePos(-1, -1);

                    if (level == null || level.TileData == null)
                        continue;

                    Session.AreaWalk.Process(level, 1, -1, UWAreaWalk.Objects, 0, 0, 63, 63, (tile, obj) =>
                    {
                        if (obj == null || obj.ID != UWSpecialSpellRulesUw2.GuardianSignetRing || !obj.DoorDirection
                            || !obj.IsHidden)
                            return false;

                        at = new UWTilePos(obj.TileX, obj.TileY);

                        return true;
                    });

                    if (at.X < 0)
                        continue;

                    UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });
                    FakeWorld world = new FakeWorld(_context) { Level = level, RemovesFromTiles = true };

                    world.Body.Floor = new UWSpot(new UWTilePos(at.X - 1, at.Y + 2), 3, 3, 0);

                    FakeSpellHostUw2 host = new FakeSpellHostUw2(world, UWCastContext.ThePlayer, file) { Data = all2, PlayerLevel = levelIndex + 1 };

                    Session.SpecialSpellRulesUw2.Cast(UWSpecialSpellRulesUw2.LinesOfPowerSpell, host);
                    worlds.Add((levelIndex + 1) + ":" + file.GetQuest(UWPlayerRecordUw2.LinesOfPowerQuest));
                }

                Check.Str("line of power: each world's marker cut from beside it sets its own bit (level:quest 128)", string.Join(" ", worlds),
                    "16:1 18:2 26:4 33:8 48:16 49:32 57:64 69:128");
            }
            finally
            {
                Session = before;
            }
        }
    }
}
